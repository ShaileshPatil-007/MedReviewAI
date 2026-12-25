using System.Text;
using System.Text.RegularExpressions;

namespace Ingestion.Worker.Policies;

/// <summary>A parent: one policy section, large enough to answer from.</summary>
public sealed record PolicySection(string Heading, string Text, IReadOnlyList<string> Children);

/// <summary>
/// Parent-child ("small-to-big") chunking. Children are small, so their vectors are precise.
/// Parents are whole sections, so the agent sees every criterion and not just the matching row.
/// </summary>
public static partial class MarkdownChunker
{
    private const int MaxParentLength = 8_000;
    private const int TargetChildLength = 700;

    public static IReadOnlyList<PolicySection> Split(string markdown)
    {
        var clean = LayoutComments().Replace(markdown.ReplaceLineEndings("\n"), string.Empty);
        var sections = new List<PolicySection>();
        var heading = "Introduction";
        var blocks = new List<string>();

        foreach (var block in SplitBlocks(clean))
        {
            if (HeadingLine().Match(block) is { Success: true } match)
            {
                AddSections(sections, heading, blocks);
                heading = match.Groups["text"].Value.Trim();
                blocks = [];
            }
            else
            {
                blocks.Add(block);
            }
        }

        AddSections(sections, heading, blocks);
        return sections;
    }

    private static void AddSections(List<PolicySection> sections, string heading, List<string> blocks)
    {
        foreach (var parentBlocks in Pack(blocks, MaxParentLength))
        {
            var children = Pack(parentBlocks, TargetChildLength)
                // The heading gives a lone table row its meaning when it is embedded.
                .Select(child => $"{heading}\n\n{string.Join("\n\n", child)}")
                .ToList();

            sections.Add(new PolicySection(heading, string.Join("\n\n", parentBlocks), children));
        }
    }

    /// <summary>Fills groups up to the limit. A block larger than the limit stays whole.</summary>
    private static IEnumerable<List<string>> Pack(IEnumerable<string> blocks, int limit)
    {
        var group = new List<string>();
        var length = 0;

        foreach (var block in blocks)
        {
            if (group.Count > 0 && length + block.Length > limit)
            {
                yield return group;
                group = [];
                length = 0;
            }

            group.Add(block);
            length += block.Length;
        }

        if (group.Count > 0)
        {
            yield return group;
        }
    }

    /// <summary>
    /// Splits on blank lines but never inside a table. Document Intelligence writes tables as
    /// HTML inside its Markdown, and hand-written files use pipe tables. Both stay in one piece.
    /// </summary>
    private static IEnumerable<string> SplitBlocks(string markdown)
    {
        var block = new StringBuilder();
        var insideTable = false;

        foreach (var line in markdown.Split('\n'))
        {
            var isHeading = !insideTable && HeadingLine().IsMatch(line);
            if (!insideTable && (string.IsNullOrWhiteSpace(line) || isHeading) && block.Length > 0)
            {
                yield return block.ToString().Trim();
                block.Clear();
            }

            if (isHeading)
            {
                yield return line.Trim();
                continue;
            }

            if (line.Contains("<table", StringComparison.OrdinalIgnoreCase))
            {
                insideTable = true;
            }

            if (insideTable || !string.IsNullOrWhiteSpace(line))
            {
                block.AppendLine(line);
            }

            if (line.Contains("</table>", StringComparison.OrdinalIgnoreCase))
            {
                insideTable = false;
            }
        }

        if (block.ToString().Trim() is { Length: > 0 } rest)
        {
            yield return rest;
        }
    }

    [GeneratedRegex(@"^#{1,6}\s+(?<text>.+)$")]
    private static partial Regex HeadingLine();

    // Page breaks, headers, and footers, for example <!-- PageNumber="3" -->
    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex LayoutComments();
}