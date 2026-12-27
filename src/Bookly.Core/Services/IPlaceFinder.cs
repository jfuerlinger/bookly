using Bookly.Contracts;

namespace Bookly.Core.Services;

public interface IPlaceFinder
{
    /// <summary>Finds places by name or postal code. Throws <see cref="HttpRequestException"/> when the service is down.</summary>
    Task<IReadOnlyList<PlaceDto>> FindAsync(string search, CancellationToken cancellationToken = default);
}
