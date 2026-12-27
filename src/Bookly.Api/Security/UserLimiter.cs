using System.Globalization;
using System.Threading.RateLimiting;
using Bookly.Core.Services;
using Microsoft.AspNetCore.RateLimiting;

namespace Bookly.Api.Security;

/// <summary>
/// Keeps one user from slowing Bookly down for all others or from using up the quota of the book catalogs.
/// Far above what a person does by hand.
/// </summary>
internal static class UserLimiter
{
    /// <summary>For calls that ask foreign services.</summary>
    public const string Lookup = "lookup";
    /// <summary>For calls that work on the whole library.</summary>
    public const string Bulk = "bulk";

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static void AddUserLimiter(this IServiceCollection services) => services.AddRateLimiter(options =>
    {
        // A page with many covers causes one call for each of them
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => PerUser(context, 1200));
        options.AddPolicy(Lookup, context => PerUser(context, 40));
        options.AddPolicy(Bulk, context => PerUser(context, 10));
        options.OnRejected = async (rejected, ct) =>
        {
            var response = rejected.HttpContext.Response;
            var wait = rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter) ? retryAfter : Window;
            response.Headers.RetryAfter = Math.Ceiling(wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            await Results.Problem(
                    detail: "Das waren zu viele Anfragen in kurzer Zeit. Bitte warte eine Minute.",
                    statusCode: StatusCodes.Status429TooManyRequests)
                .ExecuteAsync(rejected.HttpContext);
        };
    });

    private static RateLimitPartition<string> PerUser(HttpContext context, int perMinute) =>
        context.Request.Path.StartsWithSegments("/api")
            ? RateLimitPartition.GetFixedWindowLimiter(
                context.RequestServices.GetRequiredService<CurrentUser>().Id.ToString(CultureInfo.InvariantCulture),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = Window })
            : RateLimitPartition.GetNoLimiter("");
}
