using LifeOS.Domain.Common;

namespace LifeOS.Domain.Planning;

/// <summary>The three moments of a day and the hours of the planner (ADR 0035).</summary>
public static class MealMoments
{
    public const string Breakfast = "breakfast";
    public const string Lunch = "lunch";
    public const string Dinner = "dinner";

    public static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>
    {
        [Breakfast] = "Petit-déjeuner",
        [Lunch] = "Midi",
        [Dinner] = "Soir",
    };

    /// <summary>The calendar starts at 6:00 and ends at 21:00; a meal stays inside.</summary>
    public static readonly TimeOnly DayStart = new(6, 0);
    public static readonly TimeOnly DayEnd = new(21, 0);
    public const int Step = 15;
    public const int MinDuration = 15;
    public const int DefaultDuration = 60;

    public static TimeOnly DefaultStart(string moment) => moment switch
    {
        Breakfast => new TimeOnly(8, 0),
        Lunch => new TimeOnly(12, 30),
        Dinner => new TimeOnly(18, 30),
        _ => throw new ArgumentException($"Moment inconnu : {moment} (breakfast, lunch, dinner)."),
    };

    /// <summary>The time decides the moment: before 10:30 breakfast, until 16:00 lunch, then dinner.</summary>
    public static string At(TimeOnly start) =>
        start < new TimeOnly(10, 30) ? Breakfast : start < new TimeOnly(16, 0) ? Lunch : Dinner;

    public static string Parse(string? moment)
    {
        var code = moment?.Trim() ?? "";
        return Labels.ContainsKey(code) ? code : throw new ArgumentException($"Moment inconnu : {moment} (breakfast, lunch, dinner).");
    }
}

/// <summary>
/// A meal of the planner (ADR 0035): a day, a start time and a duration (the time decides the moment, at most one meal in the
/// plan per day and moment), a place, the profiles present, a note, and either « Rien à prévoir » or its content, owned by Food
/// and pointed to by <see cref="ContentId"/>. A meal made by the user has no proposal; a meal proposed by Claude belongs to a
/// <see cref="MealProposal"/> and waits (<c>pending</c>) until it is accepted (it then enters the plan, replacing the meal of
/// that moment), refused (the meal of that moment stays) or expired (its day passed, or a newer proposal took its moment).
/// </summary>
public sealed class PlannedMeal : Entity
{
    public const int MaxNoteLength = 500;
    public const int MaxNothingNoteLength = 200;
    public const int MaxReasonLength = 500;
    public const int MaxProfiles = 20;

    public const string Pending = "pending";
    public const string Accepted = "accepted";
    public const string Refused = "refused";
    public const string Expired = "expired";

    public static readonly IReadOnlyDictionary<string, string> Places = new Dictionary<string, string>
    {
        ["home"] = "Maison",
        ["work"] = "Travail",
        ["away"] = "À emporter",
    };

    public Guid HouseholdId { get; private set; }
    public DateOnly Date { get; private set; }
    /// <summary>breakfast, lunch or dinner, from <see cref="Start"/>.</summary>
    public string Moment { get; private set; } = MealMoments.Lunch;
    public TimeOnly Start { get; private set; }
    public int DurationMinutes { get; private set; }
    /// <summary>home, work or away.</summary>
    public string Place { get; private set; } = "home";
    /// <summary>Profiles of the household who eat this meal; unknown ids are left out on read.</summary>
    public List<Guid> ProfileIds { get; private set; } = [];
    /// <summary>« Rien à prévoir » : nothing to plan (restaurant, grandparents); Claude does not fill it.</summary>
    public bool Nothing { get; private set; }
    public string? NothingNote { get; private set; }
    public string? Note { get; private set; }
    /// <summary>The Food content (elements and snapshots); null for « Rien à prévoir ».</summary>
    public Guid? ContentId { get; private set; }
    public Guid? ProposalId { get; private set; }
    /// <summary>For a proposed meal: pending, accepted, refused or expired; null for a meal made by the user.</summary>
    public string? Decision { get; private set; }
    public string? RefuseReason { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    /// <summary>« Pas pris » : a planned meal counts as eaten unless the user says otherwise in its window.</summary>
    public bool Skipped { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public TimeOnly End => Start.AddMinutes(DurationMinutes);

    /// <summary>In the plan: made by the user or accepted.</summary>
    public bool IsInPlan => Decision is null or Accepted;

    /// <summary>A proposed meal still waiting, its day not passed.</summary>
    public bool IsPendingOn(DateOnly today) => Decision == Pending && Date >= today;

    /// <summary>planned (in the plan), pending, refused or expired (a pending meal whose day passed is expired).</summary>
    public string StateOn(DateOnly today) =>
        IsInPlan ? "planned" : Decision == Pending && Date < today ? Expired : Decision!;

    private PlannedMeal() { }

    /// <summary>A meal the user plans directly.</summary>
    public static PlannedMeal Plan(Guid householdId, DateOnly date, TimeOnly start, int duration, DateTimeOffset now) =>
        New(householdId, date, start, duration, null, null, now);

    /// <summary>A meal of Claude's proposal, waiting for the user.</summary>
    public static PlannedMeal Propose(Guid householdId, Guid proposalId, DateOnly date, TimeOnly start, int duration, DateOnly today, DateTimeOffset now)
    {
        if (date < today) throw new ArgumentException("Un repas proposé n'est pas dans le passé.");
        return New(householdId, date, start, duration, proposalId, Pending, now);
    }

    private static PlannedMeal New(Guid householdId, DateOnly date, TimeOnly start, int duration, Guid? proposalId, string? decision, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        var meal = new PlannedMeal
        {
            Id = Guid.NewGuid(), HouseholdId = householdId, ProposalId = proposalId, Decision = decision, CreatedAt = now,
        };
        meal.Move(date, start, duration, now);
        return meal;
    }

    /// <summary>Changes the day, the start (15-min steps) and the duration (15 min at least), between 6:00 and 21:00.</summary>
    public void Move(DateOnly date, TimeOnly start, int duration, DateTimeOffset now)
    {
        if (start.Second != 0 || start.Minute % MealMoments.Step != 0)
            throw new ArgumentException($"L'heure d'un repas va par pas de {MealMoments.Step} minutes.");
        if (duration < MealMoments.MinDuration || duration % MealMoments.Step != 0)
            throw new ArgumentException($"Un repas dure au moins {MealMoments.MinDuration} minutes, par pas de {MealMoments.Step}.");
        if (start < MealMoments.DayStart || start.ToTimeSpan() + TimeSpan.FromMinutes(duration) > MealMoments.DayEnd.ToTimeSpan())
            throw new ArgumentException("Un repas se tient entre 6 h et 21 h.");
        // Eaten another day instead: « pas pris » was about the former day.
        if (date != Date) Skipped = false;
        Date = date;
        Start = start;
        DurationMinutes = duration;
        Moment = MealMoments.At(start);
        UpdatedAt = now;
    }

    public void Describe(string? place, IEnumerable<Guid> profileIds, string? note, DateTimeOffset now)
    {
        var code = string.IsNullOrWhiteSpace(place) ? "home" : place.Trim();
        if (!Places.ContainsKey(code)) throw new ArgumentException($"Lieu inconnu : {place} (home, work, away).");
        var profiles = profileIds.Distinct().ToList();
        if (profiles.Count > MaxProfiles) throw new ArgumentException($"Au plus {MaxProfiles} profils présents.");
        Place = code;
        ProfileIds = profiles;
        Note = Clean(note, MaxNoteLength, "Note");
        UpdatedAt = now;
    }

    /// <summary>« Rien à prévoir », with an optional precision; the content goes.</summary>
    public void MarkNothing(string? note, DateTimeOffset now)
    {
        Nothing = true;
        Skipped = false;
        NothingNote = Clean(note, MaxNothingNoteLength, "Précision de « Rien à prévoir »");
        ContentId = null;
        UpdatedAt = now;
    }

    /// <summary>The meal is made of this Food content.</summary>
    public void SetContent(Guid contentId, DateTimeOffset now)
    {
        Nothing = false;
        NothingNote = null;
        ContentId = contentId;
        UpdatedAt = now;
    }

    /// <summary>A meal still editable: in the plan, or proposed and still waiting.</summary>
    public void CheckEditable(DateOnly today)
    {
        if (!IsInPlan && !IsPendingOn(today)) throw new ArgumentException("Ce repas proposé a déjà été refusé ou a expiré.");
    }

    public void Accept(DateOnly today, DateTimeOffset now)
    {
        CheckPending(today);
        Decision = Accepted;
        DecidedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Says that a meal of the plan was not eaten, or takes it back; a meal of a day to come is removed instead.</summary>
    public void MarkSkipped(bool skipped, DateOnly today, DateTimeOffset now)
    {
        if (!IsInPlan) throw new ArgumentException("Seul un repas du semainier se note « pas pris ».");
        if (skipped && Nothing) throw new ArgumentException("« Rien à prévoir » : il n'y a pas de repas à noter « pas pris ».");
        if (skipped && Date > today) throw new ArgumentException("Un repas d'un jour à venir ne se note pas « pas pris ».");
        Skipped = skipped;
        UpdatedAt = now;
    }

    public void Refuse(string? reason, DateOnly today, DateTimeOffset now)
    {
        CheckPending(today);
        Decision = Refused;
        RefuseReason = Clean(reason, MaxReasonLength, "Raison");
        DecidedAt = now;
        UpdatedAt = now;
    }

    /// <summary>A newer proposal takes this pending meal's moment.</summary>
    public void Expire(DateTimeOffset now)
    {
        Decision = Expired;
        DecidedAt = now;
        UpdatedAt = now;
    }

    private void CheckPending(DateOnly today)
    {
        if (Decision is null) throw new ArgumentException("Ce repas n'est pas une proposition.");
        if (!IsPendingOn(today)) throw new ArgumentException("Ce repas proposé a déjà reçu une réponse ou a expiré.");
    }

    internal static string? Clean(string? value, int max, string what)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length > max) throw new ArgumentException($"{what} : {max} caractères au plus.");
        return text;
    }
}

/// <summary>
/// Claude's proposal (ADR 0035, ADR 0036): an explanation and the meals and sport sessions it proposes, decided one by one.
/// </summary>
public sealed class MealProposal : Entity
{
    public const int MaxExplanationLength = 2000;
    public const int MaxMeals = 60;
    public const int MaxSessions = 40;

    public Guid HouseholdId { get; private set; }
    public string Explanation { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }

    private MealProposal() { }

    public static MealProposal Create(Guid householdId, string explanation, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        return new MealProposal
        {
            Id = Guid.NewGuid(), HouseholdId = householdId, CreatedAt = now,
            Explanation = PlannedMeal.Clean(explanation, MaxExplanationLength, "Explication")
                ?? throw new ArgumentException("Une proposition donne son explication."),
        };
    }
}

/// <summary>The planner rules of the household (ADR 0035): free text read and written by Claude, not checked by the app.</summary>
public sealed class PlannerRules : Entity
{
    public const int MaxTextLength = 8000;

    public Guid HouseholdId { get; private set; }
    public string Text { get; private set; } = "";
    public DateTimeOffset UpdatedAt { get; private set; }

    private PlannerRules() { }

    public static PlannerRules Create(Guid householdId, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        return new PlannerRules { Id = Guid.NewGuid(), HouseholdId = householdId, UpdatedAt = now };
    }

    public void Write(string? text, DateTimeOffset now)
    {
        var value = text?.Trim() ?? "";
        if (value.Length > MaxTextLength) throw new ArgumentException($"Les règles font au plus {MaxTextLength} caractères.");
        Text = value;
        UpdatedAt = now;
    }
}
