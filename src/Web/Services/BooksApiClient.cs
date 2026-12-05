using System.Net;
using System.Net.Http.Json;
using Contracts;
using Web.Models;

namespace Web.Services;

public sealed class BooksApiClient(HttpClient http)
{
    public const string Unavailable = "Api недоступний. Перевірте, чи запущено src/Api.";
    public const string ValidationFailed = "Дані не пройшли перевірку.";

    public async Task<PagedResponse<BookDto>> ListAsync(BookQuery query, CancellationToken ct = default) =>
        await http.GetFromJsonAsync<PagedResponse<BookDto>>(ListUrl(query), ct)
        ?? new PagedResponse<BookDto>([], 0, query.Page, query.PageSize);

    public async Task<BookDto?> FindAsync(string id, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/books/{Uri.EscapeDataString(id)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<BookDto>(ct);
    }

    public Task<ApiResult> CreateAsync(SaveBookRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/books", request, ct);

    public Task<ApiResult> UpdateAsync(string id, SaveBookRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/books/{Uri.EscapeDataString(id)}", request, ct);

    public Task<ApiResult> DeleteAsync(string id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"api/books/{Uri.EscapeDataString(id)}", null, ct);

    public static string ListUrl(BookQuery query)
    {
        var parts = new List<string>
        {
            $"page={query.Page}",
            $"pageSize={query.PageSize}",
            $"sort={Uri.EscapeDataString(query.Sort)}"
        };

        if (!string.IsNullOrWhiteSpace(query.Author))
            parts.Add($"author={Uri.EscapeDataString(query.Author.Trim())}");

        if (!string.IsNullOrWhiteSpace(query.Search))
            parts.Add($"search={Uri.EscapeDataString(query.Search.Trim())}");

        return "api/books?" + string.Join('&', parts);
    }

    public static string Describe(HttpRequestException ex) =>
        ex.StatusCode is { } status ? $"Сервер повернув {(int)status}." : Unavailable;

    private async Task<ApiResult> SendAsync(HttpMethod method, string url, SaveBookRequest? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);
            if (body is not null)
                request.Content = JsonContent.Create(body);

            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
                return ApiResult.Success;

            var problem = await ReadProblemAsync(response, ct);
            return response.StatusCode switch
            {
                HttpStatusCode.NotFound => new ApiResult(false, "Запис не знайдено, можливо, його вже видалили."),
                HttpStatusCode.BadRequest => new ApiResult(false, problem?.Errors is { Count: > 0 } ? ValidationFailed : problem?.Detail ?? ValidationFailed,
                    problem?.Errors),
                HttpStatusCode.Conflict => new ApiResult(false, problem?.Detail ?? "Конфлікт з бізнес-правилом."),
                _ => new ApiResult(false, $"Сервер повернув {(int)response.StatusCode}.")
            };
        }
        catch (HttpRequestException ex)
        {
            return new ApiResult(false, Describe(ex));
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return new ApiResult(false, "Api не відповів вчасно.");
        }
    }

    private static async Task<ProblemResponse?> ReadProblemAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemResponse>(ct);
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or NotSupportedException)
        {
            return null;
        }
    }
}
