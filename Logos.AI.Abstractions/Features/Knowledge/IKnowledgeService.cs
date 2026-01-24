namespace Logos.AI.Abstractions.Features.Knowledge;

public interface IKnowledgeService
{
	Task<List<KnowledgeChunk>> SearchAsync(string query, int topK = 3, CancellationToken ct = default);
}
