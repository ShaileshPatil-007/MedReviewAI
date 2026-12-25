using System.ComponentModel.DataAnnotations;

namespace Member.McpServer.CoreSystem;

public sealed class CoreSystemOptions
{
    public const string SectionName = "CoreSystem";

    [Required]
    public required Uri BaseAddress { get; init; }

    /// <summary>Comes from the Key Vault secret "CoreSystem--ApiKey". Never put it in a settings file.</summary>
    [Required, MinLength(32)]
    public required string ApiKey { get; init; }
}