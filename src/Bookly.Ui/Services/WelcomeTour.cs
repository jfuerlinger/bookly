using Bookly.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.WebUtilities;

namespace Bookly.Ui.Services;

/// <param name="Target">CSS selector of the element on the page that the step explains, null for the greeting.</param>
public sealed record TourStep(int Number, string Path, string? Target, string Title, string Text)
{
    public string Url => $"{Path}?{WelcomeTour.Parameter}={Number}";
}

/// <summary>
/// Leads a new user over the real pages. The step lives in the URL, so "back" and reloading just work.
/// While the tour runs, the pages show sample books, because a new library is empty.
/// </summary>
public sealed class WelcomeTour
{
    public const string Parameter = "tour";

    /// <summary>Says that a tour begins, before the steps point at single elements.</summary>
    public static TourStep Greeting { get; } = new(0, "", null, "Willkommen bei Bookly",
        "Wir zeigen dir in sechs kurzen Schritten, wie du Bücher erfasst, deine Bibliothek aufbaust und mit anderen tauschst.");

    public static IReadOnlyList<TourStep> Steps { get; } =
    [
        new(1, "scan", "[data-tour=scan]", "Bücher erkennen",
            "Halte den Strichcode auf der Buchrückseite vor die Kamera. Bookly erkennt das Buch und holt Titel, Autor und Cover selbst."),
        new(2, "", ".book-card", "Deine Bibliothek aufbauen",
            "Hier stehen alle deine Bücher. Du siehst, was gelesen ist, vergibst Sterne und findest jedes Buch über die Suche wieder."),
        new(3, "entdecken", "[data-tour=radius]", "Bücher in deiner Nähe",
            "Andere Benutzer bieten Bücher zum Ausborgen an. Hier stellst du ein, in welchem Umkreis du suchst."),
        new(4, $"angebot/{TourSamples.OfferedId}", "[data-tour=ask]", "Buch ausborgen",
            "Gefällt dir ein Buch, wähle „Nachfragen“ und mach dir im Chat mit dem Besitzer die Übergabe aus."),
        new(5, $"book/{TourSamples.LentId}", "[data-tour=lending]", "Buch verborgen",
            "Verborgst du selbst ein Buch, trag hier ein, wer es hat. So weißt du immer, wo deine Bücher sind."),
        new(6, "profil", "[data-tour=location]", "Dein Standort",
            "Leg hier fest, wo du bist, dann findet Bookly Bücher in deiner Nähe. Andere sehen nur die ungefähre Entfernung."),
    ];

    private NavigationManager? _navigation;

    /// <summary>Null while no tour runs, and always outside of an open page.</summary>
    public TourStep? Step =>
        _navigation is not null
        && QueryHelpers.ParseQuery(new Uri(_navigation.Uri).Query).TryGetValue(Parameter, out var text)
        && int.TryParse(text, out var number)
        && number >= 0 && number <= Steps.Count
        && (number == 0 ? Greeting : Steps[number - 1]) is var step
        && _navigation.ToBaseRelativePath(_navigation.Uri).Split('?')[0] == step.Path
            ? step
            : null;

    public void Follow(NavigationManager navigation) => _navigation = navigation;
}

/// <summary>Books that exist only in the tour. Negative ids never collide with real ones.</summary>
public static class TourSamples
{
    public const int LentId = -2;
    public const int OfferedId = -5;

    public static LocationDto Location { get; } = new("Linz", 48.31, 14.29);

    /// <summary>The covers are in the public domain, see wwwroot/tour/README.md.</summary>
    private static readonly (string File, string Title, string Author)[] Works =
    [
        ("alice", "Alice im Wunderland", "Lewis Carroll"),
        ("oz", "Der Zauberer von Oz", "L. Frank Baum"),
        ("geheimer-garten", "Der geheime Garten", "Frances Hodgson Burnett"),
        ("dschungelbuch", "Das Dschungelbuch", "Rudyard Kipling"),
        ("peter-pan", "Peter Pan", "J. M. Barrie"),
        ("sherlock-holmes", "Die Abenteuer des Sherlock Holmes", "Arthur Conan Doyle"),
        ("zeichen-der-vier", "Das Zeichen der Vier", "Arthur Conan Doyle"),
    ];

    public static IReadOnlyList<BookDto> Library { get; } =
    [
        Own(-1, ReadingStatus.Finished, rating: 5),
        Own(-2, ReadingStatus.Finished, rating: 4) with { LentTo = "Anna", LentOn = DateOnly.FromDateTime(DateTime.Today).AddDays(-9) },
        Own(-3, ReadingStatus.Unread),
        Own(-4, ReadingStatus.Reading),
    ];

    public static IReadOnlyList<SharedBookDto> Offered { get; } =
    [
        Shared(-5, 1, "Anna", 2),
        Shared(-6, 2, "Karl", 6),
        Shared(-7, 3, "Lisbeth", 11),
    ];

    public static string? CoverAddress(int id) => id < 0 && -id <= Works.Length ? $"/tour/{Works[-id - 1].File}.jpg" : null;

    private static BookDto Own(int id, ReadingStatus status, int? rating = null) => new()
    {
        Id = id,
        Title = Works[-id - 1].Title,
        Authors = [Works[-id - 1].Author],
        Status = status,
        Rating = rating,
        CoverLargeUrl = CoverAddress(id),
        MetadataSource = "manual",
        CreatedAtUtc = DateTime.UtcNow,
    };

    private static SharedBookDto Shared(int id, int ownerId, string owner, int distanceKm) => new()
    {
        Id = id,
        Title = Works[-id - 1].Title,
        Authors = [Works[-id - 1].Author],
        CoverPath = IHasCover.PathFor(id, CoverAddress(id)),
        OwnerId = ownerId,
        OwnerName = owner,
        DistanceKm = distanceKm,
    };
}
