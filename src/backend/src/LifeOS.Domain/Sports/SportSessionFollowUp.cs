namespace LifeOS.Domain.Sports;

/// <summary>A photo of a done session (ADR 0036): the WOD board, a chrono. Stored in the sport images volume.</summary>
public sealed class SportSessionPhoto
{
    public const int MaxPhotos = 6;

    public Guid Id { get; private set; }
    public string ImagePath { get; private set; } = "";
    public string ImageContentType { get; private set; } = "";
    public int Position { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }

    private SportSessionPhoto() { }

    internal static SportSessionPhoto Create(string imagePath, string imageContentType, int position, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || imagePath.Length > 500) throw new ArgumentException("Référence d'image invalide.");
        if (imageContentType is not ("image/jpeg" or "image/png" or "image/webp")) throw new ArgumentException("Format d'image invalide.");
        return new SportSessionPhoto { Id = Guid.NewGuid(), ImagePath = imagePath, ImageContentType = imageContentType, Position = position, AddedAt = now };
    }
}

/// <summary>
/// One line of loads and results of a done session (ADR 0036): always an exercise of the library, then an optional load,
/// sets, repetitions and a short note (« 3 tours en 12:30 »). Everything but the exercise is optional.
/// </summary>
public sealed class SportSessionLoad
{
    public const int MaxLines = 30;
    public const int MaxNoteLength = 200;

    public Guid Id { get; private set; }
    public Guid ExerciseId { get; private set; }
    public int Position { get; private set; }
    public decimal? LoadKg { get; private set; }
    public int? Sets { get; private set; }
    public int? Reps { get; private set; }
    public string? Note { get; private set; }

    private SportSessionLoad() { }

    internal static SportSessionLoad Create(SessionLoadValues values, int position)
    {
        if (values.ExerciseId == Guid.Empty) throw new ArgumentException("Chaque ligne de charges porte un exercice de la bibliothèque.");
        if (values.LoadKg is < 0 or > 1000) throw new ArgumentException("Charge : 0 à 1000 kg.");
        if (values.Sets is < 1 or > 50) throw new ArgumentException("Séries : 1 à 50.");
        if (values.Reps is < 1 or > 1000) throw new ArgumentException("Répétitions : 1 à 1000.");
        var note = values.Note?.Trim();
        if (note?.Length > MaxNoteLength) throw new ArgumentException($"Note d'une ligne : {MaxNoteLength} caractères au plus.");
        return new SportSessionLoad
        {
            Id = Guid.NewGuid(), ExerciseId = values.ExerciseId, Position = position,
            LoadKg = values.LoadKg is { } kg ? Math.Round(kg, 2) : null, Sets = values.Sets, Reps = values.Reps,
            Note = string.IsNullOrEmpty(note) ? null : note,
        };
    }
}

public sealed record SessionLoadValues(Guid ExerciseId, decimal? LoadKg, int? Sets, int? Reps, string? Note);

/// <summary>
/// « Suites de la séance » (ADR 0036): where it pulled (the 16 zones of the exercise card, ADR 0028), the maximal intensity
/// from 1 to 10, how many days it bothered, whether it prevented training, and a note. Claude reads it to space sessions.
/// </summary>
public sealed class SessionAftermath
{
    public const int MaxDays = 14;
    public const int MaxNoteLength = 500;

    public string[] Zones { get; private set; } = [];
    public int MaxIntensity { get; private set; }
    public int Days { get; private set; }
    public bool PreventedTraining { get; private set; }
    public string? Note { get; private set; }
    public DateTimeOffset NotedAt { get; private set; }

    private SessionAftermath() { }

    internal static SessionAftermath Create(SessionAftermathValues values, DateTimeOffset now)
    {
        var zones = (values.Zones ?? []).Select(z => z?.Trim() ?? "").Distinct().ToArray();
        if (zones.Length == 0) throw new ArgumentException("Choisis au moins une zone.");
        if (zones.FirstOrDefault(z => !ExerciseCatalog.Zones.ContainsKey(z)) is { } unknown)
            throw new ArgumentException($"Zone inconnue : {unknown} ({string.Join(", ", ExerciseCatalog.Zones.Keys)}).");
        if (values.MaxIntensity is < 1 or > 10) throw new ArgumentException("Intensité maximale : 1 à 10.");
        if (values.Days < 1 || values.Days > MaxDays) throw new ArgumentException($"Jours de gêne : 1 à {MaxDays}.");
        var note = values.Note?.Trim();
        if (note?.Length > MaxNoteLength) throw new ArgumentException($"Note : {MaxNoteLength} caractères au plus.");
        return new SessionAftermath
        {
            Zones = ExerciseCatalog.Zones.Keys.Where(zones.Contains).ToArray(), MaxIntensity = values.MaxIntensity, Days = values.Days,
            PreventedTraining = values.PreventedTraining, Note = string.IsNullOrEmpty(note) ? null : note, NotedAt = now,
        };
    }

    /// <summary>The days that bothered, from the day after the session.</summary>
    public IEnumerable<DateOnly> DaysAfter(DateOnly sessionDay) => Enumerable.Range(1, Days).Select(sessionDay.AddDays);
}

public sealed record SessionAftermathValues(IReadOnlyList<string>? Zones, int MaxIntensity, int Days, bool PreventedTraining, string? Note);
