using Logos.AI.Abstractions.Features.Knowledge;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Qdrant.Client;
using Qdrant.Client.Grpc;
using System.Security.Cryptography;
using System.Text;
using UglyToad.PdfPig; // Не забудь додати цей using

namespace Logos.AI.Engine.Features.Knowledge;

public class IngestionService(
	QdrantClient                                  qdrantClient,
	IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
	ILogger<IngestionService>                     logger) : IIngestionService
{
	private const string CollectionName = "medical_protocols";
	private const int VectorSize = 1536;

	public async Task<IngestionResult> IngestPdfProtocolAsync(Stream fileStream, string fileName, CancellationToken ct = default)
	{
		try
		{
			await EnsureCollectionExistsAsync(ct);

			// 1. Розрахунок Хешу файлу (щоб знайти дублікати)
			// Ми копіюємо стрім в пам'ять, бо його треба прочитати двічі (хеш + парсинг)
			using var memoryStream = new MemoryStream();
			await fileStream.CopyToAsync(memoryStream, ct);
			memoryStream.Position = 0;

			string fileHash = ComputeSha256Hash(memoryStream);

			// 2. Перевірка на дублікат в Qdrant
			bool exists = await CheckIfDocumentExistsAsync(fileHash, ct);
			if (exists)
			{
				logger.LogInformation("Document {FileName} is a duplicate (Hash: {Hash}). Skipping.", fileName, fileHash);
				return new IngestionResult(true, true, fileName, 0, 0, "Цей документ вже існує в базі знань.");
			}

			// 3. Парсинг PDF
			memoryStream.Position = 0; // Скидаємо позицію для читання PDF
			using var document = PdfDocument.Open(memoryStream);

			var chunks = new List<string>();
			int totalWords = 0;

			foreach (var page in document.GetPages())
			{
				string pageText = page.Text;
				if (string.IsNullOrWhiteSpace(pageText)) continue;

				// Рахуємо слова (приблизно)
				totalWords += pageText.Split(new[]
				{
					' ', '\n', '\r'
				}, StringSplitOptions.RemoveEmptyEntries).Length;

				// Просте розбиття на чанки (можна покращити overlap)
				var pageChunks = SplitTextIntoChunks(pageText, 1000);
				chunks.AddRange(pageChunks);
			}

			// 4. Генерація векторів і збереження
			int vectorsCount = 0;

			// Обробляємо чанки батчами по 10 штук для швидкості
			foreach (var batch in chunks.Chunk(10))
			{
				var embeddings = await embeddingGenerator.GenerateAsync(batch, cancellationToken: ct);

				var points = new List<PointStruct>();
				for (int i = 0; i < batch.Length; i++)
				{
					points.Add(new PointStruct
					{
						Id = Guid.NewGuid(),
						Vectors = embeddings[i].Vector.ToArray(),
						Payload =
						{
							["content"] = batch[i],
							["source_name"] = fileName,
							["doc_hash"] = fileHash, // Зберігаємо хеш для майбутніх перевірок
							["type"] = "Protocol"
						}
					});
				}

				await qdrantClient.UpsertAsync(CollectionName, points, cancellationToken: ct);
				vectorsCount += points.Count;
			}

			return new IngestionResult(
				IsSuccess: true,
				IsDuplicate: false,
				FileName: fileName,
				TotalWords: totalWords,
				VectorsCreated: vectorsCount,
				Message: $"Успішно оброблено. Додано {vectorsCount} векторів."
			);
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Error ingesting PDF {FileName}", fileName);
			return new IngestionResult(false, false, fileName, 0, 0, $"Помилка: {ex.Message}");
		}
	}
	public async Task<IngestionResult> IngestExpertNoteAsync(string content, string author, CancellationToken ct = default)
	{
		string virtualFileName = $"Note by {author}";

		try
		{
			if (string.IsNullOrWhiteSpace(content))
			{
				return new IngestionResult(false, false, virtualFileName, 0, 0, "Текст нотатки порожній.");
			}

			await EnsureCollectionExistsAsync(ct);

			// 1. Рахуємо хеш (перетворюємо рядок у потік для нашого хелпера)
			using var memStream = new MemoryStream(Encoding.UTF8.GetBytes(content));
			string docHash = ComputeSha256Hash(memStream);

			// 2. Перевірка на дублікат
			bool exists = await CheckIfDocumentExistsAsync(docHash, ct);
			if (exists)
			{
				return new IngestionResult(true, true, virtualFileName, 0, 0, "Така нотатка вже додана в базу.");
			}

			// 3. Генерація ембеддінгу
			var embedding = await embeddingGenerator.GenerateAsync(content, cancellationToken: ct);

			// 4. Збереження в Qdrant
			var point = new PointStruct
			{
				Id = Guid.NewGuid(),
				Vectors = embedding.Vector.ToArray(),
				Payload =
				{
					["content"] = content,
					["source_name"] = virtualFileName,
					["doc_hash"] = docHash,
					["type"] = "ExpertCorrection", // Важливий маркер для пріоритету
					["page"] = 0
				}
			};

			await qdrantClient.UpsertAsync(CollectionName, new[]
			{
				point
			}, cancellationToken: ct);

			// Підрахунок слів для звіту
			int wordCount = content.Split(new[]
			{
				' ', '\n', '\r'
			}, StringSplitOptions.RemoveEmptyEntries).Length;

			return new IngestionResult(
				IsSuccess: true,
				IsDuplicate: false,
				FileName: virtualFileName,
				TotalWords: wordCount,
				VectorsCreated: 1,
				Message: "Експертну думку успішно збережено."
			);
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Error ingesting expert note");
			return new IngestionResult(false, false, virtualFileName, 0, 0, $"Помилка: {ex.Message}");
		}
	}
	// --- Helpers ---

	private string ComputeSha256Hash(Stream stream)
	{
		using var sha256 = SHA256.Create();
		var bytes = sha256.ComputeHash(stream);
		return Convert.ToHexString(bytes);
	}

	private async Task<bool> CheckIfDocumentExistsAsync(string hash, CancellationToken ct)
	{
		// Шукаємо хоча б одну точку з таким хешем
		var result = await qdrantClient.ScrollAsync(
			CollectionName,
			filter: new Filter
			{
				Must =
				{
					new Condition
					{
						Field = new FieldCondition
						{
							Key = "doc_hash",
							Match = new Match
							{
								Keyword = hash
							}
						}
					}
				}
			},
			limit: 1,
			cancellationToken: ct
		);

		return result.Result.Any();
	}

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
		}
	}

	private List<string> SplitTextIntoChunks(string text, int maxChars)
	{
		// Простий сплітер (можна взяти з попереднього коду)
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
			currentChunk.Append(line).Append(" ");
		}
		if (currentChunk.Length > 0) result.Add(currentChunk.ToString());
		return result;
	}
}
