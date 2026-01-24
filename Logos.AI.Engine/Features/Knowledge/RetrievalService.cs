using Logos.AI.Abstractions.Features.Knowledge;
using Logos.AI.Abstractions.Features.Validation;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Qdrant.Client;

namespace Logos.AI.Engine.Features.Knowledge;

public class RetrievalService(
    QdrantClient                                  qdrantClient,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IDiversityValidator                           diversityValidator,
    ILogger<RetrievalService>                     logger)
    : IKnowledgeService
{
    private readonly IDiversityValidator _diversityValidator = diversityValidator; // Для розрахунку HHI
    private readonly ILogger<RetrievalService> _logger = logger;

    private const string CollectionName = "medical_protocols";

    public async Task<List<KnowledgeChunk>> SearchAsync(string query, int topK = 3, CancellationToken ct = default)
    {
        // 1. Векторизуємо запит
        var queryEmbedding = await embeddingGenerator.GenerateAsync(query, cancellationToken: ct);

        // 2. Шукаємо в Qdrant
        // TODO: Можна додати Filter, щоб шукати тільки серед "ExpertCorrection", якщо це налаштовано
        var searchResults = await qdrantClient.SearchAsync(
            CollectionName,
            queryEmbedding.Vector.ToArray(),
            limit: (ulong)topK,
            cancellationToken: ct
        );

        var results = new List<KnowledgeChunk>();

        foreach (var point in searchResults)
        {
            // Мапимо з Qdrant Payload в нашу модель
            var content = point.Payload["content"].StringValue;
            var source = point.Payload["source"].StringValue;
            var type = point.Payload["type"].StringValue;
            var page = (int)point.Payload["page"].IntegerValue;

            results.Add(new KnowledgeChunk(
                Id: point.Id.Uuid,
                Content: content,
                SourceName: source,
                SourceType: type,
                PageNumber: page,
                RelevanceScore: point.Score
            ));
        }

        // Тут можна було б порахувати HHI Diversity Score, 
        // але це зазвичай робиться вже в оркестраторі або тут і повертається окремо.
        // Поки просто повертаємо чанки.

        return results;
    }
}