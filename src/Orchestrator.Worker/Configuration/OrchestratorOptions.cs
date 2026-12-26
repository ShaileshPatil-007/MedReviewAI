using System.ComponentModel.DataAnnotations;

namespace Orchestrator.Worker.Configuration;

public sealed class OrchestratorOptions
{
    public const string SectionName = "Azure";

    [Required]
    public required Uri BlobServiceUri { get; init; }

    [Required]
    public required string ServiceBusNamespace { get; init; }

    [Required]
    public required Uri SearchEndpoint { get; init; }

    [Required]
    public required Uri OpenAiEndpoint { get; init; }

    [Required]
    public required string ChatDeployment { get; init; }

    [Required]
    public required string EmbeddingDeployment { get; init; }

    /// <summary>For example http://localhost:5090/mcp</summary>
    [Required]
    public required Uri MemberServerUrl { get; init; }

    /// <summary>Set by Container Apps in Azure. Empty on a laptop.</summary>
    public string? ManagedIdentityClientId { get; init; }
}