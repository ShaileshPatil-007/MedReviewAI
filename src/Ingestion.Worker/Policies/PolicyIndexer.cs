using System.Security.Cryptography;
using System.Text;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Azure.Search.Documents.Models;
using Microsoft.Extensions.AI;
using Shared.Core.Contracts;
using Shared.Core.Search;

namespace Ingestion.Worker.Policies;

/// <summary>Creates the index and replaces one policy document at a time.</summary>
public sealed class PolicyIndexer(
    SearchIndexClient indexClient,
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    ILogger<PolicyIndexer> logger)
{
    private const int EmbeddingBatchSize = 64;

    private readonly SearchClient _searchClient = indexClient.GetSearchClient(PolicyChunk.IndexName);

    /// <summary>Safe to run at every start: it creates the index or leaves it as it is.</summary>
    public async Task EnsureIndexAsync(CancellationToken cancellationToken)
    {
        const string profile = "hnsw-profile";
        const string algorithm = "hnsw";

        var index = new SearchIndex(PolicyChunk.IndexName)
        {
            Fields =
            {
                new SimpleField("id", SearchFieldDataType.String) { IsKey = true },
                new SimpleField("parentId", SearchFieldDataType.String) { IsFilterable = true },
                new SimpleField("documentName", SearchFieldDataType.String) { IsFilterable = true },
                new SimpleField("lineOfBusiness", SearchFieldDataType.String) { IsFilterable = true, IsFacetable = true },
                new SearchableField("section"),
                new SearchableField("content"),
                // Returned to the agent but not searched, so it does not distort the ranking.
                new SimpleField("parentContent", SearchFieldDataType.String),
                new VectorSearchField("contentVector", PolicyChunk.VectorDimensions, profile) { IsHidden = true }
            },
            VectorSearch = new VectorSearch
            {
                Algorithms = { new HnswAlgorithmConfiguration(algorithm) },
                Profiles = { new VectorSearchProfile(profile, algorithm) }
            },
            SemanticSearch = new SemanticSearch
            {
                Configurations =
                {
                    new SemanticConfiguration(PolicyChunk.SemanticConfiguration, new SemanticPrioritizedFields
                    {
                        TitleField = new SemanticField("section"),
                        ContentFields = { new SemanticField("content") }
                    })
                }
            }
        };

        await indexClient.CreateOrUpdateIndexAsync(index, cancellationToken: cancellationToken);
    }

    public async Task<int> ReplaceAsync(
        LineOfBusiness line, string documentName, string markdown, CancellationToken cancellationToken)
    {
        var chunks = await EmbedAsync(CreateChunks(line, documentName, markdown), cancellationToken);
        if (chunks.Count == 0)
        {
            return 0;
        }

        // Upload the new chunks before deleting old ones, so a search never finds an empty policy.
        await _searchClient.MergeOrUploadDocumentsAsync(
            chunks, new IndexDocumentsOptions { ThrowOnAnyError = true }, cancellationToken);
        await DeleteStaleAsync(line, documentName, chunks.Select(c => c.Id).ToHashSet(), cancellationToken);

        logger.LogInformation("Indexed {Count} chunks of {Document} for {Line}", chunks.Count, documentName, line);
        return chunks.Count;
    }

    private static List<PolicyChunk> CreateChunks(LineOfBusiness line, string documentName, string markdown) =>
        MarkdownChunker.Split(markdown)
            .SelectMany((section, sectionIndex) =>
            {
                var parentId = CreateId(line, documentName, sectionIndex);
                return section.Children.Select((child, childIndex) => new PolicyChunk
                {
                    Id = $"{parentId}-{childIndex}",
                    ParentId = parentId,
                    DocumentName = documentName,
                    LineOfBusiness = PolicyChunk.FilterValue(line),
                    Section = section.Heading,
                    Content = child,
                    ParentContent = section.Text
                });
            })
            .ToList();

    /// <summary>The same document always gets the same IDs, so running twice changes nothing.</summary>
    private static string CreateId(LineOfBusiness line, string documentName, int sectionIndex)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{line}/{documentName}/{sectionIndex}"));
        return Convert.ToHexStringLower(hash.AsSpan(0, 12));
    }

    private async Task<List<PolicyChunk>> EmbedAsync(List<PolicyChunk> chunks, CancellationToken cancellationToken)
    {
        var options = new EmbeddingGenerationOptions { Dimensions = PolicyChunk.VectorDimensions };
        var result = new List<PolicyChunk>(chunks.Count);

        foreach (var batch in chunks.Chunk(EmbeddingBatchSize))
        {
            var vectors = await embeddings.GenerateAsync(batch.Select(c => c.Content), options, cancellationToken);
            result.AddRange(batch.Zip(vectors, (chunk, vector) => chunk with { ContentVector = vector.Vector }));
        }

        return result;
    }

    /// <summary>A shorter new version of a policy must not leave old criteria behind.</summary>
    private async Task DeleteStaleAsync(
        LineOfBusiness line, string documentName, HashSet<string> currentIds, CancellationToken cancellationToken)
    {
        var options = new SearchOptions
        {
            Filter = SearchFilter.Create(
                $"documentName eq {documentName} and lineOfBusiness eq {PolicyChunk.FilterValue(line)}"),
            Size = 1000,
            Select = { "id" }
        };

        SearchResults<SearchDocument> results =
            await _searchClient.SearchAsync<SearchDocument>("*", options, cancellationToken);

        var stale = new List<string>();
        await foreach (var item in results.GetResultsAsync())
        {
            if (item.Document.GetString("id") is { } id && !currentIds.Contains(id))
            {
                stale.Add(id);
            }
        }

        if (stale.Count > 0)
        {
            await _searchClient.DeleteDocumentsAsync("id", stale, cancellationToken: cancellationToken);
        }
    }
}