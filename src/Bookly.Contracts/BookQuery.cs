using System.Text.Json.Serialization;

namespace Bookly.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<BookSort>))]
public enum BookSort
{
    Newest,
    Title,
    Author,
    Rating,
}

public sealed record BookQuery
{
    public const int MaxPageSize = 100;

    public string? Search { get; init; }
    public ReadingStatus? Status { get; init; }
    public bool LentOnly { get; init; }
    public bool PublishedOnly { get; init; }
    /// <summary>Gelesen, aber noch nicht bewertet.</summary>
    public bool UnratedOnly { get; init; }
    public BookSort Sort { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; } = 24;
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount);
