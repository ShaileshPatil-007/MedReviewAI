using Azure.Storage.Blobs;
using Azure.Storage.Sas;
using Shared.Core.Storage;

namespace Gateway.Api.Uploads;

/// <summary>Creates a short-lived SAS that can create exactly one blob and do nothing else.</summary>
public sealed class UserDelegationUploadTicketIssuer(
    BlobServiceClient blobServiceClient,
    UserDelegationKeyCache keyCache,
    TimeProvider timeProvider) : IUploadTicketIssuer
{
    private static readonly TimeSpan TicketLifetime = TimeSpan.FromMinutes(10);

    public async Task<UploadTicket> IssueAsync(UploadTicketRequest request, CancellationToken cancellationToken)
    {
        // Random, not sequential: until you add sign-in, the request ID is also what protects the request.
        var requestId = Guid.NewGuid();
        var path = RawBlobPath.ForRequest(request.LineOfBusiness, request.Urgency, requestId, request.FileName);

        var now = timeProvider.GetUtcNow();
        var expiresAt = now + TicketLifetime;

        // "Create" without "Write" means the URL cannot overwrite a blob that already exists.
        var sas = new BlobSasBuilder(BlobSasPermissions.Create, expiresAt)
        {
            BlobContainerName = RawBlobPath.ContainerName,
            BlobName = path.BlobName,
            Resource = "b",
            StartsOn = now - UserDelegationKeyCache.ClockSkew,
            Protocol = SasProtocol.Https
        };

        var key = await keyCache.GetAsync(cancellationToken);
        var blobClient = blobServiceClient
            .GetBlobContainerClient(RawBlobPath.ContainerName)
            .GetBlobClient(path.BlobName);

        return new UploadTicket(requestId, blobClient.GenerateUserDelegationSasUri(sas, key), expiresAt);
    }
}