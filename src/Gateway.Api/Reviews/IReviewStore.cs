using Shared.Core.Contracts;

namespace Gateway.Api.Reviews;

public interface IReviewStore
{
    /// <returns>The case, or null when the agents have not finished yet.</returns>
    Task<ReviewCase?> FindAsync(Guid requestId, CancellationToken cancellationToken);

    /// <returns>False when a decision already exists. The first decision always wins.</returns>
    Task<bool> TrySaveDecisionAsync(ReviewerDecision decision, CancellationToken cancellationToken);
}