using System.Text.Json.Serialization;

namespace Bookly.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<ReadingStatus>))]
public enum ReadingStatus
{
    /// <summary>In der Bibliothek, noch nicht gelesen.</summary>
    Unread,
    Reading,
    Finished,
    /// <summary>Auf der Merkliste, noch nicht im Besitz.</summary>
    Wishlist,
}
