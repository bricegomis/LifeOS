namespace LifeOS.Domain.Sports;

/// <summary>
/// One exercise of the shared, read-only catalogue (ADR 0028): free-exercise-db translated once into French and filed
/// with the codes of <see cref="ExerciseCatalog"/>. Each entry is a shared <see cref="Exercise"/> (no household), kept in
/// step with the file at startup; households use it as is.
/// </summary>
/// <param name="Id">The free-exercise-db identifier, e.g. <c>External_Rotation_with_Band</c>.</param>
/// <param name="Instructions">Steps, one per line.</param>
/// <param name="Photos">Number of photos (start, end), served from the catalogue folder.</param>
public sealed record CatalogExercise(
    string Id, string Name, string Instructions, string? Kind, string? Contraction, string? Level, bool AtHome, bool AtGym,
    IReadOnlyList<string> Equipment, IReadOnlyList<string> PrimaryMuscles, IReadOnlyList<string> SecondaryMuscles, int Photos)
{
    /// <summary>Holds and stretches are timed; everything else is counted in repetitions.</summary>
    public string Measure => Kind == "cardio" || Contraction is "isometric" or "static_stretch" ? "hold" : "reps";

    /// <summary>The stable id of the shared exercise of a catalogue entry, the same in every database.</summary>
    public static Guid ExerciseIdOf(string catalogId) => StableId($"exercise:{catalogId}");

    public static Guid PhotoIdOf(string catalogId, int index) => StableId($"photo:{catalogId}:{index}");

    /// <summary>Where a shared exercise's photo is: in the catalogue shipped with the API, not in the household storage.</summary>
    public static string PhotoPath(string catalogId, int index) => $"{PhotoPrefix}{catalogId}_{index}.jpg";

    public const string PhotoPrefix = "catalog/";

    private static Guid StableId(string key) =>
        new(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes("lifeos-exercise-catalog:" + key)));

    /// <summary>The problems of this entry against the fixed lists; empty when it is valid.</summary>
    public IEnumerable<string> Problems()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 100) yield return $"{Id}: nom";
        if (Instructions.Length > Exercise.MaxInstructionsLength) yield return $"{Id}: consigne trop longue";
        if (Kind is not null && !ExerciseCatalog.Kinds.ContainsKey(Kind)) yield return $"{Id}: type {Kind}";
        if (Contraction is not null && !ExerciseCatalog.Contractions.ContainsKey(Contraction)) yield return $"{Id}: contraction {Contraction}";
        if (Level is not null && !ExerciseCatalog.Levels.ContainsKey(Level)) yield return $"{Id}: niveau {Level}";
        if (!AtHome && !AtGym) yield return $"{Id}: ni maison ni salle";
        foreach (var code in Equipment.Where(c => !ExerciseCatalog.Equipment.ContainsKey(c))) yield return $"{Id}: matériel {code}";
        foreach (var code in PrimaryMuscles.Concat(SecondaryMuscles).Where(c => !ExerciseCatalog.Muscles.ContainsKey(c))) yield return $"{Id}: muscle {code}";
        if (PrimaryMuscles.Count == 0) yield return $"{Id}: aucun muscle principal";
        if (PrimaryMuscles.Intersect(SecondaryMuscles).Any()) yield return $"{Id}: muscle principal et secondaire";
    }
}
