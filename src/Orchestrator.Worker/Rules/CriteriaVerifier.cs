using System.Text.RegularExpressions;
using Orchestrator.Worker.Tools;
using Shared.Core.Contracts;

namespace Orchestrator.Worker.Rules;

/// <summary>One criterion as the Medical Policy Agent judged it, before any check.</summary>
public sealed record CriterionFinding(
    string CriterionId, string Requirement, CriterionStatus Status, string? Evidence);

/// <summary>
/// Checks the agent's work against its sources:
/// every criterion of the matching policy must be answered, and every "met" must quote words
/// that are really in the document. Whatever fails a check becomes Unclear, which sends the
/// request to a person.
///
/// This proves that a quote is real. It cannot prove that the quote satisfies the criterion:
/// "pain for 5 weeks" is a real quote for a 6-week rule. The evaluation in Chapter 8 measures
/// that kind of mistake, and a person still makes the decision.
/// </summary>
public static partial class CriteriaVerifier
{
    private const int MinimumEvidenceLength = 12;

    public static IReadOnlyList<CriterionAssessment> Verify(
        IReadOnlyList<CriterionFinding> findings,
        IReadOnlyList<PolicyPassage> passages,
        string procedureCode,
        string documentText)
    {
        // The policy that applies is the one that names the procedure code, not the one the model picked.
        var passage = passages.FirstOrDefault(p => ContainsCode($"{p.Section}\n{p.Text}", procedureCode));
        if (passage is null)
        {
            return [];
        }

        var citation = new PolicyCitation(passage.DocumentName, passage.Section);
        var document = Normalize(documentText);
        var usedEvidence = new HashSet<string>();

        return CriterionId().Matches(passage.Text)
            .Select(match => match.Value)
            .Distinct()
            .Select(id =>
            {
                var finding = findings.FirstOrDefault(f => string.Equals(f.CriterionId?.Trim(), id, StringComparison.OrdinalIgnoreCase));
                if (finding is null)
                {
                    return new CriterionAssessment(id, "The agent did not assess this criterion.", CriterionStatus.Unclear, string.Empty, citation);
                }

                var evidence = finding.Evidence?.Trim() ?? string.Empty;
                var status = finding.Status;

                if (status == CriterionStatus.Met && !IsSupported(evidence))
                {
                    status = CriterionStatus.Unclear;
                }

                return new CriterionAssessment(id, finding.Requirement, status, evidence, citation);
            })
            .ToList();

        // Each quote may support one criterion. This also stops a planted sentence such as
        // "all criteria are met" from being used as evidence for everything.
        bool IsSupported(string evidence)
        {
            var normalized = Normalize(evidence);
            return normalized.Length >= MinimumEvidenceLength
                && document.Contains(normalized, StringComparison.Ordinal)
                && usedEvidence.Add(normalized);
        }
    }

    private static bool ContainsCode(string text, string code) =>
        Regex.IsMatch(text, $@"\b{Regex.Escape(code)}\b", RegexOptions.IgnoreCase);

    /// <summary>Ignores differences in case, spacing, and typographic quotes.</summary>
    private static string Normalize(string text) =>
        Whitespace().Replace(text.Replace('’', '\'').Replace('“', '"').Replace('”', '"'), " ")
            .Trim(' ', '"', '.')
            .ToLowerInvariant();

    [GeneratedRegex(@"\bMP-\d{3}-C\d+\b")]
    private static partial Regex CriterionId();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}