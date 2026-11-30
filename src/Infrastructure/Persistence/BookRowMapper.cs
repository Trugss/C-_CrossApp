using Core;
using Core.Domain;

namespace Infrastructure.Persistence;

public static class BookRowMapper
{
    public static Book ToDomain(BookRow row) =>
        Book.Create(row.Id, row.Isbn, row.Title, row.Author, row.Year, row.Copies);

    public static BookRow ToRow(Book book)
    {
        var row = new BookRow { Id = book.Id };
        Apply(row, book);
        return row;
    }

    public static void Apply(BookRow row, Book book)
    {
        row.Isbn = book.Isbn;
        row.Title = book.Title;
        row.Author = book.Author;
        row.Year = book.Year;
        row.Copies = book.Copies;
        ResizeCopies(row, book.Copies);
    }

    public static string InventoryNumber(string bookId, int number) => $"{bookId}-{number:D3}";

    private static void ResizeCopies(BookRow row, int target)
    {
        var issued = row.CopyItems.Count(c => c.IsIssued);
        if (target < issued)
            throw new DomainException($"Не можна зменшити кількість до {target}: видано {issued} примірників");

        var next = row.CopyItems.Count == 0 ? 1 : row.CopyItems.Max(c => Sequence(c.InventoryNumber)) + 1;
        while (row.CopyItems.Count < target)
            row.CopyItems.Add(new CopyRow { BookId = row.Id, InventoryNumber = InventoryNumber(row.Id, next++) });

        var removable = row.CopyItems
            .Where(c => !c.IsIssued)
            .OrderByDescending(c => Sequence(c.InventoryNumber))
            .Take(row.CopyItems.Count - target)
            .ToList();

        foreach (var copy in removable)
            row.CopyItems.Remove(copy);
    }

    private static int Sequence(string inventoryNumber) =>
        int.TryParse(inventoryNumber[(inventoryNumber.LastIndexOf('-') + 1)..], out var n) ? n : 0;
}
