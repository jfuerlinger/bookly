using Bookly.Contracts;
using Bookly.Core.Entities;
using Bookly.Core.Tests.Fixtures;

namespace Bookly.Core.Tests.Builders;

public class BookBuilder
{
    private string _title = "Default Book";
    private string? _normalizedIsbn = TestData.ValidIsbn13;
    private string _metadataSource = "test";
    private List<string> _authorNames = [];
    private Action<Book> _configure = _ => { };

    public BookBuilder WithTitle(string title) { _title = title; return this; }
    public BookBuilder WithIsbn(string? isbn) { _normalizedIsbn = isbn; return this; }
    public BookBuilder WithSource(string source) { _metadataSource = source; return this; }
    public BookBuilder WithAuthors(params string[] names) { _authorNames = [..names]; return this; }

    public BookBuilder WithStatus(ReadingStatus status) { _configure += b => b.Status = status; return this; }
    public BookBuilder With(Action<Book> configure) { _configure += configure; return this; }

    public Book Build()
    {
        var book = new Book
        {
            OwnerId = 1,
            Title = _title,
            NormalizedIsbn = _normalizedIsbn,
            MetadataSource = _metadataSource,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow,
        };

        foreach (var name in _authorNames)
            book.BookAuthors.Add(new BookAuthor
            {
                Author = new Author { Name = name, OwnerId = 1 },
                Book = book
            });

        _configure(book);
        return book;
    }
}
