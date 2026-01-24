namespace Logos.AI.Abstractions.Features.AI;

public record LlmResponse(
	string Content,
	double ConfidenceScore, // Наша наукова метрика (0.0 - 1.0)
	long    InputTokens,
	long    OutputTokens
);