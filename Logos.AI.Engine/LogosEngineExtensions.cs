using Logos.AI.Abstractions.Features.AI;
using Logos.AI.Abstractions.Features.Knowledge;
using Logos.AI.Abstractions.Features.PatientAnalysis;
using Logos.AI.Abstractions.Features.Validation;
using Logos.AI.Engine.Features.AI;
using Logos.AI.Engine.Features.Knowledge;
using Logos.AI.Engine.Features.Validation;
using Logos.AI.Engine.Orchestration;
using Microsoft.Extensions.Hosting; // Для IHostApplicationBuilder
using Microsoft.Extensions.DependencyInjection;

namespace Logos.AI.Engine;

public static class LogosEngineExtensions
{
	/// <summary>
	/// Реєструє всі сервіси ядра AI Engine.
	/// Цей метод виступає як "Модуль", інкапсулюючи внутрішню структуру Engine.
	/// </summary>
	public static void AddLogosEngine(this IHostApplicationBuilder builder)
	{
		builder.Services.AddQdrantVectorStore();
		builder.Services.AddQdrantCollection<Guid, IngestedChunk>(IngestedChunk.CollectionName);
		// 1. Реєстрація Валідаторів (Features/Validation)
		// Scoped - бо вони легкі і stateless, але можуть використовувати логер
		builder.Services.AddScoped<IBiologicalValidator, BiologicalValidator>();
		builder.Services.AddScoped<IConfidenceValidator, ConfidenceValidator>();
		builder.Services.AddScoped<IDiversityValidator, DiversityValidator>();

		// 2. Реєстрація Знань (Features/Knowledge)
		builder.Services.AddScoped<IIngestionService, IngestionService>();
		builder.Services.AddScoped<IKnowledgeService, RetrievalService>();
		// IngestionService може знадобитися окремо, якщо буде адмінка
		builder.Services.AddScoped<IngestionService>(); 

		// 3. Реєстрація LLM (Features/Reasoning)
		// Тут ми реєструємо нашу обгортку, яка всередині очікує IChatClient
		builder.Services.AddScoped<ILlmService, LlmService>();

		// 4. Головний Оркестратор
		builder.Services.AddScoped<IMedicalOrchestrator, MedicalOrchestrator>();
	}
}
