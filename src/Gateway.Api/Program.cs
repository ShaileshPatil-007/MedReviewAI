using System.Threading.RateLimiting;
using Azure.Core;
using Azure.Messaging.ServiceBus;
using Azure.Storage.Blobs;
using Gateway.Api.Configuration;
using Gateway.Api.Endpoints;
using Gateway.Api.Realtime;
using Gateway.Api.Reviews;
using Gateway.Api.Uploads;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Shared.Core.Security;
using Shared.Core.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Configuration: fail at startup, not on the first request.
builder.Services.AddOptions<AzureOptions>()
    .BindConfiguration(AzureOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Azure clients are thread-safe and hold connections, so register one of each.
builder.Services.AddSingleton<TokenCredential>(sp => AzureCredentialFactory.Create(
    builder.Environment.IsDevelopment(),
    sp.GetRequiredService<IOptions<AzureOptions>>().Value.ManagedIdentityClientId));

builder.Services.AddSingleton(sp => new BlobServiceClient(
    sp.GetRequiredService<IOptions<AzureOptions>>().Value.BlobServiceUri,
    sp.GetRequiredService<TokenCredential>()));

builder.Services.AddSingleton(sp => new ServiceBusClient(
    sp.GetRequiredService<IOptions<AzureOptions>>().Value.ServiceBusNamespace,
    sp.GetRequiredService<TokenCredential>()));

// Uploads and reviews.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<UserDelegationKeyCache>();
builder.Services.AddSingleton<IUploadTicketIssuer, UserDelegationUploadTicketIssuer>();
builder.Services.AddSingleton<IReviewStore, BlobReviewStore>();

// Real-time updates.
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ReviewEventStore>();
builder.Services.AddSignalR()
    .AddJsonProtocol(options => AppJson.Configure(options.PayloadSerializerOptions));
builder.Services.AddHostedService<WorkflowEventRelay>();

// HTTP behavior.
builder.Services.ConfigureHttpJsonOptions(options => AppJson.Configure(options.SerializerOptions));
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter(ReviewEndpoints.UploadRateLimitPolicy, limiter =>
    {
        limiter.PermitLimit = 30;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        limiter.QueueLimit = 0;
    });
});

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // Unreadable JSON (for example an unknown urgency) is the caller's mistake: 400, not 500.
    StatusCodeSelector = ex => ex is BadHttpRequestException badRequest
        ? badRequest.StatusCode
        : StatusCodes.Status500InternalServerError
});
app.UseStatusCodePages();
app.UseRateLimiter();

app.MapHealthChecks("/healthz");
app.MapReviewEndpoints();
app.MapHub<ReviewsHub>(ReviewsHub.Route);

if (app.Environment.IsDevelopment())
{
    app.MapDevelopmentEndpoints();
}

app.Run();