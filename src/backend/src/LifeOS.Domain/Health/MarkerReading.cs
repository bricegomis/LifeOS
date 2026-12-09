namespace LifeOS.Domain.Health;

/// <summary>A value as read for a marker: its analysis, day, number and unit, and the report's lab range.</summary>
public sealed record MarkerValueInput(Guid AnalysisId, DateOnly Day, decimal Value, string Unit, decimal? LabMin, decimal? LabMax);

/// <summary>A value placed: in the marker's reference unit (null when its unit cannot be converted), with its status.</summary>
/// <param name="LabOrigin"><c>report</c> (the range printed on the report), <c>catalog</c> or <c>own</c>; null without a range.</param>
public sealed record MarkerValueReading(MarkerValueInput Input, decimal? Value, string? Status, decimal? LabMin, decimal? LabMax, string? LabOrigin);

/// <summary>
/// Reads a marker for a profile (ADR 0018, ADR 0033): the profile's own marker, or a catalogue entry with the profile's
/// row when there is one. Ranges and targets come from the catalogue band for the profile's sex and age (on each value's
/// day), the report's range placing a value before the catalogue's, and a personal target replacing the catalogue's.
/// </summary>
public sealed class MarkerReading
{
    public Marker? Row { get; }
    public CatalogMarker? Entry { get; }
    public IReadOnlyList<MarkerValueReading> Values { get; }
    /// <summary>The scale of today (catalogue band, own marker's fields or personal target), in the reference unit.</summary>
    public MarkerScale Scale { get; }
    /// <summary>The catalogue band the lab range comes from; null for an own marker or none.</summary>
    public CatalogRange? LabBand { get; }
    /// <summary><c>own</c>, <c>personal</c> or <c>catalog</c>; null without a target.</summary>
    public string? TargetOrigin { get; }
    public CatalogRange? TargetBand { get; }
    public int FrequencyMonths { get; }
    /// <summary>Followed: an own marker not archived; an entry whose row is not archived, or with no row, recommended for the profile.</summary>
    public bool Followed { get; }
    /// <summary>The catalogue has a band for this marker but the profile's sex or birth date is missing.</summary>
    public bool NeedsFacts { get; }
    public string? Status { get; }
    public string? Trend { get; }
    public DateOnly? NextDueOn { get; }
    public bool Due { get; }
    public bool Late { get; }

    private MarkerReading(Marker? row, CatalogMarker? entry, ProfileFacts facts, IEnumerable<MarkerValueInput> values, DateOnly today)
    {
        Row = row;
        Entry = entry;
        var ordered = values.OrderBy(v => v.Day).ToList();
        if (entry is null)
        {
            var own = row!;
            Scale = own.Scale;
            TargetOrigin = own.HasTarget ? "own" : null;
            FrequencyMonths = own.FrequencyMonths ?? 0;
            Followed = !own.IsArchived;
            Values = ordered.Select(v => PlaceOwn(own, v)).ToList();
        }
        else
        {
            (LabBand, TargetBand) = entry.RangesFor(facts, today);
            var personal = row is { HasPersonalTarget: true };
            TargetOrigin = personal ? "personal" : TargetBand is null ? null : "catalog";
            Scale = new MarkerScale(LabBand?.LabMin, LabBand?.LabMax,
                personal ? row!.TargetMin : TargetBand?.TargetMin, personal ? row!.TargetMax : TargetBand?.TargetMax);
            FrequencyMonths = row?.FrequencyMonths ?? entry.FrequencyMonths;
            Followed = row is not null ? !row.IsArchived : entry.RecommendedFor(facts, today);
            NeedsFacts = entry.NeedsFacts(facts, today);
            Values = ordered.Select(v => PlaceCommon(entry, row, facts, v)).ToList();
        }

        var placed = Values.Where(v => v.Value is not null).ToList();
        var last = Values.LastOrDefault();
        Status = last?.Status;
        Trend = placed.Count > 1 && placed[^1] == last ? Scale.TrendOf(placed[^2].Value, last.Value!.Value) : null;
        if (Followed)
        {
            NextDueOn = MarkerScale.NextDueOn(FrequencyMonths, last?.Input.Day, today);
            Due = NextDueOn <= today.AddDays(30);
            Late = NextDueOn < today;
        }
    }

    /// <summary>The profile's own marker (or a followed entry gone from the catalogue, read with what its row kept).</summary>
    public static MarkerReading Own(Marker marker, IEnumerable<MarkerValueInput> values, DateOnly today) =>
        new(marker, null, ProfileFacts.Unknown, values, today);

    /// <param name="row">The profile's row following the entry; null when it has none yet.</param>
    public static MarkerReading Common(CatalogMarker entry, Marker? row, ProfileFacts facts, IEnumerable<MarkerValueInput> values, DateOnly today) =>
        new(row, entry, facts, values, today);

    private static MarkerValueReading PlaceOwn(Marker own, MarkerValueInput v)
    {
        if (!CatalogUnit.Same(v.Unit, own.Unit)) return new(v, null, null, null, null, null);
        var report = v.LabMin is not null || v.LabMax is not null;
        var scale = report ? own.Scale with { LabMin = v.LabMin, LabMax = v.LabMax } : own.Scale;
        var origin = report ? "report" : own.LabMin is null && own.LabMax is null ? null : "own";
        return new(v, v.Value, scale.StatusOf(v.Value), scale.LabMin, scale.LabMax, origin);
    }

    private static MarkerValueReading PlaceCommon(CatalogMarker entry, Marker? row, ProfileFacts facts, MarkerValueInput v)
    {
        var reference = entry.ToReference(v.Value, v.Unit);
        var (lab, band) = entry.RangesFor(facts, v.Day);
        var personal = row is { HasPersonalTarget: true };
        var target = new MarkerScale(null, null, personal ? row!.TargetMin : band?.TargetMin, personal ? row!.TargetMax : band?.TargetMax);
        if (v.LabMin is not null || v.LabMax is not null)
        {
            // The report's range is in the report's unit: compare the number as written, then the target in the reference unit.
            if (v.LabMin is { } min && v.Value < min) return new(v, reference, "below_lab", v.LabMin, v.LabMax, "report");
            if (v.LabMax is { } max && v.Value > max) return new(v, reference, "above_lab", v.LabMin, v.LabMax, "report");
            var status = reference is { } r ? target.StatusOf(r) : null;
            return new(v, reference, status, v.LabMin, v.LabMax, "report");
        }
        if (reference is not { } value) return new(v, null, null, null, null, null);
        var scale = target with { LabMin = lab?.LabMin, LabMax = lab?.LabMax };
        return new(v, value, scale.StatusOf(value), scale.LabMin, scale.LabMax, lab is null ? null : "catalog");
    }
}
