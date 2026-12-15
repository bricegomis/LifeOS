using System.Collections.Concurrent;
using System.Threading.Channels;
using LifeOS.Application.Common;
using LifeOS.Application.Planning;
using LifeOS.Domain.Planning;
using LifeOS.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Planning;

/// <param name="Status">unconfigured (no Microsoft application id), off, code (a sign-in waits for the code to be typed) or on.</param>
/// <param name="CalendarName">Null while the calendar is not created yet (the first pass creates it).</param>
/// <param name="NeedsReconnect">Microsoft refused the token: nothing is sent until a new sign-in.</param>
/// <param name="FailingSince">Since when the passes fail; null while they go through.</param>
/// <param name="PendingChanges">Meals and sessions not yet as they should be in Outlook (only when on).</param>
/// <param name="UserCode">The code to type at <paramref name="VerificationUri"/> while the status is code.</param>
/// <param name="PollSeconds">How often the app asks whether the code was typed.</param>
/// <param name="Message">Why a sign-in just ended without connecting (refused, code expired); only in the poll's answer.</param>
public sealed record OutlookConnectionDto(string Status, string? Account, string? CalendarName, DateTimeOffset? LastCheckedAt,
    DateTimeOffset? LastSentAt, bool NeedsReconnect, DateTimeOffset? FailingSince, string? LastError, int PendingChanges,
    string? UserCode, string? VerificationUri, DateTimeOffset? CodeExpiresAt, int PollSeconds, string? Message = null);

/// <summary>Graph access tokens by household, kept in memory until they are about to expire: the refresh token is used about once an hour.</summary>
public sealed class OutlookTokenCache
{
    private readonly ConcurrentDictionary<Guid, (string Token, DateTimeOffset ExpiresAt)> _tokens = new();

    public string? Get(Guid householdId, DateTimeOffset now) =>
        _tokens.TryGetValue(householdId, out var t) && t.ExpiresAt > now.AddMinutes(2) ? t.Token : null;

    public void Set(Guid householdId, OutlookTokens tokens) => _tokens[householdId] = (tokens.AccessToken, tokens.ExpiresAt);

    public void Forget(Guid householdId) => _tokens.TryRemove(householdId, out _);
}

/// <summary>Wakes the sync before its minute, after a sign-in, so the calendar is created at once.</summary>
public sealed class OutlookSyncSignal
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Wake() => _channel.Writer.TryWrite(true);

    /// <summary>Waits for <paramref name="delay"/> or a wake, whichever comes first.</summary>
    public async Task WaitAsync(TimeSpan delay, CancellationToken ct)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var woken = _channel.Reader.WaitToReadAsync(stop.Token).AsTask();
        await Task.WhenAny(Task.Delay(delay, stop.Token), woken);
        await stop.CancelAsync();
        _channel.Reader.TryRead(out _);
        ct.ThrowIfCancellationRequested();
    }
}

/// <summary>
/// The planner written to an Outlook.com calendar (ADR 0038). The household signs in once with a device code; the API keeps
/// the refresh token encrypted, creates a « LifeOS » calendar and, at each pass, writes there the events of the calendar feed
/// (<see cref="CalendarFeedLibrary.EventsAsync"/>): created, replaced or deleted only when they changed, compared by
/// fingerprint with what it wrote. Events that left the feed's window (more than 4 weeks old) stay in Outlook and are
/// forgotten. What is changed in Outlook is never read.
/// </summary>
public sealed class OutlookSyncLibrary(LifeOSDbContext db, IOutlookCalendar outlook, CalendarFeedLibrary feed, OutlookTokenCache tokens,
    OutlookSyncSignal signal, IDataProtectionProvider protection, TimeProvider clock, ILogger<OutlookSyncLibrary> logger)
{
    public const string CalendarName = "LifeOS";
    private const int MaxCalendarNameTries = 9;
    private readonly IDataProtector _protector = protection.CreateProtector("LifeOS.Planning.Outlook.RefreshToken.v1");

    public async Task<OutlookConnectionDto> GetAsync(Guid householdId, CancellationToken ct)
    {
        var connection = await db.OutlookConnections.AsNoTracking().SingleOrDefaultAsync(c => c.HouseholdId == householdId, ct);
        var pending = connection is { IsConnected: true } && outlook.Enabled ? (await ChangesAsync(connection, ct)).Count : 0;
        return Dto(connection, pending);
    }

    /// <summary>Starts a sign-in (first one, or again to reconnect): Microsoft's code to type, valid about 15 minutes.</summary>
    public async Task<OutlookConnectionDto> StartSignInAsync(Guid householdId, CancellationToken ct)
    {
        if (!outlook.Enabled) throw new ArgumentException("La synchro Outlook n'est pas configurée sur ce serveur.");
        var code = await outlook.StartSignInAsync(ct);
        var now = clock.GetUtcNow();
        var connection = await db.OutlookConnections.SingleOrDefaultAsync(c => c.HouseholdId == householdId, ct);
        if (connection is null) db.OutlookConnections.Add(connection = OutlookConnection.Create(householdId, now));
        connection.StartSignIn(code.DeviceCode, code.UserCode, code.VerificationUri, now.AddSeconds(code.ExpiresInSeconds), code.IntervalSeconds);
        await db.SaveChangesAsync(ct);
        return Dto(connection, 0);
    }

    /// <summary>Asks Microsoft whether the code was typed and approved; connects when it was.</summary>
    public async Task<OutlookConnectionDto> PollSignInAsync(Guid householdId, CancellationToken ct)
    {
        var connection = await db.OutlookConnections.SingleOrDefaultAsync(c => c.HouseholdId == householdId, ct);
        if (connection?.SignInDeviceCode is not { } deviceCode) return await GetAsync(householdId, ct);
        var now = clock.GetUtcNow();
        if (!connection.SignInPending(now))
        {
            await EndSignInAsync(connection, ct);
            return Dto(connection, 0) with { Message = "Le code a expiré : recommence." };
        }
        var result = await outlook.PollSignInAsync(deviceCode, ct);
        switch (result.Status)
        {
            case OutlookSignInResult.Approved:
                connection.SignedIn(result.Tokens!.Account, _protector.Protect(result.Tokens.RefreshToken));
                tokens.Set(householdId, result.Tokens);
                await db.SaveChangesAsync(ct);
                signal.Wake();
                return await GetAsync(householdId, ct);
            case OutlookSignInResult.Over:
                await EndSignInAsync(connection, ct);
                return Dto(connection, 0) with { Message = "Connexion refusée ou code expiré : recommence." };
            default:
                return Dto(connection, 0);
        }
    }

    /// <summary>Abandons a sign-in in progress; a connection already made stays as it is.</summary>
    public async Task<bool> CancelSignInAsync(Guid householdId, CancellationToken ct)
    {
        var connection = await db.OutlookConnections.SingleOrDefaultAsync(c => c.HouseholdId == householdId, ct);
        if (connection is null) return false;
        await EndSignInAsync(connection, ct);
        return true;
    }

    /// <summary>Forgets the token and what was written: the calendar stays in Outlook as it is, no longer updated.</summary>
    public async Task<bool> DisconnectAsync(Guid householdId, CancellationToken ct)
    {
        var connection = await db.OutlookConnections.SingleOrDefaultAsync(c => c.HouseholdId == householdId, ct);
        if (connection is null) return false;
        db.OutlookEvents.RemoveRange(await db.OutlookEvents.Where(e => e.HouseholdId == householdId).ToListAsync(ct));
        db.OutlookConnections.Remove(connection);
        await db.SaveChangesAsync(ct);
        tokens.Forget(householdId);
        return true;
    }

    /// <summary>One pass for every connected household; a household's failure is noted on its connection and never stops the others.</summary>
    public async Task SyncAllAsync(IServiceScopeFactory scopes, CancellationToken ct)
    {
        if (!outlook.Enabled) return;
        var households = await db.OutlookConnections.AsNoTracking()
            .Where(c => c.ProtectedRefreshToken != null && !c.NeedsReconnect).Select(c => c.HouseholdId).ToListAsync(ct);
        foreach (var householdId in households)
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<OutlookSyncLibrary>().SyncAsync(householdId, ct);
        }
    }

    /// <summary>One pass for one household; failures are noted on the connection (never thrown, but cancellation).</summary>
    public async Task SyncAsync(Guid householdId, CancellationToken ct)
    {
        var connection = await db.OutlookConnections.SingleOrDefaultAsync(c => c.HouseholdId == householdId, ct);
        if (connection is not { IsConnected: true, NeedsReconnect: false }) return;
        try
        {
            var sent = await WriteAsync(connection, ct);
            connection.Checked(clock.GetUtcNow(), sent > 0);
        }
        catch (OutlookAuthorizationException e)
        {
            logger.LogWarning("Synchro Outlook du foyer {HouseholdId} : accès refusé, à reconnecter ({Error}).", householdId, e.Message);
            tokens.Forget(householdId);
            connection.Failed(clock.GetUtcNow(), "Microsoft refuse l'accès (mot de passe Microsoft changé, ou accès retiré) : reconnecte le compte.", true);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Synchro Outlook du foyer {HouseholdId} en échec : {Error}", householdId, e.Message);
            connection.Failed(clock.GetUtcNow(), e is TaskCanceledException ? "Microsoft ne répond pas." : e.Message, false);
        }
        await db.SaveChangesAsync(ct);
    }

    /// <returns>The number of events created, replaced or deleted in Outlook.</returns>
    private async Task<int> WriteAsync(OutlookConnection connection, CancellationToken ct)
    {
        var changes = await ChangesAsync(connection, ct);
        if (changes.Forgotten.Count > 0)
        {
            db.OutlookEvents.RemoveRange(changes.Forgotten);
            await db.SaveChangesAsync(ct);
            changes = await ChangesAsync(connection, ct);
        }
        if (connection.CalendarId is not null && changes.Count == 0) return 0;

        var access = await AccessTokenAsync(connection, ct);
        if (connection.CalendarId is null)
        {
            await CreateCalendarAsync(connection, access, ct);
            // What was written belonged to a former calendar: everything is written again.
            db.OutlookEvents.RemoveRange(changes.Written);
            await db.SaveChangesAsync(ct);
            changes = await ChangesAsync(connection, ct);
        }
        var sent = 0;
        try
        {
            foreach (var gone in changes.ToDelete)
            {
                await outlook.DeleteEventAsync(access, gone.EventId, ct);
                db.OutlookEvents.Remove(gone);
                await db.SaveChangesAsync(ct);
                sent++;
            }
            foreach (var (key, content, fingerprint, row) in changes.ToWrite)
            {
                if (row is not null && await outlook.UpdateEventAsync(access, row.EventId, content, ct))
                    row.Written(row.EventId, content.Start, fingerprint);
                else
                {
                    // New, or deleted by hand in Outlook: written again.
                    var id = await outlook.CreateEventAsync(access, connection.CalendarId!, content, ct);
                    if (row is null) db.OutlookEvents.Add(OutlookEvent.Create(connection.HouseholdId, key, id, content.Start, fingerprint));
                    else row.Written(id, content.Start, fingerprint);
                }
                await db.SaveChangesAsync(ct);
                sent++;
            }
        }
        catch (OutlookCalendarMissingException)
        {
            // Deleted by hand in Outlook: the next pass creates a new calendar and writes everything there.
            connection.CalendarLost();
            db.OutlookEvents.RemoveRange(await db.OutlookEvents.Where(e => e.HouseholdId == connection.HouseholdId).ToListAsync(ct));
            await db.SaveChangesAsync(ct);
            signal.Wake();
        }
        return sent;
    }

    private async Task CreateCalendarAsync(OutlookConnection connection, string access, CancellationToken ct)
    {
        for (var n = 1; n <= MaxCalendarNameTries; n++)
        {
            var name = n == 1 ? CalendarName : $"{CalendarName} ({n})";
            if (await outlook.CreateCalendarAsync(access, name, ct) is { } id)
            {
                connection.CalendarCreated(id, name);
                return;
            }
        }
        throw new HttpRequestException($"Impossible de créer le calendrier : les noms « {CalendarName} » à « {CalendarName} ({MaxCalendarNameTries}) » sont pris.");
    }

    private async Task<string> AccessTokenAsync(OutlookConnection connection, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (tokens.Get(connection.HouseholdId, now) is { } cached) return cached;
        string refresh;
        try { refresh = _protector.Unprotect(connection.ProtectedRefreshToken!); }
        catch (System.Security.Cryptography.CryptographicException)
        {
            throw new OutlookAuthorizationException("Le jeton gardé ne se déchiffre plus.");
        }
        var renewed = await outlook.RenewAsync(refresh, ct);
        // Microsoft replaces the refresh token at every use: kept at once.
        connection.TokenRenewed(_protector.Protect(renewed.RefreshToken));
        await db.SaveChangesAsync(ct);
        tokens.Set(connection.HouseholdId, renewed);
        return renewed.AccessToken;
    }

    private sealed record Changes(List<OutlookEvent> Written, List<OutlookEvent> Forgotten, List<OutlookEvent> ToDelete,
        List<(string Key, OutlookEventContent Content, string Fingerprint, OutlookEvent? Row)> ToWrite)
    {
        public int Count => ToDelete.Count + ToWrite.Count;
    }

    /// <summary>What the feed wants against what was written: to delete, to create or replace, and old events to forget.</summary>
    private async Task<Changes> ChangesAsync(OutlookConnection connection, CancellationToken ct)
    {
        var wanted = (await feed.EventsAsync(connection.HouseholdId, ct))
            .GroupBy(e => e.Uid).ToDictionary(g => g.Key, g => OutlookEventContent.From(g.First()));
        var written = await db.OutlookEvents.Where(e => e.HouseholdId == connection.HouseholdId).ToListAsync(ct);
        var windowStart = ParisTime.At(PlanningClock.Today(clock).AddDays(-CalendarFeedLibrary.PastDays), TimeOnly.MinValue);
        var gone = written.Where(w => !wanted.ContainsKey(w.Key)).ToList();
        var byKey = written.ToDictionary(w => w.Key);
        var toWrite = wanted.Select(w => (w.Key, Content: w.Value, Fingerprint: w.Value.Fingerprint(), Row: byKey.GetValueOrDefault(w.Key)))
            .Where(w => w.Row is null || w.Row.Fingerprint != w.Fingerprint).ToList();
        return new Changes(written, gone.Where(g => g.StartsAt < windowStart).ToList(), gone.Where(g => g.StartsAt >= windowStart).ToList(), toWrite);
    }

    private async Task EndSignInAsync(OutlookConnection connection, CancellationToken ct)
    {
        connection.CancelSignIn();
        if (!connection.IsConnected) db.OutlookConnections.Remove(connection);
        await db.SaveChangesAsync(ct);
    }

    private OutlookConnectionDto Dto(OutlookConnection? c, int pending)
    {
        var now = clock.GetUtcNow();
        var status = !outlook.Enabled ? "unconfigured"
            : c is null ? "off"
            : c.SignInPending(now) ? "code"
            : c.IsConnected ? "on"
            : "off";
        var code = status == "code";
        return new OutlookConnectionDto(status, c?.Account, c?.CalendarName, c?.LastCheckedAt, c?.LastSentAt, c?.NeedsReconnect ?? false,
            c?.FailingSince, c?.LastError, pending, code ? c!.SignInUserCode : null, code ? c!.SignInUri : null,
            code ? c!.SignInExpiresAt : null, code ? c!.SignInIntervalSeconds : 0);
    }
}

/// <summary>
/// Every minute, or at once after a sign-in, one pass of the Outlook sync for each connected household (ADR 0038).
/// <c>Outlook:Sync</c> set to false stops it (tests run <see cref="OutlookSyncLibrary.SyncAllAsync"/> by hand).
/// </summary>
public sealed class OutlookSyncWorker(IServiceScopeFactory scopes, OutlookSyncSignal signal, IConfiguration configuration,
    ILogger<OutlookSyncWorker> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Outlook:Sync", true)) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<OutlookSyncLibrary>().SyncAllAsync(scopes, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested) { logger.LogError(e, "Synchro Outlook en échec."); }
            try { await signal.WaitAsync(Every, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }
}
