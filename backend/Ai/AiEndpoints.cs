using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Ai;

public static class AiEndpoints
{
    private const long MaxPdfBytes = 10 * 1024 * 1024;

    public static void MapAiEndpoints(this WebApplication app)
    {
        var ai = app.MapGroup("/api/ai").RequireAuthorization().WithTags("AI");

        ai.MapGet("/status", (IAiService svc) =>
            Results.Ok(new AiStatusResponse(svc.Provider, svc.Provider != AiProviders.Offline)));

        // Suggest a category for an expense title (OpenAI / Azure OpenAI structured output).
        ai.MapPost("/categorize", async (CategorizeRequest req, IAiService svc, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Title)) return Results.BadRequest("Title is required.");
            var category = await svc.CategorizeAsync(req.Title.Trim(), Categories.All, ct);
            return Results.Ok(new CategorizeResponse(category, svc.Provider));
        });

        // Upload a receipt or bank statement PDF: parsed, chunked, embedded and stored for search.
        ai.MapPost("/documents", async (IFormFile file, ClaimsPrincipal user, RagService rag, CancellationToken ct) =>
        {
            if (file.Length == 0) return Results.BadRequest("The file is empty.");
            if (file.Length > MaxPdfBytes) return Results.BadRequest("PDFs must be 10 MB or smaller.");

            await using var stream = file.OpenReadStream();
            var header = new byte[4];
            if (await stream.ReadAsync(header, ct) < 4 || header is not [0x25, 0x50, 0x44, 0x46]) // "%PDF"
                return Results.BadRequest("Only PDF files are supported.");
            stream.Position = 0;

            try
            {
                var doc = await rag.IngestPdfAsync(user.GetUserId(), file.FileName, stream, ct);
                return Results.Created($"/api/ai/documents/{doc.Id}", doc);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).DisableAntiforgery(); // JWT bearer API, no cookies, so no CSRF token is needed.

        ai.MapGet("/documents", async (ClaimsPrincipal user, AppDbContext db, CancellationToken ct) =>
        {
            var uid = user.GetUserId();
            var docs = await db.Documents
                .Where(d => d.UserId == uid)
                .OrderByDescending(d => d.UploadedAt)
                .Select(d => new DocumentResponse(d.Id, d.FileName, d.PageCount, d.Chunks.Count, d.UploadedAt))
                .ToListAsync(ct);
            return Results.Ok(docs);
        });

        ai.MapDelete("/documents/{id:int}", async (int id, ClaimsPrincipal user, AppDbContext db, CancellationToken ct) =>
        {
            var uid = user.GetUserId();
            var doc = await db.Documents.FirstOrDefaultAsync(d => d.Id == id && d.UserId == uid, ct);
            if (doc is null) return Results.NotFound();
            db.Documents.Remove(doc); // chunks cascade
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // Ask a question; answered from the user's documents and expense records, with sources.
        ai.MapPost("/ask", async (AskRequest req, ClaimsPrincipal user, RagService rag, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Question)) return Results.BadRequest("Question is required.");
            if (req.Question.Length > 500) return Results.BadRequest("Keep questions under 500 characters.");
            return Results.Ok(await rag.AskAsync(user.GetUserId(), req.Question.Trim(), ct));
        });
    }
}

public static class ClaimsPrincipalExtensions
{
    /// <summary>Reads the signed-in user's id from the JWT "sub" claim.</summary>
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.Parse(id ?? throw new UnauthorizedAccessException());
    }
}
