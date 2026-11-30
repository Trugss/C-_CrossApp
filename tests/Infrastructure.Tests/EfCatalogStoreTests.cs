using Core;
using Core.Domain;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Tests;

public sealed class EfCatalogStoreTests : IDisposable
{
    private readonly SqliteMemoryDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private static Book NewBook(string id = "b0000001", string isbn = "978-966-03-0001-1", int copies = 3) =>
        Book.Create(id, isbn, "Захар Беркут", "Іван Франко", 2021, copies);

    [Fact]
    public void Migrate_CreatesBothTablesAndHistory()
    {
        using var db = _database.CreateContext();

        var tables = db.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type = 'table' ORDER BY name")
            .ToList();

        Assert.Contains("Books", tables);
        Assert.Contains("Copies", tables);
        Assert.Contains("__EFMigrationsHistory", tables);
        Assert.Equal(2, db.Database.GetAppliedMigrations().Count());
    }

    [Fact]
    public void Add_ThenGetInNewContext_RestoresBookAndCreatesCopyRows()
    {
        using (var db = _database.CreateContext())
            new EfCatalogStore(db).Add(NewBook());

        using var check = _database.CreateContext();
        var loaded = new EfCatalogStore(check).GetById("b0000001");

        Assert.NotNull(loaded);
        Assert.Equal("Захар Беркут", loaded.Title);
        Assert.Equal(["b0000001-001", "b0000001-002", "b0000001-003"],
            check.Copies.OrderBy(c => c.Id).Select(c => c.InventoryNumber).ToList());
    }

    [Fact]
    public void Add_DuplicateIsbn_ThrowsDomainException()
    {
        using var db = _database.CreateContext();
        var store = new EfCatalogStore(db);
        store.Add(NewBook());

        var ex = Assert.Throws<DomainException>(() => store.Add(NewBook("b0000002")));

        Assert.Contains("978-966-03-0001-1", ex.Message);
        Assert.Single(store.List());
    }

    [Fact]
    public void Update_ChangesCopies_AddsAndRemovesCopyRows()
    {
        using (var db = _database.CreateContext())
            new EfCatalogStore(db).Add(NewBook(copies: 3));

        using (var db = _database.CreateContext())
            Assert.True(new EfCatalogStore(db).Update(NewBook(copies: 1)));

        using (var db = _database.CreateContext())
            new EfCatalogStore(db).Update(NewBook(copies: 2));

        using var check = _database.CreateContext();
        Assert.Equal(["b0000001-001", "b0000001-002"],
            check.Copies.OrderBy(c => c.Id).Select(c => c.InventoryNumber).ToList());
        Assert.Equal(2, new EfCatalogStore(check).GetById("b0000001")!.Copies);
    }

    [Fact]
    public void Update_BelowIssuedCopies_ThrowsDomainException()
    {
        using (var db = _database.CreateContext())
        {
            new EfCatalogStore(db).Add(NewBook(copies: 2));
            db.Copies.ExecuteUpdate(s => s.SetProperty(c => c.IsIssued, true));
        }

        using var update = _database.CreateContext();
        Assert.Throws<DomainException>(() => new EfCatalogStore(update).Update(NewBook(copies: 1)));
    }

    [Fact]
    public void Update_Missing_ReturnsFalse_AndRemove_CascadesCopies()
    {
        using var db = _database.CreateContext();
        var store = new EfCatalogStore(db);

        Assert.False(store.Update(NewBook("missing")));

        store.Add(NewBook());
        Assert.True(store.Remove("b0000001"));
        Assert.False(store.Remove("b0000001"));
        Assert.Equal(0, db.Copies.Count());
    }
}
