using Core;
using Infrastructure;
using Infrastructure.Import;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Cli;

public static class DbCommands
{
    public static readonly string[] Commands = ["db-import", "db-info"];

    public static int Run(string command, AppSettings settings, ConsoleLog log, string[] args)
    {
        var connectionString = DatabasePath.Resolve(
            OptionValue(args, "--db") is { } db ? $"Data Source={db}" : settings.Root["ConnectionStrings:AppDb"],
            Environment.CurrentDirectory);

        Console.WriteLine($"База даних : {DatabasePath.FileOf(connectionString)}");

        using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connectionString).Options);
        var pending = context.Database.GetPendingMigrations().ToList();
        if (pending.Count > 0)
        {
            context.Database.Migrate();
            log.Info($"Застосовано міграції: {string.Join(", ", pending)}");
        }

        return command == "db-import" ? Import(context, args) : Info(context);
    }

    private static int Import(AppDbContext context, string[] args)
    {
        var path = Path.GetFullPath(OptionValue(args, "--path") ?? Path.Combine("data", "catalog.json"));
        Console.WriteLine($"Джерело    : {path}");

        if (!File.Exists(path))
        {
            Console.WriteLine("Файл не знайдено.");
            return 1;
        }

        try
        {
            var result = CopyJsonDbImporter.Import(context, path, DateTime.Today.Year);
            Console.WriteLine($"Примірників у файлі: {result.Copies}");
            Console.WriteLine($"Додано книг: {result.BooksAdded}, пропущено (ISBN уже є): {result.BooksSkipped}");
            foreach (var isbn in result.Skipped)
                Console.WriteLine($"   пропущено {isbn}");
            return 0;
        }
        catch (Exception ex) when (ex is StorageException or DomainException or ArgumentException)
        {
            Console.WriteLine($"Імпорт скасовано, базу не змінено: {ex.Message}");
            return 1;
        }
    }

    private static int Info(AppDbContext context)
    {
        var tables = context.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name")
            .ToList();

        Console.WriteLine($"Таблиці    : {string.Join(", ", tables)}");
        Console.WriteLine($"Міграції   : {string.Join(", ", context.Database.GetAppliedMigrations())}");
        Console.WriteLine($"Books: {context.Books.Count()} рядків, Copies: {context.Copies.Count()} рядків");
        Console.WriteLine();

        var books = context.Books.AsNoTracking()
            .OrderBy(b => b.Author).ThenBy(b => b.Title)
            .Select(b => new { b.Id, b.Isbn, b.Title, b.Author, b.Copies, Issued = b.CopyItems.Count(c => c.IsIssued) })
            .ToList();

        Console.WriteLine($"{"Id",-9} {"ISBN",-18} {"Назва",-24} {"Автор",-22} Прим. Видано");
        foreach (var b in books)
            Console.WriteLine($"{b.Id,-9} {b.Isbn,-18} {Cut(b.Title, 24),-24} {Cut(b.Author, 22),-22} {b.Copies,5} {b.Issued,6}");

        return 0;
    }

    private static string? OptionValue(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static string Cut(string value, int max) => value.Length <= max ? value : value[..(max - 1)] + "…";
}
