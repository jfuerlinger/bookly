using Bookly.Core.UseCases;

namespace Bookly.Api;

/// <summary>Asks the catalogs in the background for genres that are still missing; recommendations need them.</summary>
internal sealed class GenreWorker(IServiceScopeFactory scopes, ILogger<GenreWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var filled = await scope.ServiceProvider.GetRequiredService<IFillMissingGenresUseCase>().ExecuteAsync(stoppingToken);
                if (filled > 0)
                    logger.LogInformation("Genres added to {Count} books", filled);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Adding missing genres failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
