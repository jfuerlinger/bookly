namespace Bookly.Contracts;

/// <summary>Vollständiger, wieder importierbarer Stand der Bibliothek.</summary>
public sealed record LibraryExport
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;
    public DateTime ExportedAtUtc { get; init; }
    public List<BookDto> Books { get; init; } = [];
}

public sealed record ImportResult(int Imported, int Skipped, int Invalid);
