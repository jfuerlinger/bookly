using Bookly.Contracts;

namespace Bookly.Cli.Output;

internal static class BookOutput
{
    public static string Format(IEnumerable<BookDto> books, string? format) => Formatter(format).Format(books);

    private static IFormatter<BookDto> Formatter(string? format) => format switch
    {
        "json" => new JsonFormatter<BookDto>(),
        "csv" => new BookCsvFormatter(),
        _ => new BookTableFormatter(),
    };
}
