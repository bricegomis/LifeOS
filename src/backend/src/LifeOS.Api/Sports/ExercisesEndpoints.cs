using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Files;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Sports;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Files;
using LifeOS.Infrastructure.Persistence;
using LifeOS.Infrastructure.Sports;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Sports;

/// <param name="Measure">hold (seconds) or reps; frozen once the exercise has been done.</param>
/// <param name="DefaultLoadKg">Usual load in kg, by steps of 0.5, offered as the target in a routine; none or 0 means bodyweight.</param>
/// <param name="PerSide">Done on the left then on the right; a set's target applies to each side.</param>
/// <param name="Kind">strength, core, mobility, stretch, cardio or crossfit (ADR 0028, ADR 0040).</param>
/// <param name="Aliases">Acronyms and other names (T2B, DU), 8 at most, searched like the name (ADR 0040).</param>
/// <param name="Contraction">concentric_eccentric, isometric, eccentric, static_stretch, active_mobility or motor_control.</param>
/// <param name="Level">beginner, intermediate or advanced.</param>
/// <param name="Equipment">Codes: bodyweight, mat, band, dumbbell, kettlebell, bench, chair, step, barbell, cable, machine, pullup_bar, foam_roller, exercise_ball, medicine_ball, rings, jump_rope, plyo_box, rower, assault_bike, climbing_rope, sandbag.</param>
/// <param name="PrimaryMuscles">Muscle codes (the assistant tool get_exercise_reference); at least one when any muscle is given.</param>
/// <param name="EasierExerciseId">Another exercise of the household.</param>
public sealed record ExerciseRequest(
    [property: Required, StringLength(100)] string Name,
    [property: StringLength(Exercise.MaxInstructionsLength)] string? Instructions,
    [property: Required] string Measure,
    decimal? DefaultLoadKg = null,
    bool PerSide = false,
    string? Kind = null,
    string? Contraction = null,
    string? Level = null,
    bool AtHome = true,
    bool AtGym = false,
    IReadOnlyList<string>? Equipment = null,
    IReadOnlyList<string>? PrimaryMuscles = null,
    IReadOnlyList<string>? SecondaryMuscles = null,
    [property: StringLength(Exercise.MaxNotesLength)] string? Indications = null,
    [property: StringLength(Exercise.MaxNotesLength)] string? Precautions = null,
    [property: StringLength(500)] string? HomeAlternative = null,
    [property: StringLength(500)] string? VideoUrl = null,
    Guid? EasierExerciseId = null,
    Guid? HarderExerciseId = null,
    IReadOnlyList<string>? Aliases = null,
    [property: StringLength(500)] string? RxStandard = null,
    [property: StringLength(500)] string? Scaling = null)
{
    public ExerciseDescription Description => new(Kind, Contraction, Level, AtHome, AtGym, Equipment, PrimaryMuscles, SecondaryMuscles,
        Indications, Precautions, HomeAlternative, VideoUrl, EasierExerciseId, HarderExerciseId, Aliases, RxStandard, Scaling);
}

public sealed record ExercisePhotoCaptionRequest([property: StringLength(60)] string? Caption);

public sealed record ExercisePhotoOrderRequest([property: Required] IReadOnlyList<Guid> PhotoIds);

/// <summary>The fixed lists of the exercise card (ADR 0028), as code and French label.</summary>
public sealed record ExerciseReferenceDto(
    IReadOnlyList<ExerciseZoneDto> Zones, IReadOnlyList<CodeLabelDto> Kinds, IReadOnlyList<CodeLabelDto> Contractions,
    IReadOnlyList<CodeLabelDto> Levels, IReadOnlyList<CodeLabelDto> Equipment)
{
    public static readonly ExerciseReferenceDto Instance = new(
        ExerciseCatalog.Zones.Select(z => new ExerciseZoneDto(z.Key, z.Value,
            ExerciseCatalog.MuscleZones.Where(m => m.Value.Zone == z.Key).Select(m => new CodeLabelDto(m.Key, m.Value.Name)).ToList())).ToList(),
        Labels(ExerciseCatalog.Kinds), Labels(ExerciseCatalog.Contractions), Labels(ExerciseCatalog.Levels), Labels(ExerciseCatalog.Equipment));

    private static List<CodeLabelDto> Labels(IReadOnlyDictionary<string, string> values) => values.Select(v => new CodeLabelDto(v.Key, v.Value)).ToList();
}

public sealed record ExerciseZoneDto(string Code, string Name, IReadOnlyList<CodeLabelDto> Muscles);

public sealed record CodeLabelDto(string Code, string Label);

/// <summary>An exercise done alone, outside any routine.</summary>
/// <param name="Value">Seconds or repetitions per set (per side for a per-side exercise).</param>
/// <param name="LoadKg">The exercise's usual load when omitted; 0 means bodyweight.</param>
/// <param name="Date">Today when omitted; never in the future.</param>
public sealed record ExerciseLogRequest(
    [property: Range(1, ExerciseCompletion.MaxSets)] int SetsDone,
    [property: Range(1, 10000)] int Value,
    decimal? LoadKg = null,
    DateOnly? Date = null,
    Guid? ProfileId = null);

public static class ExercisesEndpoints
{
    public static IEndpointRouteBuilder MapExercisesEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sport/exercises").RequireAuthorization().WithTags("Sport").AddRequestValidation();
        // Without all: the household's own exercises and the shared ones it uses; with all, every shared exercise too.
        g.MapGet("/", async (bool? includeArchived, bool? all, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
            Results.Ok(await exercises.ListAsync(household.HouseholdId, includeArchived ?? false, all ?? false, ct)))
            .Produces<List<ExerciseDto>>();
        g.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.GetAsync(household.HouseholdId, id, ct) is { } exercise ? Results.Ok(exercise) : Results.NotFound())
            .Produces<ExerciseDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/", async (ExerciseRequest request, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
        {
            var exercise = await exercises.CreateAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/sport/exercises/{exercise.Id}", exercise);
        }).Produces<ExerciseDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        g.MapPut("/{id:guid}", async (Guid id, ExerciseRequest request, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.UpdateAsync(household.HouseholdId, id, request, ct) is { } exercise ? Results.Ok(exercise) : Results.NotFound())
            .Produces<ExerciseDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.ArchiveAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/{id:guid}/favorite", async (Guid id, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.SetFavoriteAsync(household.HouseholdId, id, true, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/{id:guid}/favorite", async (Guid id, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.SetFavoriteAsync(household.HouseholdId, id, false, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        g.MapGet("/week", async (Guid? profileId, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
            Results.Ok(await exercises.WeekSetsAsync(household.HouseholdId, profileId, ct)))
            .Produces<List<ExerciseWeekSetsDto>>();
        g.MapGet("/{id:guid}/image", async (Guid id, HouseholdContext household, HttpContext context, ExerciseLibrary exercises,
            SportImageStorage storage, ExerciseCatalogData catalog, CancellationToken ct) =>
            ServePhoto(context, await exercises.PhotoAsync(household.HouseholdId, id, null, ct), storage, catalog));
        g.MapGet("/{id:guid}/photos/{photoId:guid}", async (Guid id, Guid photoId, HouseholdContext household, HttpContext context,
            ExerciseLibrary exercises, SportImageStorage storage, ExerciseCatalogData catalog, CancellationToken ct) =>
            ServePhoto(context, await exercises.PhotoAsync(household.HouseholdId, id, photoId, ct), storage, catalog));
        g.MapPost("/{id:guid}/photos", async (Guid id, HttpRequest request, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
        {
            var file = await request.ReadFileAsync("image", "Sélectionne une image.", ct);
            var caption = request.Form["caption"].ToString();
            await using var content = file.OpenReadStream();
            return await exercises.AddPhotoAsync(household.HouseholdId, id, content, file.Length, file.ContentType, caption, ct) is { } exercise
                ? Results.Ok(exercise) : Results.NotFound();
        }).WithUploadLimit().Produces<ExerciseDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/{id:guid}/photos/order", async (Guid id, ExercisePhotoOrderRequest request, HouseholdContext household,
                ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.ReorderPhotosAsync(household.HouseholdId, id, request.PhotoIds, ct) is { } exercise ? Results.Ok(exercise) : Results.NotFound())
            .Produces<ExerciseDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/{id:guid}/photos/{photoId:guid}", async (Guid id, Guid photoId, ExercisePhotoCaptionRequest request, HouseholdContext household,
                ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.CaptionPhotoAsync(household.HouseholdId, id, photoId, request.Caption, ct) is { } exercise ? Results.Ok(exercise) : Results.NotFound())
            .Produces<ExerciseDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/{id:guid}/photos/{photoId:guid}", async (Guid id, Guid photoId, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.RemovePhotoAsync(household.HouseholdId, id, photoId, ct) is { } exercise ? Results.Ok(exercise) : Results.NotFound())
            .Produces<ExerciseDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapGet("/{id:guid}/progress", async (Guid id, Guid? profileId, int? weeks, HouseholdContext household,
            ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.ProgressAsync(household.HouseholdId, id, profileId, weeks ?? 12, ct) is { } progress
                ? Results.Ok(progress) : Results.NotFound())
            .Produces<ExerciseProgressDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/{id:guid}/logs", async (Guid id, ExerciseLogRequest request, HouseholdContext household, ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.LogAsync(household.HouseholdId, id, request, ct) is { } log ? Results.Ok(log) : Results.NotFound())
            .Produces<ExerciseCompletionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/{id:guid}/logs/{completionId:guid}", async (Guid id, Guid completionId, HouseholdContext household,
                ExerciseLibrary exercises, CancellationToken ct) =>
            await exercises.DeleteLogAsync(household.HouseholdId, id, completionId, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }

    /// <summary>A shared exercise's photo comes from the catalogue shipped with the API, the same for everyone and never changed.</summary>
    private static IResult ServePhoto(HttpContext context, ExercisePhoto? photo, SportImageStorage storage, ExerciseCatalogData catalog)
    {
        if (photo?.ImagePath.StartsWith(CatalogExercise.PhotoPrefix, StringComparison.Ordinal) != true)
            return storage.Serve(context, photo?.ImagePath, photo?.ImageContentType);
        if (catalog.PhotoFile(photo.ImagePath) is not { } file) return Results.NotFound();
        context.Response.Headers.CacheControl = "private, max-age=2592000, immutable";
        return Results.File(file, "image/jpeg");
    }
}

/// <summary>
/// The household's exercise library (ADR 0014), shared by the endpoints and the assistant tools;
/// rules in <see cref="Exercise"/>. A null or false result means "not in this household".
/// </summary>
public sealed class ExerciseLibrary(LifeOSDbContext db, SportImageStorage images, IRemoteImageSource remoteImages,
    SportProfiles profiles, SportReadContract contract, TimeProvider clock, ILogger<ExerciseLibrary> logger)
{
    /// <param name="all">Every shared exercise too; otherwise only the shared ones the household uses (routines, history, proposals).</param>
    public async Task<List<ExerciseDto>> ListAsync(Guid householdId, bool includeArchived, bool all, CancellationToken ct)
    {
        var done = await db.ExerciseCompletions.Where(c => c.HouseholdId == householdId).Select(c => c.ExerciseId).Distinct().ToListAsync(ct);
        var used = all ? [] : await UsedSharedAsync(householdId, done, ct);
        var exercises = await db.Exercises.AsNoTracking()
            .Where(e => e.HouseholdId == householdId || (e.HouseholdId == null && (all || used.Contains(e.Id))))
            .Where(e => includeArchived || !e.IsArchived || used.Contains(e.Id))
            .OrderBy(e => e.Name).ToListAsync(ct);
        var favorites = await db.ExerciseFavorites.Where(f => f.HouseholdId == householdId).Select(f => f.ExerciseId).ToListAsync(ct);
        return exercises.Select(e => ExerciseDto.From(e, done.Contains(e.Id), favorites.Contains(e.Id))).ToList();
    }

    public async Task<ExerciseDto?> GetAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var exercise = await FindAsync(householdId, id, ct);
        return exercise is null ? null : await ToDtoAsync(householdId, exercise, ct);
    }

    public async Task<ExerciseDto> CreateAsync(Guid householdId, ExerciseRequest r, CancellationToken ct)
    {
        var exercise = Exercise.Create(householdId, r.Name, r.Instructions, r.Measure, r.DefaultLoadKg, r.PerSide);
        await CheckVariantsAsync(householdId, r.Description, ct);
        exercise.Describe(r.Description);
        db.Exercises.Add(exercise);
        await db.SaveChangesAsync(ct);
        return ExerciseDto.From(exercise, measureLocked: false);
    }

    public async Task<ExerciseDto?> UpdateAsync(Guid householdId, Guid id, ExerciseRequest r, CancellationToken ct)
    {
        var exercise = await FindEditableAsync(householdId, id, ct);
        if (exercise is null) return null;
        var done = await IsDoneAsync(householdId, exercise, ct);
        exercise.Update(r.Name, r.Instructions, r.Measure, r.DefaultLoadKg, done, r.PerSide);
        await CheckVariantsAsync(householdId, r.Description, ct);
        exercise.Describe(r.Description);
        await db.SaveChangesAsync(ct);
        return ExerciseDto.From(exercise, done, await IsFavoriteAsync(householdId, id, ct));
    }

    /// <summary>Keeps an exercise at hand or not; a shared one too, since nothing of its card changes.</summary>
    public async Task<bool> SetFavoriteAsync(Guid householdId, Guid id, bool favorite, CancellationToken ct)
    {
        if (await FindAsync(householdId, id, ct) is null) return false;
        var row = await db.ExerciseFavorites.SingleOrDefaultAsync(f => f.HouseholdId == householdId && f.ExerciseId == id, ct);
        if (favorite == (row is not null)) return true;
        if (row is null) db.ExerciseFavorites.Add(ExerciseFavorite.Create(householdId, id));
        else db.ExerciseFavorites.Remove(row);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Archives an exercise no routine uses today; its history stays.</summary>
    public async Task<bool> ArchiveAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var exercise = await FindEditableAsync(householdId, id, ct);
        if (exercise is null) return false;
        var today = SportClock.Today(clock);
        var running = await db.Routines.Where(r => r.HouseholdId == householdId).ToListAsync(ct);
        if (running.FirstOrDefault(r => r.VersionOn(today).Lines.Any(line => line.ExerciseId == id)) is { } routine)
            throw new ArgumentException($"Cet exercice fait partie de la routine « {routine.Name} » ; retire-le d'abord.");
        exercise.Archive();
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>The photo asked, or the thumbnail (first photo) when <paramref name="photoId"/> is null.</summary>
    public async Task<ExercisePhoto?> PhotoAsync(Guid householdId, Guid id, Guid? photoId, CancellationToken ct)
    {
        var exercise = await db.Exercises.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id && (e.HouseholdId == householdId || e.HouseholdId == null), ct);
        return photoId is null ? exercise?.Thumbnail : exercise?.Photos.SingleOrDefault(p => p.Id == photoId);
    }

    /// <summary>Adds a photo at the end of the gallery (six at most).</summary>
    public async Task<ExerciseDto?> AddPhotoAsync(Guid householdId, Guid id, Stream content, long length, string? contentType, string? caption,
        CancellationToken ct)
    {
        var exercise = await FindEditableAsync(householdId, id, ct);
        if (exercise is null) return null;
        if (exercise.Photos.Count >= Exercise.MaxPhotos) throw new ArgumentException($"{Exercise.MaxPhotos} photos au plus par exercice.");
        await images.ReplaceImageAsync(content, length, contentType, null,
            stored => exercise.AddPhoto(stored.FileName, stored.ContentType, caption), () => db.SaveChangesAsync(ct), logger, ct);
        return await ToDtoAsync(householdId, exercise, ct);
    }

    /// <summary>Downloads an image found by the assistant, then adds it like an upload.</summary>
    public async Task<ExerciseDto?> AddPhotoFromUrlAsync(Guid householdId, Guid id, string url, string? caption, CancellationToken ct)
    {
        if (await FindEditableAsync(householdId, id, ct) is null) return null;
        var image = await remoteImages.DownloadAsync(url, ct);
        using var content = new MemoryStream(image.Bytes);
        return await AddPhotoAsync(householdId, id, content, image.Bytes.Length, image.ContentType, caption, ct);
    }

    public async Task<ExerciseDto?> RemovePhotoAsync(Guid householdId, Guid id, Guid photoId, CancellationToken ct)
    {
        var exercise = await FindEditableAsync(householdId, id, ct);
        if (exercise is null) return null;
        var oldPath = exercise.RemovePhoto(photoId);
        if (oldPath is null) return null;
        await db.SaveChangesAsync(ct);
        images.DeleteQuietly(oldPath, e => logger.LogError(e, "Unable to remove a deleted exercise photo"));
        return await ToDtoAsync(householdId, exercise, ct);
    }

    public async Task<ExerciseDto?> CaptionPhotoAsync(Guid householdId, Guid id, Guid photoId, string? caption, CancellationToken ct)
    {
        var exercise = await FindEditableAsync(householdId, id, ct);
        if (exercise is null || !exercise.CaptionPhoto(photoId, caption)) return null;
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(householdId, exercise, ct);
    }

    public async Task<ExerciseDto?> ReorderPhotosAsync(Guid householdId, Guid id, IReadOnlyList<Guid> photoIds, CancellationToken ct)
    {
        var exercise = await FindEditableAsync(householdId, id, ct);
        if (exercise is null) return null;
        exercise.ReorderPhotos(photoIds);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(householdId, exercise, ct);
    }

    /// <summary>Sets done by a profile (the main one by default) over the last 7 days, today included, per exercise.</summary>
    public async Task<List<ExerciseWeekSetsDto>> WeekSetsAsync(Guid householdId, Guid? profileId, CancellationToken ct)
    {
        var profile = await profiles.ResolveAsync(householdId, profileId, ct);
        var today = SportClock.Today(clock);
        var from = today.AddDays(-6);
        return await db.ExerciseCompletions
            .Where(c => c.HouseholdId == householdId && c.MemberProfileId == profile && c.Date >= from && c.Date <= today)
            .GroupBy(c => c.ExerciseId)
            .Select(g => new ExerciseWeekSetsDto(g.Key, g.Sum(c => c.SetsDone)))
            .ToListAsync(ct);
    }

    public async Task<ExerciseProgressDto?> ProgressAsync(Guid householdId, Guid id, Guid? profileId, int weeks, CancellationToken ct)
    {
        if (await FindAsync(householdId, id, ct) is null) return null;
        var profile = await profiles.ResolveAsync(householdId, profileId, ct);
        return await contract.ExerciseProgressAsync(householdId, profile, id, weeks, ct);
    }

    /// <summary>Notes the exercise done alone by a profile (the main one by default); it joins the exercise's history.</summary>
    public async Task<ExerciseCompletionDto?> LogAsync(Guid householdId, Guid id, ExerciseLogRequest r, CancellationToken ct)
    {
        var exercise = await FindAsync(householdId, id, ct);
        if (exercise is null) return null;
        var profile = await profiles.ResolveAsync(householdId, r.ProfileId, ct);
        var today = SportClock.Today(clock);
        var log = ExerciseCompletion.CreateAlone(householdId, exercise, profile, r.Date ?? today, r.SetsDone, r.Value, r.LoadKg, today, clock.GetUtcNow());
        db.ExerciseCompletions.Add(log);
        await db.SaveChangesAsync(ct);
        return ExerciseCompletionDto.From(log);
    }

    /// <summary>Deletes an exercise done outside a pass; a tick in a pass is removed from its routine.</summary>
    public async Task<bool> DeleteLogAsync(Guid householdId, Guid id, Guid completionId, CancellationToken ct)
    {
        var log = await db.ExerciseCompletions.SingleOrDefaultAsync(c => c.Id == completionId && c.ExerciseId == id && c.HouseholdId == householdId, ct);
        if (log is null) return false;
        if (log.InRoutine) throw new ArgumentException("Cet exercice a été coché dans un passage : décoche-le depuis sa routine.");
        db.ExerciseCompletions.Remove(log);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task CheckVariantsAsync(Guid householdId, ExerciseDescription d, CancellationToken ct)
    {
        foreach (var variant in new[] { d.EasierExerciseId, d.HarderExerciseId }.OfType<Guid>())
            if (!await db.Exercises.AnyAsync(e => e.Id == variant && (e.HouseholdId == householdId || e.HouseholdId == null), ct))
                throw new ArgumentException("Variante introuvable parmi les exercices du foyer.");
    }

    /// <summary>The shared exercises a household uses: in its routines, its history or its pending proposals.</summary>
    private async Task<List<Guid>> UsedSharedAsync(Guid householdId, List<Guid> done, CancellationToken ct)
    {
        var inRoutines = (await db.Routines.AsNoTracking().Where(r => r.HouseholdId == householdId).ToListAsync(ct))
            .SelectMany(r => r.Versions).SelectMany(v => v.Lines).Select(l => l.ExerciseId);
        var proposed = (await db.ExerciseProposals.AsNoTracking().Where(p => p.HouseholdId == householdId).ToListAsync(ct))
            .SelectMany(p => p.Lines).Select(l => l.ExerciseId);
        var ids = inRoutines.Concat(proposed).Concat(done).Distinct().ToList();
        return await db.Exercises.Where(e => e.HouseholdId == null && ids.Contains(e.Id)).Select(e => e.Id).ToListAsync(ct);
    }

    /// <summary>An exercise the household sees: its own or a shared one.</summary>
    private Task<Exercise?> FindAsync(Guid householdId, Guid id, CancellationToken ct) =>
        db.Exercises.SingleOrDefaultAsync(e => e.Id == id && (e.HouseholdId == householdId || e.HouseholdId == null), ct);

    /// <summary>An exercise the household may change: refused with a reason for a shared one.</summary>
    private async Task<Exercise?> FindEditableAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var exercise = await FindAsync(householdId, id, ct);
        exercise?.CheckEditable();
        return exercise;
    }

    private async Task<ExerciseDto> ToDtoAsync(Guid householdId, Exercise exercise, CancellationToken ct) =>
        ExerciseDto.From(exercise, await IsDoneAsync(householdId, exercise, ct), await IsFavoriteAsync(householdId, exercise.Id, ct));

    private Task<bool> IsFavoriteAsync(Guid householdId, Guid exerciseId, CancellationToken ct) =>
        db.ExerciseFavorites.AnyAsync(f => f.HouseholdId == householdId && f.ExerciseId == exerciseId, ct);

    private Task<bool> IsDoneAsync(Guid householdId, Exercise exercise, CancellationToken ct) =>
        db.ExerciseCompletions.AnyAsync(c => c.ExerciseId == exercise.Id && c.HouseholdId == householdId, ct);
}
