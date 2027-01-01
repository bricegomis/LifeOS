using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Tasks;
using LifeOS.Application.Tasks.Contracts;
using LifeOS.Domain.Tasks;
using LifeOS.Infrastructure.Persistence;
using LifeOS.Infrastructure.Tasks.Cards;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Tasks;

/// <param name="Id">The item it was, so that it keeps its tick; none for a new one.</param>
public sealed record BagItemRequest([property: Required, StringLength(BagItem.MaxLabelLength)] string Label, bool Optional = false, Guid? Id = null);

/// <param name="Items">The whole list, in order; the optional items are always shown after the others.</param>
public sealed record BagRequest([property: Required, StringLength(Bag.MaxNameLength)] string Name, [property: Required] string Icon,
    [property: Required] string Color, [property: Required, MaxLength(Bag.MaxItems)] IReadOnlyList<BagItemRequest> Items);

public sealed record BagItemPackedRequest(bool Packed);

/// <param name="BagIds">The bags to print, in order.</param>
/// <param name="BlankCards">Cards to fill by hand, added at the end.</param>
public sealed record BagCardsRequest([property: Required, MaxLength(BagLibrary.MaxPrintedBags)] IReadOnlyList<Guid> BagIds,
    [property: Range(0, BagLibrary.MaxBlankCards)] int BlankCards = 0);

public static class BagsEndpoints
{
    public static IEndpointRouteBuilder MapBagsEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/tasks").RequireAuthorization().WithTags("Tâches").AddRequestValidation();
        g.MapGet("/bags", async (bool? archived, HouseholdContext household, BagLibrary bags, CancellationToken ct) =>
            Results.Ok(await bags.ListAsync(household.HouseholdId, archived ?? false, ct)))
            .Produces<List<BagDto>>();
        g.MapGet("/bags/{id:guid}", async (Guid id, HouseholdContext household, BagLibrary bags, CancellationToken ct) =>
            Found(await bags.GetAsync(household.HouseholdId, id, ct)))
            .Produces<BagDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/bags", async (BagRequest request, HouseholdContext household, BagLibrary bags, CancellationToken ct) =>
        {
            var bag = await bags.CreateAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/tasks/bags/{bag.Id}", bag);
        }).Produces<BagDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        g.MapPut("/bags/{id:guid}", async (Guid id, BagRequest request, HouseholdContext household, BagLibrary bags, CancellationToken ct) =>
            Found(await bags.UpdateAsync(household.HouseholdId, id, request, ct)))
            .Produces<BagDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/bags/{id:guid}/duplicate", async (Guid id, HouseholdContext household, BagLibrary bags, CancellationToken ct) =>
            Found(await bags.DuplicateAsync(household.HouseholdId, id, ct)))
            .Produces<BagDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/bags/{id:guid}/archive", async (Guid id, HouseholdContext household, BagLibrary bags, CancellationToken ct) =>
            Found(await bags.ArchiveAsync(household.HouseholdId, id, ct)))
            .Produces<BagDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/bags/{id:guid}/restore", async (Guid id, HouseholdContext household, BagLibrary bags, CancellationToken ct) =>
            Found(await bags.RestoreAsync(household.HouseholdId, id, ct)))
            .Produces<BagDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/bags/{id:guid}/reset", async (Guid id, HouseholdContext household, BagLibrary bags, CancellationToken ct) =>
            Found(await bags.ResetAsync(household.HouseholdId, id, ct)))
            .Produces<BagDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/bags/{id:guid}/items/{itemId:guid}/packed", async (Guid id, Guid itemId, BagItemPackedRequest request,
            HouseholdContext household, BagLibrary bags, CancellationToken ct) =>
            Found(await bags.UpdateItemAsync(household.HouseholdId, id, itemId, null, null, null, request.Packed, ct)))
            .Produces<BagDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/bag-cards", async (BagCardsRequest request, HouseholdContext household, BagLibrary bags, CancellationToken ct) =>
            Results.File(await bags.PrintAsync(household.HouseholdId, request, ct), "application/pdf"))
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf").ProducesValidationProblem();
        return app;
    }

    private static IResult Found(BagDto? bag) => bag is null ? Results.NotFound() : Results.Ok(bag);
}

/// <summary>
/// The household's « Prêt à partir » bags (ADR 0051), shared by the endpoints and the assistant tools; rules in
/// <see cref="Bag"/>. A null result means "not in this household".
/// </summary>
public sealed class BagLibrary(LifeOSDbContext db, TimeProvider clock)
{
    public const int MaxPrintedBags = 50;
    public const int MaxBlankCards = 20;

    public async Task<List<BagDto>> ListAsync(Guid householdId, bool archived, CancellationToken ct) =>
        [.. (await db.Bags.AsNoTracking().Where(b => b.HouseholdId == householdId && (b.ArchivedAt != null) == archived).ToListAsync(ct))
            .OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(b => b.Id).Select(Dto)];

    public async Task<BagDto?> GetAsync(Guid householdId, Guid id, CancellationToken ct) =>
        await FindAsync(householdId, id, ct) is { } bag ? Dto(bag) : null;

    public async Task<BagDto> CreateAsync(Guid householdId, BagRequest r, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var bag = Bag.Create(householdId, r.Name, r.Icon, r.Color, now);
        bag.ReplaceItems(Items(r), now);
        db.Bags.Add(bag);
        await db.SaveChangesAsync(ct);
        return Dto(bag);
    }

    public Task<BagDto?> UpdateAsync(Guid householdId, Guid id, BagRequest r, CancellationToken ct) => ChangeAsync(householdId, id, bag =>
    {
        var now = clock.GetUtcNow();
        bag.Update(r.Name, r.Icon, r.Color, now);
        bag.ReplaceItems(Items(r), now);
    }, ct);

    /// <summary>Changes only what is given.</summary>
    public Task<BagDto?> DescribeAsync(Guid householdId, Guid id, string? name, string? icon, string? color, CancellationToken ct) =>
        ChangeAsync(householdId, id, bag => bag.Update(name ?? bag.Name, icon ?? bag.Icon, color ?? bag.Color, clock.GetUtcNow()), ct);

    public async Task<BagDto?> DuplicateAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        if (await FindAsync(householdId, id, ct) is not { } bag) return null;
        var copy = bag.Duplicate(clock.GetUtcNow());
        db.Bags.Add(copy);
        await db.SaveChangesAsync(ct);
        return Dto(copy);
    }

    public Task<BagDto?> ArchiveAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, bag => bag.Archive(clock.GetUtcNow()), ct);

    public Task<BagDto?> RestoreAsync(Guid householdId, Guid id, CancellationToken ct) => ChangeAsync(householdId, id, bag => bag.Restore(), ct);

    public Task<BagDto?> ResetAsync(Guid householdId, Guid id, CancellationToken ct) => ChangeAsync(householdId, id, bag => bag.Reset(), ct);

    public Task<BagDto?> AddItemAsync(Guid householdId, Guid id, string label, bool optional, int? position, CancellationToken ct) =>
        ChangeAsync(householdId, id, bag => bag.AddItem(label, optional, position, clock.GetUtcNow()), ct);

    /// <summary>Changes only what is given; ticking alone is not a change of the list.</summary>
    public Task<BagDto?> UpdateItemAsync(Guid householdId, Guid id, Guid itemId, string? label, bool? optional, int? position, bool? packed,
        CancellationToken ct) => ChangeAsync(householdId, id, bag =>
    {
        if (label is not null || optional is not null || position is not null) bag.UpdateItem(itemId, label, optional, position, clock.GetUtcNow());
        if (packed is { } inBag) bag.SetPacked(itemId, inBag);
    }, ct);

    public Task<BagDto?> RemoveItemAsync(Guid householdId, Guid id, Guid itemId, CancellationToken ct) =>
        ChangeAsync(householdId, id, bag => bag.RemoveItem(itemId, clock.GetUtcNow()), ct);

    /// <summary>The cards of the chosen bags as they are now, in a PDF; they count as printed from then on.</summary>
    public async Task<byte[]> PrintAsync(Guid householdId, BagCardsRequest r, CancellationToken ct)
    {
        var ids = r.BagIds.Distinct().ToList();
        if (ids.Count == 0 && r.BlankCards == 0) throw new ArgumentException("Choisis au moins un sac ou une fiche vierge.");
        var found = await db.Bags.Where(b => b.HouseholdId == householdId && b.ArchivedAt == null && ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        if (found.Count != ids.Count) throw new ArgumentException("Sac introuvable ou archivé dans ton foyer.");
        var bags = ids.Select(id => found[id]).ToList();
        var pdf = BagCardsPdf.Render(bags.Select(Content), r.BlankCards);
        foreach (var bag in bags) bag.MarkPrinted(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return pdf;
    }

    private static BagDto Dto(Bag bag) => BagDto.From(bag, BagCardsPdf.CountCards(Content(bag)));

    private static BagCardContent Content(Bag bag) => new(bag.Name, bag.Icon, bag.Color,
        [.. bag.OrderedItems.Where(i => !i.IsOptional).Select(i => i.Label)], [.. bag.OrderedItems.Where(i => i.IsOptional).Select(i => i.Label)]);

    private static List<(Guid?, string, bool)> Items(BagRequest r) => [.. r.Items.Select(i => (i.Id, i.Label, i.Optional))];

    private async Task<BagDto?> ChangeAsync(Guid householdId, Guid id, Action<Bag> change, CancellationToken ct)
    {
        if (await FindAsync(householdId, id, ct) is not { } bag) return null;
        change(bag);
        await db.SaveChangesAsync(ct);
        return Dto(bag);
    }

    private Task<Bag?> FindAsync(Guid householdId, Guid id, CancellationToken ct) =>
        db.Bags.SingleOrDefaultAsync(b => b.Id == id && b.HouseholdId == householdId, ct);
}
