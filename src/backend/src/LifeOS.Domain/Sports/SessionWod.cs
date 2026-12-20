using System.Globalization;

namespace LifeOS.Domain.Sports;

/// <summary>
/// The WOD of a done CrossFit session (ADR 0040, lot 2): a name (« Fran »), a format, an optional time cap, a note and a
/// score that depends on the format. Its ordered movements are <see cref="WodMovement"/>s. One WOD per session at most.
/// </summary>
public sealed class SessionWod
{
    public static readonly IReadOnlyDictionary<string, string> Formats = new Dictionary<string, string>
    {
        ["fortime"] = "For Time",
        ["amrap"] = "AMRAP",
        ["emom"] = "EMOM",
        ["tabata"] = "Tabata",
        ["force"] = "Force",
        ["other"] = "Autre",
    };

    public const int MaxNameLength = 60;
    public const int MaxNoteLength = 500;
    public const int MaxTextLength = 200;

    public string Name { get; private set; } = "";
    public string Format { get; private set; } = "";
    public int? TimeCapMinutes { get; private set; }
    /// <summary>For Time: the time.</summary>
    public int? ScoreSeconds { get; private set; }
    /// <summary>AMRAP: complete rounds; EMOM: minutes done.</summary>
    public int? ScoreRounds { get; private set; }
    /// <summary>AMRAP: repetitions after the rounds; Tabata: the worst round; Force: repetitions of the load.</summary>
    public int? ScoreReps { get; private set; }
    /// <summary>Force: the heaviest load.</summary>
    public decimal? ScoreLoadKg { get; private set; }
    /// <summary>Other: free text.</summary>
    public string? ScoreText { get; private set; }
    public string? Note { get; private set; }

    private SessionWod() { }

    internal static SessionWod Create(WodValues v)
    {
        var name = v.Name?.Trim() ?? "";
        if (name.Length == 0 || name.Length > MaxNameLength) throw new ArgumentException($"Nom du WOD obligatoire ({MaxNameLength} caractères au plus).");
        var format = v.Format?.Trim() ?? "";
        if (!Formats.ContainsKey(format)) throw new ArgumentException($"Format inconnu : {format} (valeurs : {string.Join(", ", Formats.Keys)}).");
        if (v.TimeCapMinutes is < 1 or > 240) throw new ArgumentException("Time cap : 1 à 240 minutes.");
        var note = v.Note?.Trim();
        if (note?.Length > MaxNoteLength) throw new ArgumentException($"Note : {MaxNoteLength} caractères au plus.");
        var text = v.ScoreText?.Trim();
        if (text?.Length > MaxTextLength) throw new ArgumentException($"Résultat : {MaxTextLength} caractères au plus.");
        if (v.ScoreSeconds is < 1 or > 86400) throw new ArgumentException("Temps : 1 seconde à 24 heures.");
        if (v.ScoreRounds is < 0 or > 1000) throw new ArgumentException("Tours : 0 à 1000.");
        if (v.ScoreReps is < 0 or > 10000) throw new ArgumentException("Répétitions : 0 à 10000.");
        if (v.ScoreLoadKg is < 0 or > 1000) throw new ArgumentException("Charge : 0 à 1000 kg.");

        var (seconds, rounds, reps, load, other) = (v.ScoreSeconds, v.ScoreRounds, v.ScoreReps, v.ScoreLoadKg, string.IsNullOrEmpty(text) ? null : text);
        // Only the fields of the format may be filled: a mixed score would hide which one counts.
        var allowed = format switch
        {
            "fortime" => (seconds: true, rounds: false, reps: false, load: false, text: false),
            "amrap" => (seconds: false, rounds: true, reps: true, load: false, text: false),
            "emom" => (seconds: false, rounds: true, reps: false, load: false, text: false),
            "tabata" => (seconds: false, rounds: false, reps: true, load: false, text: false),
            "force" => (seconds: false, rounds: false, reps: true, load: true, text: false),
            _ => (seconds: false, rounds: false, reps: false, load: false, text: true),
        };
        if ((seconds is not null && !allowed.seconds) || (rounds is not null && !allowed.rounds) || (reps is not null && !allowed.reps)
            || (load is not null && !allowed.load) || (other is not null && !allowed.text))
            throw new ArgumentException($"Le score d'un WOD {Formats[format]} ne prend pas ces champs.");
        return new SessionWod
        {
            Name = name, Format = format, TimeCapMinutes = v.TimeCapMinutes, ScoreSeconds = seconds, ScoreRounds = rounds,
            ScoreReps = reps, ScoreLoadKg = load is { } kg ? Math.Round(kg, 2) : null, ScoreText = other,
            Note = string.IsNullOrEmpty(note) ? null : note,
        };
    }

    public bool HasScore => ScoreSeconds is not null || ScoreRounds is not null || ScoreReps is not null || ScoreLoadKg is not null || ScoreText is not null;

    /// <summary>The score as one line (« 5:12 », « 6 tours + 12 », « 100 kg × 5 »); null when none is noted.</summary>
    public string? ScoreLabel()
    {
        if (!HasScore) return null;
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        return Format switch
        {
            "fortime" => $"{ScoreSeconds / 60}:{ScoreSeconds % 60:00}",
            "amrap" => $"{ScoreRounds ?? 0} tour{(ScoreRounds is > 1 ? "s" : "")}" + (ScoreReps is { } r ? $" + {r}" : ""),
            "emom" => $"{ScoreRounds} min",
            "tabata" => $"{ScoreReps} rép. (pire tour)",
            "force" => string.Create(fr, $"{ScoreLoadKg:0.##} kg") + (ScoreReps is { } n ? $" × {n}" : ""),
            _ => ScoreText,
        };
    }

    /// <summary>
    /// Compares this score with an earlier one of the same format: positive when this one is better, zero when equal, null when
    /// they cannot be compared (another format, a score missing, free text).
    /// </summary>
    public int? Better(SessionWod earlier)
    {
        if (Format != earlier.Format || !HasScore || !earlier.HasScore) return null;
        return Format switch
        {
            "fortime" => Sign(earlier.ScoreSeconds, ScoreSeconds),
            "amrap" => Sign(ScoreRounds, earlier.ScoreRounds) is { } r and not 0 ? r : Sign(ScoreReps, earlier.ScoreReps),
            "emom" => Sign(ScoreRounds, earlier.ScoreRounds),
            "tabata" => Sign(ScoreReps, earlier.ScoreReps),
            "force" => Sign(ScoreLoadKg, earlier.ScoreLoadKg) is { } l and not 0 ? l : Sign(ScoreReps, earlier.ScoreReps),
            _ => null,
        };
    }

    private static int? Sign<T>(T? a, T? b) where T : struct, IComparable<T> => a is { } x && b is { } y ? Math.Sign(x.CompareTo(y)) : null;
}

public sealed record WodValues(
    string? Name, string? Format, int? TimeCapMinutes, int? ScoreSeconds, int? ScoreRounds, int? ScoreReps, decimal? ScoreLoadKg,
    string? ScoreText, string? Note);

/// <summary>
/// One movement of a WOD: always an exercise of the library (the household's own or a shared one), the repetitions as the
/// board writes them (« 21-15-9 », « 10 »), an optional load and Rx or scaled.
/// </summary>
public sealed class WodMovement
{
    public const int MaxLines = 20;
    public const int MaxRepsLength = 40;

    public Guid Id { get; private set; }
    public Guid ExerciseId { get; private set; }
    public int Position { get; private set; }
    public string? Reps { get; private set; }
    public decimal? LoadKg { get; private set; }
    /// <summary>Done lighter or easier than prescribed; false means Rx.</summary>
    public bool Scaled { get; private set; }

    private WodMovement() { }

    internal static WodMovement Create(WodMovementValues v, int position)
    {
        if (v.ExerciseId == Guid.Empty) throw new ArgumentException("Chaque mouvement du WOD est un exercice de la bibliothèque.");
        if (v.LoadKg is < 0 or > 1000) throw new ArgumentException("Charge : 0 à 1000 kg.");
        var reps = v.Reps?.Trim();
        if (reps?.Length > MaxRepsLength) throw new ArgumentException($"Répétitions : {MaxRepsLength} caractères au plus.");
        return new WodMovement
        {
            Id = Guid.NewGuid(), ExerciseId = v.ExerciseId, Position = position, Reps = string.IsNullOrEmpty(reps) ? null : reps,
            LoadKg = v.LoadKg is { } kg ? Math.Round(kg, 2) : null, Scaled = v.Scaled,
        };
    }
}

public sealed record WodMovementValues(Guid ExerciseId, string? Reps, decimal? LoadKg, bool Scaled);
