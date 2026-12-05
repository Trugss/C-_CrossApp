using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Api.Tests;

public class ApiFactory : WebApplicationFactory<Program>
{
    public string DatabaseFile { get; init; } = Path.Combine(Path.GetTempPath(), $"crossapp-api-{Guid.NewGuid():N}.db");

    public bool KeepDatabase { get; init; }

    protected virtual string EnvironmentName => "Development";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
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

public sealed class ProductionApiFactory : ApiFactory
{
    protected override string EnvironmentName => "Production";
}
