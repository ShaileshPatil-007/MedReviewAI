using System.Text.Json.Serialization;
using Shared.Core.Contracts;

namespace Shared.Core.Search;

/// <summary>
/// One child chunk in the search index. The small Content is what we search.
/// The larger ParentContent is what the agent reads.
/// </summary>
public sealed record PolicyChunk
{
    public const string IndexName = "medical-policies";
    public const string SemanticConfiguration = "policy-semantic";
    public const int VectorDimensions = 1536;

    [JsonPropertyName("id")]
    public required string Id { get; init; }

    [JsonPropertyName("parentId")]
    public required string ParentId { get; init; }

    [JsonPropertyName("documentName")]
    public required string DocumentName { get; init; }

    [JsonPropertyName("lineOfBusiness")]
    public required string LineOfBusiness { get; init; }

    [JsonPropertyName("section")]
    public required string Section { get; init; }

    [JsonPropertyName("content")]
    public required string Content { get; init; }

    [JsonPropertyName("parentContent")]
    public required string ParentContent { get; init; }

    /// <summary>Written by ingestion. Queries do not ask for it back.</summary>
    [JsonPropertyName("contentVector")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReadOnlyMemory<float>? ContentVector { get; init; }

    /// <summary>The value stored in, and used to filter on, the lineOfBusiness field.</summary>
    public static string FilterValue(LineOfBusiness line) => line.ToString().ToLowerInvariant();
}