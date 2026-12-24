using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Shared.Core.Contracts;
using Shared.Core.Messaging;
using Shared.Core.Serialization;

namespace Gateway.Api.Endpoints;

/// <summary>
/// Plays a scripted request through the real Service Bus topic so you can build and test the UI
/// before the workers exist. Mapped only when ASPNETCORE_ENVIRONMENT is Development.
/// </summary>
public static class DevelopmentEndpoints
{
    private static readonly TimeSpan StepDelay = TimeSpan.FromMilliseconds(700);

    public static IEndpointRouteBuilder MapDevelopmentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/dev/requests/{requestId:guid}/simulate", SimulateAsync).WithTags("Development");
        return app;
    }

    private static async Task<IResult> SimulateAsync(
        Guid requestId,
        ServiceBusClient serviceBusClient,
        CancellationToken cancellationToken)
    {
        await using var sender = serviceBusClient.CreateSender(MessagingTopology.WorkflowTopic);
        var count = 0;

        foreach (var workflowEvent in CreateScript(requestId))
        {
            await sender.SendMessageAsync(WorkflowMessages.Progress(workflowEvent), cancellationToken);
            count++;
            await Task.Delay(StepDelay, cancellationToken);
        }

        return Results.Ok(new { requestId, eventsSent = count });
    }

    /// <summary>Uses an iterator so each event gets its own timestamp as it is sent.</summary>
    public static IEnumerable<WorkflowEvent> CreateScript(Guid requestId)
    {
        const string ingestion = "Ingestion";
        const string intake = "Intake Agent";
        const string coverage = "Coverage Agent";
        const string policy = "Medical Policy Agent";
        const string brief = "Reviewer Brief Agent";

        WorkflowEvent Event(
            WorkflowEventKind kind, string source, string title, string? detail = null, object? payload = null) =>
            WorkflowEvent.Create(requestId, kind, source, title, detail,
                payload is null ? null : JsonSerializer.SerializeToElement(payload, AppJson.Options));

        yield return Event(WorkflowEventKind.IngestionStarted, ingestion, "Reading document");
        yield return Event(WorkflowEventKind.IngestionCompleted, ingestion, "Read 2 pages");

        yield return Event(WorkflowEventKind.AgentStarted, intake, "Finding the request details");
        yield return Event(WorkflowEventKind.AgentCompleted, intake, "All required details are present");

        yield return Event(WorkflowEventKind.AgentStarted, coverage, "Checking eligibility and benefits");
        yield return Event(WorkflowEventKind.ToolCall, coverage, "get_member_eligibility",
            payload: new { memberId = "MBR-1001", dateOfBirth = "1956-04-12" });
        yield return Event(WorkflowEventKind.ToolResult, coverage, "get_member_eligibility returned a result");
        yield return Event(WorkflowEventKind.AgentCompleted, coverage, "Coverage is active");

        yield return Event(WorkflowEventKind.AgentStarted, policy, "Comparing the notes with medical policy");
        yield return Event(WorkflowEventKind.ToolCall, policy, "search_medical_policy",
            payload: new { query = "lumbar spine MRI 72148 criteria" });
        yield return Event(WorkflowEventKind.ToolResult, policy, "search_medical_policy returned a result");
        yield return Event(WorkflowEventKind.AgentCompleted, policy, "2 of 3 criteria are met");

        yield return Event(WorkflowEventKind.AgentStarted, brief, "Writing the reviewer brief");
        yield return Event(WorkflowEventKind.RecommendationReady, brief, "Clinical review required",
            payload: CreateSampleRecommendation(requestId));
    }

    public static ReviewRecommendation CreateSampleRecommendation(Guid requestId)
    {
        var receivedAt = DateTimeOffset.UtcNow.AddHours(-1);
        var citation = new PolicyCitation("medicare.pdf", "MP-101 Lumbar spine MRI (CPT 72148)");

        return new ReviewRecommendation(
            requestId,
            LineOfBusiness.Medicare,
            ReviewUrgency.Expedited,
            receivedAt,
            ReviewDeadline.For(ReviewUrgency.Expedited, receivedAt),
            RecommendedAction.ClinicalReviewRequired,
            PatientName: "Margaret Ellis",
            ProcedureCode: "72148",
            ProcedureDescription: "MRI of the lumbar spine without contrast",
            Summary: "Coverage is active and two of three criteria are documented. "
                + "The notes do not include a neurological examination.",
            Coverage: new CoverageSummary(true, true, true, "Active Medicare plan. The service is a covered benefit."),
            Criteria:
            [
                new("MP-101-C1", "Low back pain for at least 6 weeks", CriterionStatus.Met,
                    "low back pain for 9 weeks", citation),
                new("MP-101-C2", "At least 6 weeks of conservative treatment", CriterionStatus.Met,
                    "completed 7 weeks of physical therapy", citation),
                new("MP-101-C3", "Neurological examination documented", CriterionStatus.Unclear, "", citation)
            ],
            MissingInformation: [],
            ReviewReasons: ["MP-101-C3 is not clearly supported by the submitted notes."],
            CreatedAt: DateTimeOffset.UtcNow);
    }
}