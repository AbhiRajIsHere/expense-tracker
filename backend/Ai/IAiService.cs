namespace ExpenseTracker.Api.Ai;

/// <summary>
/// The three AI capabilities the app needs. Implemented by <see cref="OpenAiService"/>
/// (OpenAI or Azure OpenAI) and by <see cref="OfflineAiService"/> (no key, for local dev and tests).
/// </summary>
public interface IAiService
{
    /// <summary>Name of the active provider (OpenAI, AzureOpenAI, Offline).</summary>
    string Provider { get; }

    /// <summary>Picks one of <paramref name="categories"/> for an expense title.</summary>
    Task<string> CategorizeAsync(string title, IReadOnlyList<string> categories, CancellationToken ct = default);

    /// <summary>Returns one unit-length embedding vector per input text.</summary>
    Task<float[][]> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct = default);

    /// <summary>Answers a question using only the numbered context passages, citing them as [1], [2], ...</summary>
    Task<string> AnswerAsync(string question, IReadOnlyList<string> contextPassages, CancellationToken ct = default);
}

/// <summary>The expense categories the app supports.</summary>
public static class Categories
{
    public const string Auto = "Auto";
    public const string Fallback = "General";

    public static readonly IReadOnlyList<string> All =
        ["Food", "Travel", "Bills", "Shopping", "Health", "General"];

    /// <summary>Maps a model reply onto an allowed category (case-insensitive), or the fallback.</summary>
    public static string Normalize(string? value) =>
        All.FirstOrDefault(c => string.Equals(c, value?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? Fallback;
}
