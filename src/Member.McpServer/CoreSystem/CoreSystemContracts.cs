using Shared.Core.Contracts;

namespace Member.McpServer.CoreSystem;

public sealed record MemberRecord(
    string MemberId,
    string FullName,
    DateOnly DateOfBirth,
    LineOfBusiness LineOfBusiness,
    string PlanName,
    DateOnly CoverageStart,
    DateOnly? CoverageEnd);

public sealed record BenefitRecord(string ProcedureCode, bool Covered, string Note);

public sealed record AuthorizationRecord(string ProcedureCode, string Outcome, DateOnly DecidedOn);