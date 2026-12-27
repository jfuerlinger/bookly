using Bookly.Contracts;

namespace Bookly.Core.Entities;

public class Report
{
    public int Id { get; set; }
    public int PersonId { get; set; }
    public User Person { get; set; } = null!;
    /// <summary>Null after the account was deleted.</summary>
    public int? ReporterId { get; set; }
    public User? Reporter { get; set; }

    public ReportReason Reason { get; set; }
    public string? Text { get; set; }
    /// <summary>Copied when reporting, because the operator has no access to chats otherwise.</summary>
    public string? Messages { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
}
