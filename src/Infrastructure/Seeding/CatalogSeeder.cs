using Core.Domain;
using Infrastructure.Persistence;

namespace Infrastructure.Seeding;

public static class CatalogSeeder
{
    public static int SeedIfEmpty(AppDbContext db, IEnumerable<Book> books)
    {
        if (db.Books.Any())
            return 0;

        var rows = books.Select(BookRowMapper.ToRow).ToList();
        db.Books.AddRange(rows);
        db.SaveChanges();
        return rows.Count;
    }
}
