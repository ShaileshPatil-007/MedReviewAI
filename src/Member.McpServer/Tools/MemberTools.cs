using System.ComponentModel;
using Member.McpServer.CoreSystem;
using ModelContextProtocol.Server;
using Shared.Core.Contracts;

namespace Member.McpServer.Tools;

/// <summary>Named after FHIR's CoverageEligibilityResponse and reduced to the fields we use.</summary>
public sealed record EligibilityResult(
    string ResourceType,
    string Outcome,
    bool MemberFound,
    bool CoverageActive,
    LineOfBusiness? LineOfBusiness,
    string? PlanName,
    DateOnly? CoverageEnd)
{
    public const string FhirType = "CoverageEligibilityResponse";
}

public sealed record BenefitResult(string ProcedureCode, bool Covered, string Note);

public sealed record RecentAuthorizationResult(string ProcedureCode, bool HasRecentApproval, DateOnly? DecidedOn);

/// <summary>
/// Three read-only tools. The descriptions are part of the interface: the model chooses a tool
/// by reading them, so write them as carefully as a public API.
/// </summary>
[McpServerToolType]
public sealed class MemberTools(CoreSystemClient coreSystem, TimeProvider timeProvider)
{
    private const int RecentDays = 180;

    [McpServerTool(Name = "get_member_eligibility", ReadOnly = true, Idempotent = true)]
    [Description("Checks whether a member exists and has active coverage today. Call this first.")]
    public async Task<EligibilityResult> GetMemberEligibility(
        [Description("Member ID exactly as written on the request, for example MBR-1001")] string memberId,
        [Description("Date of birth as yyyy-MM-dd. Must match the member's record.")] DateOnly dateOfBirth,
        CancellationToken cancellationToken)
    {
        var member = await coreSystem.FindMemberAsync(memberId, cancellationToken);

        // Do not say which part was wrong. That would let a caller test whether an ID exists.
        if (member is null || member.DateOfBirth != dateOfBirth)
        {
            return new EligibilityResult(EligibilityResult.FhirType, "complete", false, false, null, null, null);
        }

        var active = member.CoverageStart <= Today && (member.CoverageEnd is null || member.CoverageEnd >= Today);
        return new EligibilityResult(
            EligibilityResult.FhirType, "complete", true, active,
            member.LineOfBusiness, member.PlanName, member.CoverageEnd);
    }

    [McpServerTool(Name = "get_benefit_coverage", ReadOnly = true, Idempotent = true)]
    [Description("Checks whether the member's plan covers a CPT or HCPCS procedure code at all.")]
    public async Task<BenefitResult> GetBenefitCoverage(
        [Description("Member ID, for example MBR-1001")] string memberId,
        [Description("CPT or HCPCS code, for example 72148")] string procedureCode,
        CancellationToken cancellationToken)
    {
        var benefit = await coreSystem.GetBenefitAsync(memberId, procedureCode, cancellationToken);
        return new BenefitResult(benefit.ProcedureCode, benefit.Covered, benefit.Note);
    }

    [McpServerTool(Name = "find_recent_authorization", ReadOnly = true, Idempotent = true)]
    [Description("Finds an approval for the same procedure in the last 180 days, to detect duplicates.")]
    public async Task<RecentAuthorizationResult> FindRecentAuthorization(
        [Description("Member ID, for example MBR-1001")] string memberId,
        [Description("CPT or HCPCS code, for example 72148")] string procedureCode,
        CancellationToken cancellationToken)
    {
        var authorizations = await coreSystem.GetAuthorizationsAsync(memberId, cancellationToken);
        var recent = authorizations
            .Where(a => string.Equals(a.ProcedureCode, procedureCode, StringComparison.OrdinalIgnoreCase)
                && a.Outcome == "approved"
                && a.DecidedOn >= Today.AddDays(-RecentDays))
            .MaxBy(a => a.DecidedOn);

        return new RecentAuthorizationResult(procedureCode, recent is not null, recent?.DecidedOn);
    }

    private DateOnly Today => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
}