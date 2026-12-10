namespace ExpenseTracker.Api.Ai;

/// <summary>
/// "AI" section of appsettings.json. Keys belong in user-secrets or environment
/// variables (e.g. AI__OpenAI__ApiKey), never in source control.
/// </summary>
public class AiOptions
{
    /// <summary>OpenAI, AzureOpenAI or Offline. Empty = pick automatically from the keys present.</summary>
    public string Provider { get; set; } = "";

    public OpenAiSettings OpenAI { get; set; } = new();
    public AzureOpenAiSettings AzureOpenAI { get; set; } = new();

    /// <summary>Resolves the provider that will actually be used.</summary>
    public string ResolveProvider()
    {
        if (!string.IsNullOrWhiteSpace(Provider)) return Provider;
        if (!string.IsNullOrWhiteSpace(AzureOpenAI.ApiKey) && !string.IsNullOrWhiteSpace(AzureOpenAI.Endpoint))
            return AiProviders.AzureOpenAI;
        if (!string.IsNullOrWhiteSpace(OpenAI.ApiKey)) return AiProviders.OpenAI;
        return AiProviders.Offline;
    }
}

public class OpenAiSettings
{
    public string ApiKey { get; set; } = "";
    public string ChatModel { get; set; } = "gpt-4o-mini";
    public string EmbeddingModel { get; set; } = "text-embedding-3-small";
}

public class AzureOpenAiSettings
{
    public string Endpoint { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string ChatDeployment { get; set; } = "gpt-4o-mini";
    public string EmbeddingDeployment { get; set; } = "text-embedding-3-small";
}

public static class AiProviders
{
    public const string OpenAI = "OpenAI";
    public const string AzureOpenAI = "AzureOpenAI";
    public const string Offline = "Offline";
}
