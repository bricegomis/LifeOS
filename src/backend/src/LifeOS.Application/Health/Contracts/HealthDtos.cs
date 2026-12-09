using LifeOS.Domain.Health;

namespace LifeOS.Application.Health.Contracts;

public sealed record SupplementLinkDto(string Label, string Url);

/// <param name="Kind">year or cure.</param>
/// <param name="CureUnit">week or month (a week is 7 days, a month 30).</param>
/// <param name="PauseLength">0: a single cure.</param>
public sealed record SupplementPeriodDto(string Kind, DateOnly StartOn, int CureLength, string CureUnit, int PauseLength, string PauseUnit)
{
    public static SupplementPeriodDto From(SupplementPeriod p) => new(p.Kind, p.StartOn, p.CureLength, p.CureUnit, p.PauseLength, p.PauseUnit);
}

public sealed record SupplementStatusDto(bool Active, int? DayInCure, int? CureDays, int? DaysLeft, DateOnly? NextCureOn, bool Ended);

public sealed record SupplementDayDto(DateOnly Day, bool Taken, bool Active);

/// <param name="Unit">gelule, comprime, g, ml, goutte or dose.</param>
/// <param name="Moment">matin, midi, soir or choix.</param>
/// <param name="MonthlyCost">price × dose × 30 / contents, for the share of days in cure; null without a price.</param>
/// <param name="Status">Where it stands today (in cure, in pause, ended).</param>
/// <param name="Streak">Days taken in a row up to today; days out of cure are skipped.</param>
/// <param name="RecentDays">The last 14 days, oldest first.</param>
public sealed record SupplementDto(Guid Id, string Name, string? Notes, decimal Dose, string Unit, string Moment, decimal PackageContent,
    decimal? PackagePrice, string? Shop, IReadOnlyList<SupplementLinkDto> Links, SupplementPeriodDto Period, bool IsStopped, bool HasImage,
    DateTimeOffset UpdatedAt, decimal? MonthlyCost, SupplementStatusDto Status, bool TakenToday, int Streak, IReadOnlyList<SupplementDayDto> RecentDays)
{
    public static SupplementDto From(Supplement s, DateOnly today)
    {
        var status = s.Period.StatusOn(today);
        return new(s.Id, s.Name, s.Notes, s.Dose, s.Unit, s.Moment, s.PackageContent, s.PackagePrice, s.Shop,
            s.OrderedLinks.Select(l => new SupplementLinkDto(l.Label, l.Url)).ToList(), SupplementPeriodDto.From(s.Period), s.IsStopped, s.HasImage,
            s.UpdatedAt, s.MonthlyCost,
            new SupplementStatusDto(status.Active && !s.IsStopped, status.DayInCure, status.CureDays, status.DaysLeft, status.NextCureOn, status.Ended),
            s.TakenOn(today), s.Streak(today),
            Enumerable.Range(0, 14).Select(i => today.AddDays(i - 13))
                .Select(day => new SupplementDayDto(day, s.TakenOn(day), !s.IsStopped && s.Period.StatusOn(day).Active)).ToList());
    }
}

/// <param name="MonthlyTotal">Sum of the monthly costs of the supplements that are not stopped (known prices only).</param>
public sealed record SupplementListDto(DateOnly Today, decimal MonthlyTotal, IReadOnlyList<SupplementDto> Supplements);

/// <param name="Kind">physique or mental.</param>
public sealed record SymptomTypeDto(Guid Id, string Name, string Kind, bool IsArchived)
{
    public static SymptomTypeDto From(SymptomType t) => new(t.Id, t.Name, t.Kind, t.IsArchived);
}

public sealed record SymptomEntryDto(Guid Id, Guid SymptomTypeId, string SymptomName, string Kind, DateOnly Day, TimeOnly? Time, int Intensity, string? Note);

/// <param name="Calm">Noted as "rien à signaler".</param>
/// <param name="MaxIntensity">The strongest symptom of the day; null without any.</param>
public sealed record SymptomDayDto(DateOnly Day, bool Calm, int? MaxIntensity, IReadOnlyList<SymptomEntryDto> Entries);

/// <summary>The journal from <paramref name="From"/> to <paramref name="Today"/>, newest day first, and the symptom list.</summary>
public sealed record SymptomJournalDto(DateOnly Today, DateOnly From, IReadOnlyList<SymptomDayDto> Days, IReadOnlyList<SymptomTypeDto> Types);

/// <param name="Value">In the marker's unit; null when the value's unit cannot be converted.</param>
/// <param name="Status">Null when the value cannot be placed.</param>
/// <param name="RawValue">As written on the report, in <paramref name="RawUnit"/>.</param>
/// <param name="LabMin">The range that placed the value, in the report's unit when <paramref name="LabOrigin"/> is report.</param>
/// <param name="LabOrigin">report (printed on the report), catalog, own; null without a range.</param>
public sealed record MarkerValueDto(Guid AnalysisId, DateOnly Day, decimal? Value, string? Status, decimal RawValue, string RawUnit,
    decimal? LabMin, decimal? LabMax, string? LabOrigin)
{
    public static MarkerValueDto From(MarkerValueReading v) =>
        new(v.Input.AnalysisId, v.Input.Day, v.Value, v.Status, v.Input.Value, v.Input.Unit, v.LabMin, v.LabMax, v.LabOrigin);
}

/// <param name="Url">https link, or null.</param>
/// <param name="Kind">recommandation, etude, revue, formation or laboratoire.</param>
/// <param name="Supports">plage, cible, frequence, depistage, texte.</param>
public sealed record MarkerSourceDto(string Title, string? Url, string Kind, IReadOnlyList<string> Supports, string? Note);

/// <param name="Kind">own: the profile's own marker, editable; common: a shared catalogue entry (ADR 0033), read-only but for the personal settings.</param>
/// <param name="CatalogKey">The catalogue entry, for a common marker.</param>
/// <param name="Followed">Shown by default and counted in to do; a common marker not followed stays available.</param>
/// <param name="Units">Accepted units, the marker's own first (values in another one are converted by an exact factor).</param>
/// <param name="LabMin">Today's lab range for the profile, in <paramref name="Unit"/> (catalogue band or own marker).</param>
/// <param name="LabBand">The catalogue band it comes from ("homme, 18-50 ans"); null for an own marker.</param>
/// <param name="TargetOrigin">own, personal (replaces the catalogue's) or catalog; null without a target.</param>
/// <param name="TargetReason">Why a personal target replaces the catalogue's.</param>
/// <param name="FrequencyMonths">0: once.</param>
/// <param name="PersonalFrequencyMonths">For a common marker, the profile's own frequency; null = the catalogue's.</param>
/// <param name="Status">Of the last value: below_lab, above_lab, in_target, normal (in the lab range, outside the target) or in_lab (in the lab range, no target set).</param>
/// <param name="Trend">From the previous value: better, worse, stable, in_target or in_lab (no target set); null with less than two values.</param>
/// <param name="NextDueOn">When to measure it again; today when never measured, null when once is enough or not followed.</param>
/// <param name="Due">To measure within 30 days, or late.</param>
/// <param name="Values">Oldest first.</param>
/// <param name="NeedsFacts">The catalogue has a range for a sex or an age the profile has not given.</param>
/// <param name="ReviewedOn">Last review of the catalogue card; null until the sourcing pass.</param>
public sealed record MarkerDto(Guid Id, string Kind, string? CatalogKey, bool Followed, string Name, IReadOnlyList<string> Aliases, string Unit,
    IReadOnlyList<string> Units, decimal? LabMin, decimal? LabMax, string? LabBand, decimal? TargetMin, decimal? TargetMax, string? TargetOrigin,
    string? TargetBand, string? TargetReason, int FrequencyMonths, int? PersonalFrequencyMonths, IReadOnlyList<string> Panels, bool IsArchived,
    IReadOnlyList<MarkerValueDto> Values, string? Status, string? Trend, DateOnly? NextDueOn, bool Due, bool Late, string? Description,
    string? WhenLow, string? WhenHigh, IReadOnlyList<MarkerSourceDto> Sources, DateOnly? ReviewedOn, bool NeedsFacts)
{
    /// <param name="id">The row's id, or for a catalogue entry without row its stable id for the account.</param>
    public static MarkerDto From(Guid id, MarkerReading r)
    {
        var values = r.Values.Select(MarkerValueDto.From).ToList();
        if (r.Entry is { } e)
            return new(id, "common", e.Key, r.Followed, e.Name, e.AliasList, e.Unit, e.AcceptedUnits, r.Scale.LabMin, r.Scale.LabMax,
                r.LabBand?.Label, r.Scale.TargetMin, r.Scale.TargetMax, r.TargetOrigin, r.TargetOrigin == "catalog" ? r.TargetBand?.Label : null,
                r.TargetOrigin == "personal" ? r.Row?.TargetReason : null, r.FrequencyMonths, r.Row?.FrequencyMonths, e.PanelList, false, values,
                r.Status, r.Trend, r.NextDueOn, r.Due, r.Late, e.Description, e.WhenLow, e.WhenHigh,
                e.SourceList.Select(s => new MarkerSourceDto(s.Title, s.Url, s.Kind, s.Supports ?? [], s.Note)).ToList(), e.ReviewedOn, r.NeedsFacts);
        var m = r.Row!;
        return new(m.Id, "own", null, r.Followed, m.Name, [], m.Unit, [m.Unit], m.LabMin, m.LabMax, null, m.TargetMin, m.TargetMax, r.TargetOrigin,
            null, null, r.FrequencyMonths, null, m.Panels, m.IsArchived, values, r.Status, r.Trend, r.NextDueOn, r.Due, r.Late,
            m.Description, m.WhenLow, m.WhenHigh, [], null, false);
    }
}

/// <param name="Panels">Every panel name used by the markers.</param>
/// <param name="Sex">The profile's sex (homme, femme) or null; with <paramref name="BirthDate"/>, what the catalogue's ranges need.</param>
public sealed record MarkerListDto(DateOnly Today, IReadOnlyList<MarkerDto> Markers, IReadOnlyList<string> Panels, string? Sex = null, DateOnly? BirthDate = null);

/// <param name="Unit">The marker's unit, the one of <paramref name="Value"/>.</param>
/// <param name="Value">Converted into the marker's unit; null when it cannot be.</param>
/// <param name="RawValue">As written on the report, in <paramref name="RawUnit"/>.</param>
/// <param name="LabMin">The range printed on the report, in <paramref name="RawUnit"/>; null when none was typed.</param>
public sealed record AnalysisValueDto(Guid MarkerId, string MarkerName, string Unit, decimal? Value, string? Status, decimal RawValue, string RawUnit,
    decimal? LabMin, decimal? LabMax);

public sealed record AnalysisDto(Guid Id, DateOnly Day, string? Laboratory, string? Notes, Guid? DocumentId, IReadOnlyList<AnalysisValueDto> Values);

/// <param name="Id">Null for a value read from Garmin (it cannot be deleted here).</param>
/// <param name="Status">below_target, in_target or above_target; null without a target.</param>
/// <param name="Source"><c>manual</c> (typed by hand) or <c>garmin</c> (imported, read-only).</param>
public sealed record MeasurementDto(Guid? Id, DateOnly Day, decimal Value, string? Note, string? Status, string Source);

/// <param name="TargetMin">Optional personal target (min and/or max).</param>
/// <param name="Values">Oldest first; one per day at most for a linked measure (a hand-typed value wins over Garmin's).</param>
/// <param name="Status">Of the last value: below_target, in_target or above_target; null without a target or a value.</param>
/// <param name="Source">The Garmin value it follows (garmin_resting_heart_rate), or null.</param>
public sealed record MeasureTypeDto(Guid Id, string Name, string Unit, decimal? TargetMin, decimal? TargetMax, bool IsArchived,
    IReadOnlyList<MeasurementDto> Values, string? Status, string? Source, string? SourceLabel);

public sealed record HealthDocumentFileDto(Guid Id, string ContentType, long Size, string? OriginalName);

/// <param name="Type">ordonnance, compte_rendu, resultat, bilan or autre.</param>
/// <param name="AnalysisIds">Analyses entered from this document.</param>
public sealed record HealthDocumentDto(Guid Id, string Type, string Title, DateOnly Day, string? Who, string? Notes, IReadOnlyList<HealthDocumentFileDto> Files,
    IReadOnlyList<Guid> AnalysisIds)
{
    public static HealthDocumentDto From(HealthDocument d, IEnumerable<Guid> analysisIds) =>
        new(d.Id, d.Type, d.Title, d.Day, d.Who, d.Notes, d.OrderedFiles.Select(f => new HealthDocumentFileDto(f.Id, f.ContentType, f.Size, f.OriginalName)).ToList(),
            analysisIds.ToList());
}

/// <param name="Time">"HH:mm:ss" when given.</param>
/// <param name="ReportTitle">Title of the report document, when linked.</param>
public sealed record AppointmentDto(Guid Id, DateOnly Day, TimeOnly? Time, string Who, string? Reason, string? Place, string? Notes, string? BookingUrl,
    Guid? ReportDocumentId, string? ReportTitle);

/// <param name="Upcoming">From today, soonest first.</param>
/// <param name="Past">Most recent first.</param>
public sealed record AppointmentListDto(DateOnly Today, IReadOnlyList<AppointmentDto> Upcoming, IReadOnlyList<AppointmentDto> Past);
