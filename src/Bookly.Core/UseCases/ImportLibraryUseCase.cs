using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Isbn;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class ImportLibraryUseCase(
    IBookRepository bookRepository,
    IAuthorRepository authorRepository,
    BooklyDbContext dbContext,
    LibraryLimit limit,
    TimeProvider timeProvider) : IImportLibraryUseCase
{
    private const int MaxBooks = UserLimits.Books;

    public async Task<UseCaseResult<ImportResult>> ExecuteAsync(
        LibraryExport export, CancellationToken cancellationToken = default)
    {
        if (export.Version != LibraryExport.CurrentVersion)
            return Invalid($"Unbekannte Dateiversion {export.Version}.");
        if (export.Books is null || export.Books.Count > MaxBooks)
            return Invalid($"Die Datei darf höchstens {MaxBooks} Bücher enthalten.");

        if (!await limit.AllowsAsync(0, cancellationToken))
            return Invalid(LibraryLimit.Message);

        // The retrying execution strategy only allows transactions it can repeat as a whole.
        var strategy = dbContext.Database.CreateExecutionStrategy();
        var result = await strategy.ExecuteAsync(ct => ImportAsync(export.Books, ct), cancellationToken);
        return UseCaseResult.Success(result);
    }

    private async Task<ImportResult> ImportAsync(List<BookDto> books, CancellationToken cancellationToken)
    {
        int imported = 0, skipped = 0, invalid = 0;
        dbContext.ChangeTracker.Clear();

        // All or nothing: a failed import must not leave half a library behind.
        await using var transaction = dbContext.Database.IsRelational()
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        foreach (var dto in books)
        {
            var input = BookInput.From(dto);
            var isbn = dto.NormalizedIsbn is null ? null : IsbnValidator.Validate(dto.NormalizedIsbn);
            if (BookInputValidator.Validate(input).Count > 0 || isbn is { IsValid: false })
            {
                invalid++;
                continue;
            }

            if (await ExistsAsync(dto, isbn?.NormalizedIsbn, cancellationToken))
            {
                skipped++;
                continue;
            }

            // Only here is it known how many books really come on top
            if (imported % 500 == 0 && !await limit.AllowsAsync(1, cancellationToken))
            {
                invalid += books.Count - imported - skipped - invalid;
                break;
            }

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var book = new Book
            {
                Isbn10 = dto.Isbn10 is { } isbn10 && IsbnValidator.IsValidIsbn10(isbn10) ? isbn10 : isbn?.Isbn10,
                Isbn13 = isbn?.Isbn13,
                NormalizedIsbn = isbn?.NormalizedIsbn,
                Title = dto.Title,
                CoverSmallUrl = SafeCover(dto.CoverSmallUrl),
                CoverMediumUrl = SafeCover(dto.CoverMediumUrl),
                CoverLargeUrl = SafeCover(dto.CoverLargeUrl),
                MetadataSource = BookMapper.Clean(dto.MetadataSource, BookLimits.MetadataSource) ?? "import",
                CreatedAtUtc = dto.CreatedAtUtc == default ? now : DateTime.SpecifyKind(dto.CreatedAtUtc, DateTimeKind.Utc),
                UpdatedAtUtc = now,
            };
            // The file may come from someone else, whose decisions must not publish anything here
            book.Apply(input with { IsPublished = false });

            foreach (var author in await authorRepository.ResolveAuthorsAsync(dto.Authors, cancellationToken))
                book.BookAuthors.Add(new BookAuthor { Author = author });

            await bookRepository.CreateBookAsync(book, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            dbContext.ChangeTracker.Clear();
            imported++;
        }

        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);

        return new ImportResult(imported, skipped, invalid);
    }

    private async Task<bool> ExistsAsync(BookDto dto, string? normalizedIsbn, CancellationToken cancellationToken) =>
        normalizedIsbn is not null
            ? await bookRepository.GetBookByIsbnAsync(normalizedIsbn, cancellationToken) is not null
            : await bookRepository.ExistsWithTitleAndAuthorAsync(
                dto.Title.Trim(), dto.Authors.Select(a => BookMapper.Clean(a)).FirstOrDefault(a => a is not null), cancellationToken);

    private static string? SafeCover(string? url) =>
        CoverUrl.ToHttps(url) is { Length: <= BookLimits.CoverUrl } safe ? safe : null;

    private static UseCaseResult<ImportResult> Invalid(string message) =>
        UseCaseResult.Invalid<ImportResult>(new Dictionary<string, string[]> { ["file"] = [message] });
}
