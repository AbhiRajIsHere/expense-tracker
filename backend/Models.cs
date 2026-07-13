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
