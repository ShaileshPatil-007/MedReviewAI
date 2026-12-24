namespace Shared.Core.Contracts;

/// <summary>
/// The member's type of plan. It drives the metadata filter on the search index,
/// so a Medicaid request is never judged against Medicare policy wording.
/// </summary>
public enum LineOfBusiness
{
    Medicare,
    Medicaid
}

public enum ReviewUrgency
{
    Standard,
    Expedited
}

/// <summary>
/// The deadline is calculated here and follows the CMS-0057-F rule
/// 72 hours for expedited requests and seven calendar days for standard ones.
/// </summary>
public static class ReviewDeadline
{
    public static DateTimeOffset For(ReviewUrgency urgency, DateTimeOffset receivedAt) => urgency switch
    {
        ReviewUrgency.Expedited => receivedAt.AddHours(72),
        ReviewUrgency.Standard => receivedAt.AddDays(7),
        _ => throw new ArgumentOutOfRangeException(nameof(urgency), urgency, "Unknown urgency.")
    };
}