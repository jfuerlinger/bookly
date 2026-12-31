using System.Text.RegularExpressions;

namespace Bookly.Core.Services;

/// <summary>Recognizes links to Amazon in the text that its app and website share.</summary>
internal static partial class AmazonLink
{
    /// <summary>First link to Amazon, always as https. Everything else in the text is ignored.</summary>
    public static Uri? Find(string? text) =>
        LinkPattern().Matches(text ?? "")
            .Select(m => Uri.TryCreate(m.Value, UriKind.Absolute, out var uri) ? Accept(uri) : null)
            .FirstOrDefault(uri => uri is not null);

    /// <summary>Null for every address that does not belong to Amazon, so that the server never calls anything else.</summary>
    public static Uri? Accept(Uri uri)
    {
        if (uri.UserInfo.Length > 0 || !uri.IsDefaultPort || !(IsShort(uri) || ShopPattern().IsMatch(uri.Host)))
            return null;
        if (uri.Scheme == Uri.UriSchemeHttps)
            return uri;
        return uri.Scheme == Uri.UriSchemeHttp
            ? new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri
            : null;
    }

    public static bool IsShort(Uri uri) => uri.Host is "amzn.eu" or "amzn.to" or "amzn.com" or "a.co";

    /// <summary>Amazon's number of the product. For printed books it is the ISBN-10.</summary>
    public static string? ProductNumber(Uri uri) =>
        !IsShort(uri) && ProductPattern().Match(uri.AbsolutePath) is { Success: true } match
            ? match.Groups[1].Value.ToUpperInvariant()
            : null;

    [GeneratedRegex(@"https?://[^\s<>""]+", RegexOptions.IgnoreCase)]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"^(?:www\.|m\.|smile\.)?amazon\.(?:de|at|com|co\.uk|fr|it|es|nl|pl|se|ie|com\.be|ca|com\.tr|com\.au)$")]
    private static partial Regex ShopPattern();

    [GeneratedRegex(@"/(?:dp(?:/product)?|gp/product(?:/glance)?|gp/aw/d|exec/obidos/ASIN|o/ASIN)/([A-Z0-9]{10})(?:[/?]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex ProductPattern();
}
