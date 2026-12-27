using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Bookly.Api.Security;

public sealed class ApiKeyOptions
{
    public const string SectionName = "InternalApi";
    public const string HeaderName = "X-Bookly-Key";

    /// <summary>Gemeinsames Geheimnis von UI und API. Nur in Development darf es fehlen.</summary>
    public string? Key { get; set; }
}

/// <summary>
/// The API sits in a private container network behind the UI. The shared key makes sure
/// that no other container on the host can read or change the library.
/// </summary>
internal sealed class ApiKeyMiddleware(RequestDelegate next, IOptions<ApiKeyOptions> options)
{
    private readonly byte[]? _expected =
        string.IsNullOrEmpty(options.Value.Key) ? null : Hash(options.Value.Key);

    public Task InvokeAsync(HttpContext context)
    {
        if (_expected is null || !context.Request.Path.StartsWithSegments("/api") || HasValidKey(context.Request))
            return next(context);

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    private bool HasValidKey(HttpRequest request) =>
        request.Headers.TryGetValue(ApiKeyOptions.HeaderName, out var key)
        && CryptographicOperations.FixedTimeEquals(Hash(key.ToString()), _expected);

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}

internal static class ApiKeyExtensions
{
    private const int MinKeyLength = 32;

    public static void AddApiKey(this WebApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();
        builder.Services.AddOptions<ApiKeyOptions>()
            .BindConfiguration(ApiKeyOptions.SectionName)
            .Validate(
                o => (development && string.IsNullOrEmpty(o.Key)) || o.Key?.Length >= MinKeyLength,
                $"{ApiKeyOptions.SectionName}:Key fehlt oder ist kürzer als {MinKeyLength} Zeichen.")
            .ValidateOnStart();
    }
}
