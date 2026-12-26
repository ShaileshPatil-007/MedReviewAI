using Shared.Core.Contracts;

namespace Orchestrator.Worker.Rules;

/// <summary>What the Intake Agent reads from the document. Null means "not in the document".</summary>
public sealed record IntakeDetails(
    string? PatientName,
    string? MemberId,
    string? DateOfBirth,
    string? ProcedureCode,
    string? ProcedureDescription,
    IReadOnlyList<string>? DiagnosisCodes,
    string? RequestingProvider,
    bool HasClinicalNotes);

/// <summary>Taken from the tool results themselves, not from what the agent said about them.</summary>
public sealed record CoverageFacts(
    bool MemberFound,
    bool CoverageActive,
    LineOfBusiness? LineOfBusiness,
    bool ServiceCovered,
    bool HasRecentApproval);

/// <summary>Passed from step to step. Each step returns a copy with its own part filled in.</summary>
public sealed record ReviewState(RequestIngested Request, ExtractedDocument Document)
{
    public IntakeDetails? Intake { get; init; }

    public IReadOnlyList<string> MissingInformation { get; init; } = [];

    public CoverageFacts? Coverage { get; init; }

    public string CoverageDetail { get; init; } = string.Empty;

    public IReadOnlyList<CriterionAssessment> Criteria { get; init; } = [];
}