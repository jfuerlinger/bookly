using System.Text.Json.Serialization;

namespace Bookly.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<ReportReason>))]
public enum ReportReason
{
    /// <summary>Beleidigung, Drohung, Belästigung.</summary>
    Harassment,
    /// <summary>Werbung oder Betrug.</summary>
    Spam,
    /// <summary>Unzulässige Namen, Bücher oder Beschreibungen.</summary>
    Content,
    Other,
}

public sealed record ReportInput
{
    public ReportReason? Reason { get; init; }
    public string? Text { get; init; }
}

public sealed record ReportReceipt(int Id);

/// <summary>Eine Meldung, sichtbar nur für den Betreiber.</summary>
public sealed record ReportDto
{
    public int Id { get; init; }
    public int PersonId { get; init; }
    public required string PersonName { get; init; }
    public bool IsSuspended { get; init; }
    /// <summary>Null, wenn das Konto der meldenden Person gelöscht ist.</summary>
    public string? ReportedBy { get; init; }
    public ReportReason Reason { get; init; }
    public string? Text { get; init; }
    /// <summary>Die letzten Nachrichten der gemeldeten an die meldende Person.</summary>
    public string? Messages { get; init; }
    public DateTime CreatedAtUtc { get; init; }
}

/// <summary>Ein vom Betreiber gesperrtes Konto.</summary>
public sealed record SuspendedPersonDto(int Id, string Name, DateTime SuspendedAtUtc);
