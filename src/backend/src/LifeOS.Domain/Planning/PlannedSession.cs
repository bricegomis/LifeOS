using LifeOS.Domain.Common;

namespace LifeOS.Domain.Planning;

/// <summary>
/// A sport session of the planner (ADR 0036), for the household's main profile: a day, a start time and an approximate
/// duration (the meals' bounds: 6:00-21:00, 15-min steps), a sport of the Sport module's fixed list (checked through its
/// contract), an optional content — a session template or a routine, whose names and values are copied, never rewritten —, a
/// planned distance, a note and « Me prévenir ». Several sessions may share a day. Like a meal, a session Claude proposes
/// waits (<c>pending</c>) until it is accepted, refused or expired. Whether a session of the plan is done is computed on read
/// (a matching done session, a finished pass of its routine) unless the user decided it by hand (<see cref="Outcome"/>).
/// </summary>
public sealed class PlannedSession : Entity
{
    public const int MaxNoteLength = 500;
    public const int MaxReasonLength = 500;
    public const int MaxNameLength = 200;

    public const string Done = "done";
    public const string NotDone = "notdone";

    /// <summary>« Me prévenir » as on todos (ADR 0034): at the time, 15 minutes or one hour before; null = no reminder.</summary>
    public static readonly IReadOnlySet<int> RemindChoices = new HashSet<int> { 0, 15, 60 };

    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public DateOnly Date { get; private set; }
    public TimeOnly Start { get; private set; }
    public int DurationMinutes { get; private set; }
    /// <summary>A sport code of the Sport module (ADR 0013), checked by its contract when written.</summary>
    public string Sport { get; private set; } = "";
    public Guid? TemplateId { get; private set; }
    /// <summary>The template's name when it was chosen.</summary>
    public string? TemplateName { get; private set; }
    public Guid? RoutineId { get; private set; }
    /// <summary>The routine's name when it was chosen.</summary>
    public string? RoutineName { get; private set; }
    public decimal? DistanceKm { get; private set; }
    public string? Note { get; private set; }
    public int? RemindMinutesBefore { get; private set; }
    public Guid? ProposalId { get; private set; }
    /// <summary>For a proposed session: pending, accepted, refused or expired; null for a session made by the user.</summary>
    public string? Decision { get; private set; }
    public string? RefuseReason { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    /// <summary>Decided by hand: done (a done session was created) or notdone; null while Garmin or the routine decide.</summary>
    public string? Outcome { get; private set; }
    /// <summary>Why it was not done, read by Claude.</summary>
    public string? OutcomeReason { get; private set; }
    /// <summary>The done session created by « Faite » in the Sport module.</summary>
    public Guid? DoneSessionId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public TimeOnly End => Start.AddMinutes(DurationMinutes);

    /// <summary>In the plan: made by the user or accepted.</summary>
    public bool IsInPlan => Decision is null or PlannedMeal.Accepted;

    /// <summary>A proposed session still waiting, its day not passed.</summary>
    public bool IsPendingOn(DateOnly today) => Decision == PlannedMeal.Pending && Date >= today;

    /// <summary>A session the Garmin or done sessions may validate: in the plan, not a routine, not decided by hand.</summary>
    public bool IsMatchable => IsInPlan && RoutineId is null && Outcome is null;

    /// <summary>
    /// pending, refused or expired for a proposal not accepted; else done (by hand, by a matching done session or by a finished
    /// pass of its routine), notdone, tovalidate (its day passed without anything) or planned.
    /// </summary>
    public string StateOn(DateOnly today, bool doneOnRead)
    {
        if (!IsInPlan) return Decision == PlannedMeal.Pending && Date < today ? PlannedMeal.Expired : Decision!;
        if (Outcome is { } outcome) return outcome;
        if (doneOnRead) return Done;
        return Date < today ? "tovalidate" : "planned";
    }

    private PlannedSession() { }

    /// <summary>A session the user plans directly.</summary>
    public static PlannedSession Plan(Guid householdId, Guid profileId, DateOnly date, TimeOnly start, int duration, DateTimeOffset now) =>
        New(householdId, profileId, date, start, duration, null, null, now);

    /// <summary>A session of Claude's proposal, waiting for the user.</summary>
    public static PlannedSession Propose(Guid householdId, Guid profileId, Guid proposalId, DateOnly date, TimeOnly start, int duration,
        DateOnly today, DateTimeOffset now)
    {
        if (date < today) throw new ArgumentException("Une séance proposée n'est pas dans le passé.");
        return New(householdId, profileId, date, start, duration, proposalId, PlannedMeal.Pending, now);
    }

    private static PlannedSession New(Guid householdId, Guid profileId, DateOnly date, TimeOnly start, int duration, Guid? proposalId,
        string? decision, DateTimeOffset now)
    {
        if (householdId == Guid.Empty || profileId == Guid.Empty) throw new ArgumentException("Foyer et profil obligatoires.");
        var session = new PlannedSession
        {
            Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = profileId, ProposalId = proposalId, Decision = decision,
            CreatedAt = now,
        };
        session.Move(date, start, duration, now);
        return session;
    }

    /// <summary>Changes the day, the start (15-min steps) and the duration (15 min at least), between 6:00 and 21:00.</summary>
    public void Move(DateOnly date, TimeOnly start, int duration, DateTimeOffset now)
    {
        if (start.Second != 0 || start.Minute % MealMoments.Step != 0)
            throw new ArgumentException($"L'heure d'une séance va par pas de {MealMoments.Step} minutes.");
        if (duration < MealMoments.MinDuration || duration % MealMoments.Step != 0)
            throw new ArgumentException($"Une séance dure au moins {MealMoments.MinDuration} minutes, par pas de {MealMoments.Step}.");
        if (start < MealMoments.DayStart || start.ToTimeSpan() + TimeSpan.FromMinutes(duration) > MealMoments.DayEnd.ToTimeSpan())
            throw new ArgumentException("Une séance se tient entre 6 h et 21 h dans le semainier.");
        Date = date;
        Start = start;
        DurationMinutes = duration;
        UpdatedAt = now;
    }

    /// <summary>The sport, the content (a template or a routine, not both, names copied), distance, note and reminder.</summary>
    public void Describe(PlannedSessionValues values, DateTimeOffset now)
    {
        var sport = values.Sport?.Trim() ?? "";
        if (sport.Length is 0 or > 20) throw new ArgumentException("Sport obligatoire.");
        if (values.TemplateId is not null && values.RoutineId is not null)
            throw new ArgumentException("Une séance prévue a une séance type ou une routine, pas les deux.");
        if (values.DistanceKm is < 0 or > 1000) throw new ArgumentException("Distance : 0 à 1000 km.");
        if (values.RemindMinutesBefore is { } remind && !RemindChoices.Contains(remind))
            throw new ArgumentException("« Me prévenir » : à l'heure (0), 15 ou 60 minutes avant, ou rien.");
        Sport = sport;
        TemplateId = values.TemplateId;
        TemplateName = values.TemplateId is null ? null : PlannedMeal.Clean(values.TemplateName, MaxNameLength, "Séance type");
        RoutineId = values.RoutineId;
        RoutineName = values.RoutineId is null ? null : PlannedMeal.Clean(values.RoutineName, MaxNameLength, "Routine");
        DistanceKm = values.DistanceKm is { } km ? Math.Round(km, 2) : null;
        Note = PlannedMeal.Clean(values.Note, MaxNoteLength, "Note");
        RemindMinutesBefore = values.RemindMinutesBefore;
        UpdatedAt = now;
    }

    /// <summary>A session still editable: in the plan, or proposed and still waiting.</summary>
    public void CheckEditable(DateOnly today)
    {
        if (!IsInPlan && !IsPendingOn(today)) throw new ArgumentException("Cette séance proposée a déjà été refusée ou a expiré.");
    }

    public void Accept(DateOnly today, DateTimeOffset now)
    {
        CheckPending(today);
        Decision = PlannedMeal.Accepted;
        DecidedAt = now;
        UpdatedAt = now;
    }

    public void Refuse(string? reason, DateOnly today, DateTimeOffset now)
    {
        CheckPending(today);
        Decision = PlannedMeal.Refused;
        RefuseReason = PlannedMeal.Clean(reason, MaxReasonLength, "Raison");
        DecidedAt = now;
        UpdatedAt = now;
    }

    /// <summary>A newer proposal covers this pending session's day.</summary>
    public void Expire(DateTimeOffset now)
    {
        Decision = PlannedMeal.Expired;
        DecidedAt = now;
        UpdatedAt = now;
    }

    /// <summary>« Faite » by hand: the done session created in the Sport module with the planned values, if any.</summary>
    public void MarkDone(Guid? doneSessionId, DateOnly today, DateTimeOffset now)
    {
        CheckDecidable(today);
        Outcome = Done;
        OutcomeReason = null;
        DoneSessionId = doneSessionId;
        UpdatedAt = now;
    }

    /// <summary>« Pas faite », with an optional reason Claude reads.</summary>
    public void MarkNotDone(string? reason, DateOnly today, DateTimeOffset now)
    {
        CheckDecidable(today);
        Outcome = NotDone;
        OutcomeReason = PlannedMeal.Clean(reason, MaxReasonLength, "Raison");
        DoneSessionId = null;
        UpdatedAt = now;
    }

    /// <summary>Back to what Garmin or the routine decide; a done session created by « Faite » stays in Sport.</summary>
    public void ClearOutcome(DateTimeOffset now)
    {
        Outcome = null;
        OutcomeReason = null;
        DoneSessionId = null;
        UpdatedAt = now;
    }

    private void CheckDecidable(DateOnly today)
    {
        if (!IsInPlan) throw new ArgumentException("Seule une séance du semainier se marque faite ou pas faite.");
        if (Date > today) throw new ArgumentException("Une séance d'un jour à venir ne se marque pas encore.");
    }

    private void CheckPending(DateOnly today)
    {
        if (Decision is null) throw new ArgumentException("Cette séance n'est pas une proposition.");
        if (!IsPendingOn(today)) throw new ArgumentException("Cette séance proposée a déjà reçu une réponse ou a expiré.");
    }
}

/// <param name="Sport">A sport code already checked by the Sport module's contract.</param>
/// <param name="RemindMinutesBefore">0, 15 or 60; null = no reminder.</param>
public sealed record PlannedSessionValues(string Sport, Guid? TemplateId = null, string? TemplateName = null, Guid? RoutineId = null,
    string? RoutineName = null, decimal? DistanceKm = null, string? Note = null, int? RemindMinutesBefore = null);
