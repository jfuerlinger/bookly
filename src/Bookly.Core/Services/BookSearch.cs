using Bookly.Core.Entities;
using Bookly.Core.Isbn;

namespace Bookly.Core.Services;

internal static class BookSearch
{
    /// <summary>Every word has to match somewhere, so "tolkien ringe" finds "Der Herr der Ringe".</summary>
    public static IQueryable<Book> Matching(this IQueryable<Book> books, string? search)
    {
        foreach (var word in (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var term = word.ToLowerInvariant();
            var isbn = IsbnValidator.Sanitize(term);
            books = books.Where(b =>
                b.Title.ToLower().Contains(term)
                || (b.Subtitle != null && b.Subtitle.ToLower().Contains(term))
                || (b.Publisher != null && b.Publisher.ToLower().Contains(term))
                || (isbn != "" && b.NormalizedIsbn != null && b.NormalizedIsbn.Contains(isbn))
                || (isbn != "" && b.Isbn10 != null && b.Isbn10.ToLower().Contains(isbn))
                || b.BookAuthors.Any(ba => ba.Author.Name.ToLower().Contains(term)));
        }
        return books;
    }
}
