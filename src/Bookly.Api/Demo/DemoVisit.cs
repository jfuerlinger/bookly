using Bookly.Contracts;
using Bookly.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Api.Demo;

/// <summary>Whether the current request comes from a visitor without an account, and which database they work in.</summary>
public sealed class DemoVisit
{
    public DbContextOptions<BooklyDbContext>? Database { get; private set; }

    public bool IsActive => Database is not null;

    public void Start(DbContextOptions<BooklyDbContext> database) => Database = database;
}

/// <summary>Has to run before anything that uses the database, and after <see cref="Security.ApiKeyMiddleware"/>.</summary>
internal sealed class DemoMiddleware(RequestDelegate next, DemoLibraries libraries)
{
    public async Task InvokeAsync(HttpContext context, DemoVisit visit)
    {
        if (context.Request.Path.StartsWithSegments("/api")
            && context.Request.Headers[UserHeader.Demo].FirstOrDefault() is { } header)
        {
            if (!Guid.TryParseExact(header, "N", out var visitor))
            {
                await Results.Problem(
                        detail: $"Die Kennung der Demo ist ungültig ({UserHeader.Demo}).",
                        statusCode: StatusCodes.Status400BadRequest)
                    .ExecuteAsync(context);
                return;
            }
            visit.Start(libraries.Open(visitor));
        }
        await next(context);
    }
}

internal static class DemoExtensions
{
    /// <summary>Has to follow the registration of the real database, which it wraps.</summary>
    public static void AddDemo(this IServiceCollection services)
    {
        services.AddSingleton<DemoLibraries>();
        services.AddScoped<DemoVisit>();

        var real = services.Last(s => s.ServiceType == typeof(BooklyDbContext)).ImplementationFactory
            ?? throw new InvalidOperationException("The database has to be registered first.");
        services.AddScoped(provider => provider.GetRequiredService<DemoVisit>().Database is { } demo
            ? new DemoDbContext(demo)
            : (BooklyDbContext)real(provider));
    }
}
