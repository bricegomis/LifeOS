using LifeOS.Domain.Health;

namespace LifeOS.Application.Health.Contracts;

/// <param name="Genotype">As written in the file; null when not read or not found.</param>
/// <param name="Status">unread, not_found, no_call or found.</param>
/// <param name="Copies">Copies of the watched allele (0, 1 or 2); null without a watched allele or a readable genotype.</param>
/// <param name="MarkerIds">Markers linked by hand.</param>
public sealed record GeneticVariantDto(Guid Id, string Rsid, string Gene, string Name, string Group, string? WatchAllele, string? Genotype, string Status,
    int? Copies, DateTimeOffset? ReadAt, string? About, string? Means, string? Todo, IReadOnlyList<Guid> MarkerIds)
{
    public static GeneticVariantDto From(GeneticVariant v) =>
        new(v.Id, v.Rsid, v.Gene, v.Name, v.Group, v.WatchAllele, v.Genotype, v.Status, v.Copies, v.ReadAt, v.About, v.Means, v.Todo, v.MarkerIds);
}

/// <summary>The genotype file: a text file of one of the owner's health documents.</summary>
public sealed record GenotypeSourceDto(Guid DocumentId, Guid FileId, string DocumentTitle, string? FileName, long Size, DateTimeOffset ChosenAt);

/// <param name="Label">"E3/E3"…; null when indeterminate.</param>
/// <param name="Rs429358">Genotype read; null when not followed, not read or not found.</param>
public sealed record ApoEDto(string? Label, string? Rs429358, string? Rs7412);

/// <param name="Groups">Every group name used by the variants.</param>
public sealed record GenotypeDto(GenotypeSourceDto? Source, IReadOnlyList<GeneticVariantDto> Variants, IReadOnlyList<string> Groups, ApoEDto ApoE);

/// <param name="Genotype">Null when the file does not have this rsID.</param>
public sealed record GenotypeLookupDto(string Rsid, string? Genotype);
