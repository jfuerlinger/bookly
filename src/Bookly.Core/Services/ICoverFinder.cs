using Bookly.Core.Models;

namespace Bookly.Core.Services;

/// <summary>What is known about a book whose cover is wanted.</summary>
public sealed record CoverQuery(string? Isbn, string Title, IReadOnlyList<string> Authors);

/// <summary>
/// Source that is only asked for a cover, after the catalogs had none. A new source is registered in
/// <see cref="BooklyCoreServiceCollectionExtensions"/>; its image host has to be added to <see cref="CoverDownloader"/>.
/// </summary>
public interface ICoverFinder
{
    string SourceName { get; }

    /// <summary>Null means "no cover there"; a source that cannot answer throws.</summary>
    Task<BookCover?> FindAsync(CoverQuery query, CancellationToken cancellationToken = default);
}
