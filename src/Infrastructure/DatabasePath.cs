using Microsoft.Data.Sqlite;

namespace Infrastructure;

public static class DatabasePath
{
    public const string DefaultConnectionString = "Data Source=data/app.db";

    public static string Resolve(string? connectionString, string baseDirectory)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString ?? DefaultConnectionString);

        if (builder.DataSource != ":memory:" && !Path.IsPathRooted(builder.DataSource))
        {
            var full = Path.GetFullPath(Path.Combine(baseDirectory, builder.DataSource));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            builder.DataSource = full;
        }

        return builder.ConnectionString;
    }

    public static string FileOf(string connectionString) =>
        new SqliteConnectionStringBuilder(connectionString).DataSource;
}
