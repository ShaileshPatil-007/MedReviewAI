using System.Text.Json;
using Microsoft.Extensions.AI;
using Orchestrator.Worker.Workflow;
using Shared.Core.Contracts;
using Shared.Core.Serialization;

namespace Orchestrator.Worker.Tools;

/// <summary>
/// Remembers what each tool really returned. The rules read this log, so a model cannot
/// change the outcome by misreporting a tool result.
/// </summary>
public sealed class ToolCallLog
{
    private readonly List<(string Tool, string Json)> _results = [];
    private readonly Lock _gate = new();

    public void Add(string tool, string json)
    {
        lock (_gate)
        {
            _results.Add((tool, json));
        }
    }

    /// <summary>Returns the latest result of a tool, or null when it was never called successfully.</summary>
    public T? FindLatest<T>(string tool) where T : class
    {
        lock (_gate)
        {
            for (var i = _results.Count - 1; i >= 0; i--)
            {
                if (_results[i].Tool == tool)
                {
                    try
                    {
                        return JsonSerializer.Deserialize<T>(_results[i].Json, AppJson.Options);
                    }
                    catch (JsonException)
                    {
                        // Text that is not JSON is not an answer.
                        return null;
                    }
                }
            }

            return null;
        }
    }
}

/// <summary>Wraps any tool, local or MCP, to record it and show it in the live timeline.</summary>
public sealed class ObservedFunction(
    AIFunction inner, string agentName, ToolCallLog log, IProgressReporter progress) : DelegatingAIFunction(inner)
{
    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        await progress.ReportAsync(
            WorkflowEventKind.ToolCall, agentName, Name,
            payload: arguments.ToDictionary(a => a.Key, a => a.Value), cancellationToken: cancellationToken);

        var result = await base.InvokeCoreAsync(arguments, cancellationToken);

        // An MCP server reports a failed call as a normal result with isError. Do not log that as
        // an answer, or "the lookup failed" would be read as "the member does not exist".
        if (result is not JsonElement { ValueKind: JsonValueKind.Object } outcome
            || !outcome.TryGetProperty("isError", out var isError)
            || isError.ValueKind != JsonValueKind.True)
        {
            log.Add(Name, result switch
            {
                TextContent text => text.Text,
                JsonElement json => json.GetRawText(),
                _ => JsonSerializer.Serialize(result, AppJson.Options)
            });
        }

        await progress.ReportAsync(
            WorkflowEventKind.ToolResult, agentName, $"{Name} returned a result", cancellationToken: cancellationToken);

        return result;
    }
}