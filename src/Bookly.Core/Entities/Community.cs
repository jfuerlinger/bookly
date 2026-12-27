namespace Bookly.Core.Entities;

/// <summary>One row per pair, whoever asked first; the lower user number stands first.</summary>
public class Friendship
{
    public int LowerId { get; set; }
    public User Lower { get; set; } = null!;
    public int HigherId { get; set; }
    public User Higher { get; set; } = null!;

    public int RequestedById { get; set; }
    public DateTime RequestedAtUtc { get; set; }
    /// <summary>Null while the other one has not agreed yet.</summary>
    public DateTime? AcceptedAtUtc { get; set; }
}

public class Block
{
    public int BlockerId { get; set; }
    public int BlockedId { get; set; }
    public User Blocked { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; }
}

public class Message
{
    public int Id { get; set; }
    public int SenderId { get; set; }
    public int RecipientId { get; set; }
    public required string Text { get; set; }
    public DateTime SentAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}
