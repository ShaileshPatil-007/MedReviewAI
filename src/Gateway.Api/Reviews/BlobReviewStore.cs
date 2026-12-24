using System.Text.Json;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Shared.Core.Contracts;
using Shared.Core.Serialization;
using Shared.Core.Storage;

namespace Gateway.Api.Reviews;

public sealed class BlobReviewStore(BlobServiceClient blobServiceClient) : IReviewStore
{
    private readonly BlobContainerClient _container =
        blobServiceClient.GetBlobContainerClient(ProcessedBlobPath.ContainerName);

    public async Task<ReviewCase?> FindAsync(Guid requestId, CancellationToken cancellationToken)
    {
        var recommendation = await ReadAsync<ReviewRecommendation>(
            ProcessedBlobPath.Recommendation(requestId), cancellationToken);

        if (recommendation is null)
        {
            return null;
        }

        var decision = await ReadAsync<ReviewerDecision>(ProcessedBlobPath.Decision(requestId), cancellationToken);
        return new ReviewCase(recommendation, decision);
    }

    public async Task<bool> TrySaveDecisionAsync(ReviewerDecision decision, CancellationToken cancellationToken)
    {
        var options = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = "application/json" },
            // "Only if nothing is there yet." Storage checks this atomically, so two reviewers
            // who press the button at the same moment cannot both succeed.
            Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
        };

        try
        {
            await _container
                .GetBlobClient(ProcessedBlobPath.Decision(decision.RequestId))
                .UploadAsync(BinaryData.FromObjectAsJson(decision, AppJson.Options), options, cancellationToken);
            return true;
        }
        catch (RequestFailedException ex) when (ex.Status is 409 or 412)
        {
            return false;
        }
    }

    private async Task<T?> ReadAsync<T>(string blobName, CancellationToken cancellationToken) where T : class
    {
        try
        {
            BlobDownloadResult result = await _container.GetBlobClient(blobName).DownloadContentAsync(cancellationToken);
            return JsonSerializer.Deserialize<T>(result.Content, AppJson.Options);
        }
        catch (RequestFailedException ex) when (ex.ErrorCode == BlobErrorCode.BlobNotFound)
        {
            return null;
        }
    }
}