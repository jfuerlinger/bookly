using Bookly.Contracts;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

public sealed class GetBookUseCase(IBookRepository bookRepository) : IGetBookUseCase
{
    public async Task<BookDto?> ExecuteAsync(int id, CancellationToken cancellationToken = default) =>
        (await bookRepository.GetBookByIdAsync(id, cancellationToken))?.ToDto();
}
