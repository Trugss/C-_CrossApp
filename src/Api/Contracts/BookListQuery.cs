namespace Api.Contracts;

public sealed record BookListQuery(string? Author, string? Search, string? Sort, int Page = 1, int PageSize = 20);
