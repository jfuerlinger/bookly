using Bookly.Contracts;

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
