namespace Logos.AI.Abstractions.Features.Knowledge;

public record KnowledgeChunk(
	string   Id,
	string Content,    // Сам текст (шматок протоколу)
	string SourceName, // Назва файлу ("3011.pdf") або "Doctor Note"
	string SourceType, // "Protocol" або "ExpertCorrection"
	int    PageNumber, // Щоб дати посилання на сторінку
	double RelevanceScore // Наскільки це співпадає із запитом (від Qdrant)
);