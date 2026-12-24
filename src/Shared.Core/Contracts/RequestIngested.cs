namespace Shared.Core.Contracts;

/// <summary>
/// Published by Ingestion.Worker when a request document has been read. The text can exceed
/// the Service Bus message limit, so the message only points to the blob (a "claim check").
/// </summary>
public sealed record RequestIngested(
    Guid RequestId,
    LineOfBusiness LineOfBusiness,
    ReviewUrgency Urgency,
    string ExtractedBlobName,
    DateTimeOffset ReceivedAt);

/// <summary>The content of the extracted blob.</summary>
/// <param name="Markdown">Everything Document Intelligence read, with tables as Markdown.</param>
/// <param name="Fields">Key-value pairs that Document Intelligence detected on the form.</param>
public sealed record ExtractedDocument(
    Guid RequestId,
    string FileName,
    int PageCount,
    string Markdown,
    IReadOnlyDictionary<string, string> Fields);

