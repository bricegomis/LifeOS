using LifeOS.Domain.Common;

namespace LifeOS.Domain.Health;

/// <summary>
/// A marker of the owner (ADR 0018, ADR 0033). Either the profile's own marker (name, unit, lab range, target, frequency
/// (0 = once), panels and texts typed by hand or by the assistant), or the profile's row following a shared catalogue entry
/// (<see cref="CatalogKey"/> set, id <see cref="MarkerCatalogRules.FollowId"/>): the catalogue gives everything, the row
/// only holds the personal settings (target with its reason, frequency) and carries the values; archived = not followed.
/// </summary>
public sealed class Marker : Entity
{
    public const int MaxPanels = 10;
    public const int MaxTextLength = 2000;
    public const int MaxReasonLength = 200;

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    /// <summary>The catalogue entry this row follows; null for the profile's own marker.</summary>
    public string? CatalogKey { get; private set; }
    /// <summary>For a followed entry, the catalogue's name when the row was made (kept if the entry ever leaves the catalogue).</summary>
    public string Name { get; private set; } = "";
    public string Unit { get; private set; } = "";
    public decimal? LabMin { get; private set; }
    public decimal? LabMax { get; private set; }
    /// <summary>The own marker's target, or the personal target replacing the catalogue's.</summary>
    public decimal? TargetMin { get; private set; }
    public decimal? TargetMax { get; private set; }
    /// <summary>Why a personal target replaces the catalogue's ("cible de mon cardiologue").</summary>
    public string? TargetReason { get; private set; }
    /// <summary>Months between two measures, 0 = once; for a followed entry, null = the catalogue's.</summary>
    public int? FrequencyMonths { get; private set; }
    public List<string> Panels { get; private set; } = [];
    /// <summary>What it measures and what it is used for.</summary>
    public string? Description { get; private set; }
    /// <summary>What a value below the range can mean and what to know about it.</summary>
    public string? WhenLow { get; private set; }
    /// <summary>What a value above the range can mean and what to know about it.</summary>
    public string? WhenHigh { get; private set; }
    public bool IsArchived { get; private set; }

    private Marker() { }

    public bool IsCommon => CatalogKey is not null;

    public static Marker Create(Guid householdId, Guid ownerUserId, Guid memberProfileId, string name, string unit, decimal? labMin, decimal? labMax,
        decimal? targetMin, decimal? targetMax, int frequencyMonths, IEnumerable<string>? panels)
    {
        CheckOwner(householdId, ownerUserId, memberProfileId);
        var marker = new Marker { Id = Guid.NewGuid(), HouseholdId = householdId, OwnerUserId = ownerUserId, MemberProfileId = memberProfileId };
        marker.Update(name, unit, labMin, labMax, targetMin, targetMax, frequencyMonths, panels);
        return marker;
    }

    /// <summary>The profile's row following a catalogue entry, with the stable id of that entry for this account.</summary>
    public static Marker Follow(Guid householdId, Guid ownerUserId, Guid memberProfileId, CatalogMarker entry)
    {
        CheckOwner(householdId, ownerUserId, memberProfileId);
        return new Marker
        {
            Id = MarkerCatalogRules.FollowId(ownerUserId, entry.Key), HouseholdId = householdId, OwnerUserId = ownerUserId,
            MemberProfileId = memberProfileId, CatalogKey = entry.Key, Name = entry.Name, Unit = entry.Unit,
        };
    }

    private static void CheckOwner(Guid householdId, Guid ownerUserId, Guid memberProfileId)
    {
        if (householdId == Guid.Empty || ownerUserId == Guid.Empty || memberProfileId == Guid.Empty)
            throw new ArgumentException("Foyer, compte et profil obligatoires.");
    }

    public void Update(string name, string unit, decimal? labMin, decimal? labMax, decimal? targetMin, decimal? targetMax, int frequencyMonths,
        IEnumerable<string>? panels)
    {
        CheckOwn();
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100) throw new ArgumentException("Nom du marqueur obligatoire (100 caractères maximum).");
        if (string.IsNullOrWhiteSpace(unit) || unit.Trim().Length > 30) throw new ArgumentException("Unité obligatoire (30 caractères maximum).");
        if (labMin > labMax) throw new ArgumentException("Plage du labo : le minimum dépasse le maximum.");
        if (targetMin > targetMax) throw new ArgumentException("Cible : le minimum dépasse le maximum.");
        CheckFrequency(frequencyMonths);
        var cleanPanels = (panels ?? []).Select(p => p?.Trim() ?? "").Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (cleanPanels.Count > MaxPanels || cleanPanels.Any(p => p.Length > 60)) throw new ArgumentException("Bilans : 10 au plus, 60 caractères chacun.");
        Name = name.Trim();
        Unit = unit.Trim();
        LabMin = labMin;
        LabMax = labMax;
        TargetMin = targetMin;
        TargetMax = targetMax;
        FrequencyMonths = frequencyMonths;
        Panels = cleanPanels;
    }

    /// <summary>Sets the explanation texts; blank clears one.</summary>
    public void Describe(string? description, string? whenLow, string? whenHigh)
    {
        CheckOwn();
        Description = Clean(description, "Description", MaxTextLength);
        WhenLow = Clean(whenLow, "Si trop bas", MaxTextLength);
        WhenHigh = Clean(whenHigh, "Si trop haut", MaxTextLength);
    }

    /// <summary>
    /// The personal settings of a followed catalogue entry: a target replacing the catalogue's (none = the catalogue's), why,
    /// and a frequency (null = the catalogue's).
    /// </summary>
    public void SetPersonal(decimal? targetMin, decimal? targetMax, string? targetReason, int? frequencyMonths)
    {
        if (!IsCommon) throw new ArgumentException("Un marqueur à toi se règle dans sa fiche.");
        if (targetMin > targetMax) throw new ArgumentException("Cible : le minimum dépasse le maximum.");
        if (frequencyMonths is { } f) CheckFrequency(f);
        TargetMin = targetMin;
        TargetMax = targetMax;
        TargetReason = targetMin is null && targetMax is null ? null : Clean(targetReason, "Raison de la cible", MaxReasonLength);
        FrequencyMonths = frequencyMonths;
    }

    public bool HasPersonalTarget => TargetMin is not null || TargetMax is not null;

    private void CheckOwn()
    {
        if (IsCommon) throw new ArgumentException("Marqueur commun : seules la cible et la fréquence personnelles se modifient.");
    }

    private static void CheckFrequency(int months)
    {
        if (months is < 0 or > 120) throw new ArgumentException("Fréquence : de 0 (une fois) à 120 mois.");
    }

    private static string? Clean(string? text, string label, int max)
    {
        var clean = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (clean?.Length > max) throw new ArgumentException($"{label} : {max} caractères maximum.");
        return clean;
    }

    public void Archive() => IsArchived = true;
    public void Restore() => IsArchived = false;

    /// <summary>The own marker's scale (lab range and target, in its unit).</summary>
    public MarkerScale Scale => new(LabMin, LabMax, TargetMin, TargetMax);

    public bool HasTarget => Scale.HasTarget;

    /// <inheritdoc cref="MarkerScale.StatusOf"/>
    public string StatusOf(decimal value) => Scale.StatusOf(value);

    /// <inheritdoc cref="MarkerScale.DistanceToTarget"/>
    public decimal DistanceToTarget(decimal value) => Scale.DistanceToTarget(value);

    /// <inheritdoc cref="MarkerScale.TrendOf"/>
    public string? TrendOf(decimal? previous, decimal last) => Scale.TrendOf(previous, last);

    /// <summary>The day it should be measured again; null when measured once and that is enough.</summary>
    public DateOnly? NextDueOn(DateOnly? lastDay, DateOnly today) => MarkerScale.NextDueOn(FrequencyMonths ?? 0, lastDay, today);
}

/// <summary>A lab range and a target in the same unit: where a value stands and how it moves.</summary>
public sealed record MarkerScale(decimal? LabMin, decimal? LabMax, decimal? TargetMin, decimal? TargetMax)
{
    public bool HasTarget => TargetMin is not null || TargetMax is not null;

    /// <summary>
    /// Where a value stands: <c>below_lab</c> or <c>above_lab</c> out of the laboratory range, else
    /// <c>in_target</c> or <c>normal</c> (in the lab range but outside the target), or
    /// <c>in_lab</c> when no target is set.
    /// </summary>
    public string StatusOf(decimal value)
    {
        if (LabMin is { } labMin && value < labMin) return "below_lab";
        if (LabMax is { } labMax && value > labMax) return "above_lab";
        if (!HasTarget) return "in_lab";
        return DistanceToTarget(value) == 0 ? "in_target" : "normal";
    }

    /// <summary>How far a value is from the target (or the lab range without a target); 0 inside.</summary>
    public decimal DistanceToTarget(decimal value)
    {
        var low = TargetMin ?? (TargetMax is null ? LabMin : null);
        var high = TargetMax ?? (TargetMin is null ? LabMax : null);
        if (low is { } l && value < l) return l - value;
        if (high is { } h && value > h) return value - h;
        return 0;
    }

    /// <summary>
    /// From the previous value to the last: <c>better</c> or <c>worse</c> when it moves toward or away from
    /// the target by more than 2 % of its span, else <c>stable</c> (<c>in_target</c> when both are inside,
    /// <c>in_lab</c> when both are inside the lab range and no target is set).
    /// </summary>
    public string? TrendOf(decimal? previous, decimal last)
    {
        if (previous is not { } before) return null;
        var (a, b) = (DistanceToTarget(before), DistanceToTarget(last));
        if (a == 0 && b == 0) return HasTarget ? "in_target" : "in_lab";
        var low = TargetMin ?? LabMin ?? 0;
        var high = TargetMax ?? LabMax ?? Math.Max(low, last);
        var span = Math.Max(high - low, Math.Abs(last) * 0.1m);
        if (span == 0) span = 1;
        if (b < a - span * 0.02m) return "better";
        if (b > a + span * 0.02m) return "worse";
        return "stable";
    }

    /// <summary>The day to measure again; today when never measured, null when measured once and that is enough.</summary>
    public static DateOnly? NextDueOn(int frequencyMonths, DateOnly? lastDay, DateOnly today) => lastDay is not { } last
        ? today
        : frequencyMonths == 0 ? null : last.AddMonths(frequencyMonths);
}

/// <summary>A laboratory analysis (ADR 0018): a day, a laboratory, an optional document, and one value per marker measured.</summary>
public sealed class Analysis : Entity
{
    public const int MaxNotesLength = 2000;

    private readonly List<AnalysisValue> _values = [];

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public DateOnly Day { get; private set; }
    public string? Laboratory { get; private set; }
    public string? Notes { get; private set; }
    /// <summary>The scanned report it was read from (a health document of the same account).</summary>
    public Guid? DocumentId { get; private set; }
    public IReadOnlyList<AnalysisValue> Values => _values;

    private Analysis() { }

    public static Analysis Create(Guid householdId, Guid ownerUserId, Guid memberProfileId, DateOnly day, string? laboratory, string? notes,
        IEnumerable<AnalysisEntry> values, DateOnly today)
    {
        if (householdId == Guid.Empty || ownerUserId == Guid.Empty || memberProfileId == Guid.Empty)
            throw new ArgumentException("Foyer, compte et profil obligatoires.");
        var analysis = new Analysis { Id = Guid.NewGuid(), HouseholdId = householdId, OwnerUserId = ownerUserId, MemberProfileId = memberProfileId };
        analysis.Update(day, laboratory, notes, values, today);
        return analysis;
    }

    public void Update(DateOnly day, string? laboratory, string? notes, IEnumerable<AnalysisEntry> values, DateOnly today)
    {
        if (day > today) throw new ArgumentException("Une analyse ne peut pas être dans le futur.");
        var lab = string.IsNullOrWhiteSpace(laboratory) ? null : laboratory.Trim();
        if (lab?.Length > 100) throw new ArgumentException("Laboratoire : 100 caractères maximum.");
        var text = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (text?.Length > MaxNotesLength) throw new ArgumentException($"Notes : {MaxNotesLength} caractères maximum.");
        var list = values.ToList();
        if (list.Count == 0) throw new ArgumentException("Saisissez au moins une valeur.");
        if (list.Any(v => v.Marker.OwnerUserId != OwnerUserId || v.Marker.HouseholdId != HouseholdId)) throw new ArgumentException("Marqueur introuvable.");
        if (list.Select(v => v.Marker.Id).Distinct().Count() != list.Count) throw new ArgumentException("Une seule valeur par marqueur.");
        if (list.Any(v => v.Value is < -1_000_000 or > 1_000_000)) throw new ArgumentException("Valeur hors limites.");
        if (list.Any(v => v.LabMin > v.LabMax)) throw new ArgumentException("Plage du compte rendu : le minimum dépasse le maximum.");
        if (list.Any(v => v.Unit?.Trim().Length > 30)) throw new ArgumentException("Unité : 30 caractères maximum.");
        Day = day;
        Laboratory = lab;
        Notes = text;
        _values.Clear();
        _values.AddRange(list.Select(v => new AnalysisValue(v.Marker.Id, v.Value,
            string.IsNullOrWhiteSpace(v.Unit) ? v.Marker.Unit : v.Unit.Trim(), v.LabMin, v.LabMax)));
    }

    public void LinkDocument(Guid? documentId) => DocumentId = documentId;

    /// <summary>
    /// Moves a value from a profile's own marker to the catalogue entry it is linked to (ADR 0033): same number and unit, and
    /// the old marker's lab range kept on the value when the value had none. Refused when the analysis already has a value
    /// for the target marker.
    /// </summary>
    public void MoveValue(Guid fromMarkerId, Marker to, decimal? labMin, decimal? labMax)
    {
        var index = _values.FindIndex(v => v.MarkerId == fromMarkerId);
        if (index < 0) return;
        if (_values.Any(v => v.MarkerId == to.Id))
            throw new ArgumentException($"L'analyse du {Day:dd/MM/yyyy} a déjà une valeur pour « {to.Name} ».");
        var old = _values[index];
        var keepOld = old.LabMin is not null || old.LabMax is not null;
        _values[index] = new AnalysisValue(to.Id, old.Value, old.Unit, keepOld ? old.LabMin : labMin, keepOld ? old.LabMax : labMax);
    }
}

/// <summary>One value to save: the number and unit of the report (the marker's unit when omitted) and the report's lab range.</summary>
public sealed record AnalysisEntry(Marker Marker, decimal Value, string? Unit = null, decimal? LabMin = null, decimal? LabMax = null);

/// <summary>A value as written on the report: its number, its unit and, when the report gives one, its lab range (ADR 0033).</summary>
public sealed class AnalysisValue
{
    public Guid MarkerId { get; private set; }
    public decimal Value { get; private set; }
    public string Unit { get; private set; } = "";
    /// <summary>The range printed on the report, in <see cref="Unit"/>; it places the value before the catalogue's.</summary>
    public decimal? LabMin { get; private set; }
    public decimal? LabMax { get; private set; }

    private AnalysisValue() { }

    internal AnalysisValue(Guid markerId, decimal value, string unit, decimal? labMin, decimal? labMax)
    {
        MarkerId = markerId;
        Value = value;
        Unit = unit;
        LabMin = labMin;
        LabMax = labMax;
    }

    public bool HasLabRange => LabMin is not null || LabMax is not null;
}

/// <summary>
/// A kind of body measure (weight, waist, resting heart rate…) with its unit and an optional personal
/// target (min and/or max; none for what cannot change, such as height). It may be linked to a value
/// imported from Garmin (<see cref="Source"/>): those days then join the hand-typed values on read.
/// </summary>
public sealed class MeasureType : Entity
{
    public const string GarminRestingHeartRate = "garmin_resting_heart_rate";

    /// <summary>The Garmin values a measure can follow, with their label and unit.</summary>
    public static readonly IReadOnlyDictionary<string, (string Label, string Unit)> Sources = new Dictionary<string, (string, string)>
    {
        [GarminRestingHeartRate] = ("FC au repos de la Garmin", "bpm"),
    };

    public static readonly IReadOnlyList<(string Name, string Unit, string? Source)> Defaults =
        [("Poids", "kg", null), ("Tour de taille", "cm", null), ("Fréquence cardiaque au repos", "bpm", GarminRestingHeartRate)];

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public string Name { get; private set; } = "";
    public string Unit { get; private set; } = "";
    public decimal? TargetMin { get; private set; }
    public decimal? TargetMax { get; private set; }
    /// <summary>A key of <see cref="Sources"/>, or null for a measure typed by hand only.</summary>
    public string? Source { get; private set; }
    public bool IsArchived { get; private set; }

    private MeasureType() { }

    public static MeasureType Create(Guid householdId, Guid ownerUserId, Guid memberProfileId, string name, string unit,
        decimal? targetMin = null, decimal? targetMax = null, string? source = null)
    {
        var type = new MeasureType { Id = Guid.NewGuid(), HouseholdId = householdId, OwnerUserId = ownerUserId, MemberProfileId = memberProfileId };
        type.Update(name, unit, targetMin, targetMax, source);
        return type;
    }

    public void Update(string name, string unit, decimal? targetMin, decimal? targetMax, string? source)
    {
        var key = string.IsNullOrWhiteSpace(source) ? null : source.Trim();
        if (key is not null && !Sources.ContainsKey(key)) throw new ArgumentException("Source Garmin inconnue.");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100) throw new ArgumentException("Nom de la mesure obligatoire (100 caractères maximum).");
        if (string.IsNullOrWhiteSpace(unit) || unit.Trim().Length > 30) throw new ArgumentException("Unité obligatoire (30 caractères maximum).");
        if (targetMin > targetMax) throw new ArgumentException("Cible : le minimum dépasse le maximum.");
        if (targetMin is < -1_000_000 or > 1_000_000 || targetMax is < -1_000_000 or > 1_000_000) throw new ArgumentException("Cible hors limites.");
        Name = name.Trim();
        Unit = unit.Trim();
        TargetMin = targetMin;
        TargetMax = targetMax;
        Source = key;
    }

    /// <summary><c>below_target</c>, <c>in_target</c> or <c>above_target</c>; null without a target.</summary>
    public string? StatusOf(decimal value)
    {
        if (TargetMin is null && TargetMax is null) return null;
        if (TargetMin is { } min && value < min) return "below_target";
        if (TargetMax is { } max && value > max) return "above_target";
        return "in_target";
    }

    public void Archive() => IsArchived = true;
    public void Restore() => IsArchived = false;
}

/// <summary>One body measure on a day.</summary>
public sealed class Measurement : Entity
{
    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public Guid MeasureTypeId { get; private set; }
    public DateOnly Day { get; private set; }
    public decimal Value { get; private set; }
    public string? Note { get; private set; }

    private Measurement() { }

    public static Measurement Create(MeasureType type, DateOnly day, decimal value, string? note, DateOnly today)
    {
        if (day > today) throw new ArgumentException("Une mesure ne peut pas être dans le futur.");
        if (value is < -1_000_000 or > 1_000_000) throw new ArgumentException("Valeur hors limites.");
        var text = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (text?.Length > 500) throw new ArgumentException("Note : 500 caractères maximum.");
        return new Measurement
        {
            Id = Guid.NewGuid(), HouseholdId = type.HouseholdId, OwnerUserId = type.OwnerUserId, MemberProfileId = type.MemberProfileId,
            MeasureTypeId = type.Id, Day = day, Value = value, Note = text,
        };
    }
}
