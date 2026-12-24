namespace Shared.Core.Contracts;

/// <summary>Only a person can choose one of these.</summary>
public enum ReviewerOutcome
{
    Approved,
    Denied,
    MoreInformationRequested
}

/// <summary>The binding decision, stored as decision.json and written exactly once.</summary>
public sealed record ReviewerDecision(
    Guid RequestId,
    ReviewerOutcome Outcome,
    string Reason,
    string ReviewerName,
    DateTimeOffset DecidedAt);

