using Core;
using Core.Abstractions;
using Core.Domain;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed class EfAsyncCatalogStore(AppDbContext db) : IAsyncCatalogStore
{
    public async Task<IReadOnlyList<Book>> ListAsync(CancellationToken ct = default)
    {
        var rows = await db.Books.AsNoTracking()
            .OrderBy(b => b.Author).ThenBy(b => b.Title)
            .ToListAsync(ct);

        return rows.Select(BookRowMapper.ToDomain).ToList();
    }

    public async Task<Book?> GetByIdAsync(string id, CancellationToken ct = default) =>
        await db.Books.AsNoTracking().SingleOrDefaultAsync(b => b.Id == id, ct) is { } row
            ? BookRowMapper.ToDomain(row)
            : null;

    public async Task AddAsync(Book book, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(book);

        if (await db.Books.AnyAsync(b => b.Id == book.Id, ct))
            throw new DomainException($"Книга з id='{book.Id}' уже існує у каталозі");

        await EnsureUniqueIsbnAsync(book, ct);
        db.Books.Add(BookRowMapper.ToRow(book));
        await SaveAsync(book, ct);
    }

    public async Task<bool> UpdateAsync(Book book, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(book);

        var row = await db.Books.Include(b => b.CopyItems).SingleOrDefaultAsync(b => b.Id == book.Id, ct);
        if (row is null)
            return false;

        await EnsureUniqueIsbnAsync(book, ct);
        BookRowMapper.Apply(row, book);
        await SaveAsync(book, ct);
        return true;
    }

    public async Task<bool> RemoveAsync(string id, CancellationToken ct = default)
    {
        var row = await db.Books.SingleOrDefaultAsync(b => b.Id == id, ct);
        if (row is null)
            return false;

        db.Books.Remove(row);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task EnsureUniqueIsbnAsync(Book book, CancellationToken ct)
    {
        var otherId = await db.Books.AsNoTracking()
            .Where(b => b.Isbn == book.Isbn && b.Id != book.Id)
            .Select(b => b.Id)
            .FirstOrDefaultAsync(ct);

        if (otherId is not null)
            throw StoreErrors.DuplicateIsbn(book.Isbn, otherId);
    }

    private async Task SaveAsync(Book book, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (StoreErrors.IsUniqueViolation(ex))
        {
            db.ChangeTracker.Clear();
            throw StoreErrors.UniqueViolation(book.Isbn, ex);
        }
    }
}
