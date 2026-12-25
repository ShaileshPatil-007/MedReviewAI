using Member.McpServer.CoreSystem;
using Member.McpServer.Tools;
using Microsoft.Extensions.Options;
using Shared.Core.Security;
using Shared.Core.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Key Vault becomes one more configuration source, so the code below reads the API key
// like any other setting. The secret "CoreSystem--ApiKey" appears as CoreSystem:ApiKey.
var vaultUri = builder.Configuration["KeyVaultUri"];
if (!string.IsNullOrWhiteSpace(vaultUri))
{
    builder.Configuration.AddAzureKeyVault(
        new Uri(vaultUri),
        AzureCredentialFactory.Create(
            builder.Environment.IsDevelopment(), builder.Configuration["ManagedIdentityClientId"]));
}

builder.Services.AddOptions<CoreSystemOptions>()
    .BindConfiguration(CoreSystemOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.ConfigureHttpJsonOptions(options => AppJson.Configure(options.SerializerOptions));

builder.Services.AddHttpClient<CoreSystemClient>((services, client) =>
{
    var options = services.GetRequiredService<IOptions<CoreSystemOptions>>().Value;
    client.BaseAddress = options.BaseAddress;
    client.DefaultRequestHeaders.Add(CoreSystemClient.ApiKeyHeader, options.ApiKey);
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<MemberTools>(AppJson.Options);

builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapHealthChecks("/healthz");
app.MapMockCoreSystem();
app.MapMcp("/mcp");

app.Run();