using System.Text.RegularExpressions;

namespace ExpenseTracker.Api.Ai;

/// <summary>
/// Splits page text into overlapping chunks for embedding. Chunks break on whitespace,
/// so words are never cut, and the overlap keeps a line item and its amount together.
/// </summary>
public static partial class TextChunker
{
    public const int DefaultChunkSize = 800;
    public const int DefaultOverlap = 150;

    public static List<string> Split(string text, int chunkSize = DefaultChunkSize, int overlap = DefaultOverlap)
    {
        if (overlap >= chunkSize) throw new ArgumentException("Overlap must be smaller than the chunk size.");

        var clean = SpaceRegex().Replace(text, " ").Trim();
        var chunks = new List<string>();
        if (clean.Length == 0) return chunks;

        int start = 0;
        while (start < clean.Length)
        {
            int end = Math.Min(start + chunkSize, clean.Length);
            if (end < clean.Length)
            {
                int lastSpace = clean.LastIndexOf(' ', end - 1, end - start);
                if (lastSpace > start + overlap) end = lastSpace;
            }

            chunks.Add(clean[start..end].Trim());
            if (end >= clean.Length) break;

            // Step back by the overlap, then forward to the next word boundary.
            int next = end - overlap;
            int space = clean.IndexOf(' ', next);
            start = space >= 0 && space < end ? space + 1 : end;
        }
        return chunks;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceRegex();
}
