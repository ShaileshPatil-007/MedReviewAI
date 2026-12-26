using System.ComponentModel;
using Ingestion.Worker.Policies;
using Member.McpServer.CoreSystem;
using Microsoft.Extensions.AI;
using Orchestrator.Worker.Tools;
using Orchestrator.Worker.Workflow;
using Shared.Core.Contracts;
using Shared.Core.Serialization;

namespace MedReview.Evaluation;

/// <summary>Searches the sample policies in memory, so a run needs only the chat model.</summary>
public sealed class LocalPolicySearch : IPolicySearch
{
    private readonly Dictionary<LineOfBusiness, IReadOnlyList<PolicyPassage>> _passages =
        Enum.GetValues<LineOfBusiness>().ToDictionary(line => line, Load);

    public Task<IReadOnlyList<PolicyPassage>> SearchAsync(
        LineOfBusiness line, string query, CancellationToken cancellationToken)
    {
        var words = query.Split([' ', ',', '(', ')', ':', '.'], StringSplitOptions.RemoveEmptyEntries);

        return Task.FromResult<IReadOnlyList<PolicyPassage>>(
        [
            .. _passages[line]
                .OrderByDescending(p => words.Count(w =>
                    $"{p.Section} {p.Text}".Contains(w, StringComparison.OrdinalIgnoreCase)))
                .Take(3)
        ]);
    }

    private static IReadOnlyList<PolicyPassage> Load(LineOfBusiness line)
    {
        var fileName = $"{line.ToString().ToLowerInvariant()}.md";
        var markdown = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "policies", fileName));

        return MarkdownChunker.Split(markdown)
            .Select((section, i) => new PolicyPassage($"{line}-{i}", fileName, section.Heading, section.Text))
            .ToList();
    }
}

/// <summary>The same three tools as the MCP server, called directly instead of over HTTP.</summary>
public sealed class LocalMemberTools : IMemberToolSource
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    public Task<MemberToolSet> OpenAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new MemberToolSet(
        [
            AIFunctionFactory.Create(GetEligibility, "get_member_eligibility", serializerOptions: AppJson.Options),
            AIFunctionFactory.Create(GetBenefit, "get_benefit_coverage", serializerOptions: AppJson.Options),
            AIFunctionFactory.Create(FindRecent, "find_recent_authorization", serializerOptions: AppJson.Options)
        ]));

    [Description("Checks whether a member exists and has active coverage today. Call this first.")]
    private static object GetEligibility(string memberId, DateOnly dateOfBirth)
    {
        var member = MemberDirectory.FindMember(memberId);
        var found = member is not null && member.DateOfBirth == dateOfBirth;
        return new
        {
            memberFound = found,
            coverageActive = found && (member!.CoverageEnd is null || member.CoverageEnd >= Today),
            lineOfBusiness = found ? member!.LineOfBusiness : (LineOfBusiness?)null
        };
    }

    [Description("Checks whether the member's plan covers a CPT or HCPCS procedure code at all.")]
    private static BenefitRecord GetBenefit(string memberId, string procedureCode) =>
        MemberDirectory.FindBenefit(procedureCode);

    [Description("Finds an approval for the same procedure in the last 180 days, to detect duplicates.")]
    private static object FindRecent(string memberId, string procedureCode) => new
    {
        hasRecentApproval = MemberDirectory.FindAuthorizations(memberId, Today)
            .Any(a => string.Equals(a.ProcedureCode, procedureCode, StringComparison.OrdinalIgnoreCase))
    };
}

public sealed class SilentProgress : IProgressReporter
{
    public Task ReportAsync(
        WorkflowEventKind kind, string source, string title, string? detail = null,
        object? payload = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
}