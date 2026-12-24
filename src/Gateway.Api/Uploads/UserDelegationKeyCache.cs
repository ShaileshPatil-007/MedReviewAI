using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace Gateway.Api.Uploads;

/// <summary>
/// Fetching a user delegation key is a network call to Azure Storage. One key can sign many
/// SAS tokens, so keep it in memory and replace it well before it expires.
/// </summary>
public sealed class UserDelegationKeyCache(BlobServiceClient blobServiceClient, TimeProvider timeProvider)
    : IDisposable
{
    private static readonly TimeSpan KeyLifetime = TimeSpan.FromHours(2);
    private static readonly TimeSpan RefreshBefore = TimeSpan.FromMinutes(30);

    /// <summary>Tolerates small clock differences between this machine and Azure Storage.</summary>
    public static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private volatile CachedKey? _current;

    public async Task<UserDelegationKey> GetAsync(CancellationToken cancellationToken)
    {
        if (IsFresh(_current))
        {
            return _current!.Key;
        }

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            // Another request may have refreshed the key while this one waited.
            if (IsFresh(_current))
            {
                return _current!.Key;
            }

            var now = timeProvider.GetUtcNow();
            var expiresOn = now + KeyLifetime;
            var options = new BlobGetUserDelegationKeyOptions(expiresOn) { StartsOn = now - ClockSkew };
            UserDelegationKey key = await blobServiceClient.GetUserDelegationKeyAsync(options, cancellationToken);

            _current = new CachedKey(key, expiresOn);
            return key;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public void Dispose() => _refreshLock.Dispose();

    private bool IsFresh(CachedKey? cached) =>
        cached is not null && cached.ExpiresOn - timeProvider.GetUtcNow() > RefreshBefore;

    private sealed record CachedKey(UserDelegationKey Key, DateTimeOffset ExpiresOn);
}