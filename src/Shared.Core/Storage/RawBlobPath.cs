using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Shared.Core.Contracts;

namespace Shared.Core.Storage;

/// <summary>
/// The blob name in raw-documents is trusted metadata: the gateway chooses it and the SAS is
/// locked to it, so the browser cannot change it.
/// <code>
/// requests/{line}/{urgency}/{requestId}/{file}.pdf   uploaded by the browser
/// policies/{line}/{file}.pdf                         uploaded by an administrator
/// </code>
/// </summary>
/// <remarks>
/// "closed" is new in C# 15. No other assembly can add a third kind of path, so a switch over
/// the two kinds needs no default branch, and adding a kind later breaks the build where it matters.
/// </remarks>
public closed partial record RawBlobPath(LineOfBusiness LineOfBusiness, string FileName)
{
    public const string ContainerName = "raw-documents";

    private const string RequestsRoot = "requests";
    private const string PoliciesRoot = "policies";
    private const int MaxFileNameLength = 100;

    public abstract string BlobName { get; }

    public sealed record RequestDocument(
        LineOfBusiness LineOfBusiness, ReviewUrgency Urgency, Guid RequestId, string FileName)
        : RawBlobPath(LineOfBusiness, FileName)
    {
        public override string BlobName =>
            $"{RequestsRoot}/{Segment(LineOfBusiness)}/{Segment(Urgency)}/{RequestId:D}/{FileName}";
    }

    public sealed record PolicyDocument(LineOfBusiness LineOfBusiness, string FileName)
        : RawBlobPath(LineOfBusiness, FileName)
    {
        public override string BlobName => $"{PoliciesRoot}/{Segment(LineOfBusiness)}/{FileName}";
    }

    /// <summary>Builds the path for a browser upload from an untrusted file name.</summary>
    public static RequestDocument ForRequest(
        LineOfBusiness line, ReviewUrgency urgency, Guid requestId, string untrustedFileName) =>
        new(line, urgency, requestId, SanitizeFileName(untrustedFileName));

    /// <summary>Parses a blob name received from Event Grid.</summary>
    public static bool TryParse(string blobName, [NotNullWhen(true)] out RawBlobPath? path)
    {
        path = blobName.Split('/') switch
        {
            [RequestsRoot, var line, var urgency, var id, var file]
                when TryParseSegment<LineOfBusiness>(line, out var l)
                    && TryParseSegment<ReviewUrgency>(urgency, out var u)
                    && Guid.TryParseExact(id, "D", out var requestId)
                    && file.Length > 0
                => new RequestDocument(l, u, requestId, file),

            [PoliciesRoot, var line, var file]
                when TryParseSegment<LineOfBusiness>(line, out var l) && file.Length > 0
                => new PolicyDocument(l, file),

            _ => null
        };

        return path is not null;
    }

    private static string Segment<TEnum>(TEnum value) where TEnum : struct, Enum =>
        value.ToString().ToLowerInvariant();

    // Enum.TryParse also accepts "1", so check that the text round-trips.
    private static bool TryParseSegment<TEnum>(string text, out TEnum value) where TEnum : struct, Enum =>
        Enum.TryParse(text, ignoreCase: true, out value) && Segment(value) == text;

    private static string SanitizeFileName(string fileName)
    {
        // Browsers on Windows may send back-slashes; keep only the last segment.
        var lastSegment = fileName.Replace('\\', '/').Split('/')[^1];
        var stem = Path.GetFileNameWithoutExtension(lastSegment);
        var safeStem = UnsafeCharacters().Replace(stem, "-").Trim('-', '.');

        if (safeStem.Length == 0)
        {
            safeStem = "document";
        }

        if (safeStem.Length > MaxFileNameLength)
        {
            safeStem = safeStem[..MaxFileNameLength];
        }

        return $"{safeStem}.pdf";
    }

    [GeneratedRegex("[^A-Za-z0-9._-]+")]
    private static partial Regex UnsafeCharacters();
}