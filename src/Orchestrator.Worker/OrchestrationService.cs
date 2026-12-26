using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Orchestrator.Worker.Workflow;
using Shared.Core.Contracts;
using Shared.Core.Messaging;
using Shared.Core.Serialization;
using Shared.Core.Storage;

namespace Orchestrator.Worker;

/// <summary>Receives "a request is ready" messages, runs the agents, and stores the recommendation.</summary>
public sealed class OrchestrationService(
    ServiceBusClient serviceBusClient,
    ServiceBusSender workflowTopic,
    BlobServiceClient blobServiceClient,
    ReviewWorkflow workflow,
    ILogger<OrchestrationService> logger) : BackgroundService
{
    private const string Source = "Orchestrator";
    private const int MaxDeliveryCount = 5; // Same value as orchestrator-sub in messaging.bicep.

    private readonly BlobContainerClient _container =
        blobServiceClient.GetBlobContainerClient(ProcessedBlobPath.ContainerName);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var processor = serviceBusClient.CreateProcessor(
            MessagingTopology.WorkflowTopic,
            MessagingTopology.OrchestratorSubscription,
            new ServiceBusProcessorOptions
            {
                AutoCompleteMessages = false,
                MaxConcurrentCalls = 2,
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
        RequestIngested? request;

        try
        {
            request = JsonSerializer.Deserialize<RequestIngested>(args.Message.Body, AppJson.Options);
        }
        catch (JsonException ex)
        {
            await args.DeadLetterMessageAsync(args.Message, "InvalidJson", ex.Message, cancellationToken);
            return;
        }

        if (request is null)
        {
            await args.DeadLetterMessageAsync(args.Message, "InvalidJson", "The message is empty.", cancellationToken);
            return;
        }

        var progress = new ServiceBusProgressReporter(workflowTopic, request.RequestId);

        try
        {
            var recommendation = await FindRecommendationAsync(request.RequestId, cancellationToken)
                ?? await CreateRecommendationAsync(request, progress, cancellationToken);

            await progress.ReportAsync(
                WorkflowEventKind.RecommendationReady, Source, "Recommendation is ready",
                payload: recommendation, cancellationToken: cancellationToken);

            await args.CompleteMessageAsync(args.Message, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Log the ID, never the content: these documents contain health information.
            logger.LogError(ex, "Request {RequestId} failed on attempt {Attempt}",
                request.RequestId, args.Message.DeliveryCount);

            if (args.Message.DeliveryCount >= MaxDeliveryCount)
            {
                await progress.ReportAsync(
                    WorkflowEventKind.Failed, Source, "The review could not be completed automatically",
                    "A person must review this request.", cancellationToken: cancellationToken);
            }

            throw; // The processor abandons the message, and Service Bus retries or dead-letters it.
        }
    }

    /// <summary>If an earlier attempt stored its result and then crashed, do not pay for the agents again.</summary>
    private async Task<ReviewRecommendation?> FindRecommendationAsync(Guid requestId, CancellationToken cancellationToken)
    {
        var blob = _container.GetBlobClient(ProcessedBlobPath.Recommendation(requestId));
        if (!await blob.ExistsAsync(cancellationToken))
        {
            return null;
        }

        BlobDownloadResult result = await blob.DownloadContentAsync(cancellationToken);
        return JsonSerializer.Deserialize<ReviewRecommendation>(result.Content, AppJson.Options);
    }

    private async Task<ReviewRecommendation> CreateRecommendationAsync(
        RequestIngested request, IProgressReporter progress, CancellationToken cancellationToken)
    {
        BlobDownloadResult extracted = await _container
            .GetBlobClient(request.ExtractedBlobName)
            .DownloadContentAsync(cancellationToken);
        var document = JsonSerializer.Deserialize<ExtractedDocument>(extracted.Content, AppJson.Options)
            ?? throw new InvalidOperationException("The extracted document is empty.");

        var recommendation = await workflow.RunAsync(request, document, progress, cancellationToken);

        await _container
            .GetBlobClient(ProcessedBlobPath.Recommendation(request.RequestId))
            .UploadAsync(
                BinaryData.FromObjectAsJson(recommendation, AppJson.Options),
                new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = "application/json" } },
                cancellationToken);

        return recommendation;
    }

    private Task HandleErrorAsync(ProcessErrorEventArgs args)
    {
        logger.LogError(args.Exception, "Service Bus error during {Source} on {Entity}", args.ErrorSource, args.EntityPath);
        return Task.CompletedTask;
    }
}