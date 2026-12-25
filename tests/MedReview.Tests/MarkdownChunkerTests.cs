using Ingestion.Worker.Policies;

namespace MedReview.Tests;

public class MarkdownChunkerTests
{
    // The shape Document Intelligence returns: HTML tables and layout comments inside Markdown.
    private const string Policy = """
        <!-- PageHeader="Lakeside Health Plan" -->

        # Medical Policy Manual

        General text.

        ## MP-101 Lumbar spine MRI (CPT 72148)

        All criteria must be met.

        <table>
        <tr><th>Criterion</th><th>Requirement</th></tr>

        <tr><td>MP-101-C1</td><td>Pain for 6 weeks</td></tr>
        <tr><td>MP-101-C2</td><td>Treatment for 6 weeks</td></tr>
        </table>

        <!-- PageBreak -->

        ## MP-102 Total knee replacement (CPT 27447)

        | Criterion | Requirement |
        | --- | --- |
        | MP-102-C1 | X-ray grade 3 or 4 |
        """;

    [Fact]
    public void Each_heading_becomes_one_parent()
    {
        var sections = MarkdownChunker.Split(Policy);

        Assert.Equal(3, sections.Count);
        Assert.Equal("MP-101 Lumbar spine MRI (CPT 72148)", sections[1].Heading);
    }

    [Fact]
    public void A_table_with_a_blank_line_stays_in_one_child()
    {
        var section = MarkdownChunker.Split(Policy)[1];

        var child = section.Children.Single(c => c.Contains("<table>"));
        Assert.Contains("MP-101-C1", child);
        Assert.Contains("MP-101-C2", child);
        Assert.Contains("</table>", child);
    }

    [Fact]
    public void Layout_comments_are_removed_and_children_carry_their_heading()
    {
        var sections = MarkdownChunker.Split(Policy);

        Assert.DoesNotContain(sections, s => s.Text.Contains("<!--"));
        Assert.All(sections, s => Assert.All(s.Children, c => Assert.StartsWith(s.Heading, c)));
    }

    [Fact]
    public void Long_sections_are_split_into_small_children_without_losing_text()
    {
        var paragraphs = Enumerable.Range(1, 40).Select(i => $"Paragraph {i}. {new string('x', 200)}");
        var sections = MarkdownChunker.Split("## Long\n\n" + string.Join("\n\n", paragraphs));

        Assert.All(sections.SelectMany(s => s.Children), c => Assert.True(c.Length < 1_000));
        Assert.Contains(sections, s => s.Text.Contains("Paragraph 40."));
    }
}