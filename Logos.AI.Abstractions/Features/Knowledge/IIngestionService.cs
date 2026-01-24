namespace Logos.AI.Abstractions.Features.Knowledge;

public interface IIngestionService
{
	// Завантаження PDF (потік файлу)
	Task IngestPdfProtocolAsync(Stream fileStream, string fileName, CancellationToken ct = default);
    
	// Додавання ручної корекції лікаря
	Task IngestExpertNoteAsync(string content, string author, CancellationToken ct = default);
}