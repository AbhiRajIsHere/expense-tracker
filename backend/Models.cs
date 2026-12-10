using System.ComponentModel.DataAnnotations;

namespace ExpenseTracker.Api;

// ---------- Entities ----------
public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public List<Expense> Expenses { get; set; } = new();
}

public class Expense
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Category { get; set; } = "General";
    public DateTime Date { get; set; }

    // FK — ties every expense to its owner
    public int UserId { get; set; }
    public User? User { get; set; }
}

// ---------- DTOs (request/response shapes) ----------
public record RegisterRequest([Required, EmailAddress] string Email, [Required, MinLength(6)] string Password);
public record LoginRequest([Required] string Email, [Required] string Password);
public record AuthResponse(string Token, string Email);

public record ExpenseRequest(
    [Required] string Title,
    [Range(0.01, 1_000_000)] decimal Amount,
    string Category,
    DateTime Date);

public record ExpenseResponse(int Id, string Title, decimal Amount, string Category, DateTime Date);

public record CategoryTotal(string Category, decimal Total);
public record SummaryResponse(decimal MonthTotal, IEnumerable<CategoryTotal> ByCategory);

// ---------- AI: documents for RAG ----------
public class UserDocument
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public int PageCount { get; set; }
    public DateTime UploadedAt { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }
    public List<DocumentChunk> Chunks { get; set; } = new();
}

/// <summary>One embedded piece of a document. UserId is stored again so searches filter without a join.</summary>
public class DocumentChunk
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public UserDocument? Document { get; set; }
    public int UserId { get; set; }
    public int Page { get; set; }
    public int Index { get; set; }
    public string Text { get; set; } = string.Empty;
    public byte[] Embedding { get; set; } = [];
}

public record CategorizeRequest([Required] string Title);
public record CategorizeResponse(string Category, string Provider);

public record DocumentResponse(int Id, string FileName, int PageCount, int ChunkCount, DateTime UploadedAt);

public record AskRequest([Required, MaxLength(500)] string Question);
public record AskSource(int Ref, string Type, string Title, int? Page, string Snippet, float? Score);
public record AskResponse(string Answer, IEnumerable<AskSource> Sources, string Provider);

public record AiStatusResponse(string Provider, bool UsesRealModel);
