using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Orchestrator.Worker.Rules;
using Orchestrator.Worker.Tools;
using Shared.Core.Contracts;

namespace Orchestrator.Worker.Workflow;

/// <summary>
/// Builds and runs the graph:
/// <code>
/// intake --complete--> coverage --active--> policy --> brief
///    \                     \                             ^
///     \--missing details----\--not active or unknown-----/
/// </code>
/// </summary>
public sealed class ReviewWorkflow(
    IChatClient chatClient,
    IMemberToolSource memberTools,
    IPolicySearch policySearch,
    TimeProvider timeProvider)
{
    public async Task<ReviewRecommendation> RunAsync(
        RequestIngested request,
        ExtractedDocument document,
        IProgressReporter progress,
        CancellationToken cancellationToken)
    {
        // A new graph for every request, so nothing can leak from one patient to the next.
        var workflow = Build(progress);

        await using var run = await InProcessExecution.RunAsync(
            workflow, new ReviewState(request, document), cancellationToken: cancellationToken);

        ReviewRecommendation? recommendation = null;
        foreach (var workflowEvent in run.OutgoingEvents)
        {
            switch (workflowEvent)
            {
                case WorkflowOutputEvent output when output.Is<ReviewRecommendation>(out var result):
                    recommendation = result;
                    break;

                // Workflow errors arrive as events. Turn them back into an exception so that
                // Service Bus retries the message.
                case WorkflowErrorEvent error:
                    throw new InvalidOperationException("The review workflow failed.", error.Exception);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return recommendation
            ?? throw new InvalidOperationException("The review workflow ended without a recommendation.");
    }

    private Microsoft.Agents.AI.Workflows.Workflow Build(IProgressReporter progress)
    {
        var intake = new IntakeExecutor(chatClient, progress);
        var coverage = new CoverageExecutor(chatClient, memberTools, progress);
        var policy = new PolicyExecutor(chatClient, policySearch, progress);
        var brief = new BriefExecutor(chatClient, progress, timeProvider);

        return new WorkflowBuilder(intake)
            .AddEdge<ReviewState>(intake, coverage, state => state is { MissingInformation.Count: 0 })
            .AddEdge<ReviewState>(intake, brief, state => state is { MissingInformation.Count: > 0 })
            .AddEdge<ReviewState>(coverage, policy, state => state is { Coverage.CoverageActive: true })
            .AddEdge<ReviewState>(coverage, brief, state => state is not { Coverage.CoverageActive: true })
            .AddEdge(policy, brief)
            .WithOutputFrom(brief)
            .Build();
    }
}