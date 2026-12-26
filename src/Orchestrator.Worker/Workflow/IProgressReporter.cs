using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Shared.Core.Contracts;
using Shared.Core.Messaging;
using Shared.Core.Serialization;

namespace Orchestrator.Worker.Workflow;

/// <summary>Reports the progress of one request to whoever is watching.</summary>
public interface IProgressReporter
{
    Task ReportAsync(
        WorkflowEventKind kind,
        string source,
        string title,
        string? detail = null,
        object? payload = null,
        CancellationToken cancellationToken = default);
}

public sealed class ServiceBusProgressReporter(ServiceBusSender sender, Guid requestId) : IProgressReporter
{
    public Task ReportAsync(
        WorkflowEventKind kind,
        string source,
        string title,
        string? detail = null,
        object? payload = null,
        CancellationToken cancellationToken = default)
    {
        JsonElement? json = payload is null ? null : JsonSerializer.SerializeToElement(payload, AppJson.Options);
        var workflowEvent = WorkflowEvent.Create(requestId, kind, source, title, detail, json);
        return sender.SendMessageAsync(WorkflowMessages.Progress(workflowEvent), cancellationToken);
    }
}