using System.Net;
using System.Net.Http.Json;
using Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Api.Tests;

public sealed class SortAndCorsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task List_SortsByYearDescending()
    {
        var page = await _client.GetFromJsonAsync<PagedResponse<BookDto>>("/api/v1/books?sort=-year&pageSize=100");

        var years = page!.Items.Select(b => b.Year).ToList();
        Assert.Equal(years.OrderByDescending(y => y), years);
        Assert.Equal(2020, years[0]);
    }

    [Fact]
    public async Task List_SortsByTitle_AndSearchesOnServer()
    {
        var page = await _client.GetFromJsonAsync<PagedResponse<BookDto>>("/api/v1/books?sort=title&search=clean");

        Assert.Equal(["Clean Architecture", "Clean Code"], page!.Items.Select(b => b.Title));
    }

    [Fact]
    public async Task List_UnknownSort_Returns400()
    {
        var response = await _client.GetAsync("/api/v1/books?sort=price");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("Sort", problem!.Errors.Keys);
    }

    [Fact]
    public async Task Cors_AllowsWebOriginOnly()
    {
        async Task<string?> Preflight(string origin)
        {
            using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/books");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "POST");
            var response = await _client.SendAsync(request);
            return response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;
        }

        Assert.Equal("http://localhost:5090", await Preflight("http://localhost:5090"));
        Assert.Null(await Preflight("http://evil.example"));
    }
}
