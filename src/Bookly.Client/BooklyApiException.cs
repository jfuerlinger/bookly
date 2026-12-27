namespace Bookly.Client;

public enum BooklyApiError
{
    /// <summary>Eingabe abgelehnt, nicht gefunden oder bereits vorhanden.</summary>
    Rejected,
    NotSignedIn,
    Unavailable,
}

/// <summary>The message is written for the person at the keyboard.</summary>
public sealed class BooklyApiException(BooklyApiError error, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public BooklyApiError Error { get; } = error;
}
