using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Bookly.Contracts;

namespace Bookly.Core.Services;

/// <summary>
/// Place search of Open-Meteo, based on GeoNames, without a key. Only the typed text goes there,
/// nothing about the user.
/// </summary>
public sealed class OpenMeteoPlaceFinder(HttpClient http) : IPlaceFinder
{
    public async Task<IReadOnlyList<PlaceDto>> FindAsync(string search, CancellationToken cancellationToken = default)
    {
        var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(search)}&count=8&language=de&format=json";
        try
        {
            var answer = await http.GetFromJsonAsync<Answer>(url, cancellationToken);
            return [.. (answer?.Results ?? []).Select(r => new PlaceDto(r.Name, r.Region, r.Country, r.Latitude, r.Longitude))];
        }
        catch (JsonException ex)
        {
            throw new HttpRequestException("The place search returned no valid answer.", ex);
        }
    }

    private sealed record Answer(List<Result>? Results);

    private sealed record Result(
        string Name, [property: JsonPropertyName("admin1")] string? Region, string? Country, double Latitude, double Longitude);
}
