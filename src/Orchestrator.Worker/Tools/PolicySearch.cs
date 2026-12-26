using Azure.Search.Documents;
using Azure.Search.Documents.Models;
using Microsoft.Extensions.AI;
using Shared.Core.Contracts;
using Shared.Core.Search;

namespace Orchestrator.Worker.Tools;

public sealed record PolicyPassage(string PassageId, string DocumentName, string Section, string Text);

public interface IPolicySearch
{
    Task<IReadOnlyList<PolicyPassage>> SearchAsync(
        LineOfBusiness line, string query, CancellationToken cancellationToken);
}

/// <summary>Hybrid search: keywords, vectors, and a semantic re-ranking of the combined result.</summary>
public sealed class AzurePolicySearch(
    SearchClient searchClient, IEmbeddingGenerator<string, Embedding<float>> embeddings) : IPolicySearch
{
    private const int ChildResults = 12;
    private const int ParentResults = 3;

    public async Task<IReadOnlyList<PolicyPassage>> SearchAsync(
        LineOfBusiness line, string query, CancellationToken cancellationToken)
    {
        var vector = await embeddings.GenerateVectorAsync(
            query, new EmbeddingGenerationOptions { Dimensions = PolicyChunk.VectorDimensions }, cancellationToken);

        var options = new SearchOptions
        {
            // Applied before ranking, so other plans' policies are never even candidates.
            Filter = SearchFilter.Create($"lineOfBusiness eq {PolicyChunk.FilterValue(line)}"),
            Size = ChildResults,
            QueryType = SearchQueryType.Semantic,
            SemanticSearch = new SemanticSearchOptions
            {
                SemanticConfigurationName = PolicyChunk.SemanticConfiguration
            },
            VectorSearch = new VectorSearchOptions
            {
                Queries = { new VectorizedQuery(vector) { KNearestNeighborsCount = 50, Fields = { "contentVector" } } }
            }
        };

        foreach (var field in new[] { "id", "parentId", "documentName", "lineOfBusiness", "section", "content", "parentContent" })
        {
            options.Select.Add(field);
        }

        SearchResults<PolicyChunk> results =
            await searchClient.SearchAsync<PolicyChunk>(query, options, cancellationToken);

        // Small to big: several children can point to one section. Return each section once.
        var passages = new List<PolicyPassage>();
        await foreach (var result in results.GetResultsAsync().WithCancellation(cancellationToken))
        {
            var chunk = result.Document;
            if (passages.All(p => p.PassageId != chunk.ParentId))
            {
                passages.Add(new PolicyPassage(chunk.ParentId, chunk.DocumentName, chunk.Section, chunk.ParentContent));
            }

            if (passages.Count == ParentResults)
            {
                break;
            }
        }

        return passages;
    }
}