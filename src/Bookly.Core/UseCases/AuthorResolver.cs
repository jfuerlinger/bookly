using Bookly.Core.Entities;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

internal static class AuthorResolver
{
    /// <summary>Maps names to authors, reusing existing ones and dropping blanks and duplicates.</summary>
    public static async Task<List<Author>> ResolveAuthorsAsync(
        this IAuthorRepository repository, IEnumerable<string?> names, CancellationToken cancellationToken)
    {
        var authors = new List<Author>();
        var distinct = names
            .Select(n => BookMapper.Clean(n, BookLimits.AuthorName))
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var name in distinct)
        {
            authors.Add(await repository.GetAuthorByNameAsync(name, cancellationToken)
                ?? await repository.CreateAuthorAsync(new Author { Name = name }, cancellationToken));
        }

        return authors;
    }
}
