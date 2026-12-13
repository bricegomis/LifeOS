using LifeOS.Api.Households;
using LifeOS.Api.Validation;

namespace LifeOS.Api.Planning;

public static class PlanningModule
{
    /// <summary>Management code shared by the planner endpoints and the assistant tools (ADR 0035).</summary>
    public static IServiceCollection AddPlanningLibraries(this IServiceCollection services) => services.AddScoped<MealPlanLibrary>();

    public static IEndpointRouteBuilder MapPlanningEndpoints(this IEndpointRouteBuilder app)
    {
        var meals = app.MapGroup("/api/planning/meals").RequireAuthorization().WithTags("Semainier").AddRequestValidation();
        meals.MapGet("/", async (DateOnly from, DateOnly to, bool? decided, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Results.Ok(await library.ListAsync(household.HouseholdId, from, to, decided == true, ct)))
            .Produces<List<PlannedMealDto>>().ProducesValidationProblem();
        meals.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Found(await library.GetAsync(household.HouseholdId, id, ct)))
            .Produces<PlannedMealDto>().ProducesProblem(StatusCodes.Status404NotFound);
        meals.MapPost("/", async (PlannedMealRequest request, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
        {
            var meal = await library.CreateAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/planning/meals/{meal.Id}", meal);
        }).Produces<PlannedMealDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        meals.MapPut("/{id:guid}", async (Guid id, PlannedMealRequest request, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Found(await library.UpdateAsync(household.HouseholdId, id, request, ct)))
            .Produces<PlannedMealDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        meals.MapPost("/{id:guid}/move", async (Guid id, MealMoveRequest request, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Found(await library.MoveAsync(household.HouseholdId, id, request, ct)))
            .Produces<PlannedMealDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        meals.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            await library.DeleteAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        meals.MapPost("/{id:guid}/accept", async (Guid id, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Found(await library.AcceptMealAsync(household.HouseholdId, id, ct)))
            .Produces<PlannedMealDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        meals.MapPost("/{id:guid}/eaten", async (Guid id, MealEatenRequest request, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Found(await library.MarkEatenAsync(household.HouseholdId, id, request.Eaten, ct)))
            .Produces<PlannedMealDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        meals.MapPost("/{id:guid}/refuse", async (Guid id, MealRefuseRequest request, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Found(await library.RefuseMealAsync(household.HouseholdId, id, request.Reason, ct)))
            .Produces<PlannedMealDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        var proposals = app.MapGroup("/api/planning/proposals").RequireAuthorization().WithTags("Semainier").AddRequestValidation();
        proposals.MapGet("/", async (bool? all, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Results.Ok(await library.ListProposalsAsync(household.HouseholdId, all == true, ct)))
            .Produces<List<MealProposalDto>>();
        proposals.MapPost("/", async (MealProposalRequest request, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
        {
            var proposal = await library.ProposeAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/planning/proposals/{proposal.Id}", proposal);
        }).Produces<MealProposalDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        proposals.MapPost("/{id:guid}/accept", async (Guid id, ProposalDecisionRequest request, HouseholdContext household, MealPlanLibrary library,
                CancellationToken ct) =>
            Found(await library.DecideAsync(household.HouseholdId, id, true, request, ct)))
            .Produces<MealProposalDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        proposals.MapPost("/{id:guid}/refuse", async (Guid id, ProposalDecisionRequest request, HouseholdContext household, MealPlanLibrary library,
                CancellationToken ct) =>
            Found(await library.DecideAsync(household.HouseholdId, id, false, request, ct)))
            .Produces<MealProposalDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        var rules = app.MapGroup("/api/planning/rules").RequireAuthorization().WithTags("Semainier").AddRequestValidation();
        rules.MapGet("/", async (HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Results.Ok(await library.RulesAsync(household.HouseholdId, ct))).Produces<PlannerRulesDto>();
        rules.MapPut("/", async (PlannerRulesRequest request, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Results.Ok(await library.WriteRulesAsync(household.HouseholdId, request.Text, ct)))
            .Produces<PlannerRulesDto>().ProducesValidationProblem();
        return app;
    }

    private static IResult Found<T>(T? value) where T : class => value is null ? Results.NotFound() : Results.Ok(value);
}
