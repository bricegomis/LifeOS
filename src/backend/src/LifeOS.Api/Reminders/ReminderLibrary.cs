using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Households;
using LifeOS.Application.Budget.Contracts;
using LifeOS.Application.Food.Contracts;
using LifeOS.Application.Games.Contracts;
using LifeOS.Application.Households;
using LifeOS.Application.Health.Contracts;
using LifeOS.Application.Planning.Contracts;
using LifeOS.Application.Screen.Contracts;
using LifeOS.Application.Reading.Contracts;
using LifeOS.Application.Reminders;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Application.Tasks.Contracts;
using LifeOS.Application.VideoGames.Contracts;
using LifeOS.Domain.Households;
using LifeOS.Domain.Reminders;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LifeOS.Api.Reminders;

/// <param name="MorningAt">hh:mm, or null for no morning reminder; same for noon and evening.</param>
/// <param name="TimedTasks">Todos and household routines with a time notify at their time (ADR 0034).</param>
/// <param name="StreakAt">Time of « Série en jeu », null = off (ADR 0034).</param>
/// <param name="Goals">Weekly goals at risk in the evening summary.</param>
/// <param name="RoutineNudgesAt">Times of « Routines à avancer », empty = off, null = unchanged (ADR 0034).</param>
/// <param name="PendingProposals">The morning summary counts Claude's proposals in « N choses à traiter »; same for Garmin and the bank.</param>
public sealed record ReminderSettingsRequest(TimeOnly? MorningAt, TimeOnly? NoonAt, TimeOnly? EveningAt, bool Supplements = true,
    bool SportRoutines = true, bool Tasks = true, bool EveningRecap = true, bool TimedTasks = true, TimeOnly? StreakAt = null,
    bool Goals = true, bool PendingProposals = true, bool PendingGarmin = true, bool PendingBank = true, bool ClaudeMessages = true,
    IReadOnlyList<TimeOnly>? RoutineNudgesAt = null);

/// <param name="Available">False when the API has no VAPID keys: notifications cannot be used.</param>
/// <param name="PublicKey">The VAPID public key the browser subscribes with.</param>
/// <param name="Devices">Number of devices of the account subscribed.</param>
public sealed record ReminderSettingsDto(bool Available, string? PublicKey, TimeOnly? MorningAt, TimeOnly? NoonAt, TimeOnly? EveningAt,
    bool Supplements, bool SportRoutines, bool Tasks, bool EveningRecap, int Devices, bool TimedTasks, TimeOnly? StreakAt, bool Goals,
    bool PendingProposals, bool PendingGarmin, bool PendingBank, bool ClaudeMessages,
    IReadOnlyList<TimeOnly> RoutineNudgesAt);

/// <param name="Kind">summary, task, streak, routine, claude or test.</param>
/// <param name="Url">The app page it opens, as a hash route.</param>
public sealed record NotificationDto(Guid Id, string Kind, string Title, string Body, string Url, DateTimeOffset SentAt, bool Read);

/// <param name="Group">proposals, garmin or bank.</param>
public sealed record PendingItemDto(string Key, string Group, string Title, string Detail, string Url);

/// <summary>The bell (ADR 0034): what waits to be treated, then the account's notifications of the last 30 days, newest first.</summary>
public sealed record NotificationsDto(int Unread, IReadOnlyList<NotificationDto> Items, IReadOnlyList<PendingItemDto> Pending);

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
    FoodReadContract food, ScreenReadContract screen, GamesReadContract games, VideoGamesReadContract videoGames, ReadingReadContract reading,
    BudgetReadContract budget, PlanningReadContract planning,
    AccountUsages usages, ReminderPush push, IOptions<WebPushOptions> options, TimeProvider clock)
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
        settings.Update(request.MorningAt, request.NoonAt, request.EveningAt, request.StreakAt, new ReminderSwitches(request.Supplements, request.SportRoutines,
            request.Tasks, request.EveningRecap, request.TimedTasks, request.Goals, request.PendingProposals, request.PendingGarmin,
            request.PendingBank, request.ClaudeMessages), clock.GetUtcNow(), request.RoutineNudgesAt);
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
            s.SportRoutines, s.Tasks, s.EveningRecap, await Devices(household.HouseholdId, household.UserId).CountAsync(ct), s.TimedTasks,
            s.StreakAt, s.Goals, s.PendingProposals, s.PendingGarmin, s.PendingBank, s.ClaudeMessages, s.RoutineNudgesAt);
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
    public async Task<ReminderDay> DayAsync(Guid householdId, Guid userId, IReadOnlySet<string> pendingGroupsOn, CancellationToken ct)
    {
        var off = await usages.OffAsync(userId, ct);
        var today = tasks.Today();
        var todos = off.Contains(Usages.Tasks) ? [] : await tasks.OpenTodosAsync(householdId, ct);
        var dues = off.Contains(Usages.Tasks) ? [] : (await tasks.RoutineDuesAsync(householdId, today, ct)).Where(d => d.IsOpen).ToList();
        var tasksToday = todos.Count(t => t.DueOn == today) + dues.Count(d => d.DueOn == today);
        var tasksLate = todos.Count(t => t.IsLate) + dues.Count(d => d.IsLate);

        var routines = new List<ReminderRoutine>();
        IReadOnlyList<string> goalLines = [];
        if (!off.Contains(Usages.Sport) && await MainProfileAsync(householdId, ct) is { } profileId)
        {
            routines = (await sport.RoutinesAsync(householdId, profileId, 0, ct))
                .Where(r => r.PlannedToday && !r.CompletedToday).Select(r => new ReminderRoutine(r.Routine.Name, r.Routine.Moment)).ToList();
            var sportToday = sport.Today();
            var week = (await sport.WeeksAsync(householdId, profileId, sportToday, 1, ct)).LastOrDefault();
            goalLines = SportReminders.GoalLines((week?.Goals ?? []).Where(g => g.Goal.Kind != "volume")
                .Select(g => new CountGoal(g.Goal.Label, g.Target, g.Achieved)).ToList(), sportToday);
        }

        // Health off: no intake to do, and the day's check-in counts as done so nothing asks for it.
        var healthToday = off.Contains(Usages.Health) ? null : await health.TodayAsync(householdId, userId, ct);
        var pending = PendingItems.MorningLine(await PendingAsync(householdId, userId, ct), pendingGroupsOn);
        return new ReminderDay(healthToday?.SupplementsLeft ?? new Dictionary<string, int>(), routines, tasksToday, tasksLate,
            healthToday?.CheckinDone ?? true, goalLines, pending);
    }

    private Task<Guid?> MainProfileAsync(Guid householdId, CancellationToken ct) =>
        db.MemberProfiles.Where(p => p.HouseholdId == householdId)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);

    /// <summary>
    /// « Série en jeu » (ADR 0034): the main profile's active challenges not reached today (none during a pause, ADR 0045) and sport routines planned today
    /// and not done, with a streak of 3 days or more.
    /// </summary>
    public async Task<ReminderMessage?> StreaksAtStakeAsync(Guid householdId, Guid userId, CancellationToken ct)
    {
        if ((await usages.OffAsync(userId, ct)).Contains(Usages.Sport)) return null;
        if (await MainProfileAsync(householdId, ct) is not { } profileId) return null;
        var challenges = (await sport.ChallengesAsync(householdId, profileId, 0, false, ct))
            .Where(c => c.Challenge.IsActive && !c.ReachedToday && c.PausedSince is null)
            .Select(c => new RunningStreak(c.Challenge.Name, c.Streak, c.JokersLeftThisWeek));
        var routines = (await sport.RoutinesAsync(householdId, profileId, 0, ct))
            .Where(r => r.PlannedToday && !r.CompletedToday)
            .Select(r => new RunningStreak(r.Routine.Name, r.Streak, r.JokersLeftThisWeek));
        return SportReminders.StreaksAtStake(challenges.Concat(routines).ToList());
    }

    /// <summary>« Routines à avancer » (ADR 0034): the main profile's sport routines behind at <paramref name="at"/>, one of the chosen times, or null.</summary>
    public async Task<ReminderMessage?> RoutineNudgeAsync(Guid householdId, Guid userId, IReadOnlyList<TimeOnly> times, TimeOnly at, CancellationToken ct)
    {
        if ((await usages.OffAsync(userId, ct)).Contains(Usages.Sport)) return null;
        if (await MainProfileAsync(householdId, ct) is not { } profileId) return null;
        var routines = (await sport.RoutinesAsync(householdId, profileId, 0, ct))
            .Where(r => r.PlannedToday && !r.CompletedToday)
            .Select(r => new RoutineProgress(r.Routine.Name, r.Routine.Moment,
                r.TodaySessions.Select(s => s.Completions.Sum(c => c.SetsDone)).DefaultIfEmpty(0).Max(), r.Routine.Lines.Sum(l => l.Sets)))
            .ToList();
        return RoutineNudges.Compose(routines, times, at);
    }

    /// <summary>
    /// « À traiter » (ADR 0034) of the account, computed on read from the contracts and the Garmin link. Claude's proposals count
    /// only what the account has not seen yet: they stay in their module, the item leaves the bell once seen. The planner's
    /// (meals and sessions) are dated: they wait until accepted, refused or expired, seen or not.
    /// </summary>
    public async Task<IReadOnlyList<PendingItem>> PendingAsync(Guid householdId, Guid userId, CancellationToken ct)
    {
        var garmin = await db.GarminLinks.AsNoTracking().Where(l => l.HouseholdId == householdId && l.UserId == userId)
            .Select(l => l.LastSuccessAt).FirstOrDefaultAsync(ct);
        var counts = await ProposalCountsAsync(householdId, ct);
        var seen = await db.SeenProposals.Where(p => p.HouseholdId == householdId && p.OwnerUserId == userId).ToListAsync(ct);
        // Proposals accepted or refused lower the count: what was seen follows it down, so the next ones show again.
        foreach (var memory in seen.Where(m => counts.TryGetValue(m.Key, out var count) && count < m.Count))
            memory.See(counts[memory.Key], clock.GetUtcNow());
        if (db.ChangeTracker.HasChanges()) await db.SaveChangesAsync(ct);
        int Unseen(string key) => counts[key] - (seen.FirstOrDefault(m => m.Key == key)?.Count ?? 0);
        var proposed = await planning.ProposalCountsAsync(householdId, ct);
        var facts = new PendingFacts(Unseen("recipes"), Unseen("exercises"), Unseen("screen"), Unseen("games"), garmin,
            await budget.MissingStatementsAsync(householdId, userId, ct), await planning.ToValidateCountAsync(householdId, ct),
            await planning.OutlookFailingSinceAsync(householdId, ct), Unseen("video-games"), Unseen("books"),
            proposed.Meals, proposed.Sessions);
        var off = await usages.OffAsync(userId, ct);
        return PendingItems.From(facts.Without(off), clock.GetUtcNow());
    }

    private async Task<Dictionary<string, int>> ProposalCountsAsync(Guid householdId, CancellationToken ct) => new()
    {
        ["recipes"] = await food.SuggestedRecipeCountAsync(householdId, ct),
        ["exercises"] = await sport.ProposalCountAsync(householdId, ct),
        ["screen"] = await screen.SuggestionCountAsync(householdId, ct),
        ["games"] = await games.SuggestionCountAsync(householdId, ct),
        ["books"] = await reading.SuggestionCountAsync(householdId, ct),
        ["video-games"] = await videoGames.SuggestionCountAsync(householdId, ct),
    };

    /// <summary>
    /// Marks Claude's proposals as seen (ADR 0034): the item of « À traiter » leaves the bell, the suggestions stay in their
    /// module and a later suggestion brings it back. <paramref name="key"/> null marks every kind; false when the key is unknown.
    /// </summary>
    public async Task<bool> SeeProposalsAsync(HouseholdContext household, string? key, CancellationToken ct)
    {
        if (key is not null && !SeenProposals.Keys.Contains(key)) return false;
        var counts = await ProposalCountsAsync(household.HouseholdId, ct);
        var seen = await db.SeenProposals.Where(p => p.HouseholdId == household.HouseholdId && p.OwnerUserId == household.UserId).ToListAsync(ct);
        var now = clock.GetUtcNow();
        foreach (var k in SeenProposals.Keys.Where(k => key is null || k == key))
        {
            if (seen.FirstOrDefault(m => m.Key == k) is { } memory) memory.See(counts[k], now);
            else db.SeenProposals.Add(SeenProposals.Create(household.HouseholdId, household.UserId, k, counts[k], now));
        }
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>
    /// Todos, household routines and planned sport sessions due today (Paris) at a time with a notification asked, not done:
    /// todos of that day, routines whose open due day is today and today's sessions of the plan still to do (ADR 0036).
    /// </summary>
    public async Task<IReadOnlyList<TimedTask>> TimedTasksAsync(Guid householdId, Guid userId, CancellationToken ct)
    {
        var off = await usages.OffAsync(userId, ct);
        var today = tasks.Today();
        var todos = (await tasks.OpenTodosAsync(householdId, ct))
            .Where(t => t.DueOn == today && t.DueAt is not null && t.RemindMinutesBefore is not null)
            .Select(t => new TimedTask("todo", t.Id, t.Title, t.DueAt!.Value, t.RemindMinutesBefore!.Value, t.DurationMinutes));
        var routines = (await tasks.RoutineDuesAsync(householdId, today, ct))
            .Where(d => d.IsOpen && d.DueOn == today && d.At is not null && d.RemindMinutesBefore is not null)
            .Select(d => new TimedTask("routine", d.RoutineId, d.Title, d.At!.Value, d.RemindMinutesBefore!.Value, d.DurationMinutes));
        var sessions = (await planning.SessionsToDoTodayAsync(householdId, ct))
            .Where(s => s.RemindMinutesBefore is not null)
            .Select(s => new TimedTask("session", s.Id, s.Title, s.Start, s.RemindMinutesBefore!.Value, s.DurationMinutes));
        var tasksOn = !off.Contains(Usages.Tasks);
        var sessionsOn = !off.Contains(Usages.Sport) && !off.Contains(Usages.Planning);
        return (tasksOn ? todos.Concat(routines) : []).Concat(sessionsOn ? sessions : []).ToList();
    }

    /// <summary>Everything sent to the account, deleted notifications included (keys already sent, messages of the day).</summary>
    private IQueryable<SentNotification> Notifications(Guid householdId, Guid userId) =>
        db.SentNotifications.Where(n => n.HouseholdId == householdId && n.OwnerUserId == userId);

    /// <summary>What the bell shows: the notifications the user has not deleted.</summary>
    private IQueryable<SentNotification> Bell(HouseholdContext household) =>
        Notifications(household.HouseholdId, household.UserId).Where(n => n.DeletedAt == null);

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

    /// <summary>
    /// A message of Claude (MCP tool <c>send_notification</c>, ADR 0034): kept for the bell and pushed, at most 5 a Paris day,
    /// refused when the account switched Claude's messages off. <paramref name="page"/> is an app address (« /tasks »
    /// or « #/tasks »), the home page by default.
    /// </summary>
    public async Task<NotificationDto> ClaudeMessageAsync(HouseholdContext household, string title, string text, string? page, CancellationToken ct)
    {
        var settings = await db.ReminderSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.HouseholdId == household.HouseholdId && s.OwnerUserId == household.UserId, ct);
        if (settings is { ClaudeMessages: false })
            throw new ArgumentException("Les messages de Claude sont coupés dans Paramètres › Notifications.");
        var (day, _) = Now();
        var dayStart = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Paris.GetUtcOffset(day.ToDateTime(TimeOnly.MinValue))).ToUniversalTime();
        var sentToday = await Notifications(household.HouseholdId, household.UserId).CountAsync(n => n.Kind == "claude" && n.SentAt >= dayStart, ct);
        if (sentToday >= SentNotification.MaxClaudeMessagesPerDay)
            throw new ArgumentException($"Déjà {SentNotification.MaxClaudeMessagesPerDay} messages aujourd'hui : regroupe-les en un seul demain.");
        var url = string.IsNullOrWhiteSpace(page) ? "#/today" : page.Trim().StartsWith('/') ? "#" + page.Trim() : page.Trim();
        var sent = await NotifyAsync(household.HouseholdId, household.UserId, "claude", $"claude:{Guid.NewGuid():N}",
            new ReminderMessage(title, text, url), ct);
        return new NotificationDto(sent!.Id, sent.Kind, sent.Title, sent.Body, sent.Url, sent.SentAt, false);
    }

    public async Task<NotificationsDto> NotificationsAsync(HouseholdContext household, CancellationToken ct)
    {
        var since = clock.GetUtcNow() - SentNotification.KeptFor;
        var items = await Bell(household).AsNoTracking().Where(n => n.SentAt >= since)
            .OrderByDescending(n => n.SentAt).ThenByDescending(n => n.Id)
            .Select(n => new NotificationDto(n.Id, n.Kind, n.Title, n.Body, n.Url, n.SentAt, n.ReadAt != null))
            .ToListAsync(ct);
        var pending = (await PendingAsync(household.HouseholdId, household.UserId, ct))
            .Select(p => new PendingItemDto(p.Key, p.Group, p.Title, p.Detail, p.Url)).ToList();
        return new NotificationsDto(items.Count(n => !n.Read), items, pending);
    }

    public async Task<bool> MarkReadAsync(HouseholdContext household, Guid id, CancellationToken ct)
    {
        var notification = await Bell(household).FirstOrDefaultAsync(n => n.Id == id, ct);
        if (notification is null) return false;
        notification.MarkRead(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Takes a notification out of the bell, or brings it back (« Annuler »).</summary>
    public async Task<bool> SetDeletedAsync(HouseholdContext household, Guid id, bool deleted, CancellationToken ct)
    {
        var notification = await Notifications(household.HouseholdId, household.UserId).FirstOrDefaultAsync(n => n.Id == id, ct);
        if (notification is null) return false;
        if (deleted) notification.Delete(clock.GetUtcNow());
        else notification.Restore();
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task MarkAllReadAsync(HouseholdContext household, CancellationToken ct)
    {
        await SeeProposalsAsync(household, null, ct);
        var now = clock.GetUtcNow();
        await Bell(household).Where(n => n.ReadAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(n => n.ReadAt, now), ct);
    }

    /// <summary>Forgets every account's notifications older than 30 days.</summary>
    public Task<int> ForgetOldAsync(CancellationToken ct)
    {
        var before = clock.GetUtcNow() - SentNotification.KeptFor;
        return db.SentNotifications.Where(n => n.SentAt < before).ExecuteDeleteAsync(ct);
    }
}
