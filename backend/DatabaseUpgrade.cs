using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api;

/// <summary>
/// EnsureCreated() does nothing when the database file already exists, so a database created
/// before the AI features would lack the document tables. This adds any missing tables
/// (and their indexes) from EF Core's own create script, leaving existing data untouched.
/// </summary>
public static class DatabaseUpgrade
{
    public static void AddMissingTables(AppDbContext db)
    {
        var existing = db.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type = 'table'")
            .ToList();

        var statements = db.Database.GenerateCreateScript()
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var missing = db.Model.GetEntityTypes()
            .Select(t => t.GetTableName())
            .OfType<string>()
            .Where(name => !existing.Contains(name))
            .ToList();

        // Run in script order (EF orders it so referenced tables come first), matching on how each
        // statement starts, since a CREATE TABLE also names other tables in its foreign keys.
        foreach (var sql in statements)
        {
            bool createsMissingTable = missing.Any(t => sql.StartsWith($"CREATE TABLE \"{t}\""));
            bool indexesMissingTable = sql.StartsWith("CREATE") && sql.Contains(" INDEX ")
                                       && missing.Any(t => sql.Contains($" ON \"{t}\" ("));
            if (createsMissingTable || indexesMissingTable)
                db.Database.ExecuteSqlRaw(sql);
        }
    }
}
