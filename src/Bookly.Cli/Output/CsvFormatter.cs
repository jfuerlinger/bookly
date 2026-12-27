using Bookly.Contracts;

namespace Bookly.Cli.Output;

public sealed class BookCsvFormatter : IFormatter<BookDto>
{
    public string Format(IEnumerable<BookDto> items)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Id,NormalizedIsbn,Title,Authors,Publisher,MetadataSource,Status,Rating");
        foreach (var b in items)
        {
            var authors = string.Join(";", b.Authors);
            sb.AppendLine($"{b.Id},{b.NormalizedIsbn},{Escape(b.Title)},{Escape(authors)},{Escape(b.Publisher ?? "")},{b.MetadataSource},{b.Status},{b.Rating}");
        }
        return sb.ToString().TrimEnd();
    }

    private static string Escape(string value) =>
        value.Contains(',') || value.Contains('"') || value.Contains('\n')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
}
