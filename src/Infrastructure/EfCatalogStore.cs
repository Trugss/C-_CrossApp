using Core;
using Core.Abstractions;
using Core.Domain;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

[Obsolete("Синхронна версія lab11. Api використовує EfAsyncCatalogStore. Лишається для тестів міграцій і каскадного видалення.")]
public sealed class EfCatalogStore(AppDbContext db) : ICatalogStore
{
    public IReadOnlyList<Book> List() =>
        db.Books.AsNoTracking()
            .OrderBy(b => b.Author).ThenBy(b => b.Title)
            .AsEnumerable()
            .Select(BookRowMapper.ToDomain)
            .ToList();

    public Book? GetById(string id) =>
        db.Books.AsNoTracking().SingleOrDefault(b => b.Id == id) is { } row
            ? BookRowMapper.ToDomain(row)
            : null;

    public void Add(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);

        if (db.Books.Any(b => b.Id == book.Id))
            throw new DomainException($"Книга з id='{book.Id}' уже існує у каталозі");

        EnsureUniqueIsbn(book);
        db.Books.Add(BookRowMapper.ToRow(book));
        Save(book);
    }

    public bool Update(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);

        var row = db.Books.Include(b => b.CopyItems).SingleOrDefault(b => b.Id == book.Id);
        if (row is null)
            return false;

        EnsureUniqueIsbn(book);
        BookRowMapper.Apply(row, book);
        Save(book);
        return true;
    }

    public bool Remove(string id)
    {
        var row = db.Books.SingleOrDefault(b => b.Id == id);
        if (row is null)
            return false;

        db.Books.Remove(row);
        db.SaveChanges();
        return true;
    }

    private void EnsureUniqueIsbn(Book book)
    {
        var otherId = db.Books.AsNoTracking()
            .Where(b => b.Isbn == book.Isbn && b.Id != book.Id)
            .Select(b => b.Id)
            .FirstOrDefault();

        if (otherId is not null)
            throw StoreErrors.DuplicateIsbn(book.Isbn, otherId);
    }

    private void Save(Book book)
    {
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex) when (StoreErrors.IsUniqueViolation(ex))
        {
            db.ChangeTracker.Clear();
            throw StoreErrors.UniqueViolation(book.Isbn, ex);
        }
    }
}
