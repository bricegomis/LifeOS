using LifeOS.Application.Screen;

namespace LifeOS.Api.Screen;

/// <summary>
/// Every hour, looks up the public ratings of the titles never looked up (a site was down when they were added) and
/// refreshes those checked more than 30 days ago (ADR 0027), 30 titles at a time. Does nothing without a key.
/// </summary>
public sealed class PublicRatingsRefresher(IServiceScopeFactory scopes, IPublicRatingsSource source, ILogger<PublicRatingsRefresher> logger)
    : BackgroundService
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
                await scope.ServiceProvider.GetRequiredService<ScreenLibrary>().RefreshDueRatingsAsync(BatchSize, StaleAfter, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested) { logger.LogError(e, "Rafraîchissement des notes du public en échec."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
