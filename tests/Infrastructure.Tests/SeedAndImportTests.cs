using Core;
using Infrastructure.Import;
using Infrastructure.Seeding;

namespace Infrastructure.Tests;

public sealed class SeedAndImportTests : IDisposable
{
    private readonly SqliteMemoryDatabase _database = new();
    private readonly string _json = Path.Combine(Path.GetTempPath(), $"crossapp-import-{Guid.NewGuid():N}.json");

    public void Dispose()
    {
        _database.Dispose();
        File.Delete(_json);
    }

    [Fact]
    public void Seeder_AddsBooksOnlyToEmptyTable()
    {
        using var db = _database.CreateContext();

        Assert.Equal(8, CatalogSeeder.SeedIfEmpty(db, SampleData.Catalog()));
        Assert.Equal(0, CatalogSeeder.SeedIfEmpty(db, SampleData.Catalog()));
        Assert.Equal(8, db.Books.Count());
    }

    [Fact]
    public void Import_GroupsCopiesByIsbn_KeepsIssuedFlags_AndSkipsExisting()
    {
        File.WriteAllText(_json, """
            [
              { "id": "CT-001", "isbn": "978-966-03-3001-1", "isIssued": false, "title": "Енеїда", "genre": "Поезія" },
              { "id": "CT-002", "isbn": "978-966-03-3001-1", "isIssued": true, "title": "Енеїда", "genre": "Поезія" },
              { "id": "CT-003", "isbn": "978-966-03-4004-2", "isIssued": false, "title": "Кобзар", "genre": "Поезія" }
            ]
            """);

        using var db = _database.CreateContext();
        CatalogSeeder.SeedIfEmpty(db, SampleData.Catalog());

        var result = CopyJsonDbImporter.Import(db, _json, 2026);

        Assert.Equal(3, result.Copies);
        Assert.Equal(1, result.BooksAdded);
        Assert.Equal(["978-966-03-4004-2"], result.Skipped);

        var book = db.Books.Single(b => b.Isbn == "978-966-03-3001-1");
        Assert.Equal(2, book.Copies);
        Assert.Equal(CopyJsonDbImporter.UnknownAuthor, book.Author);
        Assert.Equal(["CT-002"], db.Copies.Where(c => c.IsIssued).Select(c => c.InventoryNumber).ToList());

        Assert.Equal(0, CopyJsonDbImporter.Import(db, _json, 2026).BooksAdded);
    }
}
