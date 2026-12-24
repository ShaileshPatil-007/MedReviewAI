using Microsoft.Extensions.Caching.Memory;
using Shared.Core.Contracts;

namespace Gateway.Api.Realtime;

/// <summary>
/// A short replay buffer so a page refresh or a dropped connection does not lose the timeline.
/// It is a convenience, not a system of record: the durable result is in Blob Storage.
/// </summary>
public sealed class ReviewEventStore(IMemoryCache cache)
{
    private const int MaxEventsPerRequest = 500;
    private static readonly TimeSpan Retention = TimeSpan.FromHours(1);

    private readonly Lock _gate = new();

    public void Append(WorkflowEvent workflowEvent)
    {
        lock (_gate)
        {
            var events = cache.GetOrCreate(CacheKey(workflowEvent.RequestId), entry =>
            {
                entry.SlidingExpiration = Retention;
                return new List<WorkflowEvent>();
            })!;

            if (events.Count >= MaxEventsPerRequest || events.Exists(e => e.EventId == workflowEvent.EventId))
            {
                return;
            }

            events.Add(workflowEvent);
        }
    }

    public IReadOnlyList<WorkflowEvent> GetHistory(Guid requestId)
    {
        lock (_gate)
        {
            return cache.TryGetValue<List<WorkflowEvent>>(CacheKey(requestId), out var events) && events is not null
                ? [.. events.OrderBy(e => e.OccurredAt)]
                : [];
        }
    }

    private static string CacheKey(Guid requestId) => $"request-events:{requestId:D}";
}