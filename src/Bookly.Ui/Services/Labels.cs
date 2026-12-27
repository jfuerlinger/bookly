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

    public static string CssClass(this ReadingStatus status) => $"badge-{status.ToString().ToLowerInvariant()}";
}
