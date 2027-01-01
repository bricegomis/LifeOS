using LifeOS.Domain.Common;

namespace LifeOS.Domain.Reminders;

/// <summary>
/// Reminder settings of an account (ADR 0024): the times of the three moments of the day, chosen by the user (none means
/// no reminder at that moment), which reminders are on, and the last day each moment was sent (one a day).
/// </summary>
public sealed class ReminderSettings : Entity
{
    /// <summary>The moments of the day, in order.</summary>
    public static readonly IReadOnlyList<string> Moments = ["matin", "midi", "soir"];
    /// <summary>A reminder missed by more than that (the API was down) is not sent late.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(45);
    public static readonly TimeOnly DefaultStreakAt = new(20, 0);
    public const int MaxRoutineNudges = 12;

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public TimeOnly? MorningAt { get; private set; }
    public TimeOnly? NoonAt { get; private set; }
    public TimeOnly? EveningAt { get; private set; }
    public bool Supplements { get; private set; } = true;
    public bool SportRoutines { get; private set; } = true;
    public bool Tasks { get; private set; } = true;
    public bool EveningRecap { get; private set; } = true;
    /// <summary>Todos and household routines with a time notify at their time (ADR 0034).</summary>
    public bool TimedTasks { get; private set; } = true;
    /// <summary>Weekly goals at risk in the evening summary (ADR 0034).</summary>
    public bool Goals { get; private set; } = true;
    /// <summary>Time of « Série en jeu » (ADR 0034); null = off.</summary>
    public TimeOnly? StreakAt { get; private set; } = DefaultStreakAt;
    /// <summary>Times of « Routines à avancer » (ADR 0034), chosen by the user, in order; empty = off.</summary>
    public TimeOnly[] RoutineNudgesAt { get; private set; } = [new(12, 0), new(15, 0), new(18, 0)];
    /// <summary>Which « À traiter » groups the morning summary counts (ADR 0034); the bell always shows them.</summary>
    public bool PendingProposals { get; private set; } = true;
    public bool PendingGarmin { get; private set; } = true;
    public bool PendingBank { get; private set; } = true;
    /// <summary>Messages Claude sends with the MCP tool <c>send_notification</c> (ADR 0034).</summary>
    public bool ClaudeMessages { get; private set; } = true;
    public DateOnly? MorningSentOn { get; private set; }
    public DateOnly? NoonSentOn { get; private set; }
    public DateOnly? EveningSentOn { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private ReminderSettings() { }

    public static ReminderSettings Create(Guid householdId, Guid ownerUserId, DateTimeOffset now)
    {
        if (householdId == Guid.Empty || ownerUserId == Guid.Empty) throw new ArgumentException("Foyer et compte obligatoires.");
        return new ReminderSettings { Id = Guid.NewGuid(), HouseholdId = householdId, OwnerUserId = ownerUserId, UpdatedAt = now };
    }

    /// <param name="streakAt">Time of « Série en jeu », null = off.</param>
    /// <param name="routineNudgesAt">Times of « Routines à avancer », empty = off; null keeps them (an app not updated yet).</param>
    public void Update(TimeOnly? morningAt, TimeOnly? noonAt, TimeOnly? eveningAt, TimeOnly? streakAt, ReminderSwitches switches, DateTimeOffset now,
        IReadOnlyList<TimeOnly>? routineNudgesAt = null)
    {
        if (morningAt is { } m && noonAt is { } n && n <= m) throw new ArgumentException("Le midi vient après le matin.");
        if (noonAt is { } n2 && eveningAt is { } e && e <= n2) throw new ArgumentException("Le soir vient après le midi.");
        if (morningAt is { } m2 && eveningAt is { } e2 && e2 <= m2) throw new ArgumentException("Le soir vient après le matin.");
        var nudges = routineNudgesAt?.Select(t => new TimeOnly(t.Hour, t.Minute)).Distinct().Order().ToArray() ?? RoutineNudgesAt;
        if (nudges.Length > MaxRoutineNudges) throw new ArgumentException($"{MaxRoutineNudges} rappels de routines par jour au maximum.");
        RoutineNudgesAt = nudges;
        (MorningAt, NoonAt, EveningAt) = (Minute(morningAt), Minute(noonAt), Minute(eveningAt));
        (Supplements, SportRoutines, Tasks, EveningRecap, TimedTasks) =
            (switches.Supplements, switches.SportRoutines, switches.Tasks, switches.EveningRecap, switches.TimedTasks);
        (Goals, PendingProposals, PendingGarmin, PendingBank) = (switches.Goals, switches.PendingProposals, switches.PendingGarmin, switches.PendingBank);
        ClaudeMessages = switches.ClaudeMessages;
        StreakAt = Minute(streakAt);
        UpdatedAt = now;
    }

    public ReminderSwitches Switches => new(Supplements, SportRoutines, Tasks, EveningRecap, TimedTasks, Goals, PendingProposals, PendingGarmin,
        PendingBank, ClaudeMessages);

    /// <summary>The « À traiter » groups the morning summary counts.</summary>
    public IReadOnlySet<string> PendingGroupsOn => new[] { ("proposals", PendingProposals), ("garmin", PendingGarmin), ("bank", PendingBank) }
        .Where(g => g.Item2).Select(g => g.Item1).ToHashSet();

    public TimeOnly? TimeOf(string moment) => moment switch
    {
        "matin" => MorningAt,
        "midi" => NoonAt,
        "soir" => EveningAt,
        _ => throw new ArgumentException("Moment : matin, midi ou soir."),
    };

    private DateOnly? SentOn(string moment) => moment switch
    {
        "matin" => MorningSentOn,
        "midi" => NoonSentOn,
        _ => EveningSentOn,
    };

    /// <summary>Whether a notification due at <paramref name="at"/> is to be sent now: its time has come, within <see cref="Window"/>.</summary>
    public static bool IsDue(TimeOnly at, TimeOnly now) => now >= at && now - at < Window;

    /// <summary>The moments whose time has come today (within <see cref="Window"/>) and that were not sent yet.</summary>
    public IReadOnlyList<string> DueMoments(DateOnly today, TimeOnly now) =>
        Moments.Where(moment => TimeOf(moment) is { } at && IsDue(at, now) && SentOn(moment) != today).ToList();

    public void MarkSent(string moment, DateOnly day)
    {
        switch (moment)
        {
            case "matin": MorningSentOn = day; break;
            case "midi": NoonSentOn = day; break;
            case "soir": EveningSentOn = day; break;
            default: throw new ArgumentException("Moment : matin, midi ou soir.");
        }
    }

    private static TimeOnly? Minute(TimeOnly? time) => time is { } t ? new TimeOnly(t.Hour, t.Minute) : null;
}

/// <summary>Which notifications are on (ADR 0024, ADR 0034); all of them by default.</summary>
public sealed record ReminderSwitches(bool Supplements = true, bool SportRoutines = true, bool Tasks = true, bool EveningRecap = true,
    bool TimedTasks = true, bool Goals = true, bool PendingProposals = true, bool PendingGarmin = true, bool PendingBank = true,
    bool ClaudeMessages = true);

/// <summary>A device (a browser, the iPhone web app) subscribed to the account's notifications through Web Push.</summary>
public sealed class PushDevice : Entity
{
    public const int MaxEndpointLength = 1000;

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public string Endpoint { get; private set; } = "";
    public string P256dh { get; private set; } = "";
    public string Auth { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }

    private PushDevice() { }

    public static PushDevice Create(Guid householdId, Guid ownerUserId, string endpoint, string p256dh, string auth, DateTimeOffset now)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || endpoint.Length > MaxEndpointLength)
            throw new ArgumentException("Adresse de notification invalide.");
        if (string.IsNullOrWhiteSpace(p256dh) || string.IsNullOrWhiteSpace(auth) || p256dh.Length > 200 || auth.Length > 100)
            throw new ArgumentException("Clés de notification invalides.");
        return new PushDevice { Id = Guid.NewGuid(), HouseholdId = householdId, OwnerUserId = ownerUserId, Endpoint = endpoint, P256dh = p256dh.Trim(), Auth = auth.Trim(), CreatedAt = now };
    }
}

/// <summary>
/// A notification of the account, kept 30 days for the bell (ADR 0034), whether or not a device received it. Its key names
/// what it is about (a moment of a day, a todo at its time…) so that it is sent once.
/// </summary>
public sealed class SentNotification : Entity
{
    public static readonly IReadOnlyList<string> Kinds = ["summary", "task", "streak", "routine", "claude", "test"];
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(30);
    /// <summary>Claude sends at most that many messages a day (Paris), ADR 0034.</summary>
    public const int MaxClaudeMessagesPerDay = 5;
    public const int MaxKeyLength = 200;
    public const int MaxTitleLength = 120;
    public const int MaxBodyLength = 1000;
    public const int MaxUrlLength = 300;

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public string Kind { get; private set; } = "";
    public string Key { get; private set; } = "";
    public string Title { get; private set; } = "";
    public string Body { get; private set; } = "";
    /// <summary>The app page it opens, as a hash route (<c>#/tasks</c>).</summary>
    public string Url { get; private set; } = "";
    public DateTimeOffset SentAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }
    /// <summary>
    /// Deleted by the user: no longer in the bell. The row stays until the 30 days pass, because its key keeps the same
    /// notification from being sent again and Claude's messages of the day are counted.
    /// </summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    private SentNotification() { }

    public static SentNotification Create(Guid householdId, Guid ownerUserId, string kind, string key, string title, string body, string url,
        DateTimeOffset now)
    {
        if (householdId == Guid.Empty || ownerUserId == Guid.Empty) throw new ArgumentException("Foyer et compte obligatoires.");
        if (!Kinds.Contains(kind)) throw new ArgumentException("Type de notification inconnu.");
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxKeyLength) throw new ArgumentException("Clé de notification invalide.");
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > MaxTitleLength)
            throw new ArgumentException($"Titre obligatoire ({MaxTitleLength} caractères maximum).");
        if (string.IsNullOrWhiteSpace(body) || body.Trim().Length > MaxBodyLength)
            throw new ArgumentException($"Texte obligatoire ({MaxBodyLength} caractères maximum).");
        var page = string.IsNullOrWhiteSpace(url) ? "#/today" : url.Trim();
        if (!page.StartsWith("#/", StringComparison.Ordinal) || page.Length > MaxUrlLength)
            throw new ArgumentException("Page : une adresse de l'app commençant par #/.");
        return new SentNotification
        {
            Id = Guid.NewGuid(), HouseholdId = householdId, OwnerUserId = ownerUserId, Kind = kind, Key = key, Title = title.Trim(),
            Body = body.Trim(), Url = page, SentAt = now,
        };
    }

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;
    public void Delete(DateTimeOffset now) => DeletedAt ??= now;
    public void Restore() => DeletedAt = null;
}

/// <summary>
/// How many of a kind of Claude's proposals the account has already seen in « À traiter » (ADR 0034): the suggestions stay in
/// their module, only the item leaves the bell once seen, and comes back when more arrive. <see cref="Key"/> is the item's key
/// (recipes, exercises, screen, books, games, video-games).
/// </summary>
public sealed class SeenProposals : Entity
{
    public static readonly IReadOnlyList<string> Keys = ["recipes", "exercises", "screen", "books", "games", "video-games"];

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public string Key { get; private set; } = "";
    public int Count { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private SeenProposals() { }

    public static SeenProposals Create(Guid householdId, Guid ownerUserId, string key, int count, DateTimeOffset now)
    {
        if (householdId == Guid.Empty || ownerUserId == Guid.Empty) throw new ArgumentException("Foyer et compte obligatoires.");
        if (!Keys.Contains(key)) throw new ArgumentException("Proposition inconnue.");
        return new SeenProposals { Id = Guid.NewGuid(), HouseholdId = householdId, OwnerUserId = ownerUserId, Key = key, Count = Math.Max(0, count), UpdatedAt = now };
    }

    public void See(int count, DateTimeOffset now) => (Count, UpdatedAt) = (Math.Max(0, count), now);
}
