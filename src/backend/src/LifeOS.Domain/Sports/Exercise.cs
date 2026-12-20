using LifeOS.Domain.Common;

namespace LifeOS.Domain.Sports;

/// <summary>
/// A card of the household's exercise library (ADR 0014): a name, instructions, what is measured — a hold in
/// seconds or repetitions — and an optional usual load (ADR 0015), offered as the target when the exercise is added
/// to a routine. No load means bodyweight. A per-side exercise (a side plank, a lunge) is done on the left then on
/// the right: one set covers both sides, its target is per side.
/// ADR 0028 adds what a physiotherapist would note: the muscles worked (primary and secondary, from a fixed list
/// grouped in zones), type, contraction, level, where it is done, equipment, indications, precautions, an easier and
/// a harder variant, a home alternative for a gym exercise, a video link and up to six ordered photos.
/// An exercise is either the household's own, or one of the shared exercises (no household, ADR 0028): the catalogue
/// shipped with the API, synchronised at startup (<see cref="Shared"/>, <see cref="SyncFrom"/>), the same rows for every
/// household and read-only for them. Routines and logs point to either kind, so an exercise is described once.
/// Routines pick exercises; exercises are archived, not deleted.
/// </summary>
public sealed class Exercise : Entity
{
    public static readonly IReadOnlyDictionary<string, string> Measures = new Dictionary<string, string>
    {
        ["hold"] = "Tenue (secondes)",
        ["reps"] = "Répétitions",
    };

    public const int MaxInstructionsLength = 2000;
    public const int MaxNotesLength = 2000;
    public const int MaxPhotos = 6;
    public const int MaxAliases = 8;
    private static readonly string[] Captions = ["Départ", "Arrivée"];

    /// <summary>Null for a shared exercise of the catalogue.</summary>
    public Guid? HouseholdId { get; private set; }
    public string Name { get; private set; } = "";
    public string? Instructions { get; private set; }
    public string Measure { get; private set; } = "";
    /// <summary>Usual load in kg (a weight on the thighs, a dumbbell); null means bodyweight.</summary>
    public decimal? DefaultLoadKg { get; private set; }
    /// <summary>Done on one side then the other; the set's target applies to each side.</summary>
    public bool PerSide { get; private set; }
    public bool IsArchived { get; private set; }

    /// <summary>strength, core, mobility or stretch (<see cref="ExerciseCatalog.Kinds"/>); null when not classified yet.</summary>
    public string? Kind { get; private set; }
    /// <summary>One of <see cref="ExerciseCatalog.Contractions"/>; null when not classified yet.</summary>
    public string? Contraction { get; private set; }
    /// <summary>beginner, intermediate or advanced; null when not classified yet.</summary>
    public string? Level { get; private set; }
    public bool AtHome { get; private set; } = true;
    public bool AtGym { get; private set; }
    public List<string> Equipment { get; private set; } = [];
    /// <summary>Muscle codes of <see cref="ExerciseCatalog.Muscles"/>; disjoint from <see cref="SecondaryMuscles"/>.</summary>
    public List<string> PrimaryMuscles { get; private set; } = [];
    public List<string> SecondaryMuscles { get; private set; } = [];
    /// <summary>What it is good for, one per line.</summary>
    public string? Indications { get; private set; }
    /// <summary>When to avoid or lighten it, common mistakes; one per line.</summary>
    public string? Precautions { get; private set; }
    /// <summary>For a gym exercise: how to get close to it at home.</summary>
    public string? HomeAlternative { get; private set; }
    /// <summary>An https link to a demonstration video (YouTube is played in the card).</summary>
    public string? VideoUrl { get; private set; }
    /// <summary>Other names and acronyms (T2B, DU, WB), searched like the name (ADR 0040).</summary>
    public List<string> Aliases { get; private set; } = [];
    /// <summary>The standard as prescribed (« Rx »), free text.</summary>
    public string? RxStandard { get; private set; }
    /// <summary>How to scale it down, free text.</summary>
    public string? Scaling { get; private set; }
    public Guid? EasierExerciseId { get; private set; }
    public Guid? HarderExerciseId { get; private set; }
    /// <summary>The catalogue entry of a shared exercise (<see cref="CatalogExercise.Id"/>); null for a household's own exercise.</summary>
    public string? CatalogId { get; private set; }

    public bool IsShared => HouseholdId is null;

    /// <summary>A household sees its own exercises and the shared ones.</summary>
    public bool IsVisibleTo(Guid householdId) => HouseholdId is null || HouseholdId == householdId;

    private readonly List<ExercisePhoto> _photos = [];
    public IReadOnlyList<ExercisePhoto> Photos => _photos;
    public IEnumerable<ExercisePhoto> OrderedPhotos => _photos.OrderBy(p => p.Position);
    public bool HasImage => _photos.Count > 0;
    /// <summary>The first photo, used as the thumbnail.</summary>
    public ExercisePhoto? Thumbnail => OrderedPhotos.FirstOrDefault();

    private Exercise() { }

    public static Exercise Create(Guid householdId, string name, string? instructions, string measure, decimal? defaultLoadKg, bool perSide = false)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        var exercise = new Exercise { Id = Guid.NewGuid(), HouseholdId = householdId };
        exercise.Update(name, instructions, measure, defaultLoadKg, alreadyDone: false, perSide);
        return exercise;
    }

    /// <param name="alreadyDone">The exercise has completions: its measure is frozen so its history stays comparable.</param>
    public void Update(string name, string? instructions, string measure, decimal? defaultLoadKg, bool alreadyDone, bool perSide = false)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
            throw new ArgumentException("Nom de l'exercice obligatoire (100 caractères maximum).");
        var code = measure?.Trim() ?? "";
        if (!Measures.ContainsKey(code)) throw new ArgumentException("Mesure : hold (tenue en secondes) ou reps (répétitions).");
        if (alreadyDone && code != Measure)
            throw new ArgumentException("La mesure d'un exercice déjà réalisé ne change pas ; créez un autre exercice.");
        Name = name.Trim();
        Instructions = Text(instructions, MaxInstructionsLength, "Consigne");
        Measure = code;
        DefaultLoadKg = RoutineLine.NormalizeLoad(defaultLoadKg);
        PerSide = perSide;
    }

    /// <summary>Sets the physiotherapist's card (ADR 0028). Variants are checked against the household by the caller.</summary>
    public void Describe(ExerciseDescription d)
    {
        Kind = Code(d.Kind, ExerciseCatalog.Kinds, "Type");
        Contraction = Code(d.Contraction, ExerciseCatalog.Contractions, "Contraction");
        Level = Code(d.Level, ExerciseCatalog.Levels, "Niveau");
        if (!d.AtHome && !d.AtGym) throw new ArgumentException("Où : à la maison, en salle, ou les deux.");
        AtHome = d.AtHome;
        AtGym = d.AtGym;
        Equipment = Codes(d.Equipment, ExerciseCatalog.Equipment, "Matériel");
        var primary = Codes(d.PrimaryMuscles, ExerciseCatalog.Muscles, "Muscle");
        var secondary = Codes(d.SecondaryMuscles, ExerciseCatalog.Muscles, "Muscle");
        if (primary.Intersect(secondary).Any()) throw new ArgumentException("Un muscle est principal ou secondaire, pas les deux.");
        if (primary.Count == 0 && secondary.Count > 0) throw new ArgumentException("Choisissez au moins un muscle principal.");
        PrimaryMuscles = primary;
        SecondaryMuscles = secondary;
        Indications = Text(d.Indications, MaxNotesLength, "Indications");
        Precautions = Text(d.Precautions, MaxNotesLength, "Précautions");
        HomeAlternative = Text(d.HomeAlternative, 500, "Équivalent à la maison");
        VideoUrl = Url(d.VideoUrl);
        Aliases = AliasList(d.Aliases);
        RxStandard = Text(d.RxStandard, 500, "Standard Rx");
        Scaling = Text(d.Scaling, 500, "Mise à l'échelle");
        if (d.EasierExerciseId == Id || d.HarderExerciseId == Id) throw new ArgumentException("Une variante est un autre exercice.");
        if (d.EasierExerciseId is not null && d.EasierExerciseId == d.HarderExerciseId)
            throw new ArgumentException("La variante plus facile et la plus difficile sont deux exercices différents.");
        EasierExerciseId = d.EasierExerciseId;
        HarderExerciseId = d.HarderExerciseId;
    }

    /// <summary>A shared exercise (ADR 0028) built from its catalogue entry, with a stable id and its bundled photos.</summary>
    public static Exercise Shared(CatalogExercise source)
    {
        var exercise = new Exercise { Id = CatalogExercise.ExerciseIdOf(source.Id), CatalogId = source.Id, Measure = source.Measure };
        exercise.SyncFrom(source);
        return exercise;
    }

    /// <summary>
    /// Applies a new version of the catalogue to a shared exercise: name, instructions, card and photos. The measure stays
    /// as created, so its history stays comparable.
    /// </summary>
    public void SyncFrom(CatalogExercise source)
    {
        if (!IsShared || CatalogId != source.Id) throw new InvalidOperationException("Seul un exercice commun suit le catalogue.");
        Update(source.Name, source.Instructions, Measure, null, alreadyDone: true);
        Describe(new ExerciseDescription(source.Kind, source.Contraction, source.Level, source.AtHome, source.AtGym, source.Equipment,
            source.PrimaryMuscles, source.SecondaryMuscles, Indications, Precautions, HomeAlternative, VideoUrl));
        var photos = Enumerable.Range(0, Math.Min(source.Photos, MaxPhotos)).Select(i => CatalogExercise.PhotoPath(source.Id, i)).ToList();
        if (_photos.Select(p => p.ImagePath).Order().SequenceEqual(photos.Order())) return;
        _photos.Clear();
        for (var i = 0; i < photos.Count; i++)
            _photos.Add(ExercisePhoto.Create(CatalogExercise.PhotoIdOf(source.Id, i), photos[i], "image/jpeg", i < Captions.Length ? Captions[i] : null, i));
    }

    /// <summary>An entry removed from the catalogue: no longer offered, its history stays.</summary>
    public void ArchiveShared()
    {
        if (!IsShared) throw new InvalidOperationException("Seul un exercice commun suit le catalogue.");
        IsArchived = true;
    }

    /// <summary>A shared exercise is changed only by the catalogue.</summary>
    public void CheckEditable()
    {
        if (IsShared) throw new ArgumentException("Exercice commun à tous les foyers : il ne se modifie pas. Créez votre propre exercice pour l'adapter.");
    }

    public ExercisePhoto AddPhoto(string imagePath, string imageContentType, string? caption)
    {
        if (_photos.Count >= MaxPhotos) throw new ArgumentException($"{MaxPhotos} photos au plus par exercice.");
        var photo = ExercisePhoto.Create(imagePath, imageContentType, caption, _photos.Count == 0 ? 0 : _photos.Max(p => p.Position) + 1);
        _photos.Add(photo);
        return photo;
    }

    /// <returns>The stored file to delete, or null when the photo is not on this exercise.</returns>
    public string? RemovePhoto(Guid photoId)
    {
        var photo = _photos.SingleOrDefault(p => p.Id == photoId);
        if (photo is null) return null;
        _photos.Remove(photo);
        Renumber(OrderedPhotos.ToList());
        return photo.ImagePath;
    }

    public bool CaptionPhoto(Guid photoId, string? caption)
    {
        var photo = _photos.SingleOrDefault(p => p.Id == photoId);
        photo?.SetCaption(caption);
        return photo is not null;
    }

    /// <param name="photoIds">Every photo of the exercise, in the new order.</param>
    public void ReorderPhotos(IReadOnlyList<Guid> photoIds)
    {
        if (photoIds.Count != _photos.Count || photoIds.Distinct().Count() != _photos.Count || photoIds.Any(id => _photos.All(p => p.Id != id)))
            throw new ArgumentException("Donnez toutes les photos de l'exercice, chacune une fois.");
        Renumber(photoIds.Select(id => _photos.Single(p => p.Id == id)).ToList());
    }

    public void Archive()
    {
        CheckEditable();
        IsArchived = true;
    }

    private static void Renumber(List<ExercisePhoto> ordered)
    {
        for (var i = 0; i < ordered.Count; i++) ordered[i].MoveTo(i);
    }

    private static string? Text(string? value, int max, string label)
    {
        var text = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (text?.Length > max) throw new ArgumentException($"{label} : {max} caractères maximum.");
        return text;
    }

    private static string? Code(string? value, IReadOnlyDictionary<string, string> allowed, string label)
    {
        var code = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (code is not null && !allowed.ContainsKey(code))
            throw new ArgumentException($"{label} inconnu : {code} (valeurs : {string.Join(", ", allowed.Keys)}).");
        return code;
    }

    private static List<string> Codes(IEnumerable<string>? values, IReadOnlyDictionary<string, string> allowed, string label)
    {
        var codes = (values ?? []).Select(v => v?.Trim() ?? "").Where(v => v.Length > 0).Distinct().ToList();
        foreach (var code in codes) Code(code, allowed, label);
        return codes;
    }

    private static List<string> AliasList(IEnumerable<string>? values)
    {
        var aliases = (values ?? []).Select(v => v?.Trim() ?? "").Where(v => v.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (aliases.Count > MaxAliases) throw new ArgumentException($"{MaxAliases} acronymes ou autres noms au plus.");
        if (aliases.Any(a => a.Length > 30)) throw new ArgumentException("Acronyme ou autre nom : 30 caractères maximum.");
        return aliases;
    }

    private static string? Url(string? value)
    {
        var url = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (url is null) return null;
        if (url.Length > 500 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Vidéo : une adresse https (500 caractères maximum).");
        return url;
    }
}

/// <summary>The physiotherapist's card of an exercise (ADR 0028); codes from <see cref="ExerciseCatalog"/>.</summary>
public sealed record ExerciseDescription(
    string? Kind = null,
    string? Contraction = null,
    string? Level = null,
    bool AtHome = true,
    bool AtGym = false,
    IReadOnlyList<string>? Equipment = null,
    IReadOnlyList<string>? PrimaryMuscles = null,
    IReadOnlyList<string>? SecondaryMuscles = null,
    string? Indications = null,
    string? Precautions = null,
    string? HomeAlternative = null,
    string? VideoUrl = null,
    Guid? EasierExerciseId = null,
    Guid? HarderExerciseId = null,
    IReadOnlyList<string>? Aliases = null,
    string? RxStandard = null,
    string? Scaling = null);

/// <summary>One of the ordered photos of an exercise; the first is the thumbnail.</summary>
public sealed class ExercisePhoto
{
    public Guid Id { get; private set; }
    public string ImagePath { get; private set; } = "";
    public string ImageContentType { get; private set; } = "";
    public string? Caption { get; private set; }
    public int Position { get; private set; }

    private ExercisePhoto() { }

    internal static ExercisePhoto Create(string imagePath, string imageContentType, string? caption, int position) =>
        Create(Guid.NewGuid(), imagePath, imageContentType, caption, position);

    internal static ExercisePhoto Create(Guid id, string imagePath, string imageContentType, string? caption, int position)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || imagePath.Length > 500) throw new ArgumentException("Référence d'image invalide.");
        if (imageContentType is not ("image/jpeg" or "image/png" or "image/webp")) throw new ArgumentException("Format d'image invalide.");
        var photo = new ExercisePhoto { Id = id, ImagePath = imagePath, ImageContentType = imageContentType, Position = position };
        photo.SetCaption(caption);
        return photo;
    }

    internal void SetCaption(string? caption)
    {
        var text = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim();
        if (text?.Length > 60) throw new ArgumentException("Légende : 60 caractères maximum.");
        Caption = text;
    }

    internal void MoveTo(int position) => Position = position;
}
