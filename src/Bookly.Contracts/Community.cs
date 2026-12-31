using System.Text.Json.Serialization;

namespace Bookly.Contracts;

/// <summary>Das eigene Konto, nur für den Benutzer selbst.</summary>
public sealed record ProfileDto
{
    public int Id { get; init; }
    /// <summary>So sehen einen die anderen. Ohne Namen ist man für sie nicht zu finden.</summary>
    public string? Name { get; init; }
    public LocationDto? Location { get; init; }
    public int UnreadMessages { get; init; }
    /// <summary>Freundschaftsanfragen, die auf eine Antwort warten.</summary>
    public int FriendRequests { get; init; }
    /// <summary>Betreut dieses Bookly und bearbeitet Meldungen.</summary>
    public bool IsOperator { get; init; }
    /// <summary>Noch nicht erledigte Meldungen, nur für den Betreiber.</summary>
    public int OpenReports { get; init; }
    /// <summary>Die Website zeigt beim nächsten Öffnen der Bibliothek die Willkommenstour.</summary>
    public bool ShowWelcomeTour { get; init; }
}

/// <summary>Auf rund einen Kilometer gerundet.</summary>
public sealed record LocationDto(string? Place, double Latitude, double Longitude);

public sealed record ProfileInput
{
    public string? Name { get; init; }
}

public sealed record WelcomeTourInput
{
    public bool? Show { get; init; }
}

public sealed record LocationInput
{
    /// <summary>Nur zur eigenen Orientierung, andere sehen den Ort nicht.</summary>
    public string? Place { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
}

/// <summary>Treffer der Ortssuche.</summary>
public sealed record PlaceDto(string Name, string? Region, string? Country, double Latitude, double Longitude);

[JsonConverter(typeof(JsonStringEnumConverter<Relationship>))]
public enum Relationship
{
    None,
    /// <summary>Die eigene Anfrage ist noch offen.</summary>
    RequestSent,
    /// <summary>Die andere Person wartet auf eine Antwort.</summary>
    RequestReceived,
    Friend,
}

/// <summary>Ein anderer Benutzer.</summary>
public sealed record PersonDto
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public Relationship Relationship { get; init; }
    /// <summary>Null, wenn einer der beiden keinen Standort hat.</summary>
    public int? DistanceKm { get; init; }
    public int PublishedBooks { get; init; }
}

public sealed record BlockedPersonDto(int Id, string Name, DateTime BlockedAtUtc);

/// <summary>Ein Buch eines anderen Benutzers, ohne alles Persönliche.</summary>
public sealed record SharedBookDto : IHasCover
{
    public int Id { get; init; }
    public required string Title { get; init; }
    public string? Subtitle { get; init; }
    public IReadOnlyList<string> Authors { get; init; } = [];
    public string? Isbn { get; init; }
    public string? Publisher { get; init; }
    public DateOnly? PublishedOn { get; init; }
    public string? Language { get; init; }
    public int? PageCount { get; init; }
    public string? Description { get; init; }
    public List<Genre> Genres { get; init; } = [];
    public string? CoverPath { get; init; }
    /// <summary>Gerade verliehen; an wen, erfährt niemand.</summary>
    public bool IsLent { get; init; }
    public int OwnerId { get; init; }
    public required string OwnerName { get; init; }
    public int? DistanceKm { get; init; }
}

public sealed record NearbyQuery
{
    public const int DefaultRadiusKm = 25;
    public const int MaxRadiusKm = 500;

    public string? Search { get; init; }
    public int RadiusKm { get; init; } = DefaultRadiusKm;
    public int Skip { get; init; }
    public int Take { get; init; } = 24;
}

public sealed record SharedBookQuery
{
    public string? Search { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; } = 24;
}

/// <summary>Setzt alle eigenen Bücher auf einmal.</summary>
public sealed record VisibilityInput
{
    public bool? IsPublished { get; init; }
}

public sealed record VisibilityResult(int Changed);

public sealed record MessageDto(int Id, bool FromMe, string Text, DateTime SentAtUtc, DateTime? ReadAtUtc);

public sealed record MessageInput
{
    public string? Text { get; init; }
}

public sealed record ConversationDto(int PersonId, string PersonName, MessageDto LastMessage, int UnreadCount);

public sealed record MarkedAsRead(int Count);
