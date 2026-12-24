using System.ComponentModel.DataAnnotations;
using Shared.Core.Contracts;

namespace Gateway.Api.Reviews;

/// <summary>Everything the reviewer screen needs. Decision is null until a person decides.</summary>
public sealed record ReviewCase(ReviewRecommendation Recommendation, ReviewerDecision? Decision);

public sealed record DecisionRequest(
    ReviewerOutcome Outcome,

    [property: Required, StringLength(100, MinimumLength = 2)]
    string ReviewerName,

    [property: StringLength(2000)]
    string? Reason) : IValidatableObject
{
    private const int MinimumReasonLength = 20;

    // A denial without a specific reason is useless to the patient and not allowed by the rule.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Outcome != ReviewerOutcome.Approved && (Reason?.Trim().Length ?? 0) < MinimumReasonLength)
        {
            yield return new ValidationResult(
                $"Give a specific reason of at least {MinimumReasonLength} characters.", [nameof(Reason)]);
        }
    }
}