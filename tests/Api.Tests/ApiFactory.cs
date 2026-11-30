using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Api.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public string DatabaseFile { get; init; } = Path.Combine(Path.GetTempPath(), $"crossapp-api-{Guid.NewGuid():N}.db");

    public bool KeepDatabase { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:AppDb", $"Data Source={DatabaseFile}");
        builder.UseSetting("Database:Seed", "true");
        builder.ConfigureLogging(l => l.ClearProviders());
    }

    public void DeleteDatabase()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-shm", "-wal" })
            File.Delete(DatabaseFile + suffix);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && !KeepDatabase)
            DeleteDatabase();
    }
}
