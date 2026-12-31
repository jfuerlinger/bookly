using Bookly.Contracts;
using Bookly.Core.Entities;
using Bookly.Core.Services;

namespace Bookly.Core.UseCases;

internal static class BookInputValidator
{
    /// <summary>What others read must be decent. Private books are nobody else's business.</summary>
    public static bool IsPublishable(BookInput input) => !WordFilter.Rejects(
        [input.Title, input.Subtitle, input.Publisher, input.Language, input.Description, .. input.Authors ?? []]);

    public const string NotPublishable = "Dieses Buch lässt sich nicht veröffentlichen, seine Angaben enthalten ein nicht erlaubtes Wort.";

    private const int MaxAuthors = 50;

    public static string? CheckRating(int? rating) =>
        rating is < 1 or > 5 ? "Die Bewertung muss zwischen 1 und 5 liegen." : null;

    /// <summary>Returns the errors per field (camelCase, as in the JSON contract); empty when valid.</summary>
    public static Dictionary<string, string[]> Validate(BookInput input)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(input.Title))
            errors["title"] = ["Bitte einen Titel eingeben."];
        else
            CheckLength("title", input.Title, BookLimits.Title);

        CheckLength("subtitle", input.Subtitle, BookLimits.Subtitle);
        CheckLength("publisher", input.Publisher, BookLimits.Publisher);
        CheckLength("language", input.Language, BookLimits.Language);
        CheckLength("description", input.Description, BookLimits.Description);
        CheckLength("notes", input.Notes, BookLimits.Notes);
        CheckLength("lentTo", input.LentTo, BookLimits.LentTo);

        if (input.Authors is null || input.Authors.Count > MaxAuthors
            || input.Authors.Any(a => a?.Trim().Length > BookLimits.AuthorName))
            errors["authors"] = [$"Höchstens {MaxAuthors} Autoren mit je {BookLimits.AuthorName} Zeichen."];

        if (input.PageCount is < 1 or > 100_000)
            errors["pageCount"] = ["Die Seitenzahl muss zwischen 1 und 100.000 liegen."];

        if (CheckRating(input.Rating) is { } ratingError)
            errors["rating"] = [ratingError];

        if (input.Genres is { } genres && (genres.Distinct().Count() > Genres.MaxPerBook || !genres.All(Enum.IsDefined)))
            errors["genres"] = [$"Höchstens {Genres.MaxPerBook} bekannte Genres."];

        if (!Enum.IsDefined(input.Status))
            errors["status"] = ["Unbekannter Lesestatus."];

        if (input.StartedOn > input.FinishedOn)
            errors["finishedOn"] = ["Das Ende darf nicht vor dem Beginn liegen."];

        return errors;

        void CheckLength(string field, string? value, int max)
        {
            if (value?.Trim().Length > max)
                errors[field] = [$"Höchstens {max} Zeichen."];
        }
    }
}
