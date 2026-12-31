using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bookly.Contracts;
using Bookly.Ui.Security;
using Microsoft.AspNetCore.WebUtilities;
using Polly;

namespace Bookly.Ui.Services;

/// <summary>Result of an API call that a page can show without handling exceptions.</summary>
public sealed record ApiResult<T>
{
    public T? Value { get; init; }
    public HttpStatusCode? StatusCode { get; init; }
    public string? Error { get; init; }
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; init; } = new Dictionary<string, string[]>();
    public bool IsSuccess => Error is null;
}

public sealed partial class LibraryClient
{
    private const string Books = "api/library/books";

    private readonly HttpClient _http;
    private readonly ILogger<LibraryClient> _logger;
    private readonly WelcomeTour _tour;

    public LibraryClient(HttpClient http, Visitor visitor, WelcomeTour tour, ILogger<LibraryClient> logger)
    {
        visitor.AddTo(http);
        (_http, _tour, _logger) = (http, tour, logger);
    }

    public Task<ApiResult<PagedResult<BookDto>>> ListAsync(BookQuery query, CancellationToken ct = default)
    {
        if (SamplePage(TourSamples.Library, _tour.Step is not null) is { } samples)
            return Task.FromResult(samples);

        var parameters = new Dictionary<string, string?>
        {
            ["search"] = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search,
            ["status"] = query.Status?.ToString(),
            ["lentOnly"] = query.LentOnly ? "true" : null,
            ["publishedOnly"] = query.PublishedOnly ? "true" : null,
            ["unratedOnly"] = query.UnratedOnly ? "true" : null,
            ["sort"] = query.Sort.ToString(),
            ["skip"] = query.Skip.ToString(),
            ["take"] = query.Take.ToString(),
        };
        return SendAsync<PagedResult<BookDto>>(
            HttpMethod.Get, QueryHelpers.AddQueryString(Books, parameters.Where(p => p.Value is not null)), null, ct);
    }

    public Task<ApiResult<BookDto>> GetAsync(int id, CancellationToken ct = default) =>
        _tour.Step is not null
            ? Task.FromResult(Sample(TourSamples.Library.FirstOrDefault(b => b.Id == id)))
            : SendAsync<BookDto>(HttpMethod.Get, $"{Books}/{id}", null, ct);

    /// <summary>Null if there is no cover; the page then shows the title instead.</summary>
    public async Task<(byte[] Content, string ContentType)?> GetCoverAsync(int id, CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync($"{Books}/{id}/cover", ct);
            return response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType is { } contentType
                ? (await response.Content.ReadAsByteArrayAsync(ct), contentType)
                : null;
        }
        catch (Exception ex) when (
            ex is HttpRequestException or ExecutionRejectedException
            || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            _logger.LogWarning(ex, "Cover of book {Id} could not be loaded", id);
            return null;
        }
    }

    public Task<ApiResult<BookDto>> ScanAsync(string isbn, ReadingStatus status, CancellationToken ct = default) =>
        SendAsync<BookDto>(HttpMethod.Post, "api/library/isbn-scan", new IsbnScanRequest { Isbn = isbn, Status = status }, ct);

    public Task<ApiResult<BookDto>> AddAsync(AddBookManuallyRequest request, CancellationToken ct = default) =>
        SendAsync<BookDto>(HttpMethod.Post, Books, request, ct);

    public Task<ApiResult<BookDto>> UpdateAsync(int id, BookInput input, CancellationToken ct = default) =>
        SendAsync<BookDto>(HttpMethod.Put, $"{Books}/{id}", input, ct);

    public Task<ApiResult<BookDto>> RateAsync(int id, int? rating, CancellationToken ct = default) =>
        SendAsync<BookDto>(HttpMethod.Put, $"{Books}/{id}/rating", new RatingInput { Rating = rating }, ct);

    public Task<ApiResult<TasteDto>> GetTasteAsync(CancellationToken ct = default) =>
        SendAsync<TasteDto>(HttpMethod.Get, "api/library/taste", null, ct);

    public Task<ApiResult<object>> DeleteAsync(int id, CancellationToken ct = default) =>
        SendAsync<object>(HttpMethod.Delete, $"{Books}/{id}", null, ct);

    public Task<ApiResult<LibraryStatsDto>> GetStatsAsync(CancellationToken ct = default) =>
        SendAsync<LibraryStatsDto>(HttpMethod.Get, "api/library/stats", null, ct);

    public Task<ApiResult<LibraryExport>> ExportAsync(CancellationToken ct = default) =>
        SendAsync<LibraryExport>(HttpMethod.Get, "api/library/export", null, ct);

    public Task<ApiResult<ImportResult>> ImportAsync(LibraryExport export, CancellationToken ct = default) =>
        SendAsync<ImportResult>(HttpMethod.Post, "api/library/import", export, ct);

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string url, object? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);
            if (body is not null)
                request.Content = JsonContent.Create(body, body.GetType());

            using var response = await _http.SendAsync(request, ct);

            if (response.StatusCode == HttpStatusCode.NoContent)
                return new ApiResult<T> { StatusCode = response.StatusCode };

            if (response.IsSuccessStatusCode)
            {
                return new ApiResult<T>
                {
                    StatusCode = response.StatusCode,
                    Value = await response.Content.ReadFromJsonAsync<T>(ct),
                };
            }

            var result = await ReadProblemAsync<T>(response, ct);
            return result.StatusCode == HttpStatusCode.NotFound && IsAboutPeople(url)
                ? result with { Error = "Dieser Benutzer ist nicht (mehr) zu finden." }
                : result;
        }
        catch (Exception ex) when (
            ex is HttpRequestException or JsonException or ExecutionRejectedException
            || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            _logger.LogError(ex, "API call {Method} {Url} failed", method, url);
            return new ApiResult<T> { Error = "Die Bibliothek ist gerade nicht erreichbar. Bitte gleich noch einmal versuchen." };
        }
    }

    private static async Task<ApiResult<T>> ReadProblemAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        Problem? problem = null;
        if (response.Content.Headers.ContentType?.MediaType is "application/problem+json" or "application/json")
            problem = await response.Content.ReadFromJsonAsync<Problem>(ct);

        var fieldErrors = problem?.Errors ?? [];
        return new ApiResult<T>
        {
            StatusCode = response.StatusCode,
            FieldErrors = fieldErrors,
            Error = fieldErrors.Values.SelectMany(e => e).FirstOrDefault()
                ?? response.StatusCode switch
                {
                    HttpStatusCode.NotFound => problem?.Detail ?? "Dieses Buch gibt es nicht (mehr).",
                    HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests when problem?.Detail is { } detail => detail,
                    _ => "Das hat leider nicht geklappt. Bitte noch einmal versuchen.",
                },
        };
    }

    private sealed record Problem(string? Detail, Dictionary<string, string[]>? Errors);
}
