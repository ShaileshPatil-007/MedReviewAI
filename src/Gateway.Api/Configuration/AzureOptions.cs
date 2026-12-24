using System.ComponentModel.DataAnnotations;

namespace Gateway.Api.Configuration;

/// <summary>Endpoints only. There is no property for a key because nothing here accepts one.</summary>
public sealed class AzureOptions
{
    public const string SectionName = "Azure";

    /// <summary>For example https://stmedrevabc123.blob.core.windows.net/</summary>
    [Required]
    public required Uri BlobServiceUri { get; init; }

    /// <summary>For example sb-medrev-abc123.servicebus.windows.net</summary>
    [Required]
    public required string ServiceBusNamespace { get; init; }

    /// <summary>Set by Container Apps in Azure. Empty on a laptop.</summary>
    public string? ManagedIdentityClientId { get; init; }
}