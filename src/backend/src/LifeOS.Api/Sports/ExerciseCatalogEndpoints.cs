using System.Text.Json;
using LifeOS.Api.Households;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Files;
using LifeOS.Infrastructure.Persistence;
using LifeOS.Infrastructure.Sports;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Sports;

/// <summary>One catalogue exercise in a list, with the household's copy when it has one.</summary>
public sealed record CatalogExerciseSummaryDto(string Id, string Name, string? Kind, string? Contraction, string? Level, bool AtHome,
    bool AtGym, IReadOnlyList<string> Equipment, IReadOnlyList<string> PrimaryMuscles, IReadOnlyList<string> SecondaryMuscles, int Photos,
    Guid? LibraryExerciseId)
{
    public static CatalogExerciseSummaryDto From(CatalogExercise e, Guid? copy) => new(e.Id, e.Name, e.Kind, e.Contraction, e.Level,
        e.AtHome, e.AtGym, e.Equipment, e.PrimaryMuscles, e.SecondaryMuscles, e.Photos, copy);
}

/// <param name="Measure">hold or reps, the measure a copy gets.</param>
public sealed record CatalogExerciseDto(string Id, string Name, string Instructions, string Measure, string? Kind, string? Contraction,
    string? Level, bool AtHome, bool AtGym, IReadOnlyList<string> Equipment, IReadOnlyList<string> PrimaryMuscles,
    IReadOnlyList<string> SecondaryMuscles, int Photos, Guid? LibraryExerciseId)
{
    public static CatalogExerciseDto From(CatalogExercise e, Guid? copy) => new(e.Id, e.Name, e.Instructions, e.Measure, e.Kind,
        e.Contraction, e.Level, e.AtHome, e.AtGym, e.Equipment, e.PrimaryMuscles, e.SecondaryMuscles, e.Photos, copy);
}

public static class ExerciseCatalogEndpoints
{
    public static IEndpointRouteBuilder MapExerciseCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sport/exercise-catalog").RequireAuthorization().WithTags("Sport");
        g.MapGet("/", async (HouseholdContext household, ExerciseCatalogLibrary catalog, CancellationToken ct) =>
            Results.Ok(await catalog.ListAsync(household.HouseholdId, ct)))
            .Produces<List<CatalogExerciseSummaryDto>>();
        g.MapGet("/{id}", async (string id, HouseholdContext household, ExerciseCatalogLibrary catalog, CancellationToken ct) =>
            await catalog.GetAsync(household.HouseholdId, id, ct) is { } exercise ? Results.Ok(exercise) : Results.NotFound())
            .Produces<CatalogExerciseDto>().ProducesProblem(StatusCodes.Status404NotFound);
        // The photos are the same for everyone and never change: cached privately for a long time.
        g.MapGet("/{id}/photos/{index:int}", (string id, int index, HttpContext context, ExerciseCatalogData data) =>
        {
            if (data.PhotoPath(id, index) is not { } path) return Results.NotFound();
            context.Response.Headers.CacheControl = "private, max-age=2592000, immutable";
            return Results.File(path, "image/jpeg");
        });
        g.MapPost("/{id}/copy", async (string id, HouseholdContext household, ExerciseCatalogLibrary catalog, CancellationToken ct) =>
            await catalog.CopyAsync(household.HouseholdId, id, ct) is { } exercise ? Results.Ok(exercise) : Results.NotFound())
            .Produces<ExerciseDto>().ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}

/// <summary>
/// The shared catalogue (ADR 0028), read once from the files shipped with the API (<c>Sports/Catalog</c>): the
/// translated <c>exercises.json</c> and the reduced photos <c>photos/{id}_{n}.jpg</c>. The API never fetches it.
/// </summary>
public sealed class ExerciseCatalogData
{
    private readonly Dictionary<string, CatalogExercise> _byId;
    private readonly string _photos;

    public ExerciseCatalogData() : this(Path.Combine(AppContext.BaseDirectory, "Sports", "Catalog")) { }

    public ExerciseCatalogData(string folder)
    {
        _photos = Path.Combine(folder, "photos");
        var file = Path.Combine(folder, "exercises.json");
        var list = File.Exists(file)
            ? JsonSerializer.Deserialize<List<CatalogExercise>>(File.ReadAllText(file), new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []
            : [];
        All = list;
        _byId = list.ToDictionary(e => e.Id, StringComparer.Ordinal);
    }

    public IReadOnlyList<CatalogExercise> All { get; }

    public CatalogExercise? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>The file of photo <paramref name="index"/> (0 = start), or null; ids come from the catalogue, never from the caller's path.</summary>
    public string? PhotoPath(string id, int index)
    {
        if (Find(id) is not { } exercise || index < 0 || index >= exercise.Photos) return null;
        var path = Path.Combine(_photos, $"{exercise.Id}_{index}.jpg");
        return File.Exists(path) ? path : null;
    }
}

/// <summary>Reads the catalogue for a household (which exercises it already copied) and copies one into its library.</summary>
public sealed class ExerciseCatalogLibrary(LifeOSDbContext db, ExerciseCatalogData data, SportImageStorage images,
    ILogger<ExerciseCatalogLibrary> logger)
{
    private static readonly string[] Captions = ["Départ", "Arrivée"];

    public async Task<List<CatalogExerciseSummaryDto>> ListAsync(Guid householdId, CancellationToken ct)
    {
        var copies = await CopiesAsync(householdId, ct);
        return data.All.Select(e => CatalogExerciseSummaryDto.From(e, copies.TryGetValue(e.Id, out var copy) ? copy : null)).ToList();
    }

    public async Task<CatalogExerciseDto?> GetAsync(Guid householdId, string id, CancellationToken ct)
    {
        if (data.Find(id) is not { } exercise) return null;
        return CatalogExerciseDto.From(exercise, (await CopiesAsync(householdId, ct)).TryGetValue(id, out var copy) ? copy : null);
    }

    /// <summary>Copies the exercise and its photos into the household's library; returns the existing copy when there is one.</summary>
    public async Task<ExerciseDto?> CopyAsync(Guid householdId, string id, CancellationToken ct)
    {
        if (data.Find(id) is not { } source) return null;
        var existing = await db.Exercises.FirstOrDefaultAsync(e => e.HouseholdId == householdId && e.CatalogId == id && !e.IsArchived, ct);
        if (existing is not null) return ExerciseDto.From(existing, await db.ExerciseCompletions.AnyAsync(c => c.ExerciseId == existing.Id, ct));

        var exercise = Exercise.CopyOf(householdId, source);
        var stored = new List<string>();
        try
        {
            for (var i = 0; i < source.Photos && i < Exercise.MaxPhotos; i++)
            {
                if (data.PhotoPath(id, i) is not { } path) continue;
                await using var content = File.OpenRead(path);
                var file = await images.SaveAsync(content, content.Length, "image/jpeg", ct);
                stored.Add(file.FileName);
                exercise.AddPhoto(file.FileName, file.ContentType, i < Captions.Length ? Captions[i] : null);
            }
            db.Exercises.Add(exercise);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var name in stored) images.DeleteQuietly(name, e => logger.LogError(e, "Unable to remove a catalogue photo copy"));
            throw;
        }
        return ExerciseDto.From(exercise, measureLocked: false);
    }

    private async Task<Dictionary<string, Guid>> CopiesAsync(Guid householdId, CancellationToken ct) =>
        (await db.Exercises.AsNoTracking()
            .Where(e => e.HouseholdId == householdId && e.CatalogId != null && !e.IsArchived)
            .Select(e => new { e.CatalogId, e.Id }).ToListAsync(ct))
        .GroupBy(e => e.CatalogId!).ToDictionary(g => g.Key, g => g.First().Id);
}
