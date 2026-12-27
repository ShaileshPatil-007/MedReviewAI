using System.ComponentModel;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Orchestrator.Worker.Agents;
using Orchestrator.Worker.Rules;
using Orchestrator.Worker.Tools;
using Shared.Core.Contracts;
using Shared.Core.Serialization;

namespace Orchestrator.Worker.Workflow;

/// <summary>Step 1: read the request details. Has no tools, because it reads untrusted text first.</summary>
internal sealed class IntakeExecutor(IChatClient chatClient, IProgressReporter progress)
    : Executor<ReviewState, ReviewState>("intake")
{
    public override async ValueTask<ReviewState> HandleAsync(
        ReviewState state, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        await progress.ReportAsync(WorkflowEventKind.AgentStarted, ReviewAgents.IntakeName,
            "Finding the request details", cancellationToken: cancellationToken);

        var agent = ReviewAgents.CreateIntake(chatClient);
        var intake = await ReadAsync();
        if (IntakeRules.IsBlank(intake))
        {
            // The model sometimes returns an empty answer for a readable document. Ask once more.
            intake = await ReadAsync();
        }

        async Task<IntakeDetails> ReadAsync() => (await agent.RunAsync<IntakeDetails>(
            $"<document>\n{state.Document.Markdown}\n</document>",
            serializerOptions: AppJson.Options, cancellationToken: cancellationToken)).Result;

        var missing = IntakeRules.FindMissing(intake);

        await progress.ReportAsync(WorkflowEventKind.AgentCompleted, ReviewAgents.IntakeName,
            missing.Count == 0 ? "All required details are present" : $"Missing: {string.Join(", ", missing)}",
            cancellationToken: cancellationToken);

        return state with { Intake = intake, MissingInformation = missing };
    }
}

/// <summary>Step 2: ask the member system, through MCP, about eligibility and benefits.</summary>
internal sealed class CoverageExecutor(
    IChatClient chatClient, IMemberToolSource toolSource, IProgressReporter progress)
    : Executor<ReviewState, ReviewState>("coverage")
{
    // Only the fields the rules need. Property names match the MCP server's results.
    private sealed record Eligibility(bool MemberFound, bool CoverageActive, LineOfBusiness? LineOfBusiness);
    private sealed record Benefit(bool Covered);
    private sealed record RecentAuthorization(bool HasRecentApproval);

    public override async ValueTask<ReviewState> HandleAsync(
        ReviewState state, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        await progress.ReportAsync(WorkflowEventKind.AgentStarted, ReviewAgents.CoverageName,
            "Checking eligibility and benefits", cancellationToken: cancellationToken);

        var log = new ToolCallLog();
        await using var toolSet = await toolSource.OpenAsync(cancellationToken);
        var tools = toolSet.Tools
            .Select(tool => (AITool)new ObservedFunction(tool, ReviewAgents.CoverageName, log, progress))
            .ToList();

        // The agent sees four checked fields, not the document, so text in the PDF cannot
        // talk it into looking up somebody else.
        var intake = state.Intake!;
        var agent = ReviewAgents.CreateCoverage(chatClient, tools);
        var response = await agent.RunAsync(
            JsonSerializer.Serialize(
                new { intake.MemberId, intake.DateOfBirth, intake.ProcedureCode, intake.ProcedureDescription },
                AppJson.Options),
            cancellationToken: cancellationToken);

        var coverage = ReadFacts(log);

        await progress.ReportAsync(WorkflowEventKind.AgentCompleted, ReviewAgents.CoverageName,
            coverage switch
            {
                null => "Coverage could not be confirmed",
                { MemberFound: false } => "Member not found",
                { CoverageActive: false } => "Coverage is not active",
                _ => "Coverage is active"
            },
            cancellationToken: cancellationToken);

        return state with { Coverage = coverage, CoverageDetail = response.Text };
    }

    private static CoverageFacts? ReadFacts(ToolCallLog log)
    {
        var eligibility = log.FindLatest<Eligibility>("get_member_eligibility");
        if (eligibility is null)
        {
            return null;
        }

        if (!eligibility.MemberFound || !eligibility.CoverageActive)
        {
            return new CoverageFacts(eligibility.MemberFound, false, eligibility.LineOfBusiness, false, false);
        }

        var benefit = log.FindLatest<Benefit>("get_benefit_coverage");
        var recent = log.FindLatest<RecentAuthorization>("find_recent_authorization");

        // If the agent skipped a check, we do not know enough to recommend anything.
        return benefit is null || recent is null
            ? null
            : new CoverageFacts(true, true, eligibility.LineOfBusiness, benefit.Covered, recent.HasRecentApproval);
    }
}

/// <summary>Step 3: compare the clinical notes with the medical policy.</summary>
internal sealed class PolicyExecutor(IChatClient chatClient, IPolicySearch policySearch, IProgressReporter progress)
    : Executor<ReviewState, ReviewState>("policy")
{
    private sealed record PolicyFindings(IReadOnlyList<CriterionFinding> Criteria);

    public override async ValueTask<ReviewState> HandleAsync(
        ReviewState state, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        await progress.ReportAsync(WorkflowEventKind.AgentStarted, ReviewAgents.PolicyName,
            "Comparing the notes with medical policy", cancellationToken: cancellationToken);

        var retrieved = new List<PolicyPassage>();
        var line = state.Request.LineOfBusiness;

        // The plan type is captured here and is not a tool parameter, so the model cannot
        // search the policies of another plan.
        [Description("Searches the medical policy manual for this member's plan.")]
        async Task<IReadOnlyList<PolicyPassage>> SearchMedicalPolicy(
            [Description("Procedure name and code, for example: lumbar spine MRI 72148 criteria")] string query,
            CancellationToken token)
        {
            var passages = await policySearch.SearchAsync(line, query, token);
            retrieved.AddRange(passages);
            return passages;
        }

        var tool = new ObservedFunction(
            AIFunctionFactory.Create(SearchMedicalPolicy, "search_medical_policy", serializerOptions: AppJson.Options),
            ReviewAgents.PolicyName, new ToolCallLog(), progress);

        var intake = state.Intake!;
        var agent = ReviewAgents.CreatePolicy(chatClient, [tool]);
        var response = await agent.RunAsync<PolicyFindings>(
            $"""
            Procedure: {intake.ProcedureDescription} (code {intake.ProcedureCode})

            <document>
            {state.Document.Markdown}
            </document>
            """,
            serializerOptions: AppJson.Options, cancellationToken: cancellationToken);

        var criteria = CriteriaVerifier.Verify(
            response.Result.Criteria, retrieved, intake.ProcedureCode!, state.Document.Markdown);

        await progress.ReportAsync(WorkflowEventKind.AgentCompleted, ReviewAgents.PolicyName,
            $"{criteria.Count(c => c.Status == CriterionStatus.Met)} of {criteria.Count} criteria are met",
            cancellationToken: cancellationToken);

        return state with { Criteria = criteria };
    }
}

/// <summary>Step 4: let the rules choose the action, then have an agent explain it.</summary>
[YieldsOutput(typeof(ReviewRecommendation))]
internal sealed class BriefExecutor(IChatClient chatClient, IProgressReporter progress, TimeProvider timeProvider)
    : Executor<ReviewState>("brief")
{
    public override async ValueTask HandleAsync(
        ReviewState state, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        await progress.ReportAsync(WorkflowEventKind.AgentStarted, ReviewAgents.BriefName,
            "Writing the reviewer brief", cancellationToken: cancellationToken);

        // The action is final before the agent starts writing.
        var (action, reasons) = RecommendationRules.Evaluate(state);

        var agent = ReviewAgents.CreateBrief(chatClient);
        var response = await agent.RunAsync(
            JsonSerializer.Serialize(
                new
                {
                    Action = action,
                    state.Intake?.ProcedureDescription,
                    state.Intake?.ProcedureCode,
                    state.MissingInformation,
                    ReviewReasons = reasons,
                    Coverage = state.CoverageDetail,
                    Criteria = state.Criteria.Select(c => new { c.CriterionId, c.Requirement, c.Status, c.Evidence })
                },
                AppJson.Options),
            cancellationToken: cancellationToken);

        var request = state.Request;
        var recommendation = new ReviewRecommendation(
            request.RequestId,
            request.LineOfBusiness,
            request.Urgency,
            request.ReceivedAt,
            ReviewDeadline.For(request.Urgency, request.ReceivedAt),
            action,
            state.Intake?.PatientName ?? "Unknown patient",
            state.Intake?.ProcedureCode ?? "Unknown",
            state.Intake?.ProcedureDescription ?? "Unknown procedure",
            response.Text,
            state.Coverage is { } c
                ? new CoverageSummary(c.MemberFound, c.CoverageActive, c.ServiceCovered, state.CoverageDetail)
                : null,
            state.Criteria,
            state.MissingInformation,
            reasons,
            timeProvider.GetUtcNow());

        await context.YieldOutputAsync(recommendation, cancellationToken);
    }
}