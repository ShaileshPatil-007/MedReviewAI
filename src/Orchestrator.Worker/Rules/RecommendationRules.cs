using Shared.Core.Contracts;

namespace Orchestrator.Worker.Rules;

public sealed record RuleResult(RecommendedAction Action, IReadOnlyList<string> Reasons);

/// <summary>
/// The decision itself: plain C#, no model. Approval is recommended only when every check
/// passes. Anything else goes to a person, together with the reasons.
/// </summary>
public static class RecommendationRules
{
    public static RuleResult Evaluate(ReviewState state)
    {
        if (state.MissingInformation.Count > 0)
        {
            return new RuleResult(RecommendedAction.MoreInformationNeeded, []);
        }

        var reasons = new List<string>();

        switch (state.Coverage)
        {
            case null:
                reasons.Add("Coverage could not be confirmed with the member system.");
                break;
            case { MemberFound: false }:
                reasons.Add("No member matches this member ID and date of birth.");
                break;
            case { CoverageActive: false }:
                reasons.Add("The member's coverage is not active.");
                break;
            case var coverage:
                if (!coverage.ServiceCovered)
                {
                    reasons.Add("The plan does not list this service as a covered benefit.");
                }

                if (coverage.LineOfBusiness != state.Request.LineOfBusiness)
                {
                    reasons.Add("The plan type chosen at upload does not match the member's plan.");
                }

                if (coverage.HasRecentApproval)
                {
                    reasons.Add("The same service was approved in the last 180 days. This may be a duplicate.");
                }

                AddCriteriaReasons(state.Criteria, reasons);
                break;
        }

        return new RuleResult(
            reasons.Count == 0 ? RecommendedAction.ApprovalRecommended : RecommendedAction.ClinicalReviewRequired,
            reasons);
    }

    private static void AddCriteriaReasons(IReadOnlyList<CriterionAssessment> criteria, List<string> reasons)
    {
        if (criteria.Count == 0)
        {
            reasons.Add("No medical policy with criteria was found for this procedure.");
        }

        foreach (var criterion in criteria)
        {
            switch (criterion.Status)
            {
                case CriterionStatus.Met:
                    break;
                case CriterionStatus.NotMet:
                    reasons.Add($"{criterion.CriterionId} does not appear to be met.");
                    break;
                default:
                    reasons.Add($"{criterion.CriterionId} is not clearly supported by the submitted notes.");
                    break;
            }
        }
    }
}