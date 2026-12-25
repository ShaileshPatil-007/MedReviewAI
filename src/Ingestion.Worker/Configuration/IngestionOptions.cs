using System.ComponentModel.DataAnnotations;

namespace Ingestion.Worker.Configuration;

public sealed class IngestionOptions
{
    public const string SectionName = "Azure";

    [Required]
    public required Uri BlobServiceUri { get; init; }

    [Required]
    public required string ServiceBusNamespace { get; init; }

    [Required]
    public required Uri DocumentIntelligenceEndpoint { get; init; }

    [Required]
    public required Uri SearchEndpoint { get; init; }

    [Required]
    public required Uri OpenAiEndpoint { get; init; }

    [Required]
    public required string EmbeddingDeployment { get; init; }

    /// <summary>Set by Container Apps in Azure. Empty on a laptop.</summary>
    public string? ManagedIdentityClientId { get; init; }
}