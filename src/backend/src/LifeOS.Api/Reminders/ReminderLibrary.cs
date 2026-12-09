using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Households;
using LifeOS.Application.Health.Contracts;
using LifeOS.Application.Reminders;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Application.Tasks.Contracts;
using LifeOS.Domain.Reminders;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LifeOS.Api.Reminders;

/// <param name="MorningAt">hh:mm, or null for no morning reminder; same for noon and evening.</param>
/// <param name="TimedTasks">Todos and household routines with a time notify at their time (ADR 0034).</param>
public sealed record ReminderSettingsRequest(TimeOnly? MorningAt, TimeOnly? NoonAt, TimeOnly? EveningAt, bool Supplements = true,
    bool SportRoutines = true, bool Tasks = true, bool EveningRecap = true, bool TimedTasks = true);

/// <param name="Available">False when the API has no VAPID keys: notifications cannot be used.</param>
/// <param name="PublicKey">The VAPID public key the browser subscribes with.</param>
/// <param name="Devices">Number of devices of the account subscribed.</param>
public sealed record ReminderSettingsDto(bool Available, string? PublicKey, TimeOnly? MorningAt, TimeOnly? NoonAt, TimeOnly? EveningAt,
    bool Supplements, bool SportRoutines, bool Tasks, bool EveningRecap, int Devices, bool TimedTasks);

/// <param name="Kind">summary, task, streak, claude or test.</param>
/// <param name="Url">The app page it opens, as a hash route.</param>
public sealed record NotificationDto(Guid Id, string Kind, string Title, string Body, string Url, DateTimeOffset SentAt, bool Read);

/// <summary>The bell (ADR 0034): the account's notifications of the last 30 days, newest first.</summary>
public sealed record NotificationsDto(int Unread, IReadOnlyList<NotificationDto> Items);

/// <summary>A browser's push subscription, as <c>PushSubscription.toJSON()</c> gives it.</summary>
public sealed record PushDeviceRequest(
    [property: Required, StringLength(PushDevice.MaxEndpointLength)] string Endpoint,
    [property: Required] PushDeviceKeys Keys);

public sealed record PushDeviceKeys([property: Required, StringLength(200)] string P256dh, [property: Required, StringLength(100)] string Auth);


/// <summary>
/// Reminders of an account (ADR 0024), a synthesis module: settings and devices are filtered on the household and the
/// account, the content of a reminder is read from the published contracts of Tasks, Sport and Health.
/// </summary>
public sealed class ReminderLibrary(LifeOSDbContext db, TaskReadContract tasks, SportReadContract sport, HealthReadContract health,
    ReminderPush push, IOptions<WebPushOptions> options, TimeProvider clock)
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    /// <summary>Date and time of day in Paris, the household's time zone.</summary>
    public (DateOnly Day, TimeOnly Time) Now()
    {
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Paris);
        return (DateOnly.FromDateTime(local.DateTime), TimeOnly.FromDateTime(local.DateTime));
    }

    private IQueryable<PushDevice> Devices(Guid householdId, Guid userId) =>
        db.PushDevices.Where(d => d.HouseholdId == householdId && d.OwnerUserId == userId);

    public async Task<ReminderSettingsDto> GetAsync(HouseholdContext household, CancellationToken ct)
    {
        var settings = await db.ReminderSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.HouseholdId == household.HouseholdId && s.OwnerUserId == household.UserId, ct);
        return await DtoAsync(household, settings ?? ReminderSettings.Create(household.HouseholdId, household.UserId, clock.GetUtcNow()), ct);
    }

    public async Task<ReminderSettingsDto> SaveAsync(HouseholdContext household, ReminderSettingsRequest request, CancellationToken ct)
    {
        var settings = await db.ReminderSettings
            .FirstOrDefaultAsync(s => s.HouseholdId == household.HouseholdId && s.OwnerUserId == household.UserId, ct);
        if (settings is null)
        {
            settings = ReminderSettings.Create(household.HouseholdId, household.UserId, clock.GetUtcNow());
            db.ReminderSettings.Add(settings);
        }
        settings.Update(request.MorningAt, request.NoonAt, request.EveningAt, new ReminderSwitches(request.Supplements, request.SportRoutines,
            request.Tasks, request.EveningRecap, request.TimedTasks), clock.GetUtcNow());
        // A time set to now or before today does not send at once what is already past.
        var (day, time) = Now();
        foreach (var moment in settings.DueMoments(day, time)) settings.MarkSent(moment, day);
        await db.SaveChangesAsync(ct);
        return await DtoAsync(household, settings, ct);
    }

    private async Task<ReminderSettingsDto> DtoAsync(HouseholdContext household, ReminderSettings s, CancellationToken ct)
    {
        var o = options.Value;
        return new ReminderSettingsDto(o.Enabled, o.Enabled ? o.PublicKey : null, s.MorningAt, s.NoonAt, s.EveningAt, s.Supplements,
            s.SportRoutines, s.Tasks, s.EveningRecap, await Devices(household.HouseholdId, household.UserId).CountAsync(ct), s.TimedTasks);
    }

    /// <summary>Subscribes the device; an address already known moves to the caller's account with its new keys.</summary>
    public async Task SubscribeAsync(HouseholdContext household, PushDeviceRequest request, CancellationToken ct)
    {
        if (!options.Value.Enabled) throw new ArgumentException("Les notifications ne sont pas configurées sur le serveur.");
        var device = PushDevice.Create(household.HouseholdId, household.UserId, request.Endpoint.Trim(), request.Keys.P256dh, request.Keys.Auth,
            clock.GetUtcNow());
        var known = await db.PushDevices.Where(d => d.Endpoint == device.Endpoint).ToListAsync(ct);
        db.PushDevices.RemoveRange(known);
        db.PushDevices.Add(device);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> UnsubscribeAsync(HouseholdContext household, string endpoint, CancellationToken ct)
    {
        var device = await Devices(household.HouseholdId, household.UserId).FirstOrDefaultAsync(d => d.Endpoint == endpoint.Trim(), ct);
        if (device is null) return false;
        db.PushDevices.Remove(device);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public Task<List<PushDevice>> DevicesAsync(Guid householdId, Guid userId, CancellationToken ct) =>
        Devices(householdId, userId).AsNoTracking().ToListAsync(ct);

    /// <summary>
    /// What is left today for the account, from the contracts: todos and household routines of the household, sport routines
    /// of the household's main profile, the account's supplements and check-in.
    /// </summary>
    public async Task<ReminderDay> DayAsync(Guid householdId, Guid userId, CancellationToken ct)
    {
        var today = tasks.Today();
        var todos = await tasks.OpenTodosAsync(householdId, ct);
        var dues = (await tasks.RoutineDuesAsync(householdId, today, ct)).Where(d => d.IsOpen).ToList();
        var tasksToday = todos.Count(t => t.DueOn == today) + dues.Count(d => d.DueOn == today);
        var tasksLate = todos.Count(t => t.IsLate) + dues.Count(d => d.IsLate);

        var routines = new List<ReminderRoutine>();
        var profile = await db.MemberProfiles.Where(p => p.HouseholdId == householdId)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);
        if (profile is { } profileId)
            routines = (await sport.RoutinesAsync(householdId, profileId, 0, ct))
                .Where(r => r.PlannedToday && !r.CompletedToday).Select(r => new ReminderRoutine(r.Routine.Name, r.Routine.Moment)).ToList();

        var healthToday = await health.TodayAsync(householdId, userId, ct);
        return new ReminderDay(healthToday.SupplementsLeft, routines, tasksToday, tasksLate, healthToday.CheckinDone);
    }

    /// <summary>
    /// Todos and household routines due today (Paris) at a time with a notification asked, not done: todos of that day, and
    /// routines whose open due day is today.
    /// </summary>
    public async Task<IReadOnlyList<TimedTask>> TimedTasksAsync(Guid householdId, CancellationToken ct)
    {
        var today = tasks.Today();
        var todos = (await tasks.OpenTodosAsync(householdId, ct))
            .Where(t => t.DueOn == today && t.DueAt is not null && t.RemindMinutesBefore is not null)
            .Select(t => new TimedTask("todo", t.Id, t.Title, t.DueAt!.Value, t.RemindMinutesBefore!.Value, t.DurationMinutes));
        var routines = (await tasks.RoutineDuesAsync(householdId, today, ct))
            .Where(d => d.IsOpen && d.DueOn == today && d.At is not null && d.RemindMinutesBefore is not null)
            .Select(d => new TimedTask("routine", d.RoutineId, d.Title, d.At!.Value, d.RemindMinutesBefore!.Value, d.DurationMinutes));
        return todos.Concat(routines).ToList();
    }

    private IQueryable<SentNotification> Notifications(Guid householdId, Guid userId) =>
        db.SentNotifications.Where(n => n.HouseholdId == householdId && n.OwnerUserId == userId);

    /// <summary>
    /// Keeps the notification for the bell and pushes it to the account's devices, once per key: a key already sent sends
    /// nothing and returns null.
    /// </summary>
    public async Task<SentNotification?> NotifyAsync(Guid householdId, Guid userId, string kind, string key, ReminderMessage message,
        CancellationToken ct)
    {
        if (await Notifications(householdId, userId).AnyAsync(n => n.Key == key, ct)) return null;
        var notification = SentNotification.Create(householdId, userId, kind, key, message.Title, message.Body, message.Url, clock.GetUtcNow());
        db.SentNotifications.Add(notification);
        await db.SaveChangesAsync(ct);
        await push.SendAsync(await DevicesAsync(householdId, userId, ct), notification, ct);
        return notification;
    }

    public async Task<NotificationsDto> NotificationsAsync(HouseholdContext household, CancellationToken ct)
    {
        var since = clock.GetUtcNow() - SentNotification.KeptFor;
        var items = await Notifications(household.HouseholdId, household.UserId).AsNoTracking().Where(n => n.SentAt >= since)
            .OrderByDescending(n => n.SentAt).ThenByDescending(n => n.Id)
            .Select(n => new NotificationDto(n.Id, n.Kind, n.Title, n.Body, n.Url, n.SentAt, n.ReadAt != null))
            .ToListAsync(ct);
        return new NotificationsDto(items.Count(n => !n.Read), items);
    }

    public async Task<bool> MarkReadAsync(HouseholdContext household, Guid id, CancellationToken ct)
    {
        var notification = await Notifications(household.HouseholdId, household.UserId).FirstOrDefaultAsync(n => n.Id == id, ct);
        if (notification is null) return false;
        notification.MarkRead(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task MarkAllReadAsync(HouseholdContext household, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await Notifications(household.HouseholdId, household.UserId).Where(n => n.ReadAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(n => n.ReadAt, now), ct);
    }

    /// <summary>Forgets every account's notifications older than 30 days.</summary>
    public Task<int> ForgetOldAsync(CancellationToken ct)
    {
        var before = clock.GetUtcNow() - SentNotification.KeptFor;
        return db.SentNotifications.Where(n => n.SentAt < before).ExecuteDeleteAsync(ct);
    }
}
