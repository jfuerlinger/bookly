using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Bookly.Client;

namespace Bookly.Cli.SignIn;

internal sealed record TokenResponse
{
    private static readonly TimeSpan DefaultLifetime = TimeSpan.FromMinutes(5);

    [JsonPropertyName("access_token")]
    public required string AccessToken { get; init; }

    [JsonPropertyName("refresh_token")]
    public string? RefreshToken { get; init; }

    [JsonPropertyName("expires_in")]
    public int? ExpiresIn { get; init; }

    [JsonIgnore]
    public DateTimeOffset ExpiresAt =>
        DateTimeOffset.UtcNow + (ExpiresIn is { } seconds ? TimeSpan.FromSeconds(seconds) : DefaultLifetime);

    public static async Task<TokenResponse> ReadAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            if (response.IsSuccessStatusCode && await response.Content.ReadFromJsonAsync<TokenResponse>(ct) is { } token)
                return token;
        }
        catch (JsonException)
        {
            // Same message as for any other unusable answer
        }
        throw new BooklyApiException(
            BooklyApiError.Unavailable, $"Der Anmeldedienst hat kein Token ausgestellt ({(int)response.StatusCode}).");
    }
}
