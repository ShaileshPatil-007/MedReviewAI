using Azure.Messaging;
using Azure.Messaging.ServiceBus;
using Ingestion.Worker.Policies;
using Ingestion.Worker.Reading;
using Ingestion.Worker.Requests;
using Shared.Core.Messaging;
using Shared.Core.Storage;

namespace Ingestion.Worker;

/// <summary>Receives "a PDF was created" events and sends each one to the right handler.</summary>
public sealed class IngestionService(
    ServiceBusClient serviceBusClient,
    DocumentReader reader,
    RequestIngestor requestIngestor,
    PolicyIndexer policyIndexer,
    ILogger<IngestionService> logger) : BackgroundService
{
    private const string SubjectPrefix = $"/blobServices/default/containers/{RawBlobPath.ContainerName}/blobs/";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await policyIndexer.EnsureIndexAsync(stoppingToken);

        await using var processor = serviceBusClient.CreateProcessor(
            MessagingTopology.IngestionQueue,
            new ServiceBusProcessorOptions
            {
                AutoCompleteMessages = false,
                MaxConcurrentCalls = 2,
                // Keeps the lock while a long document is being read.
                MaxAutoLockRenewalDuration = TimeSpan.FromMinutes(15)
            });

        processor.ProcessMessageAsync += HandleMessageAsync;
        processor.ProcessErrorAsync += HandleErrorAsync;
        await processor.StartProcessingAsync(stoppingToken);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }

        await processor.StopProcessingAsync(CancellationToken.None);
    }

    private async Task HandleMessageAsync(ProcessMessageEventArgs args)
    {
        var cancellationToken = args.CancellationToken;
        RawBlobPath? path = null;

        try
        {
            path = ParsePath(args.Message.Body, out var receivedAt);

            // RawBlobPath is closed, so the compiler proves that these two cases are all of them.
            await (path switch
            {
                RawBlobPath.RequestDocument request =>
                    requestIngestor.IngestAsync(request, receivedAt, cancellationToken),
                RawBlobPath.PolicyDocument policy => IndexPolicyAsync(policy, cancellationToken)
            });

            await args.CompleteMessageAsync(args.Message, cancellationToken);
        }
        catch (InvalidDocumentException ex)
        {
            logger.LogWarning(ex, "Message {MessageId} was rejected", args.Message.MessageId);

            if (path is RawBlobPath.RequestDocument request)
            {
                await requestIngestor.ReportFailureAsync(request.RequestId, ex.Message, cancellationToken);
            }

            await args.DeadLetterMessageAsync(args.Message, "InvalidDocument", ex.Message, cancellationToken);
        }

        // Any other exception leaves this method. The processor then abandons the message, and
        // Service Bus delivers it again, up to five times.
    }

    private async Task IndexPolicyAsync(RawBlobPath.PolicyDocument policy, CancellationToken cancellationToken)
    {
        var text = await reader.ReadAsync(policy.BlobName, cancellationToken);
        var count = await policyIndexer.ReplaceAsync(
            policy.LineOfBusiness, policy.FileName, text.Markdown, cancellationToken);

        if (count == 0)
        {
            throw new InvalidDocumentException("The policy document contains no text.");
        }
    }

    private static RawBlobPath ParsePath(BinaryData body, out DateTimeOffset receivedAt)
    {
        CloudEvent? cloudEvent;
        try
        {
            cloudEvent = CloudEvent.Parse(body);
        }
        catch (Exception ex) when (ex is ArgumentException or System.Text.Json.JsonException)
        {
            throw new InvalidDocumentException("The message is not a CloudEvent.", ex);
        }

        // The moment the file arrived starts the clock, not the moment we got around to it.
        receivedAt = cloudEvent?.Time ?? DateTimeOffset.UtcNow;

        if (cloudEvent?.Subject is { } subject
            && subject.StartsWith(SubjectPrefix, StringComparison.Ordinal)
            && RawBlobPath.TryParse(subject[SubjectPrefix.Length..], out var path))
        {
            return path;
        }

        throw new InvalidDocumentException("The blob name does not follow the expected layout.");
    }

    private Task HandleErrorAsync(ProcessErrorEventArgs args)
    {
        logger.LogError(args.Exception, "Service Bus error during {Source} on {Entity}", args.ErrorSource, args.EntityPath);
        return Task.CompletedTask;
    }
}