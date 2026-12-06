using LifeOS.Domain.Common;

namespace LifeOS.Domain.Food.Needs;

/// <summary>
/// A food need of one household profile (ADR 0030): a free subject (« Gluten », « Légumineuses ») at a level the assistant
/// follows when it suggests, creates or plans a recipe. A need to reintroduce has a current step (portion and rhythm) and
/// a journal: dated trials, each optionally tied to a library food, and the step changes.
/// </summary>
public sealed class NeedRule : Entity
{
    public const int MaxSubjectLength = 100;
    public const int MaxDetailLength = 300;
    public const int MaxStepLength = 300;
    public const int MaxEntries = 500;

    /// <summary>The levels in display order.</summary>
    public static readonly IReadOnlyDictionary<string, string> Levels = new Dictionary<string, string>
    {
        ["avoid"] = "Éviter",
        ["limit"] = "Limiter",
        ["reintroduce"] = "Réintroduire",
    };

    private readonly List<NeedEntry> _entries = [];

    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public string Subject { get; private set; } = "";
    /// <summary>avoid, limit or reintroduce.</summary>
    public string Level { get; private set; } = "avoid";
    public string? Detail { get; private set; }
    /// <summary>The current step of a reintroduction; kept when the level changes, shown only while reintroducing.</summary>
    public string? Step { get; private set; }
    public DateOnly? StepSince { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<NeedEntry> Entries => _entries;

    private NeedRule() { }

    public static NeedRule Create(Guid householdId, Guid memberProfileId, string subject, string level, string? detail,
        string? step, DateOnly today, DateTimeOffset? now = null)
    {
        if (householdId == Guid.Empty || memberProfileId == Guid.Empty)
            throw new ArgumentException("Un besoin appartient à un profil du foyer.");
        var timestamp = now ?? DateTimeOffset.UtcNow;
        var rule = new NeedRule
        {
            Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = memberProfileId,
            CreatedAt = timestamp, UpdatedAt = timestamp,
        };
        rule.Update(subject, level, detail, step, today, timestamp);
        return rule;
    }

    /// <summary>
    /// Changes the subject, level and detail. A need that becomes « Réintroduire » without a step takes the given one;
    /// an existing step is changed only through <see cref="ChangeStep"/>, so the journal keeps it.
    /// </summary>
    public void Update(string subject, string level, string? detail, string? step, DateOnly today, DateTimeOffset? now = null)
    {
        Subject = Required(subject, MaxSubjectLength, "Le sujet");
        Level = level?.Trim().ToLowerInvariant() is { } code && Levels.ContainsKey(code)
            ? code
            : throw new ArgumentException("Le niveau doit être avoid, limit ou reintroduce.");
        Detail = Optional(detail, MaxDetailLength, "La précision");
        if (Level == "reintroduce" && Step is null)
        {
            Step = Required(step, MaxStepLength, "Le palier actuel d'une réintroduction");
            StepSince = today;
        }
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }

    /// <summary>Sets a new current step and writes the change in the journal.</summary>
    public NeedEntry ChangeStep(string step, DateOnly today, DateTimeOffset? now = null)
    {
        if (Level != "reintroduce") throw new ArgumentException("Seul un besoin à réintroduire a un palier.");
        var next = Required(step, MaxStepLength, "Le palier");
        if (next == Step) throw new ArgumentException("C'est déjà le palier actuel.");
        var entry = NeedEntry.StepChange(HouseholdId, today, Step, next);
        Add(entry);
        Step = next;
        StepSince = today;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
        return entry;
    }

    /// <summary>Notes a trial: the food (checked by the caller to be an active food of the household) or the dish is required.</summary>
    public NeedEntry AddTrial(DateOnly date, Guid? foodItemId, string? what, string? portion, string verdict, string? note,
        DateTimeOffset? now = null)
    {
        if (Level != "reintroduce") throw new ArgumentException("Les essais se notent sur un besoin à réintroduire.");
        var entry = NeedEntry.Trial(HouseholdId, date, foodItemId, what, portion, verdict, note);
        Add(entry);
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
        return entry;
    }

    public NeedEntry UpdateTrial(Guid entryId, DateOnly date, Guid? foodItemId, string? what, string? portion, string verdict,
        string? note, DateTimeOffset? now = null)
    {
        var entry = Find(entryId);
        if (entry.Kind != NeedEntry.TrialKind) throw new ArgumentException("Seul un essai se modifie.");
        entry.SetTrial(date, foodItemId, what, portion, verdict, note);
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
        return entry;
    }

    public void RemoveEntry(Guid entryId, DateTimeOffset? now = null)
    {
        _entries.Remove(Find(entryId));
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }

    public NeedEntry? FindEntry(Guid entryId) => _entries.SingleOrDefault(e => e.Id == entryId);

    /// <summary>The journal, newest first (a step change before the trials of the same day it starts).</summary>
    public IEnumerable<NeedEntry> Journal() =>
        _entries.OrderByDescending(e => e.Date).ThenBy(e => e.Kind == NeedEntry.StepKind ? 1 : 0).ThenByDescending(e => e.CreatedAt);

    /// <summary>
    /// The trials of the current step: every trial while the first step lasts (a trial noted late may predate the need),
    /// then those from the day of the last step change.
    /// </summary>
    public IEnumerable<NeedEntry> TrialsOfCurrentStep()
    {
        var changed = _entries.Any(e => e.Kind == NeedEntry.StepKind);
        return _entries.Where(e => e.Kind == NeedEntry.TrialKind && (!changed || StepSince is null || e.Date >= StepSince));
    }

    private NeedEntry Find(Guid entryId) =>
        FindEntry(entryId) ?? throw new ArgumentException("Cette ligne du journal n'existe pas.");

    private void Add(NeedEntry entry)
    {
        if (_entries.Count >= MaxEntries) throw new ArgumentException($"Un besoin garde {MaxEntries} lignes de journal au plus.");
        _entries.Add(entry);
    }

    internal static string Required(string? value, int max, string what)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException($"{what} est obligatoire.");
        var clean = value.Trim();
        if (clean.Length > max) throw new ArgumentException($"{what} ne peut pas dépasser {max} caractères.");
        return clean;
    }

    internal static string? Optional(string? value, int max, string what)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var clean = value.Trim();
        if (clean.Length > max) throw new ArgumentException($"{what} ne peut pas dépasser {max} caractères.");
        return clean;
    }
}

/// <summary>A line of a reintroduction journal: a trial, or a change of step.</summary>
public sealed class NeedEntry
{
    public const string TrialKind = "trial";
    public const string StepKind = "step";
    public const int MaxWhatLength = 200;
    public const int MaxPortionLength = 100;
    public const int MaxNoteLength = 500;

    public static readonly IReadOnlyDictionary<string, string> Verdicts = new Dictionary<string, string>
    {
        ["good"] = "Bien passé",
        ["mild"] = "Gêne légère",
        ["bad"] = "Mal passé",
    };

    public Guid Id { get; private set; }
    public Guid HouseholdId { get; private set; }
    /// <summary>trial or step.</summary>
    public string Kind { get; private set; } = TrialKind;
    public DateOnly Date { get; private set; }
    /// <summary>The library food tested, a real link (never guessed from the text).</summary>
    public Guid? FoodItemId { get; private set; }
    /// <summary>The dish or a precision (« dhal »), or what was eaten when no food is linked.</summary>
    public string? What { get; private set; }
    public string? Portion { get; private set; }
    /// <summary>good, mild or bad, for a trial.</summary>
    public string? Verdict { get; private set; }
    public string? Note { get; private set; }
    public string? FromStep { get; private set; }
    public string? ToStep { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private NeedEntry() { }

    internal static NeedEntry Trial(Guid householdId, DateOnly date, Guid? foodItemId, string? what, string? portion,
        string verdict, string? note)
    {
        var entry = new NeedEntry { Id = Guid.NewGuid(), HouseholdId = householdId, Kind = TrialKind, CreatedAt = DateTimeOffset.UtcNow };
        entry.SetTrial(date, foodItemId, what, portion, verdict, note);
        return entry;
    }

    internal static NeedEntry StepChange(Guid householdId, DateOnly date, string? from, string to) => new()
    {
        Id = Guid.NewGuid(), HouseholdId = householdId, Kind = StepKind, Date = date, FromStep = from, ToStep = to,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    internal void SetTrial(DateOnly date, Guid? foodItemId, string? what, string? portion, string verdict, string? note)
    {
        var cleanWhat = NeedRule.Optional(what, MaxWhatLength, "Le plat");
        if (foodItemId == Guid.Empty) foodItemId = null;
        if (foodItemId is null && cleanWhat is null) throw new ArgumentException("Un essai nomme l'aliment testé ou le plat.");
        Date = date;
        FoodItemId = foodItemId;
        What = cleanWhat;
        Portion = NeedRule.Optional(portion, MaxPortionLength, "La portion");
        Verdict = verdict?.Trim().ToLowerInvariant() is { } code && Verdicts.ContainsKey(code)
            ? code
            : throw new ArgumentException("Le verdict doit être good, mild ou bad.");
        Note = NeedRule.Optional(note, MaxNoteLength, "La note");
    }
}
