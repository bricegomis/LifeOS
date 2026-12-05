using LifeOS.Application.Games;

namespace LifeOS.Api.Games;

/// <summary>
/// Every hour, looks up the BoardGameGeek rating of the games never looked up (BGG was down when they were added, or they were
/// renamed) and refreshes those checked more than 30 days ago (ADR 0029), 30 games at a time. Does nothing without a token.
/// </summary>
public sealed class BggRefresher(IServiceScopeFactory scopes, IBoardGameGeekSource source, ILogger<BggRefresher> logger) : BackgroundService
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
                await scope.ServiceProvider.GetRequiredService<GameLibrary>().RefreshDueBggAsync(BatchSize, StaleAfter, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested) { logger.LogError(e, "Rafraîchissement des notes BoardGameGeek en échec."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
