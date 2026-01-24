using Logos.AI.Abstractions.Features.Knowledge;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Qdrant.Client;
using Qdrant.Client.Grpc;
using UglyToad.PdfPig;

namespace Logos.AI.Engine.Features.Knowledge;

public class IngestionService(
    QdrantClient                                  qdrantClient,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    ILogger<IngestionService>                     logger) : IIngestionService
{
    private const string CollectionName = "medical_protocols";
    private const int VectorSize = 1536; // text-embedding-3-small

    public async Task IngestPdfProtocolAsync(Stream fileStream, string fileName, CancellationToken ct = default)
    {
        await EnsureCollectionExistsAsync(ct);

        logger.LogInformation("Starting ingestion for file: {FileName}", fileName);

        // 1. Парсинг PDF
        using var document = PdfDocument.Open(fileStream);
        var chunks = new List<(string Text, int Page)>();

        foreach (var page in document.GetPages())
        {
            // TODO: Тут можна зробити розумніше розбиття (Chunking), 
            // наприклад, перекриття (overlap) між сторінками.
            // Поки беремо "одна сторінка = один текст", або ріжемо по абзацах.
            
            string pageText = page.Text;
            if (string.IsNullOrWhiteSpace(pageText)) continue;

            // Простий сплітер: розбиваємо по 500 слів (приблизно 700-800 токенів)
            // Це тупо, але для MVP працює.
            var paragraphs = SplitTextIntoChunks(pageText, 1000); 
            
            foreach (var p in paragraphs)
            {
                chunks.Add((p, page.Number));
            }
        }

        // 2. Генерація ембеддінгів (batching)
        // OpenAI краще їсти батчами
        foreach (var chunk in chunks)
        {
            // Генеруємо вектор
            var embedding = await embeddingGenerator.GenerateAsync(chunk.Text, cancellationToken: ct);
            
            // 3. Збереження в Qdrant
            var point = new PointStruct
            {
                Id = Guid.NewGuid(),
                Vectors = embedding.Vector.ToArray(),
                Payload = 
                {
                    ["content"] = chunk.Text,
                    ["source"] = fileName,
                    ["type"] = "Protocol",
                    ["page"] = chunk.Page
                }
            };

            await qdrantClient.UpsertAsync(CollectionName, new[] { point }, cancellationToken: ct);
        }

        logger.LogInformation("Ingested {Count} chunks from {FileName}", chunks.Count, fileName);
    }

    public async Task IngestExpertNoteAsync(string content, string author, CancellationToken ct = default)
    {
        await EnsureCollectionExistsAsync(ct);

        var embedding = await embeddingGenerator.GenerateAsync(content, cancellationToken: ct);

        var point = new PointStruct
        {
            Id = Guid.NewGuid(),
            Vectors = embedding.Vector.ToArray(),
            Payload =
            {
                ["content"] = content,
                ["source"] = $"Expert Note by {author}",
                ["type"] = "ExpertCorrection", // Цей тип матиме пріоритет
                ["page"] = 0
            }
        };

        await qdrantClient.UpsertAsync(CollectionName, new[] { point }, cancellationToken: ct);
    }

    // --- Helpers ---

    private async Task EnsureCollectionExistsAsync(CancellationToken ct)
    {
        var collections = await qdrantClient.ListCollectionsAsync(cancellationToken: ct);
        if (!collections.Contains(CollectionName))
        {
            await qdrantClient.CreateCollectionAsync(CollectionName, new VectorParams
            {
                Size = VectorSize,
                Distance = Distance.Cosine
            }, cancellationToken: ct);
            
            logger.LogInformation("Created Qdrant collection: {Name}", CollectionName);
        }
    }

    private List<string> SplitTextIntoChunks(string text, int maxChars)
    {
        var lines = text.Split('\n');
        var result = new List<string>();
        var currentChunk = "";

        foreach (var line in lines)
        {
            if (currentChunk.Length + line.Length > maxChars)
            {
                result.Add(currentChunk);
                currentChunk = "";
            }
            currentChunk += line + " ";
        }
        if (!string.IsNullOrWhiteSpace(currentChunk)) result.Add(currentChunk);
        
        return result;
    }
}