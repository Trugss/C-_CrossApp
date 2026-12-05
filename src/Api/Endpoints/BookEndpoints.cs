using Api.Contracts;
using Api.Validation;
using Contracts;
using Core.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

public static class BookEndpoints
{
    public static void MapBooks(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/books").WithTags("Books");

        group.MapGet("/", async ([AsParameters] BookListQuery query, AsyncCatalogService catalog, CancellationToken ct) =>
                TypedResults.Ok((await catalog.FindAsync(query.Author, query.Search, query.Page, query.PageSize, query.Sort, ct)).ToResponse()))
            .Validate<BookListQuery>()
            .WithName("ListBooks")
            .WithSummary("Список книг з фільтром за автором, пошуком, сортуванням і пагінацією");

        group.MapGet("/{id}", async Task<Results<Ok<BookDto>, ProblemHttpResult>> (string id, AsyncCatalogService catalog, CancellationToken ct) =>
                await catalog.GetAsync(id, ct) is { } found
                    ? TypedResults.Ok(found.ToDto())
                    : NotFound(id))
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetBook")
            .WithSummary("Книга за id");

        group.MapPost("/", async Task<Created<BookDto>> (SaveBookRequest request, AsyncCatalogService catalog, CancellationToken ct) =>
            {
                var created = await catalog.CreateAsync(request.Isbn, request.Title, request.Author, request.Year, request.Copies, ct);
                return TypedResults.Created($"/api/v1/books/{created.Id}", created.ToDto());
            })
            .Validate<SaveBookRequest>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateBook")
            .WithSummary("Додати книгу");

        group.MapPut("/{id}", async Task<Results<Ok<BookDto>, ProblemHttpResult>> (string id, SaveBookRequest request,
                    AsyncCatalogService catalog, CancellationToken ct) =>
                await catalog.ReplaceAsync(id, request.Isbn, request.Title, request.Author, request.Year, request.Copies, ct) is { } replaced
                    ? TypedResults.Ok(replaced.ToDto())
                    : NotFound(id))
            .Validate<SaveBookRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ReplaceBook")
            .WithSummary("Повністю замінити книгу");

        group.MapDelete("/{id}", async Task<Results<NoContent, ProblemHttpResult>> (string id, AsyncCatalogService catalog, CancellationToken ct) =>
                await catalog.DeleteAsync(id, ct)
                    ? TypedResults.NoContent()
                    : NotFound(id))
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("DeleteBook")
            .WithSummary("Видалити книгу");
    }

    private static ProblemHttpResult NotFound(string id) =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Книгу не знайдено.", detail: $"Id {id}",
            type: "https://tools.ietf.org/html/rfc9110#section-15.5.5");
}
