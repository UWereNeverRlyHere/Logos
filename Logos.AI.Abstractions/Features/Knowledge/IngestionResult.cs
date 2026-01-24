namespace Logos.AI.Abstractions.Features.Knowledge;

public record IngestionResult(
	bool   IsSuccess,
	bool   IsDuplicate,     // Чи був файл вже завантажений?
	string FileName,
	int    TotalWords,     // Скільки слів витягли
	int    VectorsCreated, // Скільки векторів створили
	string Message        // Повідомлення для користувача
);