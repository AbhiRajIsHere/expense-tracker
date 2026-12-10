using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using UglyToad.PdfPig;

namespace ExpenseTracker.Api.Ai;

/// <summary>
/// Retrieval-augmented generation over a user's own data:
/// ingest = PDF → text per page → chunks → embeddings → SQLite;
/// ask = embed question → cosine-similarity search → top chunks + expense records → grounded answer with sources.
/// </summary>
public class RagService
{
    public const int TopK = 4;
    private const int MaxRecentExpenses = 40;

    private readonly AppDbContext _db;
    private readonly IAiService _ai;

    public RagService(AppDbContext db, IAiService ai)
    {
        _db = db;
        _ai = ai;
    }

    public async Task<DocumentResponse> IngestPdfAsync(int userId, string fileName, Stream pdf, CancellationToken ct = default)
    {
        // PdfPig needs a seekable stream.
        using var buffer = new MemoryStream();
        await pdf.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        var pieces = new List<(int Page, string Text)>();
        int pageCount;
        using (var document = PdfDocument.Open(buffer))
        {
            pageCount = document.NumberOfPages;
            foreach (var page in document.GetPages())
            {
                var text = string.Join(" ", page.GetWords().Select(w => w.Text));
                pieces.AddRange(TextChunker.Split(text).Select(chunk => (page.Number, chunk)));
            }
        }

        if (pieces.Count == 0)
            throw new InvalidOperationException("No text found in this PDF. Scanned PDFs need OCR first.");

        var vectors = await _ai.EmbedAsync(pieces.Select(p => p.Text).ToList(), ct);

        var doc = new UserDocument
        {
            FileName = Path.GetFileName(fileName),
            PageCount = pageCount,
            UploadedAt = DateTime.UtcNow,
            UserId = userId,
            Chunks = pieces.Select((p, i) => new DocumentChunk
            {
                UserId = userId,
                Page = p.Page,
                Index = i,
                Text = p.Text,
                Embedding = VectorMath.ToBytes(vectors[i])
            }).ToList()
        };
        _db.Documents.Add(doc);
        await _db.SaveChangesAsync(ct);

        return new DocumentResponse(doc.Id, doc.FileName, doc.PageCount, doc.Chunks.Count, doc.UploadedAt);
    }

    public async Task<AskResponse> AskAsync(int userId, string question, CancellationToken ct = default)
    {
        var queryVector = (await _ai.EmbedAsync([question], ct))[0];

        // Semantic search over this user's chunks only. Fine for personal-scale data;
        // a vector database (Azure AI Search, pgvector) would replace this at larger scale.
        var chunks = await _db.DocumentChunks
            .Where(c => c.UserId == userId)
            .Select(c => new { c.Text, c.Page, c.Embedding, c.Document!.FileName })
            .ToListAsync(ct);

        var top = chunks
            .Select(c => (Chunk: c, Score: VectorMath.Cosine(queryVector, VectorMath.FromBytes(c.Embedding))))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(TopK)
            .ToList();

        var passages = top.Select(x => $"(from {x.Chunk.FileName}, page {x.Chunk.Page}) {x.Chunk.Text}").ToList();
        var sources = top.Select((x, i) => new AskSource(
            i + 1, "document", x.Chunk.FileName, x.Chunk.Page, Snippet(x.Chunk.Text), MathF.Round(x.Score, 3))).ToList();

        // The user's expense records are always part of the context, so questions like
        // "how much did I spend on travel this month?" are answered from real data.
        var records = await BuildExpenseContextAsync(userId, ct);
        if (records is not null)
        {
            passages.Add(records);
            sources.Add(new AskSource(passages.Count, "expenses", "Your expense records", null, Snippet(records), null));
        }

        var answer = await _ai.AnswerAsync(question, passages, ct);
        return new AskResponse(answer, sources, _ai.Provider);
    }

    private async Task<string?> BuildExpenseContextAsync(int userId, CancellationToken ct)
    {
        var recent = await _db.Expenses
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.Date)
            .Take(MaxRecentExpenses)
            .Select(e => new { e.Title, e.Amount, e.Category, e.Date })
            .ToListAsync(ct);
        if (recent.Count == 0) return null;

        var inr = CultureInfo.GetCultureInfo("en-IN");
        var now = DateTime.UtcNow;
        var thisMonth = recent.Where(e => e.Date.Month == now.Month && e.Date.Year == now.Year).ToList();

        var sb = new StringBuilder("Expense records. ");
        sb.Append($"This month ({now:MMMM yyyy}) total: ₹{thisMonth.Sum(e => e.Amount).ToString("N2", inr)}");
        var byCategory = thisMonth.GroupBy(e => e.Category)
            .Select(g => $"{g.Key} ₹{g.Sum(e => e.Amount).ToString("N2", inr)}");
        sb.Append($" ({string.Join(", ", byCategory)}). Recent expenses: ");
        sb.Append(string.Join("; ", recent.Select(e =>
            $"{e.Date:yyyy-MM-dd} {e.Title} ₹{e.Amount.ToString("N2", inr)} [{e.Category}]")));
        return sb.Append('.').ToString();
    }

    private static string Snippet(string text) => text.Length > 180 ? text[..180] + "…" : text;
}
