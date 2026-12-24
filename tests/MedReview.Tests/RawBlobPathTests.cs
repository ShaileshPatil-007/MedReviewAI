using Shared.Core.Contracts;
using Shared.Core.Storage;

namespace MedReview.Tests;

public class RawBlobPathTests
{
    private const string Id = "7f1c1f4e-0f0b-4f39-9d0a-2f6a3a5d1c11";
    private static readonly Guid RequestId = Guid.Parse(Id);

    [Fact]
    public void Request_path_round_trips()
    {
        RawBlobPath original = RawBlobPath.ForRequest(
            LineOfBusiness.Medicaid, ReviewUrgency.Expedited, RequestId, "mri request.pdf");

        Assert.Equal($"requests/medicaid/expedited/{Id}/mri-request.pdf", original.BlobName);
        Assert.True(RawBlobPath.TryParse(original.BlobName, out var parsed));
        Assert.Equal(original, parsed);
    }

    [Theory]
    [InlineData("../../policies/medicare/evil.pdf", "evil.pdf")]
    [InlineData(@"C:\Users\me\request (1).PDF", "request-1.pdf")]
    [InlineData("request.pdf.exe", "request.pdf.pdf")]
    [InlineData("???.pdf", "document.pdf")]
    public void Untrusted_file_names_cannot_escape_the_request_folder(string input, string expected)
    {
        var path = RawBlobPath.ForRequest(LineOfBusiness.Medicare, ReviewUrgency.Standard, RequestId, input);

        Assert.Equal(expected, path.FileName);
        Assert.StartsWith($"requests/medicare/standard/{Id}/", path.BlobName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("requests/medicare/standard/not-a-guid/file.pdf")]
    [InlineData("requests/gold/standard/7f1c1f4e-0f0b-4f39-9d0a-2f6a3a5d1c11/file.pdf")]
    [InlineData("requests/medicare/1/7f1c1f4e-0f0b-4f39-9d0a-2f6a3a5d1c11/file.pdf")]
    [InlineData("policies/medicare/nested/file.pdf")]
    public void Unknown_layouts_are_rejected(string blobName)
    {
        Assert.False(RawBlobPath.TryParse(blobName, out _));
    }
}