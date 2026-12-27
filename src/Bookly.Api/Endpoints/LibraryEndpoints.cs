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
            .WithSummary("Buch per ISBN anlegen und Metadaten holen");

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

        group.MapDelete("/books/{id:int}", DeleteAsync)
            .WithName("DeleteBook")
            .WithSummary("Buch löschen");

        group.MapGet("/stats", (IGetLibraryStatsUseCase useCase, CancellationToken ct) => useCase.ExecuteAsync(ct))
            .WithName("GetStats")
            .WithSummary("Kennzahlen der Bibliothek");

        group.MapGet("/export", (IExportLibraryUseCase useCase, CancellationToken ct) => useCase.ExecuteAsync(ct))
            .WithName("ExportLibrary")
            .WithSummary("Gesamte Bibliothek als JSON");

        group.MapPost("/import", ImportAsync)
            .WithName("ImportLibrary")
            .WithSummary("Exportierte Bibliothek einspielen, vorhandene Bücher bleiben unverändert")
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(MaxImportBytes));

        return group;
    }

    internal static async Task<Results<Created<BookDto>, Ok<BookDto>, ValidationProblem, ProblemHttpResult>> ScanAsync(
        IsbnScanRequest request, IAddBookUseCase useCase, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Status))
            return TypedResults.ValidationProblem(Error("status", "Unbekannter Lesestatus."));

        var result = await useCase.ExecuteAsync(
            request.Isbn ?? "", status: request.Status, cancellationToken: cancellationToken);

        return result.Outcome switch
        {
            AddBookOutcome.Created => TypedResults.Created(
                $"/api/library/books/{result.Book!.Id}", result.Book.ToDto()),
            AddBookOutcome.AlreadyExists => TypedResults.Ok(result.Book!.ToDto()),
            AddBookOutcome.ValidationFailed => TypedResults.ValidationProblem(Error("isbn", result.Error!)),
            AddBookOutcome.MetadataNotFound => TypedResults.Problem(
                title: "Buch nicht gefunden", detail: result.Error, statusCode: StatusCodes.Status404NotFound),
            _ => throw new InvalidOperationException($"Unhandled outcome {result.Outcome}."),
        };
    }

    internal static async Task<Results<FileContentHttpResult, NotFound>> GetCoverAsync(
        int id, ILoadCoverUseCase useCase, CancellationToken cancellationToken) =>
        await useCase.ExecuteAsync(id, cancellationToken) is { } cover
            ? TypedResults.File(cover.Content, cover.ContentType)
            : TypedResults.NotFound();

    internal static async Task<Ok<PagedResult<BookDto>>> ListAsync(
        IListBooksUseCase useCase,
        string? search = null,
        ReadingStatus? status = null,
        bool lentOnly = false,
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
            UseCaseOutcome.Conflict => TypedResults.Conflict(
                new HttpValidationProblemDetails(ToDictionary(result.Errors)) { Status = StatusCodes.Status409Conflict }),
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

    private static Dictionary<string, string[]> Error(string field, string message) => new() { [field] = [message] };

    private static Dictionary<string, string[]> ToDictionary(IReadOnlyDictionary<string, string[]> errors) =>
        new(errors);
}
