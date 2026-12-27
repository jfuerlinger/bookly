namespace Bookly.Core.Entities;

public class User
{
    public int Id { get; set; }

    /// <summary>
    /// Identity from the login, in lower case and never shown to other users.
    /// Null only for the library from the time before there were users, until its owner is known.
    /// </summary>
    public string? Email { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
