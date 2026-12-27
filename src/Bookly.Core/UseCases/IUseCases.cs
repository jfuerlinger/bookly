using Bookly.Contracts;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

/// <summary>Legt ein Buch anhand der ISBN an und holt die Metadaten von externen Quellen.</summary>
public interface IAddBookUseCase
{
    Task<AddBookResult> ExecuteAsync(
        string isbn,
        string? titleOverride = null,
        IEnumerable<string>? authorOverrides = null,
        ReadingStatus status = ReadingStatus.Unread,
        CancellationToken cancellationToken = default);
}

public interface IAddBookManuallyUseCase
{
    Task<UseCaseResult<BookDto>> ExecuteAsync(AddBookManuallyRequest request, CancellationToken cancellationToken = default);
}

public interface IListBooksUseCase
{
    Task<PagedResult<BookDto>> ExecuteAsync(BookQuery query, CancellationToken cancellationToken = default);
}

public interface IGetBookUseCase
{
    Task<BookDto?> ExecuteAsync(int id, CancellationToken cancellationToken = default);
}

public interface IUpdateBookUseCase
{
    Task<UseCaseResult<BookDto>> ExecuteAsync(int id, BookInput input, CancellationToken cancellationToken = default);
}

public interface IDeleteBookUseCase
{
    Task<bool> ExecuteAsync(int id, CancellationToken cancellationToken = default);
}

public interface IGetLibraryStatsUseCase
{
    Task<LibraryStatsDto> ExecuteAsync(CancellationToken cancellationToken = default);
}

public interface IExportLibraryUseCase
{
    Task<LibraryExport> ExecuteAsync(CancellationToken cancellationToken = default);
}

/// <summary>Ergänzt fehlende Bücher; bereits vorhandene bleiben unverändert.</summary>
public interface IImportLibraryUseCase
{
    Task<UseCaseResult<ImportResult>> ExecuteAsync(LibraryExport export, CancellationToken cancellationToken = default);
}

public interface IListAuthorsUseCase
{
    Task<PagedResult<AuthorDto>> ExecuteAsync(string? search, int skip, int take, CancellationToken cancellationToken = default);
}

public interface IGetAuthorUseCase
{
    Task<AuthorDto?> ExecuteAsync(int id, CancellationToken cancellationToken = default);
}

public interface IAddAuthorUseCase
{
    Task<UseCaseResult<AuthorDto>> ExecuteAsync(AuthorInput input, CancellationToken cancellationToken = default);
}

public interface IUpdateAuthorUseCase
{
    Task<UseCaseResult<AuthorDto>> ExecuteAsync(int id, AuthorInput input, CancellationToken cancellationToken = default);
}

/// <summary>Löscht den Autor und entfernt ihn von seinen Büchern; die Bücher bleiben.</summary>
public interface IDeleteAuthorUseCase
{
    Task<bool> ExecuteAsync(int id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Liefert das Cover aus dem eigenen Bestand. Fehlt es dort, wird es gesucht, geladen und gespeichert.
/// </summary>
public interface ILoadCoverUseCase
{
    Task<CoverFile?> ExecuteAsync(int bookId, CancellationToken cancellationToken = default);
}

/// <summary>Holt Cover für alle Bücher, die noch keines gespeichert haben.</summary>
public interface IFillMissingCoversUseCase
{
    /// <returns>Anzahl der neu gespeicherten Cover.</returns>
    Task<int> ExecuteAsync(CancellationToken cancellationToken = default);
}
