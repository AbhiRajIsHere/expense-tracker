using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ExpenseTracker.Api;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace ExpenseTracker.Tests;

/// <summary>Starts the real API on a throwaway SQLite file with the Offline AI provider.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public string DbPath { get; } = Path.Combine(Path.GetTempPath(), $"et-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={DbPath};Pooling=False");
        builder.UseSetting("AI:Provider", "Offline"); // never call a paid API from tests
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { File.Delete(DbPath); } catch (IOException) { }
    }
}

public class ApiTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public ApiTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> SignedInClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"user{Guid.NewGuid():N}@test.dev";
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "secret123" });
        res.EnsureSuccessStatusCode();
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    private static byte[] MakePdf(params string[] lines)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        double y = 780;
        foreach (var line in lines) { page.AddText(line, 12, new PdfPoint(40, y), font); y -= 18; }
        return builder.Build();
    }

    private static MultipartFormDataContent PdfUpload(byte[] bytes, string name)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return new MultipartFormDataContent { { file, "file", name } };
    }

    [Fact]
    public async Task AI_endpoints_require_a_signed_in_user()
    {
        var res = await _factory.CreateClient().PostAsJsonAsync("/api/ai/ask", new { question = "hi" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Status_reports_the_active_provider()
    {
        var client = await SignedInClientAsync();
        var status = await client.GetFromJsonAsync<AiStatusResponse>("/api/ai/status");
        Assert.Equal("Offline", status!.Provider);
        Assert.False(status.UsesRealModel);
    }

    [Fact]
    public async Task Auto_category_is_filled_in_by_the_AI_when_adding_an_expense()
    {
        var client = await SignedInClientAsync();
        var res = await client.PostAsJsonAsync("/api/expenses",
            new { title = "Uber to airport", amount = 450, category = "Auto", date = DateTime.UtcNow });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal("Travel", (await res.Content.ReadFromJsonAsync<ExpenseResponse>())!.Category);

        var suggestion = await client.PostAsJsonAsync("/api/ai/categorize", new { title = "Zomato lunch" });
        Assert.Equal("Food", (await suggestion.Content.ReadFromJsonAsync<CategorizeResponse>())!.Category);
    }

    [Fact]
    public async Task Uploaded_pdf_is_searchable_and_cited_and_private_to_its_owner()
    {
        var owner = await SignedInClientAsync();
        var pdf = MakePdf("Apollo Pharmacy - Tax Invoice", "Paracetamol 500mg x2", "Total paid: Rs. 540 by UPI");

        var upload = await owner.PostAsync("/api/ai/documents", PdfUpload(pdf, "apollo-receipt.pdf"));
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var doc = await upload.Content.ReadFromJsonAsync<DocumentResponse>();
        Assert.Equal("apollo-receipt.pdf", doc!.FileName);
        Assert.True(doc.ChunkCount >= 1);

        await owner.PostAsJsonAsync("/api/expenses",
            new { title = "Swiggy dinner", amount = 320, category = "Auto", date = DateTime.UtcNow });

        var ask = await owner.PostAsJsonAsync("/api/ai/ask", new { question = "How much did I pay at Apollo Pharmacy?" });
        ask.EnsureSuccessStatusCode();
        var answer = await ask.Content.ReadFromJsonAsync<AskResponse>();
        var first = answer!.Sources.First();
        Assert.Equal("document", first.Type);
        Assert.Equal("apollo-receipt.pdf", first.Title);
        Assert.Equal(1, first.Page);
        Assert.Contains("540", first.Snippet);
        Assert.Contains(answer.Sources, s => s.Type == "expenses"); // expense records are part of the context
        Assert.Contains("[1]", answer.Answer);

        // Another user can neither see nor search the owner's document.
        var other = await SignedInClientAsync();
        Assert.Empty((await other.GetFromJsonAsync<List<DocumentResponse>>("/api/ai/documents"))!);
        var otherAnswer = await (await other.PostAsJsonAsync("/api/ai/ask",
            new { question = "How much did I pay at Apollo Pharmacy?" })).Content.ReadFromJsonAsync<AskResponse>();
        Assert.DoesNotContain(otherAnswer!.Sources, s => s.Type == "document");
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/ai/documents/{doc.Id}")).StatusCode);

        // Deleting removes the document and its chunks.
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/ai/documents/{doc.Id}")).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<List<DocumentResponse>>("/api/ai/documents"))!);
    }

    [Fact]
    public async Task Non_pdf_uploads_are_rejected()
    {
        var client = await SignedInClientAsync();
        var fake = new ByteArrayContent("hello, not a pdf"u8.ToArray());
        var res = await client.PostAsync("/api/ai/documents", new MultipartFormDataContent { { fake, "file", "x.pdf" } });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}

public class DatabaseUpgradeTests
{
    [Fact]
    public void Missing_AI_tables_are_added_to_an_existing_database_without_losing_data()
    {
        var path = Path.Combine(Path.GetTempPath(), $"et-upgrade-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={path};Pooling=False").Options;
        try
        {
            using (var db = new AppDbContext(options))
            {
                // Simulate a database created before the AI features existed.
                db.Database.EnsureCreated();
                db.Users.Add(new User { Email = "old@test.dev", PasswordHash = "x" });
                db.SaveChanges();
                db.Database.ExecuteSqlRaw("DROP TABLE DocumentChunks");
                db.Database.ExecuteSqlRaw("DROP TABLE Documents");
            }

            using (var db = new AppDbContext(options))
            {
                DatabaseUpgrade.AddMissingTables(db);
                DatabaseUpgrade.AddMissingTables(db); // running twice is harmless
                Assert.Equal(0, db.DocumentChunks.Count());
                Assert.Equal(1, db.Users.Count());
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
