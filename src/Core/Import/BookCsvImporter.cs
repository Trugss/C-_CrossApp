using System.Globalization;
using System.Text;
using Core.Dto;

namespace Core.Import;

public static class BookCsvImporter
{
    private const char Separator = ';';

    public static ImportResult<CsvBookRow> Load(string path, Action<string>? onSkipped = null)
    {
        var items = new List<CsvBookRow>();
        var errors = new List<string>();

        string[] lines = File.ReadAllLines(path, Encoding.UTF8);

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNumber = i + 1;
            string line = lines[i];

            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
                continue;

            if (lineNumber == 1 && line.StartsWith("id", StringComparison.OrdinalIgnoreCase))
                continue;

            switch (ParseLine(line))
            {
                case ParseOk ok:
                    items.Add(ok.Value);
                    break;
                case ParseFailed failed:
                    var error = $"рядок {lineNumber}: {failed.Reason}";
                    errors.Add(error);
                    onSkipped?.Invoke(error);
                    break;
            }
        }

        return new ImportResult<CsvBookRow>(items, errors);
    }

    private static ParseOutcome ParseLine(string line)
    {
        string[] parts = line.Split(Separator, StringSplitOptions.TrimEntries);

        return parts switch
        {
            { Length: < 4 } => new ParseFailed($"очікується щонайменше 4 колонки, отримано {parts.Length}"),

            ["", _, _, ..] or [_, _, "", ..] => new ParseFailed("ідентифікатор або назва книги порожні"),

            [_, _, _, var yearStr, ..] when !int.TryParse(yearStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int y) || y < 1450 || y > DateTime.Now.Year =>
                new ParseFailed($"рік видання '{yearStr}' некоректний (очікується від 1450 до {DateTime.Now.Year})"),

            [var id, var isbn, var title, var yearStr] =>
                new ParseOk(new CsvBookRow(id, isbn, title, int.Parse(yearStr, CultureInfo.InvariantCulture))),

            [var id, var isbn, var title, var yearStr, var author] =>
                new ParseOk(new CsvBookRow(id, isbn, title, int.Parse(yearStr, CultureInfo.InvariantCulture), string.IsNullOrWhiteSpace(author) ? null : author)),

            _ => new ParseFailed($"занадто багато колонок: {parts.Length}")
        };
    }

    private abstract record ParseOutcome;
    private sealed record ParseOk(CsvBookRow Value) : ParseOutcome;
    private sealed record ParseFailed(string Reason) : ParseOutcome;
}
