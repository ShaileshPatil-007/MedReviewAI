using System.Net;
using Shared.Core.Serialization;

namespace Member.McpServer.CoreSystem;

/// <summary>The only class that knows the member system's URLs.</summary>
public sealed class CoreSystemClient(HttpClient http)
{
    public const string ApiKeyHeader = "X-Api-Key";

    public async Task<MemberRecord?> FindMemberAsync(string memberId, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync($"members/{Uri.EscapeDataString(memberId)}/", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<MemberRecord>(AppJson.Options, cancellationToken);
    }

    public async Task<BenefitRecord> GetBenefitAsync(
        string memberId, string procedureCode, CancellationToken cancellationToken) =>
        await http.GetFromJsonAsync<BenefitRecord>(
            $"members/{Uri.EscapeDataString(memberId)}/benefits/{Uri.EscapeDataString(procedureCode)}",
            AppJson.Options, cancellationToken)
        ?? throw new InvalidOperationException("The member system returned an empty benefit.");

    public async Task<IReadOnlyList<AuthorizationRecord>> GetAuthorizationsAsync(
        string memberId, CancellationToken cancellationToken) =>
        await http.GetFromJsonAsync<List<AuthorizationRecord>>(
            $"members/{Uri.EscapeDataString(memberId)}/authorizations", AppJson.Options, cancellationToken)
        ?? [];
}