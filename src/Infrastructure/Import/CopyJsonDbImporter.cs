using Core.Domain;
using Core.Storage;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Import;

public sealed record DbImportResult(int Copies, int BooksAdded, int BooksSkipped, IReadOnlyList<string> Skipped);

public static class CopyJsonDbImporter
{
    public const string UnknownAuthor = "Невідомий автор";

    public static DbImportResult Import(AppDbContext db, string jsonPath, int year)
    {
        var copies = new FileBookStore(jsonPath).List();
        var existing = db.Books.AsNoTracking().Select(b => b.Isbn).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var skipped = new List<string>();
        var added = 0;

        using var transaction = db.Database.BeginTransaction();

        foreach (var group in copies.GroupBy(c => c.Isbn, StringComparer.OrdinalIgnoreCase))
        {
            if (existing.Contains(group.Key))
            {
                skipped.Add(group.Key);
                continue;
            }

            var first = group.First();
            var id = Guid.NewGuid().ToString("N")[..8];
            var book = Book.Create(id, group.Key, string.IsNullOrWhiteSpace(first.Title) ? group.Key : first.Title, UnknownAuthor, year, group.Count());

            db.Books.Add(new BookRow
            {
                Id = book.Id,
                Isbn = book.Isbn,
                Title = book.Title,
                Author = book.Author,
                Year = book.Year,
                Copies = book.Copies,
                CopyItems = group.Select(c => new CopyRow
                {
                    BookId = book.Id,
                    InventoryNumber = c.Id,
                    Condition = CopyCondition.Good,
                    IsIssued = c.IsIssued
                }).ToList()
            });
            added++;
        }

        db.SaveChanges();
        transaction.Commit();
        return new DbImportResult(copies.Count, added, skipped.Count, skipped);
    }
}
