using System.ComponentModel.DataAnnotations;
using System.Text;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Health.Contracts;
using LifeOS.Domain.Health;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Health;

public sealed record GenotypeSourceRequest(Guid DocumentId, Guid FileId);

/// <param name="Rsid">"rs" followed by digits.</param>
/// <param name="WatchAllele">A, C, G or T on the "+" strand; none when omitted.</param>
/// <param name="MarkerIds">Markers of the same account, linked by hand.</param>
public sealed record GeneticVariantRequest(
    [property: Required, StringLength(20)] string Rsid,
    [property: StringLength(40)] string? Gene,
    [property: StringLength(100)] string? Name,
    [property: StringLength(60)] string? Group,
    [property: StringLength(1)] string? WatchAllele,
    IReadOnlyList<Guid>? MarkerIds,
    [property: StringLength(GeneticVariant.MaxTextLength)] string? About = null,
    [property: StringLength(GeneticVariant.MaxTextLength)] string? Means = null,
    [property: StringLength(GeneticVariant.MaxTextLength)] string? Todo = null);

public sealed record GenotypeLookupRequest([property: Required] IReadOnlyList<string> Rsids);

public static class GenotypeEndpoints
{
    public static IEndpointRouteBuilder MapGenotypeEndpoints(this IEndpointRouteBuilder app)
    {
        var genotype = app.MapGroup("/api/health/genotype").RequireAuthorization().WithTags("Santé").AddRequestValidation();
        genotype.MapGet("/", async (HouseholdContext household, GenotypeLibrary library, CancellationToken ct) =>
            Results.Ok(await library.GetAsync(household, ct))).Produces<GenotypeDto>();
        genotype.MapPut("/source", async (GenotypeSourceRequest request, HouseholdContext household, GenotypeLibrary library, CancellationToken ct) =>
            Results.Ok(await library.SetSourceAsync(household, request, ct))).Produces<GenotypeDto>().ProducesValidationProblem();
        genotype.MapPost("/reread", async (HouseholdContext household, GenotypeLibrary library, CancellationToken ct) =>
            Results.Ok(await library.RereadAsync(household, ct))).Produces<GenotypeDto>().ProducesValidationProblem();
        genotype.MapPost("/lookup", async (GenotypeLookupRequest request, HouseholdContext household, GenotypeLibrary library, CancellationToken ct) =>
            Results.Ok(await library.LookupAsync(household, request.Rsids, ct))).Produces<List<GenotypeLookupDto>>().ProducesValidationProblem();
        genotype.MapPost("/variants", async (GeneticVariantRequest request, HouseholdContext household, GenotypeLibrary library, CancellationToken ct) =>
            Results.Ok((await library.CreateAsync(household, [request], ct))[0]))
            .Produces<GeneticVariantDto>().ProducesValidationProblem();
        genotype.MapPut("/variants/{id:guid}", async (Guid id, GeneticVariantRequest request, HouseholdContext household, GenotypeLibrary library, CancellationToken ct) =>
            await library.UpdateAsync(household, id, request, ct) is { } variant ? Results.Ok(variant) : Results.NotFound())
            .Produces<GeneticVariantDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        genotype.MapDelete("/variants/{id:guid}", async (Guid id, HouseholdContext household, GenotypeLibrary library, CancellationToken ct) =>
            await library.RemoveAsync(household, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}

/// <summary>
/// The caller's followed genetic variants and genotype file (ADR 0026), shared by the endpoints and the
/// assistant tools. The API reads the genotype file only for the asked rsIDs and interprets nothing.
/// </summary>
public sealed class GenotypeLibrary(LifeOSDbContext db, HealthOwners owners, HealthDocumentLibrary documents, MarkerCatalogData catalog, TimeProvider clock)
{
    public const int MaxLookup = 500;
    public const int MaxVariants = 300;

    public async Task<GenotypeDto> GetAsync(HouseholdContext household, CancellationToken ct)
    {
        var variants = await MyVariants(household).ToListAsync(ct);
        var source = await MySource(household).SingleOrDefaultAsync(ct);
        GenotypeSourceDto? sourceDto = null;
        if (source is not null && await documents.GetAsync(household, source.DocumentId, ct) is { } doc && doc.Files.SingleOrDefault(f => f.Id == source.FileId) is { } file)
            sourceDto = new GenotypeSourceDto(doc.Id, file.Id, doc.Title, file.OriginalName, file.Size, source.ChosenAt);
        var a = variants.SingleOrDefault(v => v.Rsid == ApoE.Rs429358)?.Genotype;
        var b = variants.SingleOrDefault(v => v.Rsid == ApoE.Rs7412)?.Genotype;
        return new GenotypeDto(sourceDto,
            variants.OrderBy(v => v.Group, StringComparer.CurrentCultureIgnoreCase).ThenBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase).Select(GeneticVariantDto.From).ToList(),
            variants.Select(v => v.Group).Where(g => g.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToList(),
            new ApoEDto(ApoE.From(a, b), a, b));
    }

    /// <summary>Chooses the genotype file (a text file of one of the caller's documents) and reads every followed variant in it.</summary>
    public async Task<GenotypeDto> SetSourceAsync(HouseholdContext household, GenotypeSourceRequest r, CancellationToken ct)
    {
        var doc = await documents.GetAsync(household, r.DocumentId, ct) ?? throw new ArgumentException("Document introuvable.");
        var file = doc.Files.SingleOrDefault(f => f.Id == r.FileId) ?? throw new ArgumentException("Fichier introuvable dans ce document.");
        if (file.ContentType != "text/plain") throw new ArgumentException("Le fichier de génotype est l'export brut en .txt.");
        var source = await MySource(household).SingleOrDefaultAsync(ct);
        if (source is null)
        {
            var owner = await owners.ResolveAsync(household, ct);
            db.GenotypeSources.Add(GenotypeSource.Create(owner.HouseholdId, owner.UserId, owner.ProfileId, doc.Id, file.Id, clock.GetUtcNow()));
        }
        else source.Point(doc.Id, file.Id, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await RereadAsync(household, ct);
    }

    /// <summary>Reads every followed variant again in the genotype file.</summary>
    public async Task<GenotypeDto> RereadAsync(HouseholdContext household, CancellationToken ct)
    {
        var variants = await MyVariants(household).ToListAsync(ct);
        await ReadIntoAsync(household, variants, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(household, ct);
    }

    /// <summary>The genotypes of the asked rsIDs in the genotype file, without saving anything (to propose variants).</summary>
    public async Task<List<GenotypeLookupDto>> LookupAsync(HouseholdContext household, IReadOnlyList<string> rsids, CancellationToken ct)
    {
        if (rsids.Count == 0 || rsids.Count > MaxLookup) throw new ArgumentException($"De 1 à {MaxLookup} rsID.");
        var ids = rsids.Select(r => GeneticVariant.NormalizeRsid(r) ?? throw new ArgumentException($"rsID invalide : « {r} ».")).Distinct().ToList();
        var found = await FindAsync(household, ids.ToHashSet(), ct);
        return ids.Select(id => new GenotypeLookupDto(id, found.GetValueOrDefault(id))).ToList();
    }

    /// <summary>Follows one or several variants and reads them in the genotype file when there is one.</summary>
    public async Task<List<GeneticVariantDto>> CreateAsync(HouseholdContext household, IReadOnlyList<GeneticVariantRequest> requests, CancellationToken ct)
    {
        if (requests.Count == 0) throw new ArgumentException("Aucun variant.");
        var owner = await owners.ResolveAsync(household, ct);
        var existing = await MyVariants(household).Select(v => v.Rsid).ToListAsync(ct);
        if (existing.Count + requests.Count > MaxVariants) throw new ArgumentException($"{MaxVariants} variants suivis au plus.");
        var markers = await MarkerIdsAsync(household, ct);
        var created = requests.Select(r =>
        {
            var variant = GeneticVariant.Create(owner.HouseholdId, owner.UserId, owner.ProfileId, r.Rsid, r.Gene, r.Name, r.Group, r.WatchAllele, Markers(r, markers));
            variant.Describe(r.About, r.Means, r.Todo);
            return variant;
        }).ToList();
        var duplicate = created.Select(v => v.Rsid).GroupBy(x => x).FirstOrDefault(g => g.Count() > 1)?.Key ?? created.Select(v => v.Rsid).FirstOrDefault(existing.Contains);
        if (duplicate is not null) throw new ArgumentException($"{duplicate} est déjà suivi.");
        if (await MySource(household).AnyAsync(ct)) await ReadIntoAsync(household, created, ct);
        db.GeneticVariants.AddRange(created);
        await db.SaveChangesAsync(ct);
        return created.Select(GeneticVariantDto.From).ToList();
    }

    public async Task<GeneticVariantDto?> UpdateAsync(HouseholdContext household, Guid id, GeneticVariantRequest r, CancellationToken ct)
    {
        var variant = await MyVariants(household).SingleOrDefaultAsync(v => v.Id == id, ct);
        if (variant is null) return null;
        var rsid = variant.Rsid;
        variant.Update(r.Rsid, r.Gene, r.Name, r.Group, r.WatchAllele, Markers(r, await MarkerIdsAsync(household, ct)));
        variant.Describe(r.About, r.Means, r.Todo);
        if (variant.Rsid != rsid)
        {
            if (await MyVariants(household).AnyAsync(v => v.Id != id && v.Rsid == variant.Rsid, ct)) throw new ArgumentException($"{variant.Rsid} est déjà suivi.");
            if (await MySource(household).AnyAsync(ct)) await ReadIntoAsync(household, [variant], ct);
        }
        await db.SaveChangesAsync(ct);
        return GeneticVariantDto.From(variant);
    }

    public async Task<bool> RemoveAsync(HouseholdContext household, Guid id, CancellationToken ct)
    {
        var variant = await MyVariants(household).SingleOrDefaultAsync(v => v.Id == id, ct);
        if (variant is null) return false;
        db.GeneticVariants.Remove(variant);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task ReadIntoAsync(HouseholdContext household, IReadOnlyList<GeneticVariant> variants, CancellationToken ct)
    {
        if (variants.Count == 0) return;
        var found = await FindAsync(household, variants.Select(v => v.Rsid).ToHashSet(), ct);
        var now = clock.GetUtcNow();
        foreach (var v in variants) v.RecordReading(found.GetValueOrDefault(v.Rsid), now);
    }

    private async Task<IReadOnlyDictionary<string, string>> FindAsync(HouseholdContext household, IReadOnlySet<string> rsids, CancellationToken ct)
    {
        var source = await MySource(household).SingleOrDefaultAsync(ct)
            ?? throw new ArgumentException("Choisis d'abord ton fichier de génotype (un .txt de tes documents de santé).");
        var file = await documents.FileAsync(household, source.DocumentId, source.FileId, ct)
            ?? throw new ArgumentException("Le fichier de génotype n'existe plus : choisis-en un autre.");
        using var reader = new StreamReader(new MemoryStream(file.Bytes), Encoding.UTF8);
        return GenotypeFile.Find(reader, rsids);
    }

    private static IEnumerable<Guid> Markers(GeneticVariantRequest r, IReadOnlySet<Guid> mine) =>
        (r.MarkerIds ?? []).Select(m => mine.Contains(m) ? m : throw new ArgumentException("Marqueur introuvable dans ta liste."));

    /// <summary>The account's own markers and the catalogue's entries (their stable ids for the account, ADR 0033).</summary>
    private async Task<IReadOnlySet<Guid>> MarkerIdsAsync(HouseholdContext household, CancellationToken ct)
    {
        var own = await db.Markers.Where(m => m.HouseholdId == household.HouseholdId && m.OwnerUserId == household.UserId).Select(m => m.Id).ToListAsync(ct);
        return own.Concat(catalog.All.Select(e => MarkerCatalogRules.FollowId(household.UserId, e.Key))).ToHashSet();
    }

    private IQueryable<GeneticVariant> MyVariants(HouseholdContext household) =>
        db.GeneticVariants.Where(v => v.HouseholdId == household.HouseholdId && v.OwnerUserId == household.UserId);

    private IQueryable<GenotypeSource> MySource(HouseholdContext household) =>
        db.GenotypeSources.Where(s => s.HouseholdId == household.HouseholdId && s.OwnerUserId == household.UserId);
}
