namespace Shared.Core.Messaging;

/// <summary>
/// Names shared by the Bicep templates and every service
/// </summary>
public static class MessagingTopology
{
    /// <summary>Event Grid puts a message here for every PDF created in raw-documents.</summary>
    public const string IngestionQueue = "doc-ingestion-queue";

    public const string WorkflowTopic = "review-workflow-topic";

    /// <summary>Receives only <see cref="RequestIngestedSubject"/> messages.</summary>
    public const string OrchestratorSubscription = "orchestrator-sub";

    /// <summary>Receives only <see cref="WorkflowProgressSubject"/> messages.</summary>
    public const string GatewayUiSubscription = "gateway-ui-sub";

    /// <summary>Message subject that starts the agent workflow.</summary>
    public const string RequestIngestedSubject = "request.ingested";

    /// <summary>Message subject for live timeline updates.</summary>
    public const string WorkflowProgressSubject = "workflow.progress";
}