using System.Text.Json;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Sports;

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
        _photoPaths = list.SelectMany(e => Enumerable.Range(0, e.Photos).Select(i => CatalogExercise.PhotoPath(e.Id, i))).ToHashSet(StringComparer.Ordinal);
    }

    private readonly HashSet<string> _photoPaths;

    public IReadOnlyList<CatalogExercise> All { get; }

    public CatalogExercise? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>
    /// The file of a shared exercise's photo (<see cref="CatalogExercise.PhotoPath"/>), or null; only names of the
    /// catalogue's own photos are served, never a path from elsewhere.
    /// </summary>
    public string? PhotoFile(string imagePath)
    {
        if (!_photoPaths.Contains(imagePath)) return null;
        var path = Path.Combine(_photos, imagePath[CatalogExercise.PhotoPrefix.Length..]);
        return File.Exists(path) ? path : null;
    }
}

/// <summary>
/// Keeps the shared exercises (ADR 0028) in step with the catalogue shipped with the API, at startup after the
/// migrations: a missing entry is added, a changed one updated (never its measure); an entry gone from the file stays,
/// archived, as routines and history may point to it.
/// </summary>
public static class ExerciseCatalogSync
{
    public static async Task SynchronizeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var data = services.GetRequiredService<ExerciseCatalogData>();
        var db = services.GetRequiredService<LifeOSDbContext>();
        var shared = await db.Exercises.Where(e => e.HouseholdId == null).ToDictionaryAsync(e => e.CatalogId!, ct);
        foreach (var source in data.All)
        {
            if (shared.TryGetValue(source.Id, out var exercise)) exercise.SyncFrom(source);
            else db.Exercises.Add(Exercise.Shared(source));
        }
        foreach (var gone in shared.Values.Where(e => data.Find(e.CatalogId!) is null && !e.IsArchived)) gone.ArchiveShared();
        await db.SaveChangesAsync(ct);
    }
}
