using System.Text.Json.Serialization;
using Microsoft.Extensions.VectorData;

namespace Logos.AI.Core.Web.Services;

public class IngestedChunk
{
	public const int VectorDimensions = 1536; // 1536 is the default vector size for the OpenAI MedEmbed model
	public const string VectorDistanceFunction = DistanceFunction.CosineSimilarity;
	public const string CollectionName = "data-logos_ai_core-chunks";

	[VectorStoreKey(StorageName = "key")]
	[JsonPropertyName("key")]
	public required Guid Key { get; set; }

	[VectorStoreData(StorageName = "documentid")]
	[JsonPropertyName("documentid")]
	public required string DocumentId { get; set; }

	[VectorStoreData(StorageName = "content")]
	[JsonPropertyName("content")]
	public required string Text { get; set; }

	[VectorStoreData(StorageName = "context")]
	[JsonPropertyName("context")]
	public string? Context { get; set; }

	[VectorStoreVector(VectorDimensions, DistanceFunction = VectorDistanceFunction, StorageName = "embedding")]
	[JsonPropertyName("embedding")]
	public string? Vector => Text;
}
