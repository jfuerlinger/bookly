using Bookly.Core.Models;

namespace Bookly.Core.Services;

public interface IBookMetadataProvider
{
    string SourceName { get; }

    /// <summary>True if this provider is to be asked before all others for this ISBN.</summary>
    bool KnowsBest(string isbn) => false;

    Task<BookMetadata?> LookupAsync(string isbn, CancellationToken cancellationToken = default);
}
