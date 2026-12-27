using System.Security.Cryptography;
using System.Text;

namespace Bookly.Contracts;

public sealed record BookDto
{
    public int Id { get; init; }
    public string? Isbn10 { get; init; }
    public string? Isbn13 { get; init; }
    /// <summary>ISBN-13 ohne Trennzeichen; null bei Büchern ohne ISBN.</summary>
    public string? NormalizedIsbn { get; init; }
    public required string Title { get; init; }
    public string? Subtitle { get; init; }
    public List<string> Authors { get; init; } = [];
    public string? Publisher { get; init; }
    public DateOnly? PublishedOn { get; init; }
    public string? Language { get; init; }
    public int? PageCount { get; init; }
    public string? Description { get; init; }
    public string? CoverSmallUrl { get; init; }
    public string? CoverMediumUrl { get; init; }
    public string? CoverLargeUrl { get; init; }

    /// <summary>
    /// Adresse des gespeicherten Covers in Bookly selbst, null ohne Cover. Die Version ändert sich mit
    /// dem Bild, daher darf ein Browser es unbegrenzt behalten.
    /// </summary>
    public string? CoverPath => (CoverLargeUrl ?? CoverMediumUrl ?? CoverSmallUrl) is { } source
        ? $"/covers/{Id}?v={Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source)))[..12]}"
        : null;

    public required string MetadataSource { get; init; }
    public ReadingStatus Status { get; init; }
    public int? Rating { get; init; }
    public string? Notes { get; init; }
    public DateOnly? StartedOn { get; init; }
    public DateOnly? FinishedOn { get; init; }
    public string? LentTo { get; init; }
    public DateOnly? LentOn { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime UpdatedAtUtc { get; init; }
}
