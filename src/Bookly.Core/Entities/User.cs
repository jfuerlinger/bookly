namespace Bookly.Core.Entities;

public class User
{
    public int Id { get; set; }

    /// <summary>
    /// Identity from the login, in lower case and never shown to other users.
    /// Null only for the library from the time before there were users, until its owner is known.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>Chosen by the user and the only thing others see. Null hides the user from everybody.</summary>
    public string? Name { get; set; }
    /// <summary>Name without upper case and look-alike forms, so that no two users can share one.</summary>
    public string? NameKey { get; set; }

    public string? Place { get; set; }
    /// <summary>Rounded before saving, see <see cref="Services.Geo.Round"/>.</summary>
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    /// <summary>Set by the operator. The account can no longer do anything and is invisible to others.</summary>
    public DateTime? SuspendedAtUtc { get; set; }

    /// <summary>True for a new account until the website has shown its tour once.</summary>
    public bool ShowWelcomeTour { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
}
