using System.Text.Json;
using LifeOS.Domain.Health;

namespace LifeOS.Api.Health;

/// <summary>
/// The shared marker catalogue (ADR 0033), read once from the file shipped with the API (<c>Health/Catalog/markers.json</c>).
/// The API never fetches it and refuses to start on a broken one (<see cref="MarkerCatalogRules.Problems"/>).
/// </summary>
public sealed class MarkerCatalogData
{
    private readonly Dictionary<string, CatalogMarker> _byKey;

    public MarkerCatalogData() : this(Path.Combine(AppContext.BaseDirectory, "Health", "Catalog", "markers.json")) { }

    public MarkerCatalogData(string file)
        : this(File.Exists(file)
            ? JsonSerializer.Deserialize<List<CatalogMarker>>(File.ReadAllText(file), new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []
            : []) { }

    public MarkerCatalogData(IReadOnlyList<CatalogMarker> entries)
    {
        var problems = MarkerCatalogRules.Problems(entries);
        if (problems.Count > 0) throw new InvalidOperationException("Catalogue de marqueurs invalide : " + string.Join(" ; ", problems));
        All = entries;
        _byKey = entries.ToDictionary(e => e.Key, StringComparer.Ordinal);
    }

    public IReadOnlyList<CatalogMarker> All { get; }

    public CatalogMarker? Find(string? key) => key is null ? null : _byKey.GetValueOrDefault(key);
}
