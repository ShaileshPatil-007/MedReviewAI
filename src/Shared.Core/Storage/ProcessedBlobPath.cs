namespace Shared.Core.Storage;

/// <summary>Layout of the processed-reviews container. One virtual folder per request.</summary>
public static class ProcessedBlobPath
{
    public const string ContainerName = "processed-reviews";

    /// <summary>Text and fields read by Document Intelligence.</summary>
    public static string Extracted(Guid requestId) => $"{requestId:D}/extracted.json";

    /// <summary>What the agents recommend.</summary>
    public static string Recommendation(Guid requestId) => $"{requestId:D}/recommendation.json";

    /// <summary>What the clinical reviewer decided.</summary>
    public static string Decision(Guid requestId) => $"{requestId:D}/decision.json";
}

