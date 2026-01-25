using Microsoft.Extensions.VectorData;
namespace Logos.AI.Abstractions.Features.Knowledge;

public class ProtocolRecord
{
	public const string CollectionName = "medical_protocols";

	[VectorStoreKey] // Атрибут ключа (String, Guid, etc.)
	public Guid Id { get; set; }

	[VectorStoreData(IsFullTextIndexed = true)] // Дані. Можна вказати чи індексувати для FullText пошуку
	public string Content { get; set; } = string.Empty;

	[VectorStoreData(IsIndexed = true)] // Властивість IsIndexed важлива для фільтрації
	public string SourceName { get; set; } = string.Empty;

	[VectorStoreData(IsIndexed = true)]
	public string DocHash { get; set; } = string.Empty;

	[VectorStoreData(IsIndexed = true)]
	public string Type { get; set; } = string.Empty;

	// Розмірність (1536) йде в конструктор.
	// DistanceFunction вказується як властивість, використовуючи константи з класу DistanceFunction.
	[VectorStoreVector(1536, DistanceFunction = DistanceFunction.CosineSimilarity)]
	public ReadOnlyMemory<float> Vector { get; set; }
}
