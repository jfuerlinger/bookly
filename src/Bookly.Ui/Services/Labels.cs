using Bookly.Contracts;

namespace Bookly.Ui.Services;

internal static class Labels
{
    public static string Text(this ReadingStatus status) => status switch
    {
        ReadingStatus.Unread => "Ungelesen",
        ReadingStatus.Reading => "Lese ich",
        ReadingStatus.Finished => "Gelesen",
        ReadingStatus.Wishlist => "Merkliste",
        _ => status.ToString(),
    };

    public static string Text(this BookSort sort) => sort switch
    {
        BookSort.Newest => "Zuletzt hinzugefügt",
        BookSort.Title => "Titel",
        BookSort.Author => "Autor",
        BookSort.Rating => "Bewertung",
        _ => sort.ToString(),
    };

    /// <summary>What the stars mean, so that everyone uses them the same way.</summary>
    public static string RatingText(int? rating) => rating switch
    {
        1 => "Gar nicht mein Fall",
        2 => "Nicht so meins",
        3 => "Ganz in Ordnung",
        4 => "Hat mir gut gefallen",
        5 => "Großartig",
        _ => "Wie hat es dir gefallen?",
    };

    public static string? Text(this IReadOnlyCollection<Genre> genres) =>
        genres.Count == 0 ? null : string.Join(", ", genres.Select(g => g.Label()));

    public static string Text(this ReportReason reason) => reason switch
    {
        ReportReason.Harassment => "Beleidigung, Drohung oder Belästigung",
        ReportReason.Spam => "Werbung oder Betrug",
        ReportReason.Content => "Unzulässiger Name oder Inhalt",
        ReportReason.Other => "Etwas anderes",
        _ => reason.ToString(),
    };

    /// <summary>Catalogs often know only the year and then deliver 1 January.</summary>
    public static string Text(this DateOnly publishedOn) =>
        publishedOn is { Day: 1, Month: 1 } ? $"{publishedOn.Year}" : $"{publishedOn:d. MMMM yyyy}";

    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    /// <summary>The server's clock runs in UTC, readers expect the local time.</summary>
    public static DateTime ToViennaTime(this DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Vienna);

    /// <summary>Everything within a kilometre is "nearby", as locations are only that precise.</summary>
    public static string Distance(int km) => km <= 1 ? "in deiner Nähe" : $"{km:N0} km entfernt";

    public static string CssClass(this ReadingStatus status) => $"badge-{status.ToString().ToLowerInvariant()}";
}
