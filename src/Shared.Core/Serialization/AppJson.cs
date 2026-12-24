using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shared.Core.Serialization;

/// <summary>
/// One JSON dialect for REST, SignalR, Service Bus messages, and stored reports:
/// camelCase properties and enum names as strings.
/// </summary>
public static class AppJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>Applies the same rules to options owned by ASP.NET Core or SignalR.</summary>
    public static void Configure(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.PropertyNameCaseInsensitive = true;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Configure(options);
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}