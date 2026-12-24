using System.ComponentModel.DataAnnotations;
using Shared.Core.Contracts;

namespace Gateway.Api.Uploads;

public sealed record UploadTicketRequest(
    [property: Required, StringLength(200, MinimumLength = 5)]
    [property: RegularExpression(@"(?i).+\.pdf$", ErrorMessage = "Only .pdf files are accepted.")]
    string FileName,

    [property: Range(1, UploadLimits.MaxBytes, ErrorMessage = "The file must be between 1 byte and 20 MB.")]
    long SizeBytes,

    LineOfBusiness LineOfBusiness,
    ReviewUrgency Urgency);

/// <param name="UploadUrl">The blob URL including its SAS. Treat it like a password until it expires.</param>
public sealed record UploadTicket(Guid RequestId, Uri UploadUrl, DateTimeOffset ExpiresAt);

public static class UploadLimits
{
    public const long MaxBytes = 20 * 1024 * 1024;
}