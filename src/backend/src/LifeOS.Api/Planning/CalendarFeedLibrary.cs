using System.Globalization;
using System.Text;
using LifeOS.Api.Authentication;
using LifeOS.Application.Common;
using LifeOS.Application.Food.Contracts;
using LifeOS.Application.Households;
using LifeOS.Application.Planning;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Application.Tasks.Contracts;
using LifeOS.Domain.Households;
using LifeOS.Domain.Planning;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LifeOS.Api.Planning;

/// <param name="Token">The secret part of the address; the app builds the address with the API's base URL.</param>
/// <param name="LastReadAt">The last time a calendar read the feed, to see how often Outlook comes.</param>
public sealed record CalendarFeedDto(Guid Id, string Token, DateTimeOffset CreatedAt, DateTimeOffset? LastReadAt);

/// <summary>
/// The household's calendar feed (ADR 0037): the secret address and the iCalendar it serves, the plan's accepted meals,
/// planned sport sessions and tasks with a time (ADR 0050) from 4 weeks back. Meal contents are read through
/// <see cref="MealContentContract"/>, routine exercises through <see cref="SportReadContract"/>; a session's state is the one
/// <see cref="SessionPlanLibrary"/> computes on read.
/// </summary>
public sealed class CalendarFeedLibrary(LifeOSDbContext db, MealContentContract contents, SessionPlanLibrary sessions,
    SportReadContract sport, TaskReadContract tasks, AccountUsages usages, IOptions<AuthOptions> auth, TimeProvider clock)
{
    public const int PastDays = 28;
    public const int FutureDays = 366;
    /// <summary>A routine is projected 8 weeks ahead: each tick may move every later date of a « delay » routine.</summary>
    public const int RoutineDays = 56;
    /// <summary>What a task without a duration takes in a calendar.</summary>
    public const int UnknownDurationMinutes = 30;
    public const string Busy = "Occupé";
    private static readonly TimeSpan ReadMarkEvery = TimeSpan.FromMinutes(5);
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private static readonly IReadOnlyDictionary<string, string> MomentTitles = new Dictionary<string, string>
    {
        [MealMoments.Breakfast] = "Petit-déjeuner",
        [MealMoments.Lunch] = "Déjeuner",
        [MealMoments.Dinner] = "Dîner",
    };

    public async Task<CalendarFeedDto?> GetAsync(Guid householdId, CancellationToken ct) =>
        await db.CalendarFeeds.AsNoTracking().Where(f => f.HouseholdId == householdId)
            .Select(f => new CalendarFeedDto(f.Id, f.Token, f.CreatedAt, f.LastReadAt)).SingleOrDefaultAsync(ct);

    /// <summary>Creates the address, or gives a new one: the former address stops answering.</summary>
    public async Task<CalendarFeedDto> RenewAsync(Guid householdId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var feed = await db.CalendarFeeds.SingleOrDefaultAsync(f => f.HouseholdId == householdId, ct);
        if (feed is null) db.CalendarFeeds.Add(feed = CalendarFeed.Create(householdId, now));
        else feed.Regenerate(now);
        await db.SaveChangesAsync(ct);
        return new CalendarFeedDto(feed.Id, feed.Token, feed.CreatedAt, feed.LastReadAt);
    }

    public async Task<bool> DisableAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var feed = await db.CalendarFeeds.SingleOrDefaultAsync(f => f.HouseholdId == householdId && f.Id == id, ct);
        if (feed is null) return false;
        db.CalendarFeeds.Remove(feed);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>The iCalendar of this secret token (« .ics » at the end accepted), or null for an unknown or disabled one.</summary>
    public async Task<string?> CalendarAsync(string token, CancellationToken ct)
    {
        var value = token.EndsWith(".ics", StringComparison.OrdinalIgnoreCase) ? token[..^4] : token;
        if (value.Length != CalendarFeed.TokenLength) return null;
        var feed = await db.CalendarFeeds.SingleOrDefaultAsync(f => f.Token == value, ct);
        if (feed is null) return null;
        var now = clock.GetUtcNow();
        if (feed.MarkRead(now, ReadMarkEvery)) await db.SaveChangesAsync(ct);
        return CalendarFeedWriter.Write(await EventsAsync(feed.HouseholdId, ct), now);
    }

    /// <summary>The events of the feed: meals first, then sessions and tasks, each list by day and time.</summary>
    public async Task<List<CalendarEvent>> EventsAsync(Guid householdId, CancellationToken ct)
    {
        var today = PlanningClock.Today(clock);
        var (from, to) = (today.AddDays(-PastDays), today.AddDays(FutureDays));
        var names = await db.MemberProfiles.AsNoTracking().Where(p => p.HouseholdId == householdId)
            .ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
        var app = AppUrl();
        // A usage switched off by the household's owner (ADR 0044) leaves the feed, and so Outlook.
        var off = await usages.HouseholdOffAsync(householdId, ct);
        var meals = off.Contains(Usages.Planning) || off.Contains(Usages.Food) ? [] : await MealEventsAsync(householdId, from, to, names, app, ct);
        var planned = off.Contains(Usages.Planning) || off.Contains(Usages.Sport) ? [] : await SessionEventsAsync(householdId, from, to, app, ct);
        var timed = off.Contains(Usages.Planning) || off.Contains(Usages.Tasks) ? [] : await TaskEventsAsync(householdId, from, to, today, app, ct);
        return [.. meals, .. planned, .. timed];
    }

    private async Task<List<CalendarEvent>> MealEventsAsync(Guid householdId, DateOnly from, DateOnly to,
        IReadOnlyDictionary<Guid, string> names, string? app, CancellationToken ct)
    {
        var meals = await db.PlannedMeals.AsNoTracking()
            .Where(m => m.HouseholdId == householdId && m.Date >= from && m.Date <= to
                && (m.Decision == null || m.Decision == PlannedMeal.Accepted) && !m.Nothing && m.ContentId != null)
            .OrderBy(m => m.Date).ThenBy(m => m.Start).ToListAsync(ct);
        var read = await contents.ReadAsync(householdId, meals.Select(m => m.ContentId!.Value).ToList(), ct);
        var events = new List<CalendarEvent>();
        foreach (var meal in meals)
        {
            if (!read.TryGetValue(meal.ContentId!.Value, out var content) || content.Elements.Count == 0) continue;
            var start = ParisTime.At(meal.Date, meal.Start);
            events.Add(new CalendarEvent($"meal-{meal.Id}@lifeos", start, start.AddMinutes(meal.DurationMinutes),
                MealTitle(meal.Moment, content.Elements),
                MealDescription(meal, content.Elements, names, Link(app, meal.Date)),
                PlannedMeal.Places.GetValueOrDefault(meal.Place, meal.Place), Link(app, meal.Date)));
        }
        return events;
    }

    private async Task<List<CalendarEvent>> SessionEventsAsync(Guid householdId, DateOnly from, DateOnly to, string? app, CancellationToken ct)
    {
        var planned = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.Date >= from && s.Date <= to && (s.Decision == null || s.Decision == PlannedMeal.Accepted))
            .OrderBy(s => s.Date).ThenBy(s => s.Start).ToListAsync(ct);
        if (planned.Count == 0) return [];
        var dtos = await sessions.ToDtosAsync(householdId, planned, ct);
        var lines = new Dictionary<Guid, IReadOnlyList<RoutineLineDto>>();
        foreach (var profile in planned.Where(s => s.RoutineId is not null).Select(s => s.MemberProfileId).Distinct())
            foreach (var report in await sport.RoutinesAsync(householdId, profile, 0, ct))
                lines[report.Routine.Id] = report.Routine.Lines;
        return dtos.Select(s =>
        {
            var start = ParisTime.At(s.Date, s.Start);
            var exercises = s.RoutineId is { } routine && lines.TryGetValue(routine, out var l) ? l : [];
            return new CalendarEvent($"session-{s.Id}@lifeos", start, start.AddMinutes(s.DurationMinutes), SessionTitle(s),
                SessionDescription(s, exercises, Link(app, s.Date)), Url: Link(app, s.Date));
        }).ToList();
    }

    /// <summary>The tasks with a time; a private one only says « Occupé », without anything that tells what it is.</summary>
    private async Task<List<CalendarEvent>> TaskEventsAsync(Guid householdId, DateOnly from, DateOnly to, DateOnly today, string? app, CancellationToken ct) =>
        (await tasks.PlannerAsync(householdId, from, to, ct))
            .Where(t => t.At is not null && (t.Kind != "routine" || t.Date <= today.AddDays(RoutineDays)))
            .Select(t =>
            {
                var start = ParisTime.At(t.Date, t.At!.Value);
                var uid = t.Kind == "routine" ? $"routine-{t.Id}-{t.Date:yyyyMMdd}@lifeos" : $"todo-{t.Id}@lifeos";
                var end = start.AddMinutes(t.DurationMinutes ?? UnknownDurationMinutes);
                if (t.Private) return new CalendarEvent(uid, start, end, Busy);
                var link = app is null ? null : $"{app}#/tasks/{t.Kind}/{t.Id}";
                var lines = new List<string>();
                if (t.DurationMinutes is null) lines.Add("Durée inconnue");
                if (link is not null) lines.Add("Ouvrir dans LifeOS : " + link);
                return new CalendarEvent(uid, start, end, (t.State == "done" ? "✓ " : "") + t.Title, string.Join("\n\n", lines), Url: link);
            }).ToList();

    // Texts

    public static string MealTitle(string moment, IReadOnlyList<MealElementDto> elements)
    {
        var parts = elements.Select(e => e.Kind == "choose"
            ? "à choisir : " + MealContentContract.RoleLabel(e.Role ?? "").ToLowerInvariant()
            : MealContentContract.ShownName(e)).Where(p => p.Length > 0);
        return $"{MomentTitles.GetValueOrDefault(moment, moment)} — {string.Join(", ", parts)}";
    }

    private static string MealDescription(PlannedMeal meal, IReadOnlyList<MealElementDto> elements, IReadOnlyDictionary<Guid, string> names,
        string? link)
    {
        var text = new StringBuilder();
        text.AppendLine("Lieu : " + PlannedMeal.Places.GetValueOrDefault(meal.Place, meal.Place));
        var present = meal.ProfileIds.Where(names.ContainsKey).Select(id => names[id]).ToList();
        if (present.Count > 0) text.AppendLine("Présents : " + string.Join(", ", present));
        text.AppendLine().AppendLine("Éléments");
        foreach (var e in elements)
        {
            text.AppendLine(e.Kind == "choose"
                ? $"• À choisir : {MealContentContract.RoleLabel(e.Role ?? "").ToLowerInvariant()}" + (string.IsNullOrWhiteSpace(e.Text) ? "" : $" ({e.Text})")
                : "• " + MealContentContract.ShownName(e) + (e.Share is { } share and < 1 ? $" ({MealContentContract.ShareLabel(share)})" : ""));
            if (e.Ready) text.AppendLine("   Déjà prêt" + (string.IsNullOrWhiteSpace(e.ReadyNote) ? "" : " : " + e.ReadyNote));
        }
        if (!string.IsNullOrWhiteSpace(meal.Note)) text.AppendLine().AppendLine("Note : " + meal.Note);
        if (link is not null) text.AppendLine().AppendLine("Ouvrir dans LifeOS : " + link);
        return text.ToString().TrimEnd();
    }

    public static string SessionTitle(PlannedSessionDto s)
    {
        var mark = s.State switch { PlannedSession.Done => "✓ ", PlannedSession.NotDone => "✗ ", _ => "" };
        var name = s.RoutineName ?? s.TemplateName;
        var title = name is null ? s.SportLabel : $"{s.SportLabel} — {name}";
        var distance = s.DistanceKm is { } km ? $" · {Number(km)} km" : "";
        return $"{mark}{title} {s.DurationMinutes} min{distance}";
    }

    private static string SessionDescription(PlannedSessionDto s, IReadOnlyList<RoutineLineDto> exercises, string? link)
    {
        var text = new StringBuilder();
        var state = s.State switch
        {
            PlannedSession.Done => "Faite" + s.DoneBy switch
            {
                "garmin" => ", validée par Garmin",
                "routine" => ", passage de la routine terminé",
                "hand" => ", marquée à la main",
                _ => "",
            } + (s.DoneSession is { } done ? $" ({done.SportLabel} {done.DurationMinutes} min"
                + (done.DistanceKm is { } km ? $", {Number(km)} km" : "") + ")" : ""),
            PlannedSession.NotDone => "Pas faite" + (string.IsNullOrWhiteSpace(s.NotDoneReason) ? "" : " : " + s.NotDoneReason),
            "tovalidate" => "À valider dans LifeOS",
            _ => null,
        };
        if (state is not null) text.AppendLine(state);
        if (exercises.Count > 0)
        {
            if (text.Length > 0) text.AppendLine();
            text.AppendLine("Exercices");
            foreach (var line in exercises)
            {
                var target = line.Measure == "hold" ? $"{line.Target} s" : line.Target.ToString(French);
                var extras = new List<string>();
                if (line.LoadKg is { } load) extras.Add($"à {Number(load)} kg");
                if (line.PerSide) extras.Add("par côté");
                text.AppendLine($"• {line.ExerciseName} : {line.Sets} × {target}" + (extras.Count > 0 ? $" ({string.Join(", ", extras)})" : ""));
            }
        }
        if (!string.IsNullOrWhiteSpace(s.Note)) text.AppendLine().AppendLine("Note : " + s.Note);
        if (link is not null) text.AppendLine().AppendLine("Ouvrir dans LifeOS : " + link);
        return text.ToString().Trim();
    }

    private static string Number(decimal value) => value.ToString("0.##", French);

    /// <summary>The web app's address: the first redirect address of the web client, null when none is configured.</summary>
    private string? AppUrl()
    {
        var first = auth.Value.WebClient.RedirectUris.FirstOrDefault(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme == "https");
        if (first is null) return null;
        var url = first.Split('#')[0];
        return url.EndsWith('/') ? url : url + "/";
    }

    private static string? Link(string? app, DateOnly date) => app is null ? null : $"{app}#/planning?date={date:yyyy-MM-dd}";
}
