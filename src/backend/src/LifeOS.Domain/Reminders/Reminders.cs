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

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public TimeOnly? MorningAt { get; private set; }
    public TimeOnly? NoonAt { get; private set; }
    public TimeOnly? EveningAt { get; private set; }
    public bool Supplements { get; private set; } = true;
    public bool SportRoutines { get; private set; } = true;
    public bool Tasks { get; private set; } = true;
    public bool EveningRecap { get; private set; } = true;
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

    public void Update(TimeOnly? morningAt, TimeOnly? noonAt, TimeOnly? eveningAt, bool supplements, bool sportRoutines, bool tasks,
        bool eveningRecap, DateTimeOffset now)
    {
        if (morningAt is { } m && noonAt is { } n && n <= m) throw new ArgumentException("Le midi vient après le matin.");
        if (noonAt is { } n2 && eveningAt is { } e && e <= n2) throw new ArgumentException("Le soir vient après le midi.");
        if (morningAt is { } m2 && eveningAt is { } e2 && e2 <= m2) throw new ArgumentException("Le soir vient après le matin.");
        (MorningAt, NoonAt, EveningAt) = (Minute(morningAt), Minute(noonAt), Minute(eveningAt));
        (Supplements, SportRoutines, Tasks, EveningRecap) = (supplements, sportRoutines, tasks, eveningRecap);
        UpdatedAt = now;
    }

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

    /// <summary>The moments whose time has come today (within <see cref="Window"/>) and that were not sent yet.</summary>
    public IReadOnlyList<string> DueMoments(DateOnly today, TimeOnly now) =>
        Moments.Where(moment => TimeOf(moment) is { } at && now >= at && now - at < Window && SentOn(moment) != today).ToList();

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
