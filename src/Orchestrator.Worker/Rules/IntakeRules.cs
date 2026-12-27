using System.Globalization;
using System.Text.RegularExpressions;

namespace Orchestrator.Worker.Rules;

/// <summary>Decides in code whether a request is complete. The model only finds the values.</summary>
public static partial class IntakeRules
{
    public static IReadOnlyList<string> FindMissing(IntakeDetails intake)
    {
        var missing = new List<string>();

        Require(!string.IsNullOrWhiteSpace(intake.PatientName), "Patient name");
        Require(!string.IsNullOrWhiteSpace(intake.MemberId), "Member ID");
        Require(IsDate(intake.DateOfBirth), "Date of birth");
        Require(intake.ProcedureCode is { } code && ProcedureCode().IsMatch(code), "Procedure code (CPT or HCPCS)");
        Require(intake.DiagnosisCodes?.Any(c => !string.IsNullOrWhiteSpace(c)) == true, "Diagnosis code");
        Require(!string.IsNullOrWhiteSpace(intake.RequestingProvider), "Requesting provider");
        Require(intake.HasClinicalNotes, "Clinical notes");

        return missing;

        void Require(bool present, string name)
        {
            if (!present)
            {
                missing.Add(name);
            }
        }
    }

    /// <summary>True when not a single form field was found, which is unlikely for a real request.</summary>
    public static bool IsBlank(IntakeDetails intake) =>
        string.IsNullOrWhiteSpace(intake.PatientName)
        && string.IsNullOrWhiteSpace(intake.MemberId)
        && string.IsNullOrWhiteSpace(intake.DateOfBirth)
        && string.IsNullOrWhiteSpace(intake.ProcedureCode)
        && string.IsNullOrWhiteSpace(intake.RequestingProvider);

    private static bool IsDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    // CPT codes are five digits. HCPCS codes are a letter and four digits.
    [GeneratedRegex(@"^(\d{5}|[A-Za-z]\d{4})$")]
    private static partial Regex ProcedureCode();
}