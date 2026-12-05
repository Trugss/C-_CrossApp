using System.Net;
using System.Net.Http.Json;
using Contracts;

namespace Api.Tests;

public sealed class PersistenceTests
{
    [Fact]
    public async Task CreatedBook_SurvivesApiRestart()
    {
        var file = Path.Combine(Path.GetTempPath(), $"crossapp-restart-{Guid.NewGuid():N}.db");
        BookDto? created;

        using (var first = new ApiFactory { DatabaseFile = file, KeepDatabase = true })
        {
            var response = await first.CreateClient().PostAsJsonAsync("/api/v1/books",
                new SaveBookRequest("978-966-03-0303-3", "Захар Беркут", "Іван Франко", 2021, 2));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            created = await response.Content.ReadFromJsonAsync<BookDto>();
        }

        using var second = new ApiFactory { DatabaseFile = file };
        try
        {
            var loaded = await second.CreateClient().GetFromJsonAsync<BookDto>($"/api/v1/books/{created!.Id}");
            Assert.Equal(created, loaded);
        }
        finally
        {
            second.DeleteDatabase();
        }
    }

    [Fact]
    public async Task Seeder_FillsOnlyEmptyDatabase()
    {
        var file = Path.Combine(Path.GetTempPath(), $"crossapp-seed-{Guid.NewGuid():N}.db");

        using (var first = new ApiFactory { DatabaseFile = file, KeepDatabase = true })
        {
            var client = first.CreateClient();
            Assert.Equal(8, (await client.GetFromJsonAsync<PagedResponse<BookDto>>("/api/v1/books?pageSize=100"))!.Total);
            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/books/a1b2c3d4")).StatusCode);
        }

        using var second = new ApiFactory { DatabaseFile = file };
        try
        {
            var page = await second.CreateClient().GetFromJsonAsync<PagedResponse<BookDto>>("/api/v1/books?pageSize=100");
            Assert.Equal(7, page!.Total);
        }
        finally
        {
            second.DeleteDatabase();
        }
    }
}
