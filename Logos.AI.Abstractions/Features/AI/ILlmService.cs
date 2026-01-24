namespace Logos.AI.Abstractions.Features.AI;

public interface ILlmService
{
	Task<LlmResponse> GenerateAsync(string systemPrompt, string userPrompt, CancellationToken ct = default);
}
