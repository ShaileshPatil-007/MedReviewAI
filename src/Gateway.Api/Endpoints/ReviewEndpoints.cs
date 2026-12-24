using Gateway.Api.Realtime;
using Gateway.Api.Reviews;
using Gateway.Api.Uploads;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.SignalR;
using Shared.Core.Contracts;

namespace Gateway.Api.Endpoints;

public static class ReviewEndpoints
{
    public const string UploadRateLimitPolicy = "upload-tickets";

    public static IEndpointRouteBuilder MapReviewEndpoints(this IEndpointRouteBuilder app)
    {
        var requests = app.MapGroup("/api/requests").WithTags("Prior authorization");

        requests.MapPost("/upload-ticket", CreateUploadTicketAsync)
            .RequireRateLimiting(UploadRateLimitPolicy);

        requests.MapGet("/{requestId:guid}", GetCaseAsync);
        requests.MapPost("/{requestId:guid}/decision", DecideAsync);

        return app;
    }

    private static async Task<Ok<UploadTicket>> CreateUploadTicketAsync(
        UploadTicketRequest request,
        IUploadTicketIssuer issuer,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        // The body contains a live SAS, so no proxy or browser may cache it.
        response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(await issuer.IssueAsync(request, cancellationToken));
    }

    private static async Task<Results<Ok<ReviewCase>, NotFound>> GetCaseAsync(
        Guid requestId,
        IReviewStore store,
        CancellationToken cancellationToken)
    {
        var reviewCase = await store.FindAsync(requestId, cancellationToken);
        return reviewCase is null ? TypedResults.NotFound() : TypedResults.Ok(reviewCase);
    }

    private static async Task<Results<Ok<ReviewerDecision>, NotFound, Conflict>> DecideAsync(
        Guid requestId,
        DecisionRequest request,
        IReviewStore store,
        ReviewEventStore eventStore,
        IHubContext<ReviewsHub, IReviewsClient> hubContext,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (await store.FindAsync(requestId, cancellationToken) is null)
        {
            return TypedResults.NotFound();
        }

        var decision = new ReviewerDecision(
            requestId,
            request.Outcome,
            request.Reason?.Trim() ?? string.Empty,
            request.ReviewerName.Trim(),
            timeProvider.GetUtcNow());

        if (!await store.TrySaveDecisionAsync(decision, cancellationToken))
        {
            return TypedResults.Conflict();
        }

        var workflowEvent = WorkflowEvent.Create(
            requestId, WorkflowEventKind.ReviewerDecided, decision.ReviewerName, "Decision recorded");
        eventStore.Append(workflowEvent);
        await hubContext.Clients
            .Group(ReviewsHub.GroupName(requestId))
            .WorkflowEventReceived(workflowEvent);

        return TypedResults.Ok(decision);
    }
}