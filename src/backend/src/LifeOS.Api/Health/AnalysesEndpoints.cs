using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Health;
using LifeOS.Application.Health.Contracts;
using LifeOS.Domain.Health;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Health;

/// <param name="FrequencyMonths">Months between two measures, 0 = once.</param>
/// <param name="Panels">Panel names, e.g. "Bilan fer".</param>
/// <param name="Description">What it measures and what it is used for.</param>
/// <param name="WhenLow">What a value below the range can mean.</param>
/// <param name="WhenHigh">What a value above the range can mean.</param>
public sealed record MarkerRequest(
    [property: Required, StringLength(100)] string Name,
    [property: Required, StringLength(30)] string Unit,
    decimal? LabMin, decimal? LabMax, decimal? TargetMin, decimal? TargetMax,
    [property: Range(0, 120)] int FrequencyMonths,
    IReadOnlyList<string>? Panels,
    [property: StringLength(Marker.MaxTextLength)] string? Description = null,
    [property: StringLength(Marker.MaxTextLength)] string? WhenLow = null,
    [property: StringLength(Marker.MaxTextLength)] string? WhenHigh = null);

/// <param name="TargetMin">Personal target replacing the catalogue's; both empty = the catalogue's.</param>
/// <param name="TargetReason">Why ("cible de mon cardiologue").</param>
/// <param name="FrequencyMonths">Months between two measures (0 = once); null = the catalogue's.</param>
public sealed record MarkerSettingsRequest(decimal? TargetMin, decimal? TargetMax,
    [property: StringLength(Marker.MaxReasonLength)] string? TargetReason, [property: Range(0, 120)] int? FrequencyMonths);

/// <param name="CatalogKey">The catalogue entry the own marker becomes (ADR 0033).</param>
public sealed record MarkerLinkRequest([property: Required, StringLength(80)] string CatalogKey);

/// <param name="Value">As written on the report.</param>
/// <param name="Unit">As written on the report; the marker's unit when omitted. Another accepted unit is converted on read.</param>
/// <param name="LabMin">The range printed on the report (in <paramref name="Unit"/>), optional.</param>
public sealed record AnalysisValueRequest(Guid MarkerId, decimal Value, [property: StringLength(30)] string? Unit = null,
    decimal? LabMin = null, decimal? LabMax = null);

/// <param name="Day">Day of the sample; today when omitted.</param>
/// <param name="DocumentId">The report it was read from (a health document); none when omitted.</param>
public sealed record AnalysisRequest(DateOnly? Day, [property: StringLength(100)] string? Laboratory, [property: StringLength(Analysis.MaxNotesLength)] string? Notes,
    Guid? DocumentId, [property: Required] IReadOnlyList<AnalysisValueRequest> Values);

/// <param name="TargetMin">Optional personal target; leave both empty for what does not change (height…).</param>
/// <param name="Source">Garmin value to follow (garmin_resting_heart_rate); null for a measure typed by hand only.</param>
public sealed record MeasureTypeRequest([property: Required, StringLength(100)] string Name, [property: Required, StringLength(30)] string Unit,
    decimal? TargetMin = null, decimal? TargetMax = null, [property: StringLength(40)] string? Source = null);

/// <param name="Day">Today when omitted.</param>
public sealed record MeasurementRequest(Guid MeasureTypeId, DateOnly? Day, decimal Value, [property: StringLength(500)] string? Note);

public static class AnalysesEndpoints
{
    public static IEndpointRouteBuilder MapAnalysesEndpoints(this IEndpointRouteBuilder app)
    {
        var markers = app.MapGroup("/api/health/markers").RequireAuthorization().WithTags("Santé").AddRequestValidation();
        markers.MapGet("/", async (bool? includeArchived, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.MarkersAsync(household, includeArchived ?? false, ct))).Produces<MarkerListDto>();
        markers.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.MarkerAsync(household, id, ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesProblem(StatusCodes.Status404NotFound);
        markers.MapPost("/", async (MarkerRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.CreateMarkerAsync(household, request, ct))).Produces<MarkerDto>().ProducesValidationProblem();
        markers.MapPut("/{id:guid}", async (Guid id, MarkerRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.UpdateMarkerAsync(household, id, request, null, ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        markers.MapPost("/{id:guid}/archive", async (Guid id, bool? restore, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.UpdateMarkerAsync(household, id, null, !(restore ?? false), ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesProblem(StatusCodes.Status404NotFound);
        markers.MapPut("/{id:guid}/settings", async (Guid id, MarkerSettingsRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.SettingsAsync(household, id, request, ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        markers.MapPost("/{id:guid}/follow", async (Guid id, bool? stop, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.FollowAsync(household, id, !(stop ?? false), ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesProblem(StatusCodes.Status404NotFound);
        markers.MapPost("/{id:guid}/link", async (Guid id, MarkerLinkRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.LinkAsync(household, id, request.CatalogKey, ct) is { } marker ? Results.Ok(marker) : Results.NotFound())
            .Produces<MarkerDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        var analyses = app.MapGroup("/api/health/analyses").RequireAuthorization().WithTags("Santé").AddRequestValidation();
        analyses.MapGet("/", async (HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.AnalysesAsync(household, ct))).Produces<List<AnalysisDto>>();
        analyses.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.AnalysisAsync(household, id, ct) is { } analysis ? Results.Ok(analysis) : Results.NotFound())
            .Produces<AnalysisDto>().ProducesProblem(StatusCodes.Status404NotFound);
        analyses.MapPost("/", async (AnalysisRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.CreateAnalysisAsync(household, request, ct))).Produces<AnalysisDto>().ProducesValidationProblem();
        analyses.MapPut("/{id:guid}", async (Guid id, AnalysisRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.UpdateAnalysisAsync(household, id, request, ct) is { } analysis ? Results.Ok(analysis) : Results.NotFound())
            .Produces<AnalysisDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        analyses.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.RemoveAnalysisAsync(household, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        var measures = app.MapGroup("/api/health/measures").RequireAuthorization().WithTags("Santé").AddRequestValidation();
        measures.MapGet("/", async (HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.MeasuresAsync(household, ct))).Produces<List<MeasureTypeDto>>();
        measures.MapPost("/types", async (MeasureTypeRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.CreateMeasureTypeAsync(household, request, ct))).Produces<MeasureTypeDto>().ProducesValidationProblem();
        measures.MapPut("/types/{id:guid}", async (Guid id, MeasureTypeRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.UpdateMeasureTypeAsync(household, id, request, ct) is { } type ? Results.Ok(type) : Results.NotFound())
            .Produces<MeasureTypeDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        measures.MapPost("/types/{id:guid}/archive", async (Guid id, bool? restore, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.ArchiveMeasureTypeAsync(household, id, !(restore ?? false), ct) is { } type ? Results.Ok(type) : Results.NotFound())
            .Produces<MeasureTypeDto>().ProducesProblem(StatusCodes.Status404NotFound);
        measures.MapPost("/values", async (MeasurementRequest request, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            Results.Ok(await library.AddMeasurementAsync(household, request, ct))).Produces<MeasureTypeDto>().ProducesValidationProblem();
        measures.MapDelete("/values/{id:guid}", async (Guid id, HouseholdContext household, AnalysisLibrary library, CancellationToken ct) =>
            await library.RemoveMeasurementAsync(household, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}

/// <summary>
/// The caller's markers, analyses and body measures (ADR 0018), shared by the endpoints and the
/// assistant tools: positions, trends and due dates are computed on read. Null or false means "not the caller's".
/// Markers are the profile's own and the shared catalogue's (ADR 0033): an entry has, for the account, the stable id
/// <see cref="MarkerCatalogRules.FollowId"/>; its row is made the first time it gets a value, a setting or a follow choice.
/// </summary>
public sealed class AnalysisLibrary(LifeOSDbContext db, HealthOwners owners, MarkerCatalogData catalog, TimeProvider clock)
{
    private DateOnly Today => HealthClock.Today(clock);

    /// <summary>Everything a marker is read with: the account's rows and values, and the profile's sex and birth date.</summary>
    private sealed record Library(Guid UserId, List<Marker> Rows, ILookup<Guid, MarkerValueInput> Values, ProfileFacts Facts)
    {
        public Marker? Row(Guid id) => Rows.FirstOrDefault(m => m.Id == id);
    }

    private async Task<Library> LoadAsync(HouseholdContext household, CancellationToken ct)
    {
        var rows = await MyMarkers(household).ToListAsync(ct);
        var analyses = await MyAnalyses(household).AsNoTracking().ToListAsync(ct);
        var values = analyses.SelectMany(a => a.Values.Select(v => (v.MarkerId, Input: new MarkerValueInput(a.Id, a.Day, v.Value, v.Unit, v.LabMin, v.LabMax))))
            .ToLookup(v => v.MarkerId, v => v.Input);
        return new Library(household.UserId, rows, values, await FactsAsync(household, ct));
    }

    /// <summary>The sex and birth date of the health profile (household core), for the catalogue's ranges.</summary>
    private async Task<ProfileFacts> FactsAsync(HouseholdContext household, CancellationToken ct)
    {
        var profile = await db.MemberProfiles.AsNoTracking().Where(p => p.HouseholdId == household.HouseholdId)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(p => new { p.Sex, p.BirthDate }).FirstOrDefaultAsync(ct);
        return profile is null ? ProfileFacts.Unknown : new ProfileFacts(profile.Sex, profile.BirthDate);
    }

    private CatalogMarker? EntryOf(Library lib, Guid id, Marker? row) =>
        row is not null ? catalog.Find(row.CatalogKey) : catalog.All.FirstOrDefault(e => MarkerCatalogRules.FollowId(lib.UserId, e.Key) == id);

    private MarkerDto Read(Library lib, Guid id, Marker? row, CatalogMarker? entry)
    {
        var reading = entry is null
            ? MarkerReading.Own(row!, lib.Values[id], Today)
            : MarkerReading.Common(entry, row, lib.Facts, lib.Values[id], Today);
        return MarkerDto.From(id, reading);
    }

    private List<MarkerDto> ReadAll(Library lib, bool includeArchived)
    {
        var own = lib.Rows.Where(r => catalog.Find(r.CatalogKey) is null && (includeArchived || !r.IsArchived))
            .Select(r => Read(lib, r.Id, r, null));
        var common = catalog.All.Select(e =>
        {
            var id = MarkerCatalogRules.FollowId(lib.UserId, e.Key);
            return Read(lib, id, lib.Row(id), e);
        });
        return own.Concat(common).OrderBy(m => m.IsArchived).ThenByDescending(m => m.Followed).ThenByDescending(m => m.Late).ThenByDescending(m => m.Due)
            .ThenBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<MarkerListDto> MarkersAsync(HouseholdContext household, bool includeArchived, CancellationToken ct)
    {
        var lib = await LoadAsync(household, ct);
        var dtos = ReadAll(lib, includeArchived);
        return new MarkerListDto(Today, dtos, dtos.SelectMany(m => m.Panels).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToList(),
            lib.Facts.Sex, lib.Facts.BirthDate);
    }

    public async Task<MarkerDto?> MarkerAsync(HouseholdContext household, Guid id, CancellationToken ct)
    {
        var lib = await LoadAsync(household, ct);
        var row = lib.Row(id);
        var entry = EntryOf(lib, id, row);
        return row is null && entry is null ? null : Read(lib, id, row, entry);
    }

    /// <summary>The stable ids of the catalogue's entries for this account, with the account's own markers (genotype links).</summary>
    public async Task<IReadOnlySet<Guid>> MarkerIdsAsync(HouseholdContext household, CancellationToken ct)
    {
        var ids = await MyMarkers(household).Select(m => m.Id).ToListAsync(ct);
        return ids.Concat(catalog.All.Select(e => MarkerCatalogRules.FollowId(household.UserId, e.Key))).ToHashSet();
    }

    public async Task<MarkerDto> CreateMarkerAsync(HouseholdContext household, MarkerRequest r, CancellationToken ct)
    {
        var owner = await owners.ResolveAsync(household, ct);
        var marker = Marker.Create(owner.HouseholdId, owner.UserId, owner.ProfileId, r.Name, r.Unit, r.LabMin, r.LabMax, r.TargetMin, r.TargetMax,
            r.FrequencyMonths, r.Panels);
        marker.Describe(r.Description, r.WhenLow, r.WhenHigh);
        db.Markers.Add(marker);
        await db.SaveChangesAsync(ct);
        return MarkerDto.From(marker.Id, MarkerReading.Own(marker, [], Today));
    }

    /// <summary>Replaces an own marker (<paramref name="r"/>) or archives / restores it (<paramref name="archive"/>).</summary>
    public async Task<MarkerDto?> UpdateMarkerAsync(HouseholdContext household, Guid id, MarkerRequest? r, bool? archive, CancellationToken ct)
    {
        var lib = await LoadAsync(household, ct);
        var marker = lib.Row(id);
        if (marker is null || catalog.Find(marker.CatalogKey) is not null)
            return EntryOf(lib, id, marker) is null ? null
                : throw new ArgumentException("Marqueur commun : seules la cible et la fréquence personnelles se modifient, et on choisit de le suivre ou non.");
        if (r is not null)
        {
            marker.Update(r.Name, r.Unit, r.LabMin, r.LabMax, r.TargetMin, r.TargetMax, r.FrequencyMonths, r.Panels);
            marker.Describe(r.Description, r.WhenLow, r.WhenHigh);
        }
        if (archive == true) marker.Archive();
        if (archive == false) marker.Restore();
        await db.SaveChangesAsync(ct);
        return Read(lib, id, marker, null);
    }

    /// <summary>The personal target and frequency of a catalogue entry (ADR 0033).</summary>
    public async Task<MarkerDto?> SettingsAsync(HouseholdContext household, Guid id, MarkerSettingsRequest r, CancellationToken ct)
    {
        var lib = await LoadAsync(household, ct);
        var row = lib.Row(id);
        var entry = EntryOf(lib, id, row);
        if (entry is null) return row is null ? null : throw new ArgumentException("Un marqueur à toi se règle dans sa fiche.");
        row ??= await FollowRowAsync(household, lib, entry, ct);
        row.SetPersonal(r.TargetMin, r.TargetMax, r.TargetReason, r.FrequencyMonths);
        await db.SaveChangesAsync(ct);
        return Read(lib, id, row, entry);
    }

    /// <summary>Follows a catalogue entry, or stops following it (it stays in the catalogue, without alert).</summary>
    public async Task<MarkerDto?> FollowAsync(HouseholdContext household, Guid id, bool follow, CancellationToken ct)
    {
        var lib = await LoadAsync(household, ct);
        var row = lib.Row(id);
        var entry = EntryOf(lib, id, row);
        if (entry is null) return row is null ? null : throw new ArgumentException("Un marqueur à toi s'archive ou se rétablit.");
        row ??= await FollowRowAsync(household, lib, entry, ct);
        if (follow) row.Restore(); else row.Archive();
        await db.SaveChangesAsync(ct);
        return Read(lib, id, row, entry);
    }

    /// <summary>
    /// Links an own marker to a catalogue entry (ADR 0033), chosen explicitly: its values move to the entry with their
    /// number and unit, its lab range goes onto those that had none, its target and frequency become personal settings
    /// only when they differ from the catalogue's, the genotype links follow, and the own marker is deleted.
    /// </summary>
    public async Task<MarkerDto?> LinkAsync(HouseholdContext household, Guid id, string catalogKey, CancellationToken ct)
    {
        var lib = await LoadAsync(household, ct);
        var own = lib.Row(id);
        if (own is null) return null;
        if (catalog.Find(own.CatalogKey) is not null) throw new ArgumentException("Ce marqueur est déjà un marqueur commun.");
        var entry = catalog.Find(catalogKey.Trim()) ?? throw new ArgumentException($"Entrée du catalogue inconnue : « {catalogKey} ».");
        if (entry.AcceptedUnit(own.Unit) is null)
            throw new ArgumentException($"L'unité « {own.Unit} » n'est pas acceptée par « {entry.Name} » ({string.Join(", ", entry.AcceptedUnits)}).");
        var targetId = MarkerCatalogRules.FollowId(household.UserId, entry.Key);
        var target = lib.Row(targetId) ?? await FollowRowAsync(household, lib, entry, ct);
        target.Restore();

        var analyses = await MyAnalyses(household).Where(a => a.Values.Any(v => v.MarkerId == own.Id)).ToListAsync(ct);
        foreach (var analysis in analyses) analysis.MoveValue(own.Id, target, own.LabMin, own.LabMax);

        var band = entry.RangesFor(lib.Facts, Today).Target;
        var (min, max) = (Convert(entry, own.TargetMin, own.Unit), Convert(entry, own.TargetMax, own.Unit));
        var sameTarget = (min, max) == (band?.TargetMin, band?.TargetMax) || (min is null && max is null);
        if (!target.HasPersonalTarget && !sameTarget) target.SetPersonal(min, max, "Reprise de ton ancienne fiche.", target.FrequencyMonths);
        if (target.FrequencyMonths is null && own.FrequencyMonths is { } f && f != entry.FrequencyMonths)
            target.SetPersonal(target.TargetMin, target.TargetMax, target.TargetReason, f);

        var variants = await db.GeneticVariants.Where(v => v.HouseholdId == household.HouseholdId && v.OwnerUserId == household.UserId).ToListAsync(ct);
        foreach (var variant in variants) variant.ReplaceMarker(own.Id, target.Id);
        db.Markers.Remove(own);
        await db.SaveChangesAsync(ct);
        return await MarkerAsync(household, targetId, ct);
    }

    private static decimal? Convert(CatalogMarker entry, decimal? value, string unit) => value is { } v ? entry.ToReference(v, unit) : null;

    private async Task<Marker> FollowRowAsync(HouseholdContext household, Library lib, CatalogMarker entry, CancellationToken ct)
    {
        var owner = await owners.ResolveAsync(household, ct);
        var row = Marker.Follow(owner.HouseholdId, owner.UserId, owner.ProfileId, entry);
        db.Markers.Add(row);
        lib.Rows.Add(row);
        return row;
    }

    public async Task<List<AnalysisDto>> AnalysesAsync(HouseholdContext household, CancellationToken ct)
    {
        var lib = await LoadAsync(household, ct);
        var analyses = await MyAnalyses(household).AsNoTracking().ToListAsync(ct);
        return analyses.OrderByDescending(a => a.Day).Select(a => AnalysisDto(lib, a)).ToList();
    }

    public async Task<AnalysisDto?> AnalysisAsync(HouseholdContext household, Guid id, CancellationToken ct)
    {
        var analysis = await MyAnalyses(household).AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct);
        return analysis is null ? null : AnalysisDto(await LoadAsync(household, ct), analysis);
    }

    public async Task<AnalysisDto> CreateAnalysisAsync(HouseholdContext household, AnalysisRequest r, CancellationToken ct)
    {
        var owner = await owners.ResolveAsync(household, ct);
        var lib = await LoadAsync(household, ct);
        var values = await EntriesAsync(household, lib, r, ct);
        var analysis = Analysis.Create(owner.HouseholdId, owner.UserId, owner.ProfileId, r.Day ?? Today, r.Laboratory, r.Notes, values, Today);
        analysis.LinkDocument(await DocumentAsync(household, r.DocumentId, ct));
        db.Analyses.Add(analysis);
        await db.SaveChangesAsync(ct);
        return (await AnalysisAsync(household, analysis.Id, ct))!;
    }

    public async Task<AnalysisDto?> UpdateAnalysisAsync(HouseholdContext household, Guid id, AnalysisRequest r, CancellationToken ct)
    {
        var analysis = await MyAnalyses(household).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (analysis is null) return null;
        var lib = await LoadAsync(household, ct);
        analysis.Update(r.Day ?? analysis.Day, r.Laboratory, r.Notes, await EntriesAsync(household, lib, r, ct), Today);
        analysis.LinkDocument(await DocumentAsync(household, r.DocumentId, ct));
        await db.SaveChangesAsync(ct);
        return await AnalysisAsync(household, id, ct);
    }

    public async Task<bool> RemoveAnalysisAsync(HouseholdContext household, Guid id, CancellationToken ct)
    {
        var analysis = await MyAnalyses(household).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (analysis is null) return false;
        db.Analyses.Remove(analysis);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>
    /// The values to save: an own marker takes its own unit only; a catalogue entry takes its accepted units (the catalogue's
    /// spelling is kept) and gets its row, followed, the first time it has a value.
    /// </summary>
    private async Task<List<AnalysisEntry>> EntriesAsync(HouseholdContext household, Library lib, AnalysisRequest r, CancellationToken ct)
    {
        var entries = new List<AnalysisEntry>();
        foreach (var v in r.Values)
        {
            var row = lib.Row(v.MarkerId);
            var entry = EntryOf(lib, v.MarkerId, row);
            if (row is null && entry is null) throw new ArgumentException("Marqueur introuvable dans ta liste.");
            string? unit;
            if (entry is not null)
            {
                if (row is null) { row = await FollowRowAsync(household, lib, entry, ct); }
                if (row.IsArchived) row.Restore();
                unit = v.Unit is null ? entry.Unit : entry.AcceptedUnit(v.Unit)
                    ?? throw new ArgumentException($"Unité « {v.Unit} » non acceptée pour « {entry.Name} » : {string.Join(", ", entry.AcceptedUnits)}.");
            }
            else
            {
                if (v.Unit is not null && !CatalogUnit.Same(v.Unit, row!.Unit))
                    throw new ArgumentException($"« {row.Name} » se saisit en {row.Unit} (pas de conversion pour un marqueur à toi).");
                unit = row!.Unit;
            }
            entries.Add(new AnalysisEntry(row, v.Value, unit, v.LabMin, v.LabMax));
        }
        return entries;
    }

    private AnalysisDto AnalysisDto(Library lib, Analysis a)
    {
        var values = a.Values.Select(v =>
        {
            var row = lib.Row(v.MarkerId);
            var entry = EntryOf(lib, v.MarkerId, row);
            if (row is null && entry is null) return null;
            var reading = entry is null
                ? MarkerReading.Own(row!, lib.Values[v.MarkerId], Today)
                : MarkerReading.Common(entry, row, lib.Facts, lib.Values[v.MarkerId], Today);
            var placed = reading.Values.FirstOrDefault(x => x.Input.AnalysisId == a.Id);
            return new AnalysisValueDto(v.MarkerId, entry?.Name ?? row!.Name, entry?.Unit ?? row!.Unit, placed?.Value, placed?.Status, v.Value, v.Unit,
                v.LabMin, v.LabMax);
        }).OfType<AnalysisValueDto>().OrderBy(v => v.MarkerName, StringComparer.CurrentCultureIgnoreCase).ToList();
        return new(a.Id, a.Day, a.Laboratory, a.Notes, a.DocumentId, values);
    }

    public async Task<List<MeasureTypeDto>> MeasuresAsync(HouseholdContext household, CancellationToken ct)
    {
        var types = await MyMeasureTypes(household).ToListAsync(ct);
        if (types.Count == 0)
        {
            var owner = await owners.ResolveAsync(household, ct);
            types = MeasureType.Defaults.Select(d => MeasureType.Create(owner.HouseholdId, owner.UserId, owner.ProfileId, d.Name, d.Unit, source: d.Source)).ToList();
            db.MeasureTypes.AddRange(types);
            await db.SaveChangesAsync(ct);
        }
        var values = await db.Measurements.Where(m => m.HouseholdId == household.HouseholdId && m.OwnerUserId == household.UserId).ToListAsync(ct);
        var garmin = await GarminAsync(household, types, ct);
        return types.OrderBy(t => t.IsArchived).ThenBy(t => t.Name).Select(t => MeasureDto(t, values, garmin)).ToList();
    }

    public async Task<MeasureTypeDto> CreateMeasureTypeAsync(HouseholdContext household, MeasureTypeRequest r, CancellationToken ct)
    {
        var owner = await owners.ResolveAsync(household, ct);
        var type = MeasureType.Create(owner.HouseholdId, owner.UserId, owner.ProfileId, r.Name, r.Unit, r.TargetMin, r.TargetMax, r.Source);
        db.MeasureTypes.Add(type);
        await db.SaveChangesAsync(ct);
        return await MeasureDtoAsync(household, type, ct);
    }

    public async Task<MeasureTypeDto?> UpdateMeasureTypeAsync(HouseholdContext household, Guid id, MeasureTypeRequest r, CancellationToken ct)
    {
        var type = await MyMeasureTypes(household).SingleOrDefaultAsync(t => t.Id == id, ct);
        if (type is null) return null;
        type.Update(r.Name, r.Unit, r.TargetMin, r.TargetMax, r.Source);
        await db.SaveChangesAsync(ct);
        return await MeasureDtoAsync(household, type, ct);
    }

    public async Task<MeasureTypeDto?> ArchiveMeasureTypeAsync(HouseholdContext household, Guid id, bool archive, CancellationToken ct)
    {
        var type = await MyMeasureTypes(household).SingleOrDefaultAsync(t => t.Id == id, ct);
        if (type is null) return null;
        if (archive) type.Archive(); else type.Restore();
        await db.SaveChangesAsync(ct);
        return await MeasureDtoAsync(household, type, ct);
    }

    public async Task<MeasureTypeDto> AddMeasurementAsync(HouseholdContext household, MeasurementRequest r, CancellationToken ct)
    {
        var type = await MyMeasureTypes(household).SingleOrDefaultAsync(t => t.Id == r.MeasureTypeId && !t.IsArchived, ct)
            ?? throw new ArgumentException("Mesure introuvable dans ta liste.");
        db.Measurements.Add(Measurement.Create(type, r.Day ?? Today, r.Value, r.Note, Today));
        await db.SaveChangesAsync(ct);
        return await MeasureDtoAsync(household, type, ct);
    }

    public async Task<bool> RemoveMeasurementAsync(HouseholdContext household, Guid id, CancellationToken ct)
    {
        var measurement = await db.Measurements.SingleOrDefaultAsync(m => m.Id == id && m.HouseholdId == household.HouseholdId && m.OwnerUserId == household.UserId, ct);
        if (measurement is null) return false;
        db.Measurements.Remove(measurement);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>A document of the same account, once documents exist; refused otherwise.</summary>
    private async Task<Guid?> DocumentAsync(HouseholdContext household, Guid? id, CancellationToken ct)
    {
        if (id is not { } documentId) return null;
        return await DocumentExistsAsync(household, documentId, ct) ? documentId : throw new ArgumentException("Document introuvable.");
    }

    private Task<bool> DocumentExistsAsync(HouseholdContext household, Guid id, CancellationToken ct) =>
        db.HealthDocuments.AnyAsync(d => d.Id == id && d.HouseholdId == household.HouseholdId && d.OwnerUserId == household.UserId, ct);

    private async Task<MeasureTypeDto> MeasureDtoAsync(HouseholdContext household, MeasureType type, CancellationToken ct) =>
        MeasureDto(type, await db.Measurements.Where(m => m.MeasureTypeId == type.Id && m.OwnerUserId == household.UserId).ToListAsync(ct),
            await GarminAsync(household, [type], ct));

    /// <summary>The Garmin values the given measures follow, by source then day (only the caller's own days).</summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<DateOnly, decimal>>> GarminAsync(
        HouseholdContext household, IReadOnlyCollection<MeasureType> types, CancellationToken ct)
    {
        var result = new Dictionary<string, IReadOnlyDictionary<DateOnly, decimal>>();
        if (types.Any(t => t.Source == MeasureType.GarminRestingHeartRate))
            result[MeasureType.GarminRestingHeartRate] = await db.DailyWellness.AsNoTracking()
                .Where(w => w.HouseholdId == household.HouseholdId && w.OwnerUserId == household.UserId && w.RestingHeartRate != null)
                .ToDictionaryAsync(w => w.Date, w => (decimal)w.RestingHeartRate!.Value, ct);
        return result;
    }

    /// <summary>Hand-typed values, plus for a linked measure Garmin's days that have no hand-typed value.</summary>
    private static MeasureTypeDto MeasureDto(MeasureType t, IEnumerable<Measurement> values,
        IReadOnlyDictionary<string, IReadOnlyDictionary<DateOnly, decimal>> garmin)
    {
        var manual = values.Where(v => v.MeasureTypeId == t.Id)
            .Select(v => new MeasurementDto(v.Id, v.Day, v.Value, v.Note, t.StatusOf(v.Value), "manual")).ToList();
        var typedDays = manual.Select(v => v.Day).ToHashSet();
        var imported = t.Source is { } source && garmin.TryGetValue(source, out var days)
            ? days.Where(d => !typedDays.Contains(d.Key)).Select(d => new MeasurementDto(null, d.Key, d.Value, null, t.StatusOf(d.Value), "garmin"))
            : [];
        var list = manual.Concat(imported).OrderBy(v => v.Day).ToList();
        return new(t.Id, t.Name, t.Unit, t.TargetMin, t.TargetMax, t.IsArchived, list, list.LastOrDefault()?.Status,
            t.Source, t.Source is { } s ? MeasureType.Sources[s].Label : null);
    }

    private IQueryable<Marker> MyMarkers(HouseholdContext household) =>
        db.Markers.Where(m => m.HouseholdId == household.HouseholdId && m.OwnerUserId == household.UserId);

    private IQueryable<Analysis> MyAnalyses(HouseholdContext household) =>
        db.Analyses.Where(a => a.HouseholdId == household.HouseholdId && a.OwnerUserId == household.UserId);

    private IQueryable<MeasureType> MyMeasureTypes(HouseholdContext household) =>
        db.MeasureTypes.Where(t => t.HouseholdId == household.HouseholdId && t.OwnerUserId == household.UserId);
}
