namespace Bookly.Core.Services;

internal static class CoverUrl
{
    /// <summary>Only absolute web addresses are kept; http is upgraded to avoid mixed content.</summary>
    public static string? ToHttps(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return null;

        if (uri.Scheme == Uri.UriSchemeHttps)
            return url;

        return uri.Scheme == Uri.UriSchemeHttp && uri.IsDefaultPort
            ? $"https://{url["http://".Length..]}"
            : null;
    }
}
