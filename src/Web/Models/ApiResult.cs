namespace Web.Models;

public sealed record ApiResult(bool Ok, string? Message = null, IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public static readonly ApiResult Success = new(true);
}
