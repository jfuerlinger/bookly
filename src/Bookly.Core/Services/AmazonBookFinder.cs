using System.Net;
using Bookly.Core.Isbn;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Bookly.Core.Services;

/// <summary>
/// Follows the short links of the Amazon app until the address names the product. The client must not follow
/// redirects itself, because each address is checked first. Only for products without an ISBN-10 the product
/// page is needed, which <see cref="AmazonProvider"/> reads with all its restraint.
/// </summary>
public sealed class AmazonBookFinder(
    HttpClient httpClient,
    AmazonProvider products,
    IConfiguration configuration,
    ILogger<AmazonBookFinder> logger) : IAmazonBookFinder
{
    private const int MaxRedirects = 5;

    public async Task<AmazonFind> FindAsync(string? text, CancellationToken cancellationToken = default)
    {
        if (AmazonLink.Find(text) is not { } link)
            return new(AmazonFindOutcome.NoProduct);

        try
        {
            var number = AmazonLink.ProductNumber(link);
            if (number is null && AmazonLink.IsShort(link))
            {
                if (!AmazonProvider.IsEnabled(configuration))
                    return new(AmazonFindOutcome.Unavailable);
                number = await FollowAsync(link, cancellationToken);
            }

            if (number is null)
                return new(AmazonFindOutcome.NoProduct);
            if (IsbnValidator.IsValidIsbn10(number))
                return new(AmazonFindOutcome.Found, number);
            return await products.FindIsbnAsync(number, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Amazon did not answer for a shared link");
            return new(AmazonFindOutcome.Unavailable);
        }
    }

    private async Task<string?> FollowAsync(Uri link, CancellationToken cancellationToken)
    {
        for (var i = 0; i < MaxRedirects; i++)
        {
            using var response = await httpClient.GetAsync(link, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;
            if ((int)response.StatusCode is < 300 or >= 400 || response.Headers.Location is not { } location)
                throw new HttpRequestException($"No redirect but status {(int)response.StatusCode}", null, response.StatusCode);

            if (AmazonLink.Accept(new Uri(link, location)) is not { } next)
                return null;
            if (AmazonLink.ProductNumber(next) is { } number)
                return number;
            link = next;
        }
        return null;
    }
}
