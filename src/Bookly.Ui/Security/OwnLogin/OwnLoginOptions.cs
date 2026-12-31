using System.Diagnostics.CodeAnalysis;

namespace Bookly.Ui.Security.OwnLogin;

public sealed class OwnLoginOptions
{
    public const string SectionName = "Login";

    /// <summary>Address in the browser, for example https://bookly.example.com</summary>
    public Uri? PublicUrl { get; set; }
    public string? GoogleClientId { get; set; }
    public string? GoogleClientSecret { get; set; }
    /// <summary>Offers a sample library to visitors who are not signed in.</summary>
    public bool Demo { get; set; } = true;
    /// <summary>Only tests use another one.</summary>
    public string GoogleAuthority { get; set; } = "https://accounts.google.com";

    [MemberNotNullWhen(true, nameof(PublicUrl), nameof(GoogleClientId), nameof(GoogleClientSecret))]
    public bool IsConfigured =>
        PublicUrl is not null && !string.IsNullOrWhiteSpace(GoogleClientId) && !string.IsNullOrWhiteSpace(GoogleClientSecret);

    internal string Origin => PublicUrl!.GetLeftPart(UriPartial.Authority);
}
