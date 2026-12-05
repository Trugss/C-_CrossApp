using System.Net;
using System.Text.Json;
using Infrastructure;

namespace Api.Tests;

public sealed class HealthAndStartupTests : IClassFixture<ProductionApiFactory>
{
    private readonly ProductionApiFactory _factory;
    private readonly HttpClient _client;

    public HealthAndStartupTests(ProductionApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_Returns200_WithDatabaseCheck()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Healthy", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("Healthy", body.RootElement.GetProperty("checks").GetProperty("database").GetString());
    }

    [Fact]
    public async Task Production_AppliesMigrationsOnStartup_SoCrudWorksWithoutDotnetEf()
    {
        var response = await _client.GetAsync("/api/v1/books?pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(File.Exists(_factory.DatabaseFile));
    }
}

public sealed class DatabasePathTests
{
    [Fact]
    public void Resolve_RootedPath_CreatesMissingDirectory()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"crossapp-volume-{Guid.NewGuid():N}");
        try
        {
            var resolved = DatabasePath.Resolve($"Data Source={Path.Combine(dir, "app.db")}", "/ignored");

            Assert.True(Directory.Exists(dir));
            Assert.Equal(Path.Combine(dir, "app.db"), DatabasePath.FileOf(resolved));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Resolve_RelativePath_IsUnderContentRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), $"crossapp-root-{Guid.NewGuid():N}");
        try
        {
            var resolved = DatabasePath.Resolve("Data Source=data/app.db", root);

            Assert.Equal(Path.Combine(root, "data", "app.db"), DatabasePath.FileOf(resolved));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }
}
