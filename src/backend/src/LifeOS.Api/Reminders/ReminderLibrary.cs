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
public sealed record ReminderSettingsRequest(TimeOnly? MorningAt, TimeOnly? NoonAt, TimeOnly? EveningAt, bool Supplements = true,
    bool SportRoutines = true, bool Tasks = true, bool EveningRecap = true);

/// <param name="Available">False when the API has no VAPID keys: notifications cannot be used.</param>
/// <param name="PublicKey">The VAPID public key the browser subscribes with.</param>
/// <param name="Devices">Number of devices of the account subscribed.</param>
public sealed record ReminderSettingsDto(bool Available, string? PublicKey, TimeOnly? MorningAt, TimeOnly? NoonAt, TimeOnly? EveningAt,
    bool Supplements, bool SportRoutines, bool Tasks, bool EveningRecap, int Devices);

/// <summary>A browser's push subscription, as <c>PushSubscription.toJSON()</c> gives it.</summary>
public sealed record PushDeviceRequest(
    [property: Required, StringLength(PushDevice.MaxEndpointLength)] string Endpoint,
    [property: Required] PushDeviceKeys Keys);

public sealed record PushDeviceKeys([property: Required, StringLength(200)] string P256dh, [property: Required, StringLength(100)] string Auth);

public sealed record PushDeviceRemoveRequest([property: Required, StringLength(PushDevice.MaxEndpointLength)] string Endpoint);

/// <summary>
/// Reminders of an account (ADR 0024), a synthesis module: settings and devices are filtered on the household and the
/// account, the content of a reminder is read from the published contracts of Tasks, Sport and Health.
/// </summary>
public sealed class ReminderLibrary(LifeOSDbContext db, TaskReadContract tasks, SportReadContract sport, HealthReadContract health,
    IOptions<WebPushOptions> options, TimeProvider clock)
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
        settings.Update(request.MorningAt, request.NoonAt, request.EveningAt, request.Supplements, request.SportRoutines, request.Tasks,
            request.EveningRecap, clock.GetUtcNow());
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
            s.SportRoutines, s.Tasks, s.EveningRecap, await Devices(household.HouseholdId, household.UserId).CountAsync(ct));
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
}
