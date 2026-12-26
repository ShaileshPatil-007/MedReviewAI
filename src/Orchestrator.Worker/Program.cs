using System.ClientModel.Primitives;
using Azure.Core;
using Azure.Messaging.ServiceBus;
using Azure.Search.Documents;
using Azure.Storage.Blobs;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using Orchestrator.Worker;
using Orchestrator.Worker.Configuration;
using Orchestrator.Worker.Tools;
using Orchestrator.Worker.Workflow;
using Shared.Core.Messaging;
using Shared.Core.Search;
using Shared.Core.Security;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<OrchestratorOptions>()
    .BindConfiguration(OrchestratorOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<OrchestratorOptions>>().Value);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TokenCredential>(sp => AzureCredentialFactory.Create(
    builder.Environment.IsDevelopment(), sp.GetRequiredService<OrchestratorOptions>().ManagedIdentityClientId));

builder.Services.AddSingleton(sp => new BlobServiceClient(
    sp.GetRequiredService<OrchestratorOptions>().BlobServiceUri, sp.GetRequiredService<TokenCredential>()));

builder.Services.AddSingleton(sp => new ServiceBusClient(
    sp.GetRequiredService<OrchestratorOptions>().ServiceBusNamespace, sp.GetRequiredService<TokenCredential>()));
builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<ServiceBusClient>().CreateSender(MessagingTopology.WorkflowTopic));

builder.Services.AddSingleton(sp => new SearchClient(
    sp.GetRequiredService<OrchestratorOptions>().SearchEndpoint,
    PolicyChunk.IndexName,
    sp.GetRequiredService<TokenCredential>()));

// The standard OpenAI client, pointed at Azure and signed in with Entra ID. No key.
builder.Services.AddSingleton(sp =>
{
    var policy = new BearerTokenPolicy(
        sp.GetRequiredService<TokenCredential>(), "https://cognitiveservices.azure.com/.default");
    return new OpenAIClient(policy, new OpenAIClientOptions
    {
        Endpoint = new Uri(sp.GetRequiredService<OrchestratorOptions>().OpenAiEndpoint, "openai/v1/")
    });
});

// From here on, the code depends only on IChatClient and IEmbeddingGenerator.
builder.Services.AddSingleton<IChatClient>(sp => sp.GetRequiredService<OpenAIClient>()
    .GetChatClient(sp.GetRequiredService<OrchestratorOptions>().ChatDeployment)
    .AsIChatClient());
builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(sp => sp.GetRequiredService<OpenAIClient>()
    .GetEmbeddingClient(sp.GetRequiredService<OrchestratorOptions>().EmbeddingDeployment)
    .AsIEmbeddingGenerator());

builder.Services.AddSingleton<IPolicySearch, AzurePolicySearch>();
builder.Services.AddSingleton<IMemberToolSource, McpMemberToolSource>();
builder.Services.AddSingleton<ReviewWorkflow>();
builder.Services.AddHostedService<OrchestrationService>();

builder.Build().Run();