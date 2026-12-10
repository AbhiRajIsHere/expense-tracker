using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ExpenseTracker.Api;
using ExpenseTracker.Api.Ai;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

// Keep the "sub" claim as-is instead of remapping it to a long URI.
JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();

var builder = WebApplication.CreateBuilder(args);

// --- Services ---
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=expenses.db"));

builder.Services.AddScoped<TokenService>();

// --- AI: OpenAI, Azure OpenAI, or Offline (no key) chosen from the "AI" config section ---
builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<IConfiguration>().GetSection("AI").Get<AiOptions>() ?? new AiOptions());
builder.Services.AddSingleton<IAiService>(sp =>
{
    var options = sp.GetRequiredService<AiOptions>();
    return options.ResolveProvider() == AiProviders.Offline
        ? new OfflineAiService()
        : new OpenAiService(options);
});
builder.Services.AddScoped<RagService>();

var jwt = builder.Configuration.GetSection("Jwt");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt["Issuer"],
            ValidAudience = jwt["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["SigningKey"]!))
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Expense Tracker API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste your JWT here (no 'Bearer ' prefix)."
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Create the database on first run.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    DatabaseUpgrade.AddMissingTables(db);
    var ai = scope.ServiceProvider.GetRequiredService<IAiService>();
    app.Logger.LogInformation("AI provider: {Provider}", ai.Provider);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// Helper: read the signed-in user's id from the JWT.
// Depending on claim mapping, the subject arrives as "sub" or as NameIdentifier.
static int GetUserId(ClaimsPrincipal user) => user.GetUserId();

// ---------------- Auth ----------------
var auth = app.MapGroup("/api/auth");

auth.MapPost("/register", async (RegisterRequest req, AppDbContext db, TokenService tokens) =>
{
    if (string.IsNullOrWhiteSpace(req.Email) || req.Password.Length < 6)
        return Results.BadRequest("Email required and password must be at least 6 characters.");

    if (await db.Users.AnyAsync(u => u.Email == req.Email))
        return Results.Conflict("An account with this email already exists.");

    var user = new User { Email = req.Email, PasswordHash = PasswordHasher.Hash(req.Password) };
    db.Users.Add(user);
    await db.SaveChangesAsync();

    return Results.Ok(new AuthResponse(tokens.CreateToken(user), user.Email));
});

auth.MapPost("/login", async (LoginRequest req, AppDbContext db, TokenService tokens) =>
{
    var user = await db.Users.FirstOrDefaultAsync(u => u.Email == req.Email);
    if (user is null || !PasswordHasher.Verify(req.Password, user.PasswordHash))
        return Results.Unauthorized();

    return Results.Ok(new AuthResponse(tokens.CreateToken(user), user.Email));
});

// ---------------- Expenses ----------------
var expenses = app.MapGroup("/api/expenses").RequireAuthorization();

expenses.MapGet("/", async (ClaimsPrincipal user, AppDbContext db) =>
{
    var uid = GetUserId(user);
    var list = await db.Expenses
        .Where(e => e.UserId == uid)
        .OrderByDescending(e => e.Date)
        .Select(e => new ExpenseResponse(e.Id, e.Title, e.Amount, e.Category, e.Date))
        .ToListAsync();
    return Results.Ok(list);
});

// Category "Auto" (or empty) asks the AI to pick one; any AI failure falls back to "General".
static async Task<string> ResolveCategoryAsync(string? requested, string title, IAiService ai, ILogger logger)
{
    if (!string.IsNullOrWhiteSpace(requested) && requested != Categories.Auto) return requested;
    try
    {
        return await ai.CategorizeAsync(title, Categories.All);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "AI categorization failed; using {Fallback}", Categories.Fallback);
        return Categories.Fallback;
    }
}

expenses.MapPost("/", async (ExpenseRequest req, ClaimsPrincipal user, AppDbContext db, IAiService ai, ILogger<Program> logger) =>
{
    var expense = new Expense
    {
        Title = req.Title,
        Amount = req.Amount,
        Category = await ResolveCategoryAsync(req.Category, req.Title, ai, logger),
        Date = req.Date == default ? DateTime.UtcNow : req.Date,
        UserId = GetUserId(user)
    };
    db.Expenses.Add(expense);
    await db.SaveChangesAsync();
    return Results.Created($"/api/expenses/{expense.Id}",
        new ExpenseResponse(expense.Id, expense.Title, expense.Amount, expense.Category, expense.Date));
});

expenses.MapPut("/{id:int}", async (int id, ExpenseRequest req, ClaimsPrincipal user, AppDbContext db, IAiService ai, ILogger<Program> logger) =>
{
    var uid = GetUserId(user);
    var expense = await db.Expenses.FirstOrDefaultAsync(e => e.Id == id && e.UserId == uid);
    if (expense is null) return Results.NotFound();

    expense.Title = req.Title;
    expense.Amount = req.Amount;
    expense.Category = await ResolveCategoryAsync(req.Category, req.Title, ai, logger);
    expense.Date = req.Date;
    await db.SaveChangesAsync();
    return Results.NoContent();
});

expenses.MapDelete("/{id:int}", async (int id, ClaimsPrincipal user, AppDbContext db) =>
{
    var uid = GetUserId(user);
    var expense = await db.Expenses.FirstOrDefaultAsync(e => e.Id == id && e.UserId == uid);
    if (expense is null) return Results.NotFound();

    db.Expenses.Remove(expense);
    await db.SaveChangesAsync();
    return Results.NoContent();
});

expenses.MapGet("/summary", async (ClaimsPrincipal user, AppDbContext db) =>
{
    var uid = GetUserId(user);
    var now = DateTime.UtcNow;
    var monthExpenses = await db.Expenses
        .Where(e => e.UserId == uid && e.Date.Month == now.Month && e.Date.Year == now.Year)
        .ToListAsync();

    var byCategory = monthExpenses
        .GroupBy(e => e.Category)
        .Select(g => new CategoryTotal(g.Key, g.Sum(e => e.Amount)))
        .OrderByDescending(c => c.Total);

    return Results.Ok(new SummaryResponse(monthExpenses.Sum(e => e.Amount), byCategory));
});

app.MapAiEndpoints();

app.Run();

// Lets the integration tests start the API with WebApplicationFactory<Program>.
public partial class Program { }
