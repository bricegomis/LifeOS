using System.Text.Json;

namespace LifeOS.Api.Sports;

/// <summary>A publication behind a figure, with what it measured.</summary>
public sealed record StandingSource(string Title, string Url, string Note);

/// <summary>Percent of French adults who say they have already run a distance.</summary>
public sealed record DistanceShare(string Code, int Percent, int Men, int Women);

public sealed record ActivityShare(int MenPercent, int WomenPercent, int Year);

/// <summary>VO2max of one sex and age band (<see cref="AgeTo"/> excluded), one value per percentile of the table.</summary>
public sealed record Vo2MaxBand(string Sex, int AgeFrom, int AgeTo, IReadOnlyList<decimal> Values);

public sealed record Vo2MaxTable(IReadOnlyList<decimal> Percentiles, IReadOnlyList<Vo2MaxBand> Bands);

/// <summary>Where a VO2max stands in its band: the percent of people below it, and the marks to draw.</summary>
public sealed record Vo2MaxPosition(string Sex, int AgeFrom, int AgeTo, decimal Percentile, decimal P25, decimal P50, decimal P75, decimal P90);

public sealed record StandingReference(IReadOnlyList<DistanceShare> Distances, int WeeklyRunnersPercent, StandingSource DistancesSource,
    StandingSource LongRunSource, StandingSource WeeklyMinutesSource, ActivityShare Activity, StandingSource ActivitySource,
    Vo2MaxTable Vo2Max, StandingSource Vo2MaxSource);

/// <summary>
/// The published figures « Où j'en suis » compares with (ADR 0043), read once from <c>Sports/Catalog/standing.json</c>, shipped
/// with the API and changed by a PR. The API never fetches them; a figure without a solid source is left out of the file.
/// </summary>
public sealed class StandingReferenceData
{
    public StandingReferenceData() : this(Path.Combine(AppContext.BaseDirectory, "Sports", "Catalog", "standing.json")) { }

    public StandingReferenceData(string file) =>
        Reference = JsonSerializer.Deserialize<StandingReference>(File.ReadAllText(file), new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Références de « Où j'en suis » vides.");

    public StandingReference Reference { get; }

    /// <summary>Place of a value among people of the same sex and age band, read between the two nearest percentiles; null without a band.</summary>
    public Vo2MaxPosition? Position(decimal value, string? sex, int? age)
    {
        var band = Reference.Vo2Max.Bands.FirstOrDefault(b => b.Sex == sex && age >= b.AgeFrom && age < b.AgeTo);
        if (band is null) return null;
        var percentiles = Reference.Vo2Max.Percentiles;
        decimal At(decimal percentile) => band.Values[percentiles.ToList().IndexOf(percentile)];
        return new Vo2MaxPosition(band.Sex, band.AgeFrom, band.AgeTo, Percentile(value, percentiles, band.Values), At(25), At(50), At(75), At(90));
    }

    private static decimal Percentile(decimal value, IReadOnlyList<decimal> percentiles, IReadOnlyList<decimal> values)
    {
        if (value <= values[0]) return percentiles[0];
        for (var i = 1; i < values.Count; i++)
        {
            if (value > values[i]) continue;
            var span = values[i] - values[i - 1];
            var share = span == 0 ? 1 : (value - values[i - 1]) / span;
            return Math.Round(percentiles[i - 1] + share * (percentiles[i] - percentiles[i - 1]), 1);
        }
        return percentiles[^1];
    }
}
