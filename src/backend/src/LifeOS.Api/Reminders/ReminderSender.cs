using System.Net;
using System.Text.Json;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using LifeOS.Application.Reminders;
using LifeOS.Domain.Reminders;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LifeOS.Api.Reminders;

/// <summary>Sends a Web Push notification to the devices of an account; forgets the devices the push service no longer knows.</summary>
public sealed class ReminderPush(PushServiceClient client, IOptions<WebPushOptions> options, LifeOSDbContext db, ILogger<ReminderPush> logger)
{
    /// <summary>
    /// The payload the Angular service worker shows, opening the notification's message on a tap (the message leads to
    /// its page). Its own tag: a notification never replaces another one on the device.
    /// </summary>
    public static string Payload(SentNotification notification) => JsonSerializer.Serialize(new
    {
        notification = new
        {
            title = notification.Title,
            body = notification.Body,
            icon = "icon-192.png",
            tag = $"lifeos-{notification.Id:N}",
            data = new { onActionClick = new { @default = new { operation = "navigateLastFocusedOrOpen", url = $"#/notifications/{notification.Id}" } } },
        },
    });

    /// <returns>Number of devices reached.</returns>
    public async Task<int> SendAsync(IReadOnlyList<PushDevice> devices, SentNotification notification, CancellationToken ct)
    {
        var o = options.Value;
        if (!o.Enabled || devices.Count == 0) return 0;
        using var vapid = new VapidAuthentication(o.PublicKey!, o.PrivateKey!) { Subject = o.Subject };
        // High urgency: with a normal one Apple waits for a moment good for the battery, which a sleeping iPhone may not
        // reach within the hour the message lives, and the notification is dropped (a test sent with the app open arrives).
        var payload = new PushMessage(Payload(notification)) { TimeToLive = 3600, Urgency = PushMessageUrgency.High };
        var reached = 0;
        foreach (var device in devices)
        {
            var subscription = new PushSubscription { Endpoint = device.Endpoint };
            subscription.SetKey(PushEncryptionKeyName.P256DH, device.P256dh);
            subscription.SetKey(PushEncryptionKeyName.Auth, device.Auth);
            try
            {
                await client.RequestPushMessageDeliveryAsync(subscription, payload, vapid, ct);
                reached++;
            }
            catch (PushServiceClientException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                await db.PushDevices.Where(d => d.Id == device.Id).ExecuteDeleteAsync(ct);
            }
            catch (Exception e) when (e is PushServiceClientException or HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                logger.LogWarning(e, "Notification non remise à un appareil.");
            }
        }
        return reached;
    }
}

/// <summary>
/// Every minute (ADR 0024, ADR 0034), for each account with settings: the summaries of the moments whose time has come, and
/// the tasks with a time whose notification is due. Each is kept for the bell and pushed to the account's devices when the
/// VAPID keys are configured; a moment is marked sent even when nothing was left to say. Notifications older than 30 days
/// are forgotten. <c>Reminders:Sender</c> set to false stops it (tests run it by hand).
/// </summary>
public sealed class ReminderSender(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<ReminderSender> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Reminders:Sender", true)) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try { await RunOnceAsync(stoppingToken); }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested) { logger.LogError(e, "Envoi des rappels en échec."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LifeOSDbContext>();
        var library = scope.ServiceProvider.GetRequiredService<ReminderLibrary>();
        var (day, time) = library.Now();
        await library.ForgetOldAsync(ct);
        // An account with a device but settings never saved gets the defaults the settings page shows (streak at 20:00,
        // tasks at their time), instead of being skipped.
        var unset = await db.PushDevices
            .Where(d => !db.ReminderSettings.Any(s => s.HouseholdId == d.HouseholdId && s.OwnerUserId == d.OwnerUserId))
            .Select(d => new { d.HouseholdId, d.OwnerUserId }).Distinct().ToListAsync(ct);
        if (unset.Count > 0)
        {
            var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
            db.ReminderSettings.AddRange(unset.Select(a => ReminderSettings.Create(a.HouseholdId, a.OwnerUserId, now)));
            await db.SaveChangesAsync(ct);
        }
        var accounts = await db.ReminderSettings.AsNoTracking().Select(s => s.Id).ToListAsync(ct);
        foreach (var id in accounts)
        {
            // Its own scope: an account that fails leaves nothing half-saved behind and does not hold the others back.
            using var account = scopes.CreateScope();
            try { await RemindAsync(account.ServiceProvider, id, day, time, ct); }
            catch (Exception e) when (!ct.IsCancellationRequested) { logger.LogError(e, "Rappels en échec pour les réglages {Settings}.", id); }
        }
    }

    private static async Task RemindAsync(IServiceProvider services, Guid settingsId, DateOnly day, TimeOnly time, CancellationToken ct)
    {
        var db = services.GetRequiredService<LifeOSDbContext>();
        var library = services.GetRequiredService<ReminderLibrary>();
        if (await db.ReminderSettings.FirstOrDefaultAsync(s => s.Id == settingsId, ct) is not { } settings) return;
        var moments = settings.DueMoments(day, time);
        if (moments.Count > 0)
        {
            var reminderDay = await library.DayAsync(settings.HouseholdId, settings.OwnerUserId, settings.PendingGroupsOn, ct);
            var choices = new ReminderChoices(settings.Supplements, settings.SportRoutines, settings.Tasks, settings.EveningRecap, settings.Goals);
            foreach (var moment in moments)
            {
                if (ReminderComposer.Compose(moment, choices, reminderDay) is { } message)
                    await library.NotifyAsync(settings.HouseholdId, settings.OwnerUserId, "summary", $"summary:{moment}:{day:yyyy-MM-dd}", message, ct);
                settings.MarkSent(moment, day);
            }
            await db.SaveChangesAsync(ct);
        }
        if (settings.StreakAt is { } streakAt && ReminderSettings.IsDue(streakAt, time)
            && await library.StreaksAtStakeAsync(settings.HouseholdId, settings.OwnerUserId, ct) is { } streaks)
            await library.NotifyAsync(settings.HouseholdId, settings.OwnerUserId, "streak", $"streak:{day:yyyy-MM-dd}", streaks, ct);
        if (RoutineNudges.DueAt(settings.RoutineNudgesAt, time) is { } nudgeAt
            && await library.RoutineNudgeAsync(settings.HouseholdId, settings.OwnerUserId, settings.RoutineNudgesAt, nudgeAt, ct) is { } nudge)
            await library.NotifyAsync(settings.HouseholdId, settings.OwnerUserId, "routine", $"routines:{day:yyyy-MM-dd}:{nudgeAt:HHmm}", nudge, ct);
        if (settings.TimedTasks)
            foreach (var due in TimedTaskReminders.Due(await library.TimedTasksAsync(settings.HouseholdId, settings.OwnerUserId, ct), day, time))
                await library.NotifyAsync(settings.HouseholdId, settings.OwnerUserId, "task", due.Key, due.Message, ct);
    }
}
