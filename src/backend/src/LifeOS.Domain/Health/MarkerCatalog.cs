using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace LifeOS.Domain.Health;

/// <summary>
/// One entry of the shared marker catalogue shipped with the API (ADR 0033): what is true for everyone (name, other
/// names, reference unit and accepted units, panels, texts, reference ranges and targets by sex and age band, frequency,
/// recommended screening, sources). It holds no personal data; a profile's values and settings live in its own rows.
/// </summary>
public sealed record CatalogMarker(
    string Key,
    string Name,
    IReadOnlyList<string>? Aliases,
    string Unit,
    IReadOnlyList<CatalogUnit>? Units,
    IReadOnlyList<string>? Panels,
    string? Description,
    string? WhenLow,
    string? WhenHigh,
    IReadOnlyList<CatalogRange>? Ranges,
    int FrequencyMonths,
    IReadOnlyList<CatalogScreening>? Screening,
    IReadOnlyList<CatalogSource>? Sources,
    DateOnly? ReviewedOn)
{
    public IReadOnlyList<string> AliasList => Aliases ?? [];
    public IReadOnlyList<CatalogUnit> UnitList => Units ?? [];
    public IReadOnlyList<string> PanelList => Panels ?? [];
    public IReadOnlyList<CatalogRange> RangeList => Ranges ?? [];
    public IReadOnlyList<CatalogScreening> ScreeningList => Screening ?? [];
    public IReadOnlyList<CatalogSource> SourceList => Sources ?? [];

    /// <summary>The reference unit first, then the other accepted units.</summary>
    public IReadOnlyList<string> AcceptedUnits => [Unit, .. UnitList.Select(u => u.Unit)];

    /// <summary>
    /// The value in the reference unit, or null when the unit is not one this marker accepts (never guessed). A factor is
    /// exact (molar mass or a power of ten); the only formula is HbA1c's from mmol/mol (IFCC) to % (NGSP).
    /// </summary>
    public decimal? ToReference(decimal value, string unit)
    {
        if (CatalogUnit.Same(unit, Unit)) return value;
        var match = UnitList.FirstOrDefault(u => CatalogUnit.Same(u.Unit, unit));
        if (match is null) return null;
        var converted = match.Formula switch
        {
            CatalogUnit.IfccToNgsp => 0.09148m * value + 2.152m,
            null when match.Factor is { } factor => value * factor,
            _ => (decimal?)null,
        };
        return converted is { } c ? Math.Round(c, 4) : null;
    }

    /// <summary>The accepted unit written as the catalogue writes it, or null.</summary>
    public string? AcceptedUnit(string unit) => AcceptedUnits.FirstOrDefault(u => CatalogUnit.Same(u, unit));

    /// <summary>The lab range and the target for a profile on a day (the most specific band of each), or nulls.</summary>
    public (CatalogRange? Lab, CatalogRange? Target) RangesFor(ProfileFacts facts, DateOnly day)
    {
        var age = facts.AgeOn(day);
        var matching = RangeList.Where(r => r.Applies(facts.Sex, age))
            .OrderByDescending(r => r.Sex != CatalogRange.Everyone).ThenBy(r => r.AgeSpan).ToList();
        return (matching.FirstOrDefault(r => r.LabMin is not null || r.LabMax is not null),
            matching.FirstOrDefault(r => r.TargetMin is not null || r.TargetMax is not null));
    }

    /// <summary>True when some range exists for a sex or an age the profile has not given.</summary>
    public bool NeedsFacts(ProfileFacts facts, DateOnly day)
    {
        var (lab, target) = RangesFor(facts, day);
        var missing = RangeList.Any(r => (r.Sex != CatalogRange.Everyone && facts.Sex is null) || (r.HasAgeBand && facts.BirthDate is null));
        return missing && (lab is null || target is null);
    }

    /// <summary>Recommended for this profile today, so a never-measured marker shows as to do.</summary>
    public bool RecommendedFor(ProfileFacts facts, DateOnly today) =>
        ScreeningList.Any(s => s.Applies(facts.Sex, facts.AgeOn(today)));
}

/// <param name="Factor">The value in this unit × factor = the value in the reference unit.</param>
/// <param name="Formula">Instead of a factor: <c>ifcc_to_ngsp</c> (HbA1c, mmol/mol to %).</param>
public sealed record CatalogUnit(string Unit, decimal? Factor, string? Formula)
{
    public const string IfccToNgsp = "ifcc_to_ngsp";

    /// <summary>Same unit, ignoring case, spaces and the two ways of writing micro.</summary>
    public static bool Same(string? a, string? b) => Normalize(a) == Normalize(b);

    private static string Normalize(string? unit) =>
        (unit ?? "").Trim().Replace(" ", "").Replace('μ', 'µ').ToLowerInvariant();
}

/// <param name="Sex"><c>homme</c>, <c>femme</c> or <c>tous</c>.</param>
/// <param name="AgeFrom">From this age, in years (inclusive); null = no lower bound.</param>
/// <param name="AgeTo">Up to this age, in years (exclusive); null = no upper bound.</param>
public sealed record CatalogRange(string Sex, int? AgeFrom, int? AgeTo, decimal? LabMin, decimal? LabMax, decimal? TargetMin, decimal? TargetMax)
{
    public const string Everyone = "tous";

    public bool HasAgeBand => AgeFrom is not null || AgeTo is not null;

    internal int AgeSpan => (AgeTo ?? 200) - (AgeFrom ?? 0);

    /// <summary>A sex-specific band needs the profile's sex, an age band needs its age.</summary>
    public bool Applies(string? sex, int? age) =>
        (Sex == Everyone || Sex == sex) && (!HasAgeBand || (age is { } a && (AgeFrom is null || a >= AgeFrom) && (AgeTo is null || a < AgeTo)));

    /// <summary>"homme, 18-50 ans", "tous les âges"…</summary>
    public string Label
    {
        get
        {
            var who = Sex == Everyone ? "tout le monde" : Sex;
            if (!HasAgeBand) return who;
            if (AgeFrom is { } from && AgeTo is { } to) return $"{who}, {from}-{to} ans";
            return AgeFrom is { } f ? $"{who}, dès {f} ans" : $"{who}, avant {AgeTo} ans";
        }
    }
}

/// <summary>Who a never-measured marker is recommended to (sex, age band), with an optional note.</summary>
public sealed record CatalogScreening(string Sex, int? AgeFrom, int? AgeTo, string? Note)
{
    public bool Applies(string? sex, int? age) => new CatalogRange(Sex, AgeFrom, AgeTo, null, null, null, null).Applies(sex, age);
}

/// <param name="Kind"><c>recommandation</c>, <c>etude</c>, <c>revue</c>, <c>formation</c> or <c>laboratoire</c>.</param>
/// <param name="Supports">What it backs: <c>plage</c>, <c>cible</c>, <c>frequence</c>, <c>depistage</c>, <c>texte</c>.</param>
public sealed record CatalogSource(string Title, string? Url, string Kind, IReadOnlyList<string>? Supports, string? Note);

/// <summary>What the catalogue needs to know about a profile: its sex (homme or femme) and birth date, both optional.</summary>
public sealed record ProfileFacts(string? Sex, DateOnly? BirthDate)
{
    public static readonly ProfileFacts Unknown = new(null, null);

    public int? AgeOn(DateOnly day)
    {
        if (BirthDate is not { } birth || day < birth) return null;
        var age = day.Year - birth.Year;
        return birth.AddYears(age) > day ? age - 1 : age;
    }
}

/// <summary>Checks the catalogue shipped with the API; the API refuses to start on a broken one.</summary>
public static class MarkerCatalogRules
{
    public static readonly string[] Sexes = ["homme", "femme", CatalogRange.Everyone];
    public static readonly string[] SourceKinds = ["recommandation", "etude", "revue", "formation", "laboratoire"];

    /// <summary>The problems of the catalogue, empty when it is sound.</summary>
    public static IReadOnlyList<string> Problems(IReadOnlyList<CatalogMarker> entries)
    {
        var problems = new List<string>();
        foreach (var dup in entries.GroupBy(e => e.Key).Where(g => g.Count() > 1)) problems.Add($"Clé en double : {dup.Key}");
        foreach (var e in entries)
        {
            void Fail(string message) => problems.Add($"{e.Key} : {message}");
            if (!System.Text.RegularExpressions.Regex.IsMatch(e.Key, "^[a-z0-9]+(-[a-z0-9]+)*$") || e.Key.Length > 80) Fail("clé invalide");
            if (string.IsNullOrWhiteSpace(e.Name) || e.Name.Length > 100) Fail("nom invalide");
            if (string.IsNullOrWhiteSpace(e.Unit) || e.Unit.Length > 30) Fail("unité invalide");
            if (e.FrequencyMonths is < 0 or > 120) Fail("fréquence hors de 0..120");
            if (e.PanelList.Count > Marker.MaxPanels) Fail("trop de bilans");
            foreach (var text in new[] { e.Description, e.WhenLow, e.WhenHigh })
                if (text?.Length > Marker.MaxTextLength) Fail("texte trop long");
            foreach (var u in e.UnitList)
            {
                if (CatalogUnit.Same(u.Unit, e.Unit)) Fail($"unité {u.Unit} = unité de référence");
                if ((u.Factor is null) == (u.Formula is null)) Fail($"unité {u.Unit} : un facteur ou une formule");
                if (u.Factor is <= 0) Fail($"unité {u.Unit} : facteur positif");
                if (u.Formula is not null and not CatalogUnit.IfccToNgsp) Fail($"unité {u.Unit} : formule inconnue");
            }
            if (e.UnitList.GroupBy(u => u.Unit.ToLowerInvariant()).Any(g => g.Count() > 1)) Fail("unité en double");
            foreach (var r in e.RangeList)
            {
                if (!Sexes.Contains(r.Sex)) Fail($"sexe inconnu {r.Sex}");
                if (r.AgeFrom > r.AgeTo || r.AgeFrom < 0) Fail("tranche d'âge invalide");
                if (r.LabMin > r.LabMax) Fail("plage du labo inversée");
                if (r.TargetMin > r.TargetMax) Fail("cible inversée");
            }
            foreach (var s in e.ScreeningList)
                if (!Sexes.Contains(s.Sex) || s.AgeFrom > s.AgeTo) Fail("dépistage invalide");
            foreach (var s in e.SourceList)
            {
                if (string.IsNullOrWhiteSpace(s.Title)) Fail("source sans titre");
                if (!SourceKinds.Contains(s.Kind)) Fail($"nature de source inconnue {s.Kind}");
                if (s.Url is { } url && !url.StartsWith("https://", StringComparison.Ordinal)) Fail("lien de source non https");
            }
        }
        return problems;
    }

    /// <summary>
    /// The id a profile's marker following a catalogue entry has (ADR 0033): stable, derived from the account and the key,
    /// so the entry has the same id for that account before and after its row exists.
    /// </summary>
    public static Guid FollowId(Guid ownerUserId, string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"lifeos-marker:{ownerUserId:N}:{key}")));
        var bytes = hash[..16];
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x50);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes);
    }
}
