using Azure;
using Azure.AI.DocumentIntelligence;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Shared.Core.Storage;

namespace Ingestion.Worker.Reading;

public sealed record DocumentText(string Markdown, int PageCount, IReadOnlyDictionary<string, string> Fields);

/// <summary>Downloads a PDF, checks it, and turns it into Markdown.</summary>
public sealed class DocumentReader(BlobServiceClient blobServiceClient, DocumentIntelligenceClient documentClient)
{
    private const long MaxBytes = 20 * 1024 * 1024;

    public async Task<DocumentText> ReadAsync(string blobName, CancellationToken cancellationToken)
    {
        var pdf = await DownloadAsync(blobName, cancellationToken);

        var options = new AnalyzeDocumentOptions("prebuilt-layout", pdf)
        {
            OutputContentFormat = DocumentContentFormat.Markdown
        };
        options.Features.Add(DocumentAnalysisFeature.KeyValuePairs);

        AnalyzeResult result;
        try
        {
            var operation = await documentClient.AnalyzeDocumentAsync(
                WaitUntil.Completed, options, cancellationToken);
            result = operation.Value;
        }
        catch (RequestFailedException ex) when (ex.Status == 400)
        {
            throw new InvalidDocumentException("Document Intelligence could not read the PDF.", ex);
        }

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in result.KeyValuePairs)
        {
            if (!string.IsNullOrWhiteSpace(pair.Key?.Content) && !string.IsNullOrWhiteSpace(pair.Value?.Content))
            {
                fields.TryAdd(pair.Key.Content.Trim(), pair.Value.Content.Trim());
            }
        }

        return new DocumentText(result.Content, result.Pages.Count, fields);
    }

    /// <summary>These are the real checks. The browser and the SAS cannot enforce either of them.</summary>
    private async Task<BinaryData> DownloadAsync(string blobName, CancellationToken cancellationToken)
    {
        var blob = blobServiceClient.GetBlobContainerClient(RawBlobPath.ContainerName).GetBlobClient(blobName);

        BlobProperties properties = await blob.GetPropertiesAsync(cancellationToken: cancellationToken);
        if (properties.ContentLength is 0 or > MaxBytes)
        {
            throw new InvalidDocumentException($"The file size of {properties.ContentLength} bytes is not allowed.");
        }

        BlobDownloadResult download = await blob.DownloadContentAsync(cancellationToken);
        if (!download.Content.ToMemory().Span.StartsWith("%PDF-"u8))
        {
            throw new InvalidDocumentException("The file is not a PDF.");
        }

        return download.Content;
    }
}