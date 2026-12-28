using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace Bookly.Ui.Security.OwnLogin;

/// <summary>Anybody can register programs, so those that nobody uses must not pile up.</summary>
internal sealed class OAuthCleanup(IServiceScopeFactory scopes, TimeProvider time, ILogger<OAuthCleanup> logger) : BackgroundService
{
    public const string LastUsed = "last_used";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await CleanAsync(scope.ServiceProvider, time.GetUtcNow(), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Cleaning up registered programs failed");
            }
        }
    }

    internal static async Task CleanAsync(IServiceProvider services, DateTimeOffset now, CancellationToken ct)
    {
        await services.GetRequiredService<IOpenIddictTokenManager>().PruneAsync(now.AddDays(-1), ct);
        await services.GetRequiredService<IOpenIddictAuthorizationManager>().PruneAsync(now.AddDays(-1), ct);

        var applications = services.GetRequiredService<IOpenIddictApplicationManager>();
        var authorizations = services.GetRequiredService<IOpenIddictAuthorizationManager>();
        var unused = new List<object>();
        await foreach (var application in applications.ListAsync(cancellationToken: ct))
        {
            var properties = await applications.GetPropertiesAsync(application, ct);
            if (!properties.TryGetValue(LastUsed, out var used) || used.GetDateTimeOffset() < now.AddDays(-2))
                unused.Add(application);
        }
        foreach (var application in unused)
        {
            var id = (await applications.GetIdAsync(application, ct))!;
            if (!await authorizations.FindByApplicationIdAsync(id, ct).AnyAsync(ct))
                await applications.DeleteAsync(application, ct);
        }
    }
}
