namespace Shared.Core.Contracts;

/// <summary>
/// What the system suggests. There is deliberately no "Deny" value: the software cannot
/// express a denial, so no prompt, bug, or model mistake can produce one.
/// </summary>
public enum RecommendedAction
{
    ApprovalRecommended,
    ClinicalReviewRequired,
    MoreInformationNeeded
}

public enum CriterionStatus
{
    Met,
    NotMet,
    Unclear
}

/// <summary>Points back to the policy text that defines a criterion.</summary>
public sealed record PolicyCitation(string DocumentName, string Section);

/// <param name="Evidence">Words copied from the request document. Checked by code, not trusted.</param>
public sealed record CriterionAssessment(
    string CriterionId,
    string Requirement,
    CriterionStatus Status,
    string Evidence,
    PolicyCitation? Citation);

public sealed record CoverageSummary(bool MemberFound, bool CoverageActive, bool ServiceCovered, string Detail);

/// <summary>The result of the agent workflow, stored as recommendation.json.</summary>
/// <param name="ReviewReasons">Why a person must look at it. Written by code, never by the model.</param>
public sealed record ReviewRecommendation(
    Guid RequestId,
    LineOfBusiness LineOfBusiness,
    ReviewUrgency Urgency,
    DateTimeOffset ReceivedAt,
    DateTimeOffset DueAt,
    RecommendedAction Action,
    string PatientName,
    string ProcedureCode,
    string ProcedureDescription,
    string Summary,
    CoverageSummary? Coverage,
    IReadOnlyList<CriterionAssessment> Criteria,
    IReadOnlyList<string> MissingInformation,
    IReadOnlyList<string> ReviewReasons,
    DateTimeOffset CreatedAt);

