using System.ClientModel.Primitives;
using Azure.AI.DocumentIntelligence;
using Azure.Core;
using Azure.Messaging.ServiceBus;
using Azure.Search.Documents.Indexes;
using Azure.Storage.Blobs;
using Ingestion.Worker;
using Ingestion.Worker.Configuration;
using Ingestion.Worker.Policies;
using Ingestion.Worker.Reading;
using Ingestion.Worker.Requests;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using Shared.Core.Messaging;
using Shared.Core.Security;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<IngestionOptions>()
    .BindConfiguration(IngestionOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<IngestionOptions>>().Value);
builder.Services.AddSingleton<TokenCredential>(sp => AzureCredentialFactory.Create(
    builder.Environment.IsDevelopment(), sp.GetRequiredService<IngestionOptions>().ManagedIdentityClientId));

builder.Services.AddSingleton(sp => new BlobServiceClient(
    sp.GetRequiredService<IngestionOptions>().BlobServiceUri, sp.GetRequiredService<TokenCredential>()));

builder.Services.AddSingleton(sp => new ServiceBusClient(
    sp.GetRequiredService<IngestionOptions>().ServiceBusNamespace, sp.GetRequiredService<TokenCredential>()));
builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<ServiceBusClient>().CreateSender(MessagingTopology.WorkflowTopic));

builder.Services.AddSingleton(sp => new DocumentIntelligenceClient(
    sp.GetRequiredService<IngestionOptions>().DocumentIntelligenceEndpoint, sp.GetRequiredService<TokenCredential>()));

builder.Services.AddSingleton(sp => new SearchIndexClient(
    sp.GetRequiredService<IngestionOptions>().SearchEndpoint, sp.GetRequiredService<TokenCredential>()));

// The standard OpenAI client, pointed at Azure and signed in with Entra ID. No key.
builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(sp =>
{
    var options = sp.GetRequiredService<IngestionOptions>();
    var policy = new BearerTokenPolicy(
        sp.GetRequiredService<TokenCredential>(), "https://cognitiveservices.azure.com/.default");
    var client = new OpenAIClient(
        policy, new OpenAIClientOptions { Endpoint = new Uri(options.OpenAiEndpoint, "openai/v1/") });

    return client.GetEmbeddingClient(options.EmbeddingDeployment).AsIEmbeddingGenerator();
});

builder.Services.AddSingleton<DocumentReader>();
builder.Services.AddSingleton<RequestIngestor>();
builder.Services.AddSingleton<PolicyIndexer>();
builder.Services.AddHostedService<IngestionService>();

builder.Build().Run();