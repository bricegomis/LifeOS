using System.Threading.Channels;
using LifeOS.Application.Notes;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Notes;

public static class NotesModule
{
    /// <summary>Management code shared by the Notes endpoints and the assistant tools (ADR 0046).</summary>
    public static IServiceCollection AddNoteLibraries(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<NoteLibrary>().AddScoped<NoteFiles>().AddSingleton<LinkTitleSignal>();
        if (configuration.GetValue("Notes:LinkTitles", true)) services.AddHostedService<LinkTitleWorker>();
        return services;
    }
}

/// <summary>Wakes the worker as soon as a lone link is noted.</summary>
public sealed class LinkTitleSignal
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Ring() => _channel.Writer.TryWrite(true);

    public ValueTask<bool> WaitAsync(CancellationToken ct) => _channel.Reader.ReadAsync(ct);
}

/// <summary>
/// Reads the page titles of the links noted alone (ADR 0046): the note is saved first, its title comes a moment later. The
/// wish is stored with the note, so what a restart interrupted is read at startup. One try per link.
/// </summary>
public sealed class LinkTitleWorker(IServiceScopeFactory scopes, LinkTitleSignal signal, ILogger<LinkTitleWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await RunOnceAsync(scopes, stoppingToken); }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested) { logger.LogError(e, "Lecture des titres de liens en échec."); }
            await signal.WaitAsync(stoppingToken);
        }
    }

    public static async Task RunOnceAsync(IServiceScopeFactory scopes, CancellationToken ct)
    {
        List<Guid> waiting;
        using (var scope = scopes.CreateScope())
            waiting = await scope.ServiceProvider.GetRequiredService<LifeOSDbContext>().NotePages
                .Where(p => p.WantsLinkTitle).OrderByDescending(p => p.CreatedAt).Select(p => p.Id).Take(50).ToListAsync(ct);
        // A slow site never holds the others back; each has its own database context.
        await Parallel.ForEachAsync(waiting, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (id, token) =>
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<LifeOSDbContext>();
            var source = scope.ServiceProvider.GetRequiredService<ILinkTitleSource>();
            var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            var link = (await db.NotePages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, token))?.LoneLink;
            var title = link is null ? null : await source.ReadAsync(link, token);
            // The note is read again after the call: it may have been written, titled or deleted meanwhile.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                db.ChangeTracker.Clear();
                var page = await db.NotePages.SingleOrDefaultAsync(p => p.Id == id, token);
                if (page is null) return;
                page.SetLinkTitle(page.LoneLink == link ? title : null, clock.GetUtcNow());
                try { await db.SaveChangesAsync(token); return; }
                catch (DbUpdateConcurrencyException) { /* Written at that very moment: read it again. */ }
            }
        });
    }
}
