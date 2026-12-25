using Azure.Messaging.ServiceBus;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Ingestion.Worker.Reading;
using Shared.Core.Contracts;
using Shared.Core.Messaging;
using Shared.Core.Serialization;
using Shared.Core.Storage;

namespace Ingestion.Worker.Requests;

/// <summary>Reads one authorization request and tells the orchestrator that it is ready.</summary>
public sealed class RequestIngestor(
    DocumentReader reader, BlobServiceClient blobServiceClient, ServiceBusSender workflowTopic)
{
    private const string Source = "Ingestion";

    public async Task IngestAsync(
        RawBlobPath.RequestDocument path, DateTimeOffset receivedAt, CancellationToken cancellationToken)
    {
        await PublishAsync(path.RequestId, WorkflowEventKind.IngestionStarted, "Reading document", cancellationToken);

        var text = await reader.ReadAsync(path.BlobName, cancellationToken);
        var blobName = ProcessedBlobPath.Extracted(path.RequestId);

        await blobServiceClient
            .GetBlobContainerClient(ProcessedBlobPath.ContainerName)
            .GetBlobClient(blobName)
            .UploadAsync(
                BinaryData.FromObjectAsJson(
                    new ExtractedDocument(path.RequestId, path.FileName, text.PageCount, text.Markdown, text.Fields),
                    AppJson.Options),
                new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = "application/json" } },
                cancellationToken);

        await PublishAsync(
            path.RequestId, WorkflowEventKind.IngestionCompleted, $"Read {text.PageCount} page(s)", cancellationToken);

        // Last, because this message starts the agents and they need the blob to exist.
        await workflowTopic.SendMessageAsync(
            WorkflowMessages.Ingested(new RequestIngested(
                path.RequestId, path.LineOfBusiness, path.Urgency, blobName, receivedAt)),
            cancellationToken);
    }

    public Task ReportFailureAsync(Guid requestId, string reason, CancellationToken cancellationToken) =>
        PublishAsync(requestId, WorkflowEventKind.Failed, reason, cancellationToken);

    private Task PublishAsync(
        Guid requestId, WorkflowEventKind kind, string title, CancellationToken cancellationToken) =>
        workflowTopic.SendMessageAsync(
            WorkflowMessages.Progress(WorkflowEvent.Create(requestId, kind, Source, title)), cancellationToken);
}