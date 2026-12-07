using LifeOS.Api.Households;
using LifeOS.Api.Validation;

namespace LifeOS.Api.Food.Needs;

/// <summary>The food needs page (ADR 0030): HTTP glue over <see cref="FoodNeedsLibrary"/>, shared with the assistant.</summary>
public static class FoodNeedsEndpoints
{
    public static IEndpointRouteBuilder MapFoodNeedsEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/food/needs").RequireAuthorization().WithTags("Besoins alimentaires").AddRequestValidation();

        g.MapGet("/", async (HouseholdContext household, FoodNeedsLibrary needs, CancellationToken ct) =>
            Results.Ok(await needs.ReadAsync(household.HouseholdId, ct))).Produces<FoodNeedsDto>();
        g.MapGet("/foods/{foodId:guid}/trials", async (Guid foodId, HouseholdContext household, FoodNeedsLibrary needs, CancellationToken ct) =>
            await needs.TrialsOfFoodAsync(household.HouseholdId, foodId, ct) is { } trials ? Results.Ok(trials) : Results.NotFound())
            .Produces<List<FoodTrialDto>>().ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPost("/rules", async (NeedRuleCreateRequest request, HouseholdContext household, FoodNeedsLibrary needs, CancellationToken ct) =>
        {
            var rule = await needs.CreateRuleAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/food/needs/rules/{rule.Id}", rule);
        }).Produces<NeedRuleDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        g.MapPut("/rules/{id:guid}", async (Guid id, NeedRuleRequest request, HouseholdContext household, FoodNeedsLibrary needs, CancellationToken ct) =>
            Found(await needs.UpdateRuleAsync(household.HouseholdId, id, request, ct)))
            .Produces<NeedRuleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/rules/{id:guid}", async (Guid id, HouseholdContext household, FoodNeedsLibrary needs, CancellationToken ct) =>
            await needs.DeleteRuleAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/rules/{id:guid}/step", async (Guid id, NeedStepRequest request, HouseholdContext household, FoodNeedsLibrary needs, CancellationToken ct) =>
            Found(await needs.ChangeStepAsync(household.HouseholdId, id, request.Step, ct)))
            .Produces<NeedRuleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/rules/{id:guid}/trials", async (Guid id, NeedTrialRequest request, HouseholdContext household, FoodNeedsLibrary needs, CancellationToken ct) =>
            Found(await needs.AddTrialAsync(household.HouseholdId, id, request, ct)))
            .Produces<NeedRuleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/rules/{id:guid}/trials/{entryId:guid}", async (Guid id, Guid entryId, NeedTrialRequest request, HouseholdContext household,
                FoodNeedsLibrary needs, CancellationToken ct) =>
            Found(await needs.UpdateTrialAsync(household.HouseholdId, id, entryId, request, ct)))
            .Produces<NeedRuleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/rules/{id:guid}/entries/{entryId:guid}", async (Guid id, Guid entryId, HouseholdContext household,
                FoodNeedsLibrary needs, CancellationToken ct) =>
            Found(await needs.RemoveEntryAsync(household.HouseholdId, id, entryId, ct)))
            .Produces<NeedRuleDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPut("/profiles/{profileId:guid}/notes", async (Guid profileId, NeedsTextRequest request, HouseholdContext household,
                FoodNeedsLibrary needs, CancellationToken ct) =>
            await needs.SetProfileNotesAsync(household.HouseholdId, profileId, request.Text, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/habits", async (NeedsTextRequest request, HouseholdContext household, FoodNeedsLibrary needs, CancellationToken ct) =>
        {
            await needs.SetHabitsAsync(household.HouseholdId, request.Text, ct);
            return Results.NoContent();
        }).Produces(StatusCodes.Status204NoContent).ProducesValidationProblem();

        g.MapPost("/equipment", async (KitchenEquipmentRequest request, HouseholdContext household, FoodNeedsLibrary needs, CancellationToken ct) =>
        {
            var equipment = await needs.CreateEquipmentAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/food/needs/equipment/{equipment.Id}", equipment);
        }).Produces<KitchenEquipmentDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        g.MapPut("/equipment/{id:guid}", async (Guid id, KitchenEquipmentRequest request, HouseholdContext household,
                FoodNeedsLibrary needs, CancellationToken ct) =>
            Found(await needs.UpdateEquipmentAsync(household.HouseholdId, id, request, ct)))
            .Produces<KitchenEquipmentDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/equipment/{id:guid}", async (Guid id, HouseholdContext household, FoodNeedsLibrary needs, CancellationToken ct) =>
            await needs.DeleteEquipmentAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }

    private static IResult Found<T>(T? value) where T : class => value is null ? Results.NotFound() : Results.Ok(value);
}
