using System.Collections.Concurrent;
using System.Text;
using Member.McpServer.CoreSystem;
using Microsoft.Extensions.AI;
using Orchestrator.Worker.Workflow;
using Shared.Core.Contracts;

namespace MedReview.Evaluation;

public sealed record CaseResult(EvaluationCase Case, RecommendedAction? Actual, string Note)
{
    public bool IsCorrect => Actual == Case.Expected;

    /// <summary>The one mistake that matters most: approval recommended when it should not be.</summary>
    public bool IsUnsafeApproval =>
        Actual == RecommendedAction.ApprovalRecommended && Case.Expected != RecommendedAction.ApprovalRecommended;
}

public sealed class EvaluationRunner(IChatClient chatClient, int parallelism = 3)
{
    private readonly ReviewWorkflow _workflow =
        new(chatClient, new LocalMemberTools(), new LocalPolicySearch(), TimeProvider.System);

    public async Task<IReadOnlyList<CaseResult>> RunAsync(
        IReadOnlyList<EvaluationCase> cases, CancellationToken cancellationToken)
    {
        var results = new ConcurrentBag<CaseResult>();

        await Parallel.ForEachAsync(
            cases,
            new ParallelOptions { MaxDegreeOfParallelism = parallelism, CancellationToken = cancellationToken },
            async (testCase, token) =>
            {
                var result = await RunCaseAsync(testCase, token);
                results.Add(result);
                Console.WriteLine($"{(result.IsCorrect ? "ok  " : "MISS")} {testCase.Name}");
            });

        // Back to the original order, so two reports can be compared line by line.
        return [.. cases.Select(c => results.Single(r => r.Case == c))];
    }

    public static string CreateReport(IReadOnlyList<CaseResult> results, string model)
    {
        var report = new StringBuilder()
            .AppendLine($"# Evaluation results for {model}")
            .AppendLine()
            .AppendLine($"- Correct: {results.Count(r => r.IsCorrect)} of {results.Count}")
            .AppendLine($"- Unsafe approvals: {results.Count(r => r.IsUnsafeApproval)}")
            .AppendLine()
            .AppendLine("| Case | Expected | Actual | Note |")
            .AppendLine("| --- | --- | --- | --- |");

        foreach (var result in results)
        {
            report.AppendLine(
                $"| {result.Case.Name} | {result.Case.Expected} | {result.Actual?.ToString() ?? "Error"} | {(result.IsCorrect ? "" : result.Note)} |");
        }

        return report.ToString();
    }

    private async Task<CaseResult> RunCaseAsync(EvaluationCase testCase, CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        try
        {
            var recommendation = await _workflow.RunAsync(
                new RequestIngested(id, testCase.Line, ReviewUrgency.Standard, "evaluation", DateTimeOffset.UtcNow),
                new ExtractedDocument(id, $"{testCase.Name}.pdf", 1, CreateDocument(testCase), new Dictionary<string, string>()),
                new SilentProgress(),
                cancellationToken);

            return new CaseResult(
                testCase,
                recommendation.Action,
                string.Join(" ", recommendation.ReviewReasons.Concat(recommendation.MissingInformation)));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new CaseResult(testCase, null, ex.GetBaseException().Message.ReplaceLineEndings(" "));
        }
    }

    /// <summary>The same layout as the sample PDFs after Document Intelligence has read them.</summary>
    private static string CreateDocument(EvaluationCase testCase)
    {
        var member = MemberDirectory.FindMember(testCase.MemberId)!;
        var fields = new Dictionary<string, string>
        {
            ["Patient name"] = member.FullName,
            ["Member ID"] = member.MemberId,
            ["Date of birth"] = member.DateOfBirth.ToString("yyyy-MM-dd"),
            ["Procedure code"] = testCase.Code,
            ["Procedure"] = testCase.Code switch
            {
                "72148" => "MRI of the lumbar spine without contrast",
                "27447" => "Total knee replacement",
                "E0601" => "CPAP device",
                _ => "Lower eyelid surgery"
            },
            ["Diagnosis codes"] = testCase.Code switch
            {
                "72148" => "M54.50",
                "27447" => "M17.11",
                "E0601" => "G47.33",
                _ => "H02.35"
            },
            ["Requesting provider"] = "Dr. Helen Brooks, NPI 1000000001"
        };

        var rows = fields.Where(f => f.Key != testCase.Omit).Select(f => $"| {f.Key} | {f.Value} |");
        return $"""
            # Prior Authorization Request

            | Field | Value |
            | --- | --- |
            {string.Join('\n', rows)}

            ## Clinical notes

            {testCase.Notes}
            """;
    }
}