using LifeOS.Application.VideoGames;

namespace LifeOS.Api.VideoGames;

/// <summary>
/// Every hour, looks up the IGDB data of the games never looked up (IGDB was down when they were added, or they were renamed)
/// and refreshes those checked more than 30 days ago (ADR 0042), 30 games at a time. Does nothing without IGDB credentials.
/// </summary>
public sealed class IgdbRefresher(IServiceScopeFactory scopes, IIgdbSource source, ILogger<IgdbRefresher> logger) : BackgroundService
{
    public static readonly TimeSpan StaleAfter = TimeSpan.FromDays(30);
    public const int BatchSize = 30;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!source.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<VideoGameLibrary>().RefreshDueIgdbAsync(BatchSize, StaleAfter, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested) { logger.LogError(e, "Rafraîchissement des données IGDB en échec."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
