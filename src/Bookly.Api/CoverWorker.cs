using Bookly.Core.UseCases;

namespace Bookly.Api;

/// <summary>Loads missing covers in the background, so that the library shows them without waiting.</summary>
internal sealed class CoverWorker(IServiceScopeFactory scopes, ILogger<CoverWorker> logger) : BackgroundService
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
                var loaded = await scope.ServiceProvider.GetRequiredService<IFillMissingCoversUseCase>().ExecuteAsync(stoppingToken);
                if (loaded > 0)
                    logger.LogInformation("{Count} missing covers loaded", loaded);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Loading missing covers failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
