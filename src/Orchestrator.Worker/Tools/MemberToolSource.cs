using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using Orchestrator.Worker.Configuration;

namespace Orchestrator.Worker.Tools;

/// <summary>The member tools for one workflow run, plus the connection that keeps them alive.</summary>
public sealed class MemberToolSet(IReadOnlyList<AIFunction> tools, IAsyncDisposable? connection = null) : IAsyncDisposable
{
    public IReadOnlyList<AIFunction> Tools { get; } = tools;

    public ValueTask DisposeAsync() => connection?.DisposeAsync() ?? ValueTask.CompletedTask;
}

public interface IMemberToolSource
{
    Task<MemberToolSet> OpenAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Asks the MCP server which tools it has. Nothing about them is hard-coded here: a tool
/// added to the server is available to the agent on the next run.
/// </summary>
public sealed class McpMemberToolSource(OrchestratorOptions options, ILoggerFactory loggerFactory) : IMemberToolSource
{
    public async Task<MemberToolSet> OpenAsync(CancellationToken cancellationToken)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Name = "member-server",
                Endpoint = options.MemberServerUrl,
                TransportMode = HttpTransportMode.StreamableHttp
            },
            loggerFactory);

        var client = await McpClient.CreateAsync(
            transport, loggerFactory: loggerFactory, cancellationToken: cancellationToken);
        var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);

        // McpClientTool is an AIFunction, so MCP tools and local tools look the same to an agent.
        return new MemberToolSet([.. tools], client);
    }
}