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
    /// <summary>The payload the Angular service worker shows, opening <see cref="ReminderMessage.Url"/> on a tap.</summary>
    public static string Payload(ReminderMessage message) => JsonSerializer.Serialize(new
    {
        notification = new
        {
            title = message.Title,
            body = message.Body,
            icon = "icon-192.png",
            tag = "lifeos-reminder",
            data = new { onActionClick = new { @default = new { operation = "navigateLastFocusedOrOpen", url = message.Url } } },
        },
    });

    /// <returns>Number of devices reached.</returns>
    public async Task<int> SendAsync(IReadOnlyList<PushDevice> devices, ReminderMessage message, CancellationToken ct)
    {
        var o = options.Value;
        if (!o.Enabled || devices.Count == 0) return 0;
        using var vapid = new VapidAuthentication(o.PublicKey!, o.PrivateKey!) { Subject = o.Subject };
        var payload = new PushMessage(Payload(message)) { TimeToLive = 3600, Urgency = PushMessageUrgency.Normal, Topic = "reminder" };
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
/// Every minute, sends the reminders whose time has come (ADR 0024): for each account with settings and at least one device,
/// the due moments of the day, composed from the contracts; a moment is marked sent even when nothing was left to say.
/// </summary>
public sealed class ReminderSender(IServiceScopeFactory scopes, IOptions<WebPushOptions> options, ILogger<ReminderSender> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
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
        var push = scope.ServiceProvider.GetRequiredService<ReminderPush>();
        var (day, time) = library.Now();
        var accounts = await db.ReminderSettings
            .Where(s => db.PushDevices.Any(d => d.HouseholdId == s.HouseholdId && d.OwnerUserId == s.OwnerUserId))
            .ToListAsync(ct);
        foreach (var settings in accounts)
        {
            var moments = settings.DueMoments(day, time);
            if (moments.Count == 0) continue;
            var reminderDay = await library.DayAsync(settings.HouseholdId, settings.OwnerUserId, ct);
            var choices = new ReminderChoices(settings.Supplements, settings.SportRoutines, settings.Tasks, settings.EveningRecap);
            var devices = await library.DevicesAsync(settings.HouseholdId, settings.OwnerUserId, ct);
            foreach (var moment in moments)
            {
                if (ReminderComposer.Compose(moment, choices, reminderDay) is { } message) await push.SendAsync(devices, message, ct);
                settings.MarkSent(moment, day);
            }
            await db.SaveChangesAsync(ct);
        }
    }
}
