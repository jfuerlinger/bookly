using System.Diagnostics.CodeAnalysis;

namespace Bookly.Ui.Security.OwnLogin;

public sealed class OwnLoginOptions
{
    public const string SectionName = "Login";

    /// <summary>Address in the browser, for example https://bookly.example.com</summary>
    public Uri? PublicUrl { get; set; }
    public string? GoogleClientId { get; set; }
    public string? GoogleClientSecret { get; set; }
    /// <summary>Services ID, for example com.example.bookly.login. Without the four values there is no login with Apple.</summary>
    public string? AppleClientId { get; set; }
    public string? AppleTeamId { get; set; }
    public string? AppleKeyId { get; set; }
    /// <summary>Content of the .p8 file.</summary>
    public string? ApplePrivateKey { get; set; }
    /// <summary>Offers a sample library to visitors who are not signed in.</summary>
    public bool Demo { get; set; } = true;
    /// <summary>Only tests use another one.</summary>
    public string GoogleAuthority { get; set; } = "https://accounts.google.com";

    [MemberNotNullWhen(true, nameof(PublicUrl), nameof(GoogleClientId), nameof(GoogleClientSecret))]
    public bool IsConfigured =>
        PublicUrl is not null && !string.IsNullOrWhiteSpace(GoogleClientId) && !string.IsNullOrWhiteSpace(GoogleClientSecret);

    /// <summary>Half a configuration is a mistake, not a decision against Apple.</summary>
    internal bool HasApple => new[] { AppleClientId, AppleTeamId, AppleKeyId, ApplePrivateKey }.Count(v => !string.IsNullOrWhiteSpace(v)) switch
    {
        0 => false,
        4 => true,
        _ => throw new InvalidOperationException(
            $"Für die Anmeldung mit Apple braucht es {SectionName}:AppleClientId, :AppleTeamId, :AppleKeyId und :ApplePrivateKey."),
    };

    internal string Origin => PublicUrl!.GetLeftPart(UriPartial.Authority);
}
