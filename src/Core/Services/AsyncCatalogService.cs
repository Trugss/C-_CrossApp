using System.Security.Cryptography;
using Core.Abstractions;
using Core.Domain;

namespace Core.Services;

public sealed class AsyncCatalogService(IAsyncCatalogStore store)
{
    private readonly IAsyncCatalogStore _store = store ?? throw new ArgumentNullException(nameof(store));

    public async Task<CatalogPage> FindAsync(string? author = null, string? search = null, int page = 1, int pageSize = 20,
        string? sort = null, CancellationToken ct = default)
    {
        if (page < 1)
            throw new ArgumentOutOfRangeException(nameof(page), "Номер сторінки починається з 1");

        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Розмір сторінки має бути додатним");

        IEnumerable<Book> query = await _store.ListAsync(ct);

        if (!string.IsNullOrWhiteSpace(author))
            query = query.Where(b => b.HasAuthor(author));

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(b => b.Matches(search));

        var filtered = Sort(query, sort).ThenBy(b => b.Id, StringComparer.Ordinal).ToList();

        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new CatalogPage(items, filtered.Count, page, pageSize);
    }

    public static IOrderedEnumerable<Book> Sort(IEnumerable<Book> books, string? sort)
    {
        var key = string.IsNullOrWhiteSpace(sort) ? "author" : sort.Trim();
        var descending = key.StartsWith('-');
        var text = StringComparer.CurrentCulture;

        return key.TrimStart('-') switch
        {
            "author" => descending
                ? books.OrderByDescending(b => b.Author, text).ThenBy(b => b.Title, text)
                : books.OrderBy(b => b.Author, text).ThenBy(b => b.Title, text),
            "title" => descending ? books.OrderByDescending(b => b.Title, text) : books.OrderBy(b => b.Title, text),
            "year" => descending ? books.OrderByDescending(b => b.Year) : books.OrderBy(b => b.Year),
            "copies" => descending ? books.OrderByDescending(b => b.Copies) : books.OrderBy(b => b.Copies),
            _ => throw new ArgumentException($"Невідоме сортування '{sort}'", nameof(sort))
        };
    }

    public Task<Book?> GetAsync(string id, CancellationToken ct = default) => _store.GetByIdAsync(id, ct);

    public async Task<Book> CreateAsync(string isbn, string title, string author, int year, int copies, CancellationToken ct = default)
    {
        var book = Book.Create(NewId(), isbn, title, author, year, copies);
        await _store.AddAsync(book, ct);
        return book;
    }

    public async Task<Book?> ReplaceAsync(string id, string isbn, string title, string author, int year, int copies,
        CancellationToken ct = default)
    {
        if (await _store.GetByIdAsync(id, ct) is null)
            return null;

        var replacement = Book.Create(id, isbn, title, author, year, copies);
        return await _store.UpdateAsync(replacement, ct) ? replacement : null;
    }

    public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => _store.RemoveAsync(id, ct);

    private static string NewId() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
}
