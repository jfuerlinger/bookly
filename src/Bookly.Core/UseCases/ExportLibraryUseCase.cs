using Bookly.Contracts;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

public sealed class ExportLibraryUseCase(IBookRepository bookRepository, TimeProvider timeProvider) : IExportLibraryUseCase
{
    public async Task<LibraryExport> ExecuteAsync(CancellationToken cancellationToken = default) => new()
    {
        ExportedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
        Books = [.. (await bookRepository.GetAllBooksAsync(cancellationToken)).Select(b => b.ToDto())],
    };
}
