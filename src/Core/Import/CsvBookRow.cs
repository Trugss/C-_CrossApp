namespace Core.Import;

public sealed record CsvBookRow(
    string Id,
    string Isbn,
    string Title,
    int Year,
    string? Author = null);
