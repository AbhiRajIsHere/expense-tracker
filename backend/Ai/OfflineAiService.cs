using System.Text;
using System.Text.RegularExpressions;

namespace ExpenseTracker.Api.Ai;

/// <summary>
/// Runs with no API key, for local development and automated tests. Uses keyword rules for
/// categories, hashed bag-of-words vectors for embeddings, and an extractive (non-generative)
/// answer that lists the most relevant passages. Set an OpenAI or Azure OpenAI key for real AI.
/// </summary>
public partial class OfflineAiService : IAiService
{
    private const int Dimensions = 512;

    private static readonly Dictionary<string, string[]> Keywords = new()
    {
        ["Food"] = ["food", "swiggy", "zomato", "restaurant", "cafe", "coffee", "lunch", "dinner", "breakfast",
                    "pizza", "burger", "grocery", "groceries", "bigbasket", "blinkit", "zepto", "snacks", "tea"],
        ["Travel"] = ["uber", "ola", "rapido", "taxi", "cab", "auto", "metro", "bus", "train", "irctc", "flight",
                      "airline", "indigo", "petrol", "diesel", "fuel", "toll", "parking", "hotel", "trip"],
        ["Bills"] = ["electricity", "water", "gas", "rent", "wifi", "broadband", "internet", "recharge", "mobile",
                     "postpaid", "dth", "emi", "insurance", "bill", "maintenance", "subscription", "netflix"],
        ["Shopping"] = ["amazon", "flipkart", "myntra", "ajio", "meesho", "clothes", "shoes", "shirt", "mall",
                        "electronics", "headphones", "phone", "laptop", "gift"],
        ["Health"] = ["pharmacy", "medicine", "medicines", "doctor", "hospital", "clinic", "lab", "test", "dental",
                      "apollo", "pharmeasy", "1mg", "gym", "chemist"],
    };

    public string Provider => AiProviders.Offline;

    public Task<string> CategorizeAsync(string title, IReadOnlyList<string> categories, CancellationToken ct = default)
    {
        var words = Tokenize(title).ToHashSet();
        var best = Keywords
            .Where(k => categories.Contains(k.Key))
            .Select(k => (Category: k.Key, Hits: k.Value.Count(words.Contains)))
            .Where(x => x.Hits > 0)
            .OrderByDescending(x => x.Hits)
            .Select(x => x.Category)
            .FirstOrDefault();
        return Task.FromResult(best ?? Categories.Fallback);
    }

    public Task<float[][]> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct = default) =>
        Task.FromResult(texts.Select(Embed).ToArray());

    public Task<string> AnswerAsync(string question, IReadOnlyList<string> contextPassages, CancellationToken ct = default)
    {
        if (contextPassages.Count == 0)
            return Task.FromResult("I couldn't find anything about that in your documents or expenses.");

        var sb = new StringBuilder("Offline mode (no AI key configured): here are the most relevant passages.\n");
        for (int i = 0; i < Math.Min(3, contextPassages.Count); i++)
        {
            var p = contextPassages[i];
            sb.Append($"\n[{i + 1}] {(p.Length > 220 ? p[..220] + "…" : p)}");
        }
        return Task.FromResult(sb.ToString());
    }

    /// <summary>Feature hashing: each word adds to one of 512 buckets; the vector is then unit-length.</summary>
    private static float[] Embed(string text)
    {
        var v = new float[Dimensions];
        foreach (var word in Tokenize(text))
            v[(int)(StableHash(word) % Dimensions)] += 1f;
        return VectorMath.Normalize(v);
    }

    private static IEnumerable<string> Tokenize(string text) =>
        WordRegex().Matches(text.ToLowerInvariant()).Select(m => m.Value);

    // string.GetHashCode is randomized per process; FNV-1a keeps stored vectors valid across restarts.
    private static uint StableHash(string s)
    {
        uint hash = 2166136261;
        foreach (char c in s) { hash ^= c; hash *= 16777619; }
        return hash;
    }

    [GeneratedRegex(@"[a-z0-9]+")]
    private static partial Regex WordRegex();
}
