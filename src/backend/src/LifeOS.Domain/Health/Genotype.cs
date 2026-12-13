using System.Text.RegularExpressions;
using LifeOS.Domain.Common;

namespace LifeOS.Domain.Health;

/// <summary>
/// A genetic variant the owner follows (ADR 0026): its rsID, gene and name, a free group, the allele to
/// watch on the "+" strand, the genotype last read in the owner's genotype file, three optional texts
/// (written by hand or by the assistant, never by the API) and markers linked by hand.
/// </summary>
public sealed partial class GeneticVariant : Entity
{
    public const int MaxTextLength = 2000;
    public const int MaxMarkers = 10;

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public string Rsid { get; private set; } = "";
    public string Gene { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string Group { get; private set; } = "";
    /// <summary>A, C, G or T on the "+" strand; null when nothing is watched.</summary>
    public string? WatchAllele { get; private set; }
    /// <summary>As written in the file (e.g. "AG", "--"); null when not read or not found.</summary>
    public string? Genotype { get; private set; }
    /// <summary>When it was last looked up in the file; null when never.</summary>
    public DateTimeOffset? ReadAt { get; private set; }
    public string? About { get; private set; }
    public string? Means { get; private set; }
    public string? Todo { get; private set; }
    public List<Guid> MarkerIds { get; private set; } = [];

    private GeneticVariant() { }

    public static GeneticVariant Create(Guid householdId, Guid ownerUserId, Guid memberProfileId, string rsid, string? gene, string? name, string? group,
        string? watchAllele, IEnumerable<Guid>? markerIds)
    {
        if (householdId == Guid.Empty || ownerUserId == Guid.Empty || memberProfileId == Guid.Empty)
            throw new ArgumentException("Foyer, compte et profil obligatoires.");
        var variant = new GeneticVariant { Id = Guid.NewGuid(), HouseholdId = householdId, OwnerUserId = ownerUserId, MemberProfileId = memberProfileId };
        variant.Update(rsid, gene, name, group, watchAllele, markerIds);
        return variant;
    }

    /// <summary>A changed rsID forgets the genotype read for the former one.</summary>
    /// <summary>Points a linked marker to another one (an own marker linked to the catalogue, ADR 0033).</summary>
    public void ReplaceMarker(Guid from, Guid to)
    {
        if (!MarkerIds.Contains(from)) return;
        MarkerIds = MarkerIds.Select(m => m == from ? to : m).Distinct().ToList();
    }

    public void Update(string rsid, string? gene, string? name, string? group, string? watchAllele, IEnumerable<Guid>? markerIds)
    {
        var id = NormalizeRsid(rsid) ?? throw new ArgumentException("rsID invalide : « rs » suivi de chiffres, ex. rs1801133.");
        var cleanGene = (gene ?? "").Trim();
        var cleanName = string.IsNullOrWhiteSpace(name) ? (cleanGene.Length > 0 ? $"{cleanGene} {id}" : id) : name.Trim();
        var cleanGroup = (group ?? "").Trim();
        if (cleanGene.Length > 40) throw new ArgumentException("Gène : 40 caractères maximum.");
        if (cleanName.Length > 100) throw new ArgumentException("Nom : 100 caractères maximum.");
        if (cleanGroup.Length > 60) throw new ArgumentException("Groupe : 60 caractères maximum.");
        var watch = string.IsNullOrWhiteSpace(watchAllele) ? null : watchAllele.Trim().ToUpperInvariant();
        if (watch is not (null or "A" or "C" or "G" or "T")) throw new ArgumentException("Allèle à surveiller : A, C, G ou T.");
        var markers = (markerIds ?? []).Where(m => m != Guid.Empty).Distinct().ToList();
        if (markers.Count > MaxMarkers) throw new ArgumentException($"{MaxMarkers} marqueurs liés au plus.");
        if (id != Rsid) { Genotype = null; ReadAt = null; }
        Rsid = id;
        Gene = cleanGene;
        Name = cleanName;
        Group = cleanGroup;
        WatchAllele = watch;
        MarkerIds = markers;
    }

    /// <summary>Sets the explanation texts; blank clears one.</summary>
    public void Describe(string? about, string? means, string? todo)
    {
        About = Clean(about, "À quoi il sert");
        Means = Clean(means, "Ce que dit ton génotype");
        Todo = Clean(todo, "Ce qu'on peut faire");
    }

    /// <summary>Records a lookup in the file: the genotype found, or null when the file does not have this rsID.</summary>
    public void RecordReading(string? genotype, DateTimeOffset at)
    {
        Genotype = genotype;
        ReadAt = at;
    }

    /// <summary><c>unread</c>, <c>not_found</c>, <c>no_call</c> (the chip could not read it, "--") or <c>found</c>.</summary>
    public string Status => ReadAt is null ? "unread" : Genotype is null ? "not_found" : Genotype.Trim('-').Length == 0 ? "no_call" : "found";

    /// <summary>How many copies of the watched allele the genotype carries; null without a watched allele or a readable genotype.</summary>
    public int? Copies => WatchAllele is { } watch && Status == "found" && Genotype!.All(c => c is 'A' or 'C' or 'G' or 'T')
        ? Genotype!.Count(c => c == watch[0]) : null;

    /// <summary>"rs1801133" from " RS1801133 "; null when it is not an rsID.</summary>
    public static string? NormalizeRsid(string? value)
    {
        var id = (value ?? "").Trim().ToLowerInvariant();
        return RsidPattern().IsMatch(id) ? id : null;
    }

    private static string? Clean(string? text, string label)
    {
        var clean = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (clean?.Length > MaxTextLength) throw new ArgumentException($"{label} : {MaxTextLength} caractères maximum.");
        return clean;
    }

    [GeneratedRegex("^rs[0-9]{1,12}$")]
    private static partial Regex RsidPattern();
}

/// <summary>The owner's genotype file (ADR 0026): one text file of one of the owner's health documents.</summary>
public sealed class GenotypeSource : Entity
{
    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public Guid DocumentId { get; private set; }
    public Guid FileId { get; private set; }
    public DateTimeOffset ChosenAt { get; private set; }

    private GenotypeSource() { }

    public static GenotypeSource Create(Guid householdId, Guid ownerUserId, Guid memberProfileId, Guid documentId, Guid fileId, DateTimeOffset at)
    {
        if (householdId == Guid.Empty || ownerUserId == Guid.Empty || memberProfileId == Guid.Empty)
            throw new ArgumentException("Foyer, compte et profil obligatoires.");
        var source = new GenotypeSource { Id = Guid.NewGuid(), HouseholdId = householdId, OwnerUserId = ownerUserId, MemberProfileId = memberProfileId };
        source.Point(documentId, fileId, at);
        return source;
    }

    public void Point(Guid documentId, Guid fileId, DateTimeOffset at)
    {
        if (documentId == Guid.Empty || fileId == Guid.Empty) throw new ArgumentException("Choisis le fichier de génotype.");
        DocumentId = documentId;
        FileId = fileId;
        ChosenAt = at;
    }
}

/// <summary>
/// Reads a raw genotype export (ADR 0026): one variant per line, tab-separated <c>rsid, chromosome,
/// position, genotype</c> (SelfDecode, GRCh38, "+" strand), comment lines starting with <c>#</c>. Only
/// the asked rsIDs are kept; nothing is interpreted.
/// </summary>
public static class GenotypeFile
{
    public static IReadOnlyDictionary<string, string> Find(TextReader reader, IReadOnlySet<string> rsids)
    {
        var found = new Dictionary<string, string>();
        if (rsids.Count == 0) return found;
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var tab = line.IndexOf('\t');
            if (tab <= 0) continue;
            var rsid = line[..tab].Trim().ToLowerInvariant();
            if (!rsids.Contains(rsid) || found.ContainsKey(rsid)) continue;
            var columns = line.Split('\t');
            if (columns.Length < 4) continue;
            var genotype = columns[3].Trim().ToUpperInvariant();
            if (genotype.Length is >= 1 and <= 4 && genotype.All(c => c is 'A' or 'C' or 'G' or 'T' or 'D' or 'I' or '-')) found[rsid] = genotype;
            if (found.Count == rsids.Count) break;
        }
        return found;
    }
}

/// <summary>
/// The APOE genotype from rs429358 and rs7412 on the "+" strand (ADR 0026): ε4 carries C at rs429358,
/// ε2 carries T at rs7412, ε3 neither. Null when a genotype is missing, unreadable or ambiguous.
/// </summary>
public static class ApoE
{
    public const string Rs429358 = "rs429358";
    public const string Rs7412 = "rs7412";

    public static string? From(string? rs429358, string? rs7412)
    {
        if (!Readable(rs429358, 'T', 'C') || !Readable(rs7412, 'C', 'T')) return null;
        var e4 = rs429358!.Count(c => c == 'C');
        var e2 = rs7412!.Count(c => c == 'T');
        if (e4 + e2 > 2) return null;
        var alleles = Enumerable.Repeat(2, e2).Concat(Enumerable.Repeat(3, 2 - e4 - e2)).Concat(Enumerable.Repeat(4, e4)).ToList();
        return $"E{alleles[0]}/E{alleles[1]}";
    }

    private static bool Readable(string? genotype, char a, char b) => genotype is { Length: 2 } && genotype.All(c => c == a || c == b);
}
