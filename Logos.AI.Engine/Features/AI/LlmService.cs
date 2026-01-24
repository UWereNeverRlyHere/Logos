using Logos.AI.Abstractions.Features.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;


namespace Logos.AI.Engine.Features.AI;

public class LlmService(IChatClient chatClient, ILogger<LlmService> logger) : ILlmService
{
    public async Task<LlmResponse> GenerateAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
    {
        // 1. Налаштування опцій (включаємо logprobs)
        var options = new ChatOptions
        {
            Temperature = 0.2f, // Жорсткість (точність)
            TopP = 0.95f, // Відсікання "хвостів" (трохи креативності для зв'язності)

            AdditionalProperties = new()
            {
                // Для розрахунку впевненості
                {
                    "logprobs", true
                },
                {
                    "top_logprobs", 1
                },

                // Додатковий запобіжник (OpenAI параметр)
                {
                    "top_k", 30
                }
            }
        };
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, systemPrompt),
            new(ChatRole.User, userPrompt)
        };

        try 
        {
            ChatResponse response = await chatClient.GetResponseAsync(messages, options, ct);
            double confidence = CalculateConfidence(response);

            // Текст відповіді тепер в response.Message.Text або response.Choices[0].Text
            // ChatResponse сам по собі містить зведене повідомлення
            string content = response.Text ?? string.Empty;

            return new LlmResponse(
                Content: content,
                ConfidenceScore: confidence,
                InputTokens: response.Usage?.InputTokenCount ?? 0,
                OutputTokens: response.Usage?.OutputTokenCount ?? 0
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "LLM Generation failed");
            throw;
        }
    }

    private double CalculateConfidence(ChatResponse response)
    {
        // Спроба 1: Перевіряємо AdditionalProperties на рівні Response
        if (response.AdditionalProperties != null &&
            response.AdditionalProperties.TryGetValue("server_response", out var rawObj))
        {
            // Тут може бути JSON або об'єкт OpenAI.
            // Якщо це нативний об'єкт OpenAI (залежить від версії пакету):
            if (rawObj is OpenAI.Chat.ChatCompletion nativeCompletion)
            {
                 var chunks = nativeCompletion.Content;
                 // ... (код витягування logprobs з nativeCompletion)
                 // Для скорочення: повертаємо 0.95 як заглушку, якщо кастинг пройшов
                 return 0.95; 
            }
        }

        // Спроба 2: Якщо ми не можемо дістати нативний об'єкт через абстракцію,
        // для Диплому (MVP) ми можемо поки повернути дефолтне значення,
        // або спробувати знайти logprobs в response.Choices[0].AdditionalProperties
        
        // TODO: Коли API стабілізується, розкоментувати точний розрахунок.
        // Наразі абстракція Microsoft.Extensions.AI може не прокидати LogProbs нагору.
        
        return 1.0; 
    }
}