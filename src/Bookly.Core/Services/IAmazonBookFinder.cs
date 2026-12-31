namespace Bookly.Core.Services;

public enum AmazonFindOutcome
{
    Found,
    /// <summary>The text has no link to a product on Amazon.</summary>
    NoProduct,
    /// <summary>A product, but Amazon names no ISBN: an e-book, an audiobook or no book at all.</summary>
    NoIsbn,
    /// <summary>Amazon does not answer, blocks the request or is switched off.</summary>
    Unavailable,
}

public readonly record struct AmazonFind(AmazonFindOutcome Outcome, string? Isbn = null);

/// <summary>Finds out which book somebody shared from Amazon.</summary>
public interface IAmazonBookFinder
{
    Task<AmazonFind> FindAsync(string? text, CancellationToken cancellationToken = default);
}
