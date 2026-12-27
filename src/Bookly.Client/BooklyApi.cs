using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Bookly.Client;

public sealed record ImageFile(byte[] Content, string ContentType);

/// <summary>The HTTP API under /api/library; the client's BaseAddress is the server.</summary>
public sealed class BooklyApi(HttpClient http)
{
    private const string Root = "api/library/";

    public Task<T> GetAsync<T>(string path, CancellationToken ct) => SendAsync<T>(HttpMethod.Get, path, null, ct);

    public Task<T> PostAsync<T>(string path, object body, CancellationToken ct) =>
        SendAsync<T>(HttpMethod.Post, path, body, ct);

    public Task<T> PutAsync<T>(string path, object body, CancellationToken ct) =>
        SendAsync<T>(HttpMethod.Put, path, body, ct);

    public async Task<ImageFile> GetImageAsync(string path, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Get, path, null, ct);
        var contentType = response.Content.Headers.ContentType?.MediaType;
        return contentType?.StartsWith("image/", StringComparison.Ordinal) == true
            ? new ImageFile(await response.Content.ReadAsByteArrayAsync(ct), contentType)
            : throw NotBookly();
    }

    public async Task DeleteAsync(string path, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Delete, path, null, ct);
    }

    /// <summary>Also tells whether the server created something (201) or already had it (200).</summary>
    public async Task<(T Value, bool Created)> PostOrFindAsync<T>(string path, object body, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Post, path, body, ct);
        return (await ReadAsync<T>(response, ct), response.StatusCode == HttpStatusCode.Created);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var response = await SendAsync(method, path, body, ct);
        return await ReadAsync<T>(response, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, Root + path);
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType(), options: BooklyJson.Options);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (Exception ex) when (
            ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new BooklyApiException(
                BooklyApiError.Unavailable, $"Bookly ist unter {http.BaseAddress} nicht erreichbar: {ex.Message}", ex);
        }

        if (response.IsSuccessStatusCode)
            return response;

        using (response)
            throw await ToExceptionAsync(response, ct);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(BooklyJson.Options, ct)
                ?? throw new JsonException("Leere Antwort.");
        }
        catch (JsonException ex)
        {
            throw NotBookly(ex);
        }
    }

    private static BooklyApiException NotBookly(Exception? inner = null) =>
        new(BooklyApiError.Unavailable, "Der Server hat nicht wie Bookly geantwortet. Stimmt die Adresse?", inner);

    private static async Task<BooklyApiException> ToExceptionAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var problem = await ReadProblemAsync(response, ct);
        // A login page in front of the server answers with a redirect. Bookly itself explains a refusal,
        // for example of a suspended account, and signing in again would not help then.
        if ((int)response.StatusCode is 401 or (>= 300 and < 400)
            || (response.StatusCode == HttpStatusCode.Forbidden && problem?.Detail is null))
            return new BooklyApiException(BooklyApiError.NotSignedIn, "Nicht angemeldet.");

        if ((int)response.StatusCode >= 500)
        {
            return new BooklyApiException(
                BooklyApiError.Unavailable, $"Der Server meldet einen Fehler ({(int)response.StatusCode}).");
        }

        var message = problem?.Errors is { Count: > 0 } errors
            ? string.Join(" ", errors.Select(e => $"{e.Key}: {string.Join(" ", e.Value)}"))
            : problem?.Detail
                ?? (response.StatusCode == HttpStatusCode.NotFound
                    ? "Diesen Eintrag gibt es nicht."
                    : $"Der Server hat die Anfrage abgelehnt ({(int)response.StatusCode}).");
        return new BooklyApiException(BooklyApiError.Rejected, message);
    }

    private static async Task<Problem?> ReadProblemAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.Content.Headers.ContentType?.MediaType is not ("application/problem+json" or "application/json"))
            return null;
        try
        {
            return await response.Content.ReadFromJsonAsync<Problem>(BooklyJson.Options, ct);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record Problem(string? Detail, Dictionary<string, string[]>? Errors);
}
