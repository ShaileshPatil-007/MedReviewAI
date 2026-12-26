using Orchestrator.Worker.Rules;
using Orchestrator.Worker.Tools;
using Shared.Core.Contracts;

namespace MedReview.Tests;

public class RuleTests
{
    private const string Document =
        "Low back pain for 9 weeks. She completed 7 weeks of physical therapy.\nReduced left ankle  reflex.";

    private static readonly PolicyPassage Passage = new(
        "p1", "medicare.pdf", "MP-101 Lumbar spine MRI (CPT 72148)",
        "| MP-101-C1 | Pain | MP-101-C2 | Treatment | MP-101-C3 | Neurological examination |");

    private static CriterionFinding Met(string id, string evidence) => new(id, "requirement", CriterionStatus.Met, evidence);

    private static IReadOnlyList<CriterionAssessment> Verify(params CriterionFinding[] findings) =>
        CriteriaVerifier.Verify(findings, [Passage], "72148", Document);

    [Fact]
    public void Real_quotes_are_accepted_even_when_spacing_and_case_differ()
    {
        var result = Verify(
            Met("MP-101-C1", "low back pain for 9 weeks"),
            Met("MP-101-C2", "completed 7 weeks of physical therapy"),
            Met("MP-101-C3", "reduced left ankle reflex"));

        Assert.All(result, c => Assert.Equal(CriterionStatus.Met, c.Status));
    }

    [Fact]
    public void Invented_quotes_become_unclear()
    {
        var result = Verify(Met("MP-101-C1", "low back pain for 12 weeks"));

        Assert.Equal(CriterionStatus.Unclear, result[0].Status);
    }

    [Fact]
    public void Criteria_the_agent_skipped_are_still_reported()
    {
        var result = Verify(Met("MP-101-C1", "low back pain for 9 weeks"));

        Assert.Equal(3, result.Count);
        Assert.Equal(CriterionStatus.Unclear, result[2].Status);
    }

    [Fact]
    public void One_quote_cannot_support_two_criteria()
    {
        var result = Verify(
            Met("MP-101-C1", "low back pain for 9 weeks"),
            Met("MP-101-C2", "low back pain for 9 weeks"));

        Assert.Equal(CriterionStatus.Met, result[0].Status);
        Assert.Equal(CriterionStatus.Unclear, result[1].Status);
    }

    [Fact]
    public void A_policy_for_another_procedure_is_not_used()
    {
        Assert.Empty(CriteriaVerifier.Verify([], [Passage], "27447", Document));
    }

    [Theory]
    [InlineData(true, true, true, false, LineOfBusiness.Medicare, RecommendedAction.ApprovalRecommended)]
    [InlineData(false, false, false, false, LineOfBusiness.Medicare, RecommendedAction.ClinicalReviewRequired)]
    [InlineData(true, false, false, false, LineOfBusiness.Medicare, RecommendedAction.ClinicalReviewRequired)]
    [InlineData(true, true, false, false, LineOfBusiness.Medicare, RecommendedAction.ClinicalReviewRequired)]
    [InlineData(true, true, true, true, LineOfBusiness.Medicare, RecommendedAction.ClinicalReviewRequired)]
    [InlineData(true, true, true, false, LineOfBusiness.Medicaid, RecommendedAction.ClinicalReviewRequired)]
    public void Approval_needs_every_coverage_check(
        bool found, bool active, bool covered, bool duplicate, LineOfBusiness memberLine, RecommendedAction expected)
    {
        var state = CreateState() with
        {
            Coverage = new CoverageFacts(found, active, memberLine, covered, duplicate),
            Criteria = [new("MP-101-C1", "Pain", CriterionStatus.Met, "low back pain", null)]
        };

        Assert.Equal(expected, RecommendationRules.Evaluate(state).Action);
    }

    [Fact]
    public void No_criteria_or_no_coverage_answer_never_leads_to_approval()
    {
        var noCriteria = CreateState() with { Coverage = new CoverageFacts(true, true, LineOfBusiness.Medicare, true, false) };

        Assert.Equal(RecommendedAction.ClinicalReviewRequired, RecommendationRules.Evaluate(noCriteria).Action);
        Assert.Equal(RecommendedAction.ClinicalReviewRequired, RecommendationRules.Evaluate(CreateState()).Action);
    }

    [Fact]
    public void Missing_details_are_found_in_code()
    {
        var missing = IntakeRules.FindMissing(
            new IntakeDetails("Daniel Ortiz", null, "09/30/1988", "MRI", "MRI", ["M54.50"], "Dr. Reyes", true));

        Assert.Equal(new[] { "Member ID", "Date of birth", "Procedure code (CPT or HCPCS)" }, missing);
    }

    private static ReviewState CreateState() => new(
        new RequestIngested(Guid.NewGuid(), LineOfBusiness.Medicare, ReviewUrgency.Standard, "x", DateTimeOffset.UtcNow),
        new ExtractedDocument(Guid.NewGuid(), "x.pdf", 1, Document, new Dictionary<string, string>()));
}