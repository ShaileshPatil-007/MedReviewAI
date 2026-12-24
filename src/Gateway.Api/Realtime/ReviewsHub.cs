using Microsoft.AspNetCore.SignalR;
using Shared.Core.Contracts;

namespace Gateway.Api.Realtime;

/// <summary>Methods the server can call on the browser. A typed hub turns typos into build errors.</summary>
public interface IReviewsClient
{
    Task WorkflowEventReceived(WorkflowEvent workflowEvent);
}

public sealed class ReviewsHub(ReviewEventStore eventStore) : Hub<IReviewsClient>
{
    public const string Route = "/hubs/reviews";

    /// <summary>
    /// Subscribes this connection to one request and returns everything that already happened.
    /// Join the group first and read the history second. In the opposite order, an event that
    /// arrives between the two steps would be lost. In this order it can only arrive twice,
    /// and the browser removes duplicates by event ID.
    /// </summary>
    public async Task<IReadOnlyList<WorkflowEvent>> JoinRequest(Guid requestId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(requestId), Context.ConnectionAborted);
        return eventStore.GetHistory(requestId);
    }

    public Task LeaveRequest(Guid requestId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(requestId), Context.ConnectionAborted);

    public static string GroupName(Guid requestId) => $"request:{requestId:D}";
}