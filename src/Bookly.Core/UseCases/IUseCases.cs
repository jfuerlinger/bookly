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

/// <summary>Legt das Buch an, das jemand bei Amazon geteilt hat.</summary>
public interface IAddBookFromAmazonUseCase
{
    /// <param name="link">Link oder geteilter Text, in dem er vorkommt.</param>
    Task<AddBookResult> ExecuteAsync(
        string? link, ReadingStatus status = ReadingStatus.Unread, CancellationToken cancellationToken = default);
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

/// <summary>Vergibt Sterne oder nimmt sie zurück, alles andere am Buch bleibt.</summary>
public interface IRateBookUseCase
{
    Task<UseCaseResult<BookDto>> ExecuteAsync(int id, RatingInput input, CancellationToken cancellationToken = default);
}

/// <summary>Leitet aus den eigenen Bewertungen ab, welche Genres und Autoren gefallen.</summary>
public interface IGetTasteUseCase
{
    Task<TasteDto> ExecuteAsync(CancellationToken cancellationToken = default);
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
/// Prüft nicht, wem das Buch gehört; Anfragen von Benutzern gehen über <see cref="IGetCoverUseCase"/>.
/// </summary>
public interface ILoadCoverUseCase
{
    Task<CoverFile?> ExecuteAsync(int bookId, CancellationToken cancellationToken = default);
}

/// <summary>Liefert das Cover eines Buchs, das der Benutzer sehen darf.</summary>
public interface IGetCoverUseCase
{
    Task<CoverFile?> ExecuteAsync(int bookId, CancellationToken cancellationToken = default);
}

/// <summary>Holt Cover für alle Bücher, die noch keines gespeichert haben.</summary>
public interface IFillMissingCoversUseCase
{
    /// <returns>Anzahl der neu gespeicherten Cover.</returns>
    Task<int> ExecuteAsync(CancellationToken cancellationToken = default);
}

/// <summary>Holt Genres aus den Katalogen für alle Bücher mit ISBN, die noch keine haben.</summary>
public interface IFillMissingGenresUseCase
{
    /// <returns>Anzahl der ergänzten Bücher.</returns>
    Task<int> ExecuteAsync(CancellationToken cancellationToken = default);
}

public readonly record struct SignedInUser(int Id, bool IsSuspended);

/// <summary>Findet das Konto zur geprüften E-Mail-Adresse und legt es beim ersten Mal an.</summary>
public interface ISignInUseCase
{
    /// <param name="createIfMissing">Darf ein neues Konto entstehen?</param>
    /// <returns>Null bei einer ungültigen Adresse oder wenn es kein Konto gibt und keines entstehen darf.</returns>
    Task<SignedInUser?> ExecuteAsync(string? email, bool createIfMissing = true, CancellationToken cancellationToken = default);
}

/// <summary>Löscht das eigene Konto mit allem, was dazugehört.</summary>
public interface IDeleteAccountUseCase
{
    /// <returns>E-Mail-Adresse des gelöschten Kontos.</returns>
    Task<string> ExecuteAsync(CancellationToken cancellationToken = default);
}

/// <summary>Gibt der Bibliothek aus der Zeit vor den Benutzern ihren Besitzer.</summary>
public interface IAssignFirstOwnerUseCase
{
    Task ExecuteAsync(string? email, CancellationToken cancellationToken = default);
}
