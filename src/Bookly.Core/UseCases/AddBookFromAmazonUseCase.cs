using Bookly.Contracts;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

public sealed class AddBookFromAmazonUseCase(IAmazonBookFinder finder, IAddBookUseCase addBook) : IAddBookFromAmazonUseCase
{
    private const int MaxLength = 4000;

    public async Task<AddBookResult> ExecuteAsync(
        string? link, ReadingStatus status = ReadingStatus.Unread, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(link))
            return Failed(AddBookOutcome.ValidationFailed, "Bitte einen Link von Amazon angeben.");
        if (link.Length > MaxLength)
            return Failed(AddBookOutcome.ValidationFailed, $"Höchstens {MaxLength} Zeichen.");

        var find = await finder.FindAsync(link, cancellationToken);
        return find.Outcome switch
        {
            AmazonFindOutcome.Found => await addBook.ExecuteAsync(find.Isbn!, status: status, cancellationToken: cancellationToken),
            AmazonFindOutcome.NoProduct => Failed(AddBookOutcome.ValidationFailed, "Das ist kein Link zu einem Buch bei Amazon."),
            AmazonFindOutcome.NoIsbn => Failed(AddBookOutcome.MetadataNotFound,
                "Amazon nennt dazu keine ISBN. Bei E-Books und Hörbüchern hilft es, die gedruckte Ausgabe zu teilen."),
            _ => Failed(AddBookOutcome.SourceUnavailable,
                "Amazon verrät gerade nicht, welches Buch das ist. Nimm es über die ISBN auf oder versuch es später noch einmal."),
        };
    }

    private static AddBookResult Failed(AddBookOutcome outcome, string error) => new() { Outcome = outcome, Error = error };
}
