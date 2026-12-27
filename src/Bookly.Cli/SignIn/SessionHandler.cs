using System.Net;
using System.Net.Http.Headers;
using Bookly.Client;

namespace Bookly.Cli.SignIn;

/// <summary>Adds the access token to every request and renews it when it runs out.</summary>
internal sealed class SessionHandler(SessionStore sessions, HttpMessageHandler transport) : DelegatingHandler(transport)
{
    private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(1);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var token = LoadToken();
        if (token.ExpiresAt - RenewBefore <= DateTimeOffset.UtcNow)
            token = await RenewAsync(token, ct);

        // Buffer the body, so that the request can be repeated.
        if (request.Content is not null)
            await request.Content.LoadIntoBufferAsync(ct);

        var response = await SendAsync(request, token, ct);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;

        // Rejected before it reached Bookly, so even a POST can be repeated safely.
        response.Dispose();
        return await SendAsync(request, await RenewAsync(token, ct), ct);
    }

    private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, SessionToken token, CancellationToken ct)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return base.SendAsync(request, ct);
    }

    private SessionToken LoadToken() => sessions.Load()?.Token ?? throw NotSignedIn("Nicht angemeldet.");

    private async Task<SessionToken> RenewAsync(SessionToken rejected, CancellationToken ct)
    {
        using var _ = await sessions.LockAsync(ct);

        // Another process may have been faster.
        var current = LoadToken();
        if (current.AccessToken != rejected.AccessToken)
            return current;
        if (current.RefreshToken is null)
            throw NotSignedIn("Die Anmeldung ist abgelaufen.");

        using var request = new HttpRequestMessage(HttpMethod.Post, current.TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = current.RefreshToken,
                ["client_id"] = current.ClientId,
                ["resource"] = current.Resource,
            }),
        };
        using var response = await base.SendAsync(request, ct);
        if ((int)response.StatusCode is 400 or 401)
            throw NotSignedIn("Die Anmeldung ist abgelaufen.");

        var renewed = await TokenResponse.ReadAsync(response, ct);
        var token = current with
        {
            AccessToken = renewed.AccessToken,
            RefreshToken = renewed.RefreshToken ?? current.RefreshToken,
            ExpiresAt = renewed.ExpiresAt,
        };
        sessions.Save(sessions.Load()! with { Token = token });
        return token;
    }

    private static BooklyApiException NotSignedIn(string message) => new(BooklyApiError.NotSignedIn, message);
}
