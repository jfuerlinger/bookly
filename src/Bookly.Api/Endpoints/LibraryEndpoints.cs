using Bookly.Api.Security;
using Bookly.Contracts;
using Bookly.Core.UseCases;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Bookly.Api.Endpoints;

public static class LibraryEndpoints
{
    private const long MaxImportBytes = 20 * 1024 * 1024;

    public static RouteGroupBuilder MapLibraryEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/library").WithTags("Library");

        group.MapPost("/isbn-scan", ScanAsync)
            .WithName("IsbnScan")
            .RequireRateLimiting(UserLimiter.Lookup)
            .WithSummary("Buch per ISBN anlegen und Metadaten holen");

        group.MapPost("/amazon-link", AddFromAmazonAsync)
            .WithName("AddFromAmazon")
            .RequireRateLimiting(UserLimiter.Lookup)
            .WithSummary("Buch über einen bei Amazon geteilten Link anlegen");

        group.MapGet("/books", ListAsync)
            .WithName("ListBooks")
            .WithSummary("Bücher suchen, filtern, sortieren und seitenweise abrufen");

        group.MapPost("/books", AddManuallyAsync)
            .WithName("AddBook")
            .WithSummary("Buch von Hand anlegen, ISBN optional");

        group.MapGet("/books/{id:int}", GetAsync)
            .WithName("GetBook")
            .WithSummary("Ein Buch abrufen");

        group.MapGet("/books/{id:int}/cover", GetCoverAsync)
            .WithName("GetCover")
            .WithSummary("Coverbild eines Buchs");

        group.MapPut("/books/{id:int}", UpdateAsync)
            .WithName("UpdateBook")
            .WithSummary("Alle bearbeitbaren Felder eines Buchs ersetzen");

        group.MapPut("/books/{id:int}/rating", async (int id, RatingInput input, IRateBookUseCase useCase, CancellationToken ct) =>
                UseCaseResults.ToResult(await useCase.ExecuteAsync(id, input, ct)))
            .WithName("RateBook")
            .Produces<BookDto>()
            .WithSummary("Buch mit 1 bis 5 Sternen bewerten, ohne Wert wird die Bewertung gelöscht");

        group.MapGet("/taste", (IGetTasteUseCase useCase, CancellationToken ct) => useCase.ExecuteAsync(ct))
            .WithName("GetTaste")
            .WithSummary("Beliebte Genres und Autoren laut den eigenen Bewertungen");

        group.MapDelete("/books/{id:int}", DeleteAsync)
            .WithName("DeleteBook")
            .WithSummary("Buch löschen");

        group.MapGet("/stats", (IGetLibraryStatsUseCase useCase, CancellationToken ct) => useCase.ExecuteAsync(ct))
            .WithName("GetStats")
            .WithSummary("Kennzahlen der Bibliothek");

        group.MapGet("/export", (IExportLibraryUseCase useCase, CancellationToken ct) => useCase.ExecuteAsync(ct))
            .WithName("ExportLibrary")
            .RequireRateLimiting(UserLimiter.Bulk)
            .WithSummary("Gesamte Bibliothek als JSON");

        group.MapPost("/import", ImportAsync)
            .WithName("ImportLibrary")
            .RequireRateLimiting(UserLimiter.Bulk)
            .WithSummary("Exportierte Bibliothek einspielen, vorhandene Bücher bleiben unverändert")
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(MaxImportBytes));

        group.MapGet("/authors", ListAuthorsAsync)
            .WithName("ListAuthors")
            .WithSummary("Autoren suchen und seitenweise abrufen");

        group.MapPost("/authors", AddAuthorAsync)
            .WithName("AddAuthor")
            .WithSummary("Autor anlegen");

        group.MapGet("/authors/{id:int}", GetAuthorAsync)
            .WithName("GetAuthor")
            .WithSummary("Einen Autor abrufen");

        group.MapPut("/authors/{id:int}", UpdateAuthorAsync)
            .WithName("UpdateAuthor")
            .WithSummary("Autor umbenennen, gilt für alle seine Bücher");

        group.MapDelete("/authors/{id:int}", DeleteAuthorAsync)
            .WithName("DeleteAuthor")
            .WithSummary("Autor löschen, seine Bücher bleiben ohne ihn erhalten");

        return group;
    }

    internal static async Task<Results<Created<BookDto>, Ok<BookDto>, ValidationProblem, ProblemHttpResult>> ScanAsync(
        IsbnScanRequest request, IAddBookUseCase useCase, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Status))
            return TypedResults.ValidationProblem(Error("status", "Unbekannter Lesestatus."));

        var result = await useCase.ExecuteAsync(
            request.Isbn ?? "", request.Title, request.Authors, request.Status, cancellationToken);

        return ToHttp(result, "isbn");
    }

    private static async Task<Results<Created<BookDto>, Ok<BookDto>, ValidationProblem, ProblemHttpResult>> AddFromAmazonAsync(
        AmazonLinkRequest request, IAddBookFromAmazonUseCase useCase, CancellationToken cancellationToken) =>
        Enum.IsDefined(request.Status)
            ? ToHttp(await useCase.ExecuteAsync(request.Link, request.Status, cancellationToken), "link")
            : TypedResults.ValidationProblem(Error("status", "Unbekannter Lesestatus."));

    /// <param name="field">Feld der Anfrage, zu dem eine Ablehnung gehört.</param>
    private static Results<Created<BookDto>, Ok<BookDto>, ValidationProblem, ProblemHttpResult> ToHttp(
        AddBookResult result, string field) =>
        result.Outcome switch
        {
            AddBookOutcome.Created => TypedResults.Created(
                $"/api/library/books/{result.Book!.Id}", result.Book.ToDto()),
            AddBookOutcome.AlreadyExists => TypedResults.Ok(result.Book!.ToDto()),
            AddBookOutcome.ValidationFailed => TypedResults.ValidationProblem(Error(field, result.Error!)),
            AddBookOutcome.MetadataNotFound => TypedResults.Problem(
                title: "Buch nicht gefunden", detail: result.Error, statusCode: StatusCodes.Status404NotFound),
            // Not 502 to 504: the clients take those for an outage of Bookly itself
            AddBookOutcome.SourceUnavailable => TypedResults.Problem(
                title: "Amazon antwortet nicht", detail: result.Error, statusCode: StatusCodes.Status424FailedDependency),
            _ => throw new InvalidOperationException($"Unhandled outcome {result.Outcome}."),
        };

    internal static async Task<Results<FileContentHttpResult, NotFound>> GetCoverAsync(
        int id, IGetCoverUseCase useCase, CancellationToken cancellationToken) =>
        await useCase.ExecuteAsync(id, cancellationToken) is { } cover
            ? TypedResults.File(cover.Content, cover.ContentType)
            : TypedResults.NotFound();

    internal static async Task<Ok<PagedResult<BookDto>>> ListAsync(
        IListBooksUseCase useCase,
        string? search = null,
        ReadingStatus? status = null,
        bool lentOnly = false,
        bool publishedOnly = false,
        bool unratedOnly = false,
        BookSort sort = BookSort.Newest,
        int skip = 0,
        int take = 24,
        CancellationToken cancellationToken = default) =>
        TypedResults.Ok(await useCase.ExecuteAsync(
            new BookQuery
            {
                Search = search,
                Status = status,
                LentOnly = lentOnly,
                PublishedOnly = publishedOnly,
                UnratedOnly = unratedOnly,
                Sort = sort,
                Skip = skip,
                Take = take,
            },
            cancellationToken));

    private static async Task<Results<Ok<BookDto>, NotFound>> GetAsync(
        int id, IGetBookUseCase useCase, CancellationToken cancellationToken) =>
        await useCase.ExecuteAsync(id, cancellationToken) is { } book
            ? TypedResults.Ok(book)
            : TypedResults.NotFound();

    private static async Task<Results<Created<BookDto>, ValidationProblem, Conflict<HttpValidationProblemDetails>>> AddManuallyAsync(
        AddBookManuallyRequest request, IAddBookManuallyUseCase useCase, CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(request, cancellationToken);
        return result.Outcome switch
        {
            UseCaseOutcome.Success => TypedResults.Created($"/api/library/books/{result.Value!.Id}", result.Value),
            UseCaseOutcome.Conflict => ConflictProblem(result.Errors),
            _ => TypedResults.ValidationProblem(ToDictionary(result.Errors)),
        };
    }

    private static async Task<Results<Ok<BookDto>, ValidationProblem, NotFound>> UpdateAsync(
        int id, BookInput input, IUpdateBookUseCase useCase, CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(id, input, cancellationToken);
        return result.Outcome switch
        {
            UseCaseOutcome.Success => TypedResults.Ok(result.Value),
            UseCaseOutcome.NotFound => TypedResults.NotFound(),
            _ => TypedResults.ValidationProblem(ToDictionary(result.Errors)),
        };
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        int id, IDeleteBookUseCase useCase, CancellationToken cancellationToken) =>
        await useCase.ExecuteAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Ok<ImportResult>, ValidationProblem>> ImportAsync(
        LibraryExport export, IImportLibraryUseCase useCase, CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(export, cancellationToken);
        return result.Outcome == UseCaseOutcome.Success
            ? TypedResults.Ok(result.Value)
            : TypedResults.ValidationProblem(ToDictionary(result.Errors));
    }

    private static async Task<Ok<PagedResult<AuthorDto>>> ListAuthorsAsync(
        IListAuthorsUseCase useCase,
        string? search = null,
        int skip = 0,
        int take = 24,
        CancellationToken cancellationToken = default) =>
        TypedResults.Ok(await useCase.ExecuteAsync(search, skip, take, cancellationToken));

    private static async Task<Results<Ok<AuthorDto>, NotFound>> GetAuthorAsync(
        int id, IGetAuthorUseCase useCase, CancellationToken cancellationToken) =>
        await useCase.ExecuteAsync(id, cancellationToken) is { } author
            ? TypedResults.Ok(author)
            : TypedResults.NotFound();

    private static async Task<Results<Created<AuthorDto>, ValidationProblem, Conflict<HttpValidationProblemDetails>>> AddAuthorAsync(
        AuthorInput input, IAddAuthorUseCase useCase, CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(input, cancellationToken);
        return result.Outcome switch
        {
            UseCaseOutcome.Success => TypedResults.Created($"/api/library/authors/{result.Value!.Id}", result.Value),
            UseCaseOutcome.Conflict => ConflictProblem(result.Errors),
            _ => TypedResults.ValidationProblem(ToDictionary(result.Errors)),
        };
    }

    private static async Task<Results<Ok<AuthorDto>, ValidationProblem, NotFound, Conflict<HttpValidationProblemDetails>>> UpdateAuthorAsync(
        int id, AuthorInput input, IUpdateAuthorUseCase useCase, CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(id, input, cancellationToken);
        return result.Outcome switch
        {
            UseCaseOutcome.Success => TypedResults.Ok(result.Value),
            UseCaseOutcome.NotFound => TypedResults.NotFound(),
            UseCaseOutcome.Conflict => ConflictProblem(result.Errors),
            _ => TypedResults.ValidationProblem(ToDictionary(result.Errors)),
        };
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAuthorAsync(
        int id, IDeleteAuthorUseCase useCase, CancellationToken cancellationToken) =>
        await useCase.ExecuteAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static Conflict<HttpValidationProblemDetails> ConflictProblem(IReadOnlyDictionary<string, string[]> errors) =>
        TypedResults.Conflict(
            new HttpValidationProblemDetails(ToDictionary(errors)) { Status = StatusCodes.Status409Conflict });

    private static Dictionary<string, string[]> Error(string field, string message) => new() { [field] = [message] };

    private static Dictionary<string, string[]> ToDictionary(IReadOnlyDictionary<string, string[]> errors) =>
        new(errors);
}
