using LifeOS.Domain.Common;

namespace LifeOS.Domain.Sports;

/// <summary>
/// A proposal from the assistant (ADR 0028): a new routine for a profile, or exercises to add to an existing routine,
/// with the general reason and a reason per exercise. Nothing changes until the user accepts it; accepting creates or
/// changes the routine (copying catalogue exercises into the library first), refusing deletes it. An exercise is
/// either one of the household's library or one of the shared catalogue.
/// </summary>
public sealed class ExerciseProposal : Entity
{
    public const int MaxLines = 20;

    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public string Title { get; private set; } = "";
    public string Reason { get; private set; } = "";
    /// <summary>For instance « Ce n'est pas un avis médical… » on a proposal tied to a pain.</summary>
    public string? Warning { get; private set; }
    /// <summary>The routine to add the exercises to; null for a new routine.</summary>
    public Guid? RoutineId { get; private set; }
    /// <summary>Name, days (bits, Monday = 1) and moment of a new routine.</summary>
    public string? RoutineName { get; private set; }
    public int Days { get; private set; }
    public string? Moment { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private readonly List<ExerciseProposalLine> _lines = [];
    public IReadOnlyList<ExerciseProposalLine> Lines => _lines;
    public IEnumerable<ExerciseProposalLine> OrderedLines => _lines.OrderBy(l => l.Position);

    private ExerciseProposal() { }

    /// <param name="routineId">An existing routine of the same profile, or null with <paramref name="routineName"/> for a new one.</param>
    public static ExerciseProposal Create(Guid householdId, Guid memberProfileId, string title, string reason, string? warning,
        Guid? routineId, string? routineName, int days, string? moment, IReadOnlyList<ExerciseProposalLineInput> lines, DateTimeOffset now)
    {
        if (householdId == Guid.Empty || memberProfileId == Guid.Empty) throw new ArgumentException("Foyer et profil obligatoires.");
        var proposal = new ExerciseProposal
        {
            Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = memberProfileId, CreatedAt = now,
            Title = Required(title, 100, "Titre"), Reason = Required(reason, 2000, "Raison"), Warning = Optional(warning, 500, "Avertissement"),
        };
        if (routineId is { } id)
        {
            if (!string.IsNullOrWhiteSpace(routineName)) throw new ArgumentException("Une proposition ajoute à une routine ou en crée une, pas les deux.");
            proposal.RoutineId = id;
        }
        else
        {
            proposal.RoutineName = Required(routineName, 100, "Nom de la nouvelle routine");
            if (days is < 1 or > 127) throw new ArgumentException("Jours de la routine : au moins un.");
            proposal.Days = days;
            if (moment is not (null or "matin" or "midi" or "soir")) throw new ArgumentException("Moment : matin, midi ou soir.");
            proposal.Moment = moment;
        }
        if (lines.Count is 0 or > MaxLines) throw new ArgumentException($"Une proposition compte de 1 à {MaxLines} exercices.");
        var seen = new HashSet<string>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = ExerciseProposalLine.Create(householdId, lines[i], i);
            if (!seen.Add(line.ExerciseId?.ToString() ?? line.CatalogId!)) throw new ArgumentException("Un exercice figure deux fois dans la proposition.");
            proposal._lines.Add(line);
        }
        return proposal;
    }

    private static string Required(string? value, int max, string label)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0 || text.Length > max) throw new ArgumentException($"{label} obligatoire ({max} caractères maximum).");
        return text;
    }

    private static string? Optional(string? value, int max, string label)
    {
        var text = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (text?.Length > max) throw new ArgumentException($"{label} : {max} caractères maximum.");
        return text;
    }
}

/// <param name="ExerciseId">An exercise of the household's library, or null with <paramref name="CatalogId"/>.</param>
/// <param name="CatalogId">A shared catalogue exercise, copied into the library when the proposal is accepted.</param>
/// <param name="Target">Seconds or repetitions per set (per side for a per-side exercise).</param>
/// <param name="LoadKg">Null or 0 means bodyweight.</param>
/// <param name="Why">Why this exercise, in a sentence.</param>
public sealed record ExerciseProposalLineInput(Guid? ExerciseId, string? CatalogId, int Sets, int Target, decimal? LoadKg, string? Why);

public sealed class ExerciseProposalLine
{
    public int Position { get; private set; }
    /// <summary>The proposal's household, so a library exercise is checked by a composite foreign key.</summary>
    public Guid HouseholdId { get; private set; }
    public Guid? ExerciseId { get; private set; }
    public string? CatalogId { get; private set; }
    public int Sets { get; private set; }
    public int Target { get; private set; }
    public decimal? LoadKg { get; private set; }
    public string? Why { get; private set; }

    private ExerciseProposalLine() { }

    internal static ExerciseProposalLine Create(Guid householdId, ExerciseProposalLineInput input, int position)
    {
        var catalogId = string.IsNullOrWhiteSpace(input.CatalogId) ? null : input.CatalogId.Trim();
        if ((input.ExerciseId is null) == (catalogId is null))
            throw new ArgumentException("Chaque exercice proposé vient de la bibliothèque (exerciseId) ou du catalogue (catalogId).");
        if (catalogId?.Length > 100) throw new ArgumentException("Identifiant du catalogue trop long.");
        if (input.Sets is < 1 or > 20) throw new ArgumentException("Séries : 1 à 20.");
        var why = string.IsNullOrWhiteSpace(input.Why) ? null : input.Why.Trim();
        if (why?.Length > 300) throw new ArgumentException("Raison d'un exercice : 300 caractères maximum.");
        return new ExerciseProposalLine
        {
            Position = position, HouseholdId = householdId, ExerciseId = input.ExerciseId, CatalogId = catalogId, Sets = input.Sets,
            Target = RoutineLine.CheckTarget(input.Target), LoadKg = RoutineLine.NormalizeLoad(input.LoadKg), Why = why,
        };
    }
}
