using Shared.Core.Contracts;

namespace Member.McpServer.CoreSystem;

/// <summary>Synthetic data. None of these people exist.</summary>
public static class MemberDirectory
{
    private static readonly Dictionary<string, MemberRecord> Members = new MemberRecord[]
    {
        new("MBR-1001", "Margaret Ellis", new(1956, 4, 12), LineOfBusiness.Medicare, "Lakeside Advantage", new(2024, 1, 1), null),
        new("MBR-1002", "Daniel Ortiz", new(1988, 9, 30), LineOfBusiness.Medicaid, "Lakeside Community", new(2025, 3, 1), null),
        new("MBR-1003", "Ruth Palmer", new(1949, 1, 22), LineOfBusiness.Medicare, "Lakeside Advantage", new(2023, 1, 1), new(2026, 10, 31)),
        new("MBR-1004", "Samuel Greene", new(1951, 7, 8), LineOfBusiness.Medicare, "Lakeside Advantage", new(2022, 1, 1), null),
        new("MBR-1005", "Aisha Khan", new(1979, 3, 17), LineOfBusiness.Medicaid, "Lakeside Community", new(2024, 6, 1), null),
        new("MBR-1006", "Peter Novak", new(1955, 11, 2), LineOfBusiness.Medicare, "Lakeside Advantage", new(2021, 1, 1), null)
    }.ToDictionary(m => m.MemberId, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, BenefitRecord> Benefits = new BenefitRecord[]
    {
        new("72148", true, "Covered when medical policy MP-101 is met."),
        new("27447", true, "Covered when medical policy MP-102 is met."),
        new("E0601", true, "Covered when medical policy MP-103 is met."),
        new("15820", false, "Cosmetic eyelid surgery is excluded from this plan.")
    }.ToDictionary(b => b.ProcedureCode, StringComparer.OrdinalIgnoreCase);

    public static MemberRecord? FindMember(string memberId) => Members.GetValueOrDefault(memberId.Trim());

    public static BenefitRecord FindBenefit(string procedureCode) =>
        Benefits.GetValueOrDefault(procedureCode.Trim())
        ?? new BenefitRecord(procedureCode, false, "The code is not in the benefit table.");

    /// <summary>Samuel Greene had the same MRI approved 40 days ago, to test the duplicate check.</summary>
    public static IReadOnlyList<AuthorizationRecord> FindAuthorizations(string memberId, DateOnly today) =>
        string.Equals(memberId.Trim(), "MBR-1004", StringComparison.OrdinalIgnoreCase)
            ? [new AuthorizationRecord("72148", "approved", today.AddDays(-40))]
            : [];
}