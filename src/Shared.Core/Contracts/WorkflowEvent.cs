using System.Text.Json;

namespace Shared.Core.Contracts;

public enum WorkflowEventKind
{
    IngestionStarted,
    IngestionCompleted,
    AgentStarted,
    ToolCall,
    ToolResult,
    AgentCompleted,
    RecommendationReady,
    ReviewerDecided,
    Failed
}

/// <summary>
/// One line in the live timeline. Workers publish these to the topic and the
/// gateway relays them to the browser unchanged.
/// </summary>
/// <param name="EventId">Lets the browser drop duplicates (delivery is at least once).</param>
/// <param name="Source">Who did it, for example "Ingestion" or "Coverage Agent".</param>
/// <param name="Payload">Optional JSON tool arguments or the final recommendation.</param>
public sealed record WorkflowEvent(
    Guid EventId,
    Guid RequestId,
    WorkflowEventKind Kind,
    string Source,
    string Title,
    string? Detail,
    JsonElement? Payload,
    DateTimeOffset OccurredAt)
{
    public static WorkflowEvent Create(
        Guid requestId,
        WorkflowEventKind kind,
        string source,
        string title,
        string? detail = null,
        JsonElement? payload = null) =>
        new(Guid.NewGuid(), requestId, kind, source, title, detail, payload, DateTimeOffset.UtcNow);
}