using Core;
using Core.Services;

namespace Infrastructure.Tests;

public sealed class EfAsyncCatalogStoreTests : IDisposable
{
    private readonly SqliteMemoryDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Service_CreateReplaceDelete_GoesThroughDatabase()
    {
        string id;
        using (var db = _database.CreateContext())
        {
            var service = new AsyncCatalogService(new EfAsyncCatalogStore(db));
            id = (await service.CreateAsync("978-966-03-0002-2", "Земля", "Ольга Кобилянська", 2021, 3)).Id;
        }

        using (var db = _database.CreateContext())
        {
            var service = new AsyncCatalogService(new EfAsyncCatalogStore(db));
            var replaced = await service.ReplaceAsync(id, "978-966-03-0002-2", "Земля. Повість", "Ольга Кобилянська", 2022, 4);
            Assert.Equal("Земля. Повість", replaced!.Title);
        }

        using (var db = _database.CreateContext())
        {
            var service = new AsyncCatalogService(new EfAsyncCatalogStore(db));
            Assert.Equal(4, (await service.GetAsync(id))!.Copies);
            Assert.True(await service.DeleteAsync(id));
            Assert.Null(await service.GetAsync(id));
            Assert.Null(await service.ReplaceAsync(id, "978-966-03-0002-2", "X", "Y", 2022, 1));
        }
    }

    [Fact]
    public async Task Service_FindAsync_FiltersAndPages()
    {
        using var db = _database.CreateContext();
        var store = new EfAsyncCatalogStore(db);
        foreach (var book in SampleData.Catalog())
            await store.AddAsync(book);

        var page = await new AsyncCatalogService(store).FindAsync(author: "martin", page: 2, pageSize: 1);

        Assert.Equal(2, page.Total);
        Assert.Equal("Clean Code", Assert.Single(page.Items).Title);
    }

    [Fact]
    public async Task AddAsync_DuplicateIsbn_ThrowsDomainException()
    {
        using var db = _database.CreateContext();
        var service = new AsyncCatalogService(new EfAsyncCatalogStore(db));
        await service.CreateAsync("978-966-03-0003-3", "Собор", "Олесь Гончар", 1968, 1);

        await Assert.ThrowsAsync<DomainException>(() =>
            service.CreateAsync("978-966-03-0003-3", "Собор", "Олесь Гончар", 1989, 1));
    }

    [Fact]
    public async Task ListAsync_CancelledToken_Throws()
    {
        using var db = _database.CreateContext();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new EfAsyncCatalogStore(db).ListAsync(cts.Token));
    }
}
