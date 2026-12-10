using System.ClientModel;
using System.Text.Json;
using Azure;
using Azure.AI.OpenAI;
using OpenAI;
using OpenAI.Chat;
using OpenAI.Embeddings;

namespace ExpenseTracker.Api.Ai;

/// <summary>
/// OpenAI and Azure OpenAI share one implementation: AzureOpenAIClient derives from
/// OpenAIClient, so only client construction differs; chat and embedding calls are identical.
/// </summary>
public class OpenAiService : IAiService
{
    private readonly ChatClient _chat;
    private readonly EmbeddingClient _embeddings;

    public string Provider { get; }

    public OpenAiService(AiOptions options)
    {
        Provider = options.ResolveProvider();
        if (Provider == AiProviders.AzureOpenAI)
        {
            var az = options.AzureOpenAI;
            var client = new AzureOpenAIClient(new Uri(az.Endpoint), new AzureKeyCredential(az.ApiKey));
            _chat = client.GetChatClient(az.ChatDeployment);
            _embeddings = client.GetEmbeddingClient(az.EmbeddingDeployment);
        }
        else
        {
            var oa = options.OpenAI;
            var client = new OpenAIClient(new ApiKeyCredential(oa.ApiKey));
            _chat = client.GetChatClient(oa.ChatModel);
            _embeddings = client.GetEmbeddingClient(oa.EmbeddingModel);
        }
    }

    public async Task<string> CategorizeAsync(string title, IReadOnlyList<string> categories, CancellationToken ct = default)
    {
        // Structured output: the model must return {"category": <one of the allowed values>}.
        var schema = BinaryData.FromObjectAsJson(new
        {
            type = "object",
            properties = new { category = new { type = "string", @enum = categories } },
            required = new[] { "category" },
            additionalProperties = false
        });

        var options = new ChatCompletionOptions
        {
            Temperature = 0,
            ResponseFormat = ChatResponseFormat.CreateJsonSchemaFormat(
                "expense_category", schema, jsonSchemaIsStrict: true)
        };

        List<ChatMessage> messages =
        [
            new SystemChatMessage(
                "You categorize personal expenses for an Indian user. " +
                $"Choose exactly one category from: {string.Join(", ", categories)}. " +
                "Use General when nothing fits."),
            new UserChatMessage($"Expense: {title}")
        ];

        ChatCompletion completion = await _chat.CompleteChatAsync(messages, options, ct);
        using var json = JsonDocument.Parse(completion.Content[0].Text);
        // Validate even strict output before it reaches the database.
        return Categories.Normalize(json.RootElement.GetProperty("category").GetString());
    }

    public async Task<float[][]> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct = default)
    {
        var result = new List<float[]>(texts.Count);
        // Batch to stay well under the per-request input limit.
        foreach (var batch in texts.Chunk(64))
        {
            OpenAIEmbeddingCollection embeddings = await _embeddings.GenerateEmbeddingsAsync(batch, cancellationToken: ct);
            result.AddRange(embeddings.Select(e => VectorMath.Normalize(e.ToFloats().ToArray())));
        }
        return result.ToArray();
    }

    public async Task<string> AnswerAsync(string question, IReadOnlyList<string> contextPassages, CancellationToken ct = default)
    {
        var context = string.Join("\n\n", contextPassages.Select((p, i) => $"[{i + 1}] {p}"));

        List<ChatMessage> messages =
        [
            new SystemChatMessage(
                "You are an assistant for a personal expense tracker. Answer the user's question using ONLY the " +
                "numbered context passages (their receipts, bank statements and expense records). Cite the passages " +
                "you used as [1], [2], etc. Amounts are in Indian rupees (₹). If the context does not contain the " +
                "answer, say so instead of guessing. Keep the answer short."),
            new UserChatMessage($"Context:\n{context}\n\nQuestion: {question}")
        ];

        ChatCompletion completion = await _chat.CompleteChatAsync(
            messages, new ChatCompletionOptions { Temperature = 0.2f }, ct);
        return completion.Content[0].Text;
    }
}
