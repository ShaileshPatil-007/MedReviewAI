using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Member.McpServer.CoreSystem;

/// <summary>
/// Stands in for the insurer's real member system: a separate HTTP API that wants an API key.
/// To use a real one, change CoreSystem:BaseAddress and delete this file.
/// </summary>
public static class MockCoreSystemEndpoints
{
    public static IEndpointRouteBuilder MapMockCoreSystem(this IEndpointRouteBuilder app)
    {
        var core = app.MapGroup("/mock-core/members/{memberId}").AddEndpointFilter(RequireApiKeyAsync);

        core.MapGet("/", (string memberId) =>
            MemberDirectory.FindMember(memberId) is { } member ? Results.Ok(member) : Results.NotFound());

        core.MapGet("/benefits/{procedureCode}", (string procedureCode) =>
            Results.Ok(MemberDirectory.FindBenefit(procedureCode)));

        core.MapGet("/authorizations", (string memberId, TimeProvider time) =>
            Results.Ok(MemberDirectory.FindAuthorizations(memberId, DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime))));

        return app;
    }

    private static async ValueTask<object?> RequireApiKeyAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var options = context.HttpContext.RequestServices.GetRequiredService<IOptions<CoreSystemOptions>>().Value;
        var supplied = context.HttpContext.Request.Headers[CoreSystemClient.ApiKeyHeader].ToString();

        // Compares in constant time, so response timing does not reveal how much of a guess was right.
        var valid = CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(supplied)),
            SHA256.HashData(Encoding.UTF8.GetBytes(options.ApiKey)));

        return valid ? await next(context) : Results.Unauthorized();
    }
}