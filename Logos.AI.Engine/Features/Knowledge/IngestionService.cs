using System.Security.Cryptography;
using System.Text;
using Logos.AI.Abstractions.Features.Knowledge;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.VectorData; // Основний простір імен
using UglyToad.PdfPig;

namespace Logos.AI.Engine.Features.Knowledge;

public class IngestionService(
    IVectorSearchable<Guid, ProtocolRecord> vectorCollection,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    ILogger<IngestionService> logger) : IIngestionService
{
    public async Task<IngestionResult> IngestPdfProtocolAsync(Stream fileStream, string fileName, CancellationToken ct = default)
    {
        try
        {
            // Створює колекцію в Qdrant, якщо її немає (базуючись на атрибутах ProtocolRecord)
            await vectorCollection.CreateCollectionIfNotExistsAsync(ct);

            using var memoryStream = new MemoryStream();
            await fileStream.CopyToAsync(memoryStream, ct);
            memoryStream.Position = 0;

            string fileHash = ComputeSha256Hash(memoryStream);

            // TODO: Для точної перевірки існування краще використовувати GetAsync по детермінованому ID 
            // або пошук, але наразі пропустимо складну логіку фільтрації хешу.

            memoryStream.Position = 0;
            using var document = PdfDocument.Open(memoryStream);
            
            var chunks = new List<string>();
            int totalWords = 0;

            foreach (var page in document.GetPages())
            {
                var text = page.Text;
                if (string.IsNullOrWhiteSpace(text)) continue;
                totalWords += text.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries).Length;
                chunks.AddRange(SplitTextIntoChunks(text, 1000));
            }

            int vectorsCount = 0;

            foreach (var batch in chunks.Chunk(10))
            {
                var embeddings = await embeddingGenerator.GenerateAsync(batch, cancellationToken: ct);
                
                // Використовуємо IAsyncEnumerable або просто цикл для Upsert
                // IVectorStoreRecordCollection підтримує батч-операції через UpsertBatchAsync (якщо підтримується провайдером)
                // або по одному. Для надійності в прев'ю краще цикл, або перевірити UpsertBatchAsync.
                
                var records = new List<ProtocolRecord>();
                for (int i = 0; i < batch.Length; i++)
                {
                    records.Add(new ProtocolRecord
                    {
                        Id = Guid.NewGuid(),
                        Content = batch[i],
                        SourceName = fileName,
                        DocHash = fileHash,
                        Type = "Protocol",
                        Vector = embeddings[i].Vector
                    });
                }

                // UpsertBatchAsync - це розширення, яке варто використовувати для швидкості
                await foreach(var _ in vectorCollection.UpsertBatchAsync(records, cancellationToken: ct))
                {
                    // Можна логувати прогрес
                }
                
                vectorsCount += records.Count;
            }

            return new IngestionResult(true, false, fileName, totalWords, vectorsCount, $"Успішно оброблено {vectorsCount} фрагментів.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Помилка інгестії PDF");
            return new IngestionResult(false, false, fileName, 0, 0, ex.Message);
        }
    }

    public async Task<IngestionResult> IngestExpertNoteAsync(string content, string author, CancellationToken ct = default)
    {
        var virtualFileName = $"Note by {author}";
        try
        {
            await vectorCollection.CreateCollectionIfNotExistsAsync(ct);
            
            using var ms = new MemoryStream(Encoding.UTF8.GetBytes(content));
            string docHash = ComputeSha256Hash(ms);

            var embedding = await embeddingGenerator.GenerateAsync(content, cancellationToken: ct);

            var record = new ProtocolRecord
            {
                Id = Guid.NewGuid(),
                Content = content,
                SourceName = virtualFileName,
                DocHash = docHash,
                Type = "ExpertCorrection",
                Vector = embedding.Vector
            };

            await vectorCollection.UpsertAsync(record, cancellationToken: ct);

            return new IngestionResult(true, false, virtualFileName, 0, 1, "Експертну нотатку збережено.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Помилка інгестії нотатки");
            return new IngestionResult(false, false, virtualFileName, 0, 0, ex.Message);
        }
    }

    private string ComputeSha256Hash(Stream stream)
    {
        using var sha256 = SHA256.Create();
        var bytes = sha256.ComputeHash(stream);
        return Convert.ToHexString(bytes);
    }

    private List<string> SplitTextIntoChunks(string text, int maxChars)
    {
        // Проста реалізація, можна покращити через Tokenizer
        var lines = text.Split('\n');
        var result = new List<string>();
        var currentChunk = new StringBuilder();

        foreach (var line in lines)
        {
            if (currentChunk.Length + line.Length > maxChars)
            {
                result.Add(currentChunk.ToString());
                currentChunk.Clear();
            }
            currentChunk.Append(line).Append(' ');
        }
        if (currentChunk.Length > 0) result.Add(currentChunk.ToString());
        return result;
    }
}