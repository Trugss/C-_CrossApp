using System.Net;
using Contracts;
using Web.Models;
using Web.Services;

namespace Web.Tests;

public sealed class BooksApiClientTests
{
    private static BooksApiClient Client(StubHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") });

    private static readonly SaveBookRequest Request = new("978-966-03-0101-5", "Захар Беркут", "Іван Франко", 2021, 3);

    [Fact]
    public void ListUrl_EscapesFilters_AndPassesSortAndPaging()
    {
        var url = BooksApiClient.ListUrl(new BookQuery(" франко ", null, "-year", 2, 5));

        Assert.Equal("api/v1/books?page=2&pageSize=5&sort=-year&author=%D1%84%D1%80%D0%B0%D0%BD%D0%BA%D0%BE", url);
    }

    [Fact]
    public async Task ListAsync_ReadsPagedResponse()
    {
        var handler = new StubHandler(_ => StubHandler.Json(HttpStatusCode.OK,
            """{"items":[{"id":"a1","isbn":"978-1","title":"Кобзар","author":"Тарас Шевченко","year":2019,"copies":4}],"total":1,"page":1,"pageSize":10}"""));

        var page = await Client(handler).ListAsync(new BookQuery());

        Assert.Equal("Кобзар", Assert.Single(page.Items).Title);
        Assert.Equal(1, page.Total);
    }

    [Fact]
    public async Task FindAsync_404_ReturnsNull()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.Null(await Client(handler).FindAsync("ffffffff"));
    }

    [Fact]
    public async Task CreateAsync_400_ReturnsFieldErrors()
    {
        var handler = new StubHandler(_ => StubHandler.Json(HttpStatusCode.BadRequest,
            """{"title":"One or more validation errors occurred.","status":400,"errors":{"Isbn":["ISBN має містити 10 або 13 цифр."],"Year":["Рік видання має бути від 1450 до 2026."]}}"""));

        var result = await Client(handler).CreateAsync(Request);

        Assert.False(result.Ok);
        Assert.Equal(BooksApiClient.ValidationFailed, result.Message);
        Assert.Equal(["Isbn", "Year"], result.Errors!.Keys.Order());
    }

    [Fact]
    public async Task UpdateAsync_409_ReturnsDetail_AndUsesPut()
    {
        var handler = new StubHandler(_ => StubHandler.Json(HttpStatusCode.Conflict,
            """{"title":"Конфлікт з бізнес-правилом.","status":409,"detail":"Книга з ISBN 978-966-03-0101-5 уже є в каталозі"}"""));

        var result = await Client(handler).UpdateAsync("b1", Request);

        Assert.False(result.Ok);
        Assert.Contains("уже є в каталозі", result.Message);
        Assert.Equal(HttpMethod.Put, handler.Requests.Single().Method);
        Assert.Equal("/api/v1/books/b1", handler.Requests.Single().RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task DeleteAsync_404_ReturnsNotFoundMessage()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var result = await Client(handler).DeleteAsync("ffffffff");

        Assert.False(result.Ok);
        Assert.Contains("не знайдено", result.Message);
    }

    [Fact]
    public async Task ApiDown_ReturnsUnavailableMessage_AndListThrowsHttpRequestException()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException("Connection refused"));
        var client = Client(handler);

        Assert.Equal(BooksApiClient.Unavailable, (await client.CreateAsync(Request)).Message);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => client.ListAsync(new BookQuery()));
        Assert.Equal(BooksApiClient.Unavailable, BooksApiClient.Describe(ex));
    }

    [Fact]
    public async Task CancelledToken_StopsRequest()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client(handler).ListAsync(new BookQuery(), cts.Token));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void WebProject_DoesNotReferenceInfrastructureOrCore()
    {
        var references = typeof(BooksApiClient).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

        Assert.Contains("Contracts", references);
        Assert.DoesNotContain("Infrastructure", references);
        Assert.DoesNotContain("Core", references);
    }
}
