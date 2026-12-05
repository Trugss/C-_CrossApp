using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Errors;
using Contracts;
using Core.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Api.Tests;

public sealed class ProblemDetailsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GetMissing_Returns404ProblemDetails_WithIdInDetail()
    {
        var response = await _client.GetAsync("/api/v1/books/ffffffff");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement;
        Assert.Equal(404, root.GetProperty("status").GetInt32());
        Assert.Equal("Книгу не знайдено.", root.GetProperty("title").GetString());
        Assert.Equal("Id ffffffff", root.GetProperty("detail").GetString());
        Assert.Equal("/api/v1/books/ffffffff", root.GetProperty("instance").GetString());
        Assert.True(root.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Errors400And404_ShareTheSameProblemShape()
    {
        var notFound = await _client.PutAsJsonAsync("/api/v1/books/ffffffff",
            new SaveBookRequest("978-966-03-9999-9", "Тіні забутих предків", "Михайло Коцюбинський", 2012, 2));
        var invalid = await _client.PostAsJsonAsync("/api/v1/books", new SaveBookRequest("", "", "", 1, 0));

        foreach (var response in new[] { notFound, invalid })
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            foreach (var field in new[] { "type", "title", "status", "instance", "traceId" })
                Assert.True(body.RootElement.TryGetProperty(field, out _), $"{(int)response.StatusCode}: немає поля {field}");
        }

        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Json_UsesCamelCasePropertyNames()
    {
        var text = await _client.GetStringAsync("/api/v1/books?pageSize=1");

        using var body = JsonDocument.Parse(text);
        Assert.True(body.RootElement.TryGetProperty("items", out var items));
        Assert.True(body.RootElement.TryGetProperty("pageSize", out _));
        var first = items[0];
        Assert.True(first.TryGetProperty("isbn", out _));
        Assert.False(first.TryGetProperty("Isbn", out _));
    }

    [Fact]
    public async Task OldUnversionedRoute_Returns404Problem()
    {
        var response = await _client.GetAsync("/api/books");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task DomainInvariantViolation_IsTranslatedTo400ValidationProblem()
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();
        var handler = new DomainExceptionHandler(services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<DomainExceptionHandler>.Instance);
        var exception = Assert.ThrowsAny<ArgumentException>(() => Book.Create("b1", "978-1", "Назва", "Автор", 1000, 1));

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var problem = await JsonSerializer.DeserializeAsync<ValidationProblemDetails>(context.Response.Body, WebJson);
        Assert.Contains("Year", problem!.Errors.Keys);
        Assert.DoesNotContain("Parameter", problem.Errors["Year"][0]);
    }

    [Fact]
    public async Task UnrelatedArgumentException_IsNotHandledAsDomainError()
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var handler = new DomainExceptionHandler(services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<DomainExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(new DefaultHttpContext { RequestServices = services },
            new ArgumentException("зовнішня помилка"), CancellationToken.None);

        Assert.False(handled);
    }
}

public sealed class ProductionErrorTests : IClassFixture<ProductionApiFactory>
{
    private readonly HttpClient _client;

    public ProductionErrorTests(ProductionApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Production_InvalidJson_Returns400Problem_WithoutStackTrace()
    {
        var response = await _client.PostAsync("/api/v1/books",
            new StringContent("{ не json", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("   at ", text);
        Assert.DoesNotContain("Exception", text);
    }

    [Fact]
    public async Task Production_DevOnlyEndpointsAreNotMapped()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync("/dev/fail", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/openapi/v1.json")).StatusCode);
    }
}
