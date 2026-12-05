using Contracts;

namespace Web.Models;

public sealed record BookQuery(string? Author = null, string? Search = null, string Sort = BookSort.Default, int Page = 1, int PageSize = 10);
