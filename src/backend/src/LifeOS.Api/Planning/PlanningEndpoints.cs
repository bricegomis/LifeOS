using LifeOS.Application.Food.Contracts;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Planning.Contracts;

namespace LifeOS.Api.Planning;

public static class PlanningModule
{
    /// <summary>
    /// Management code shared by the planner endpoints and the assistant tools (ADR 0035), and the published read contract
    /// whose port is computed by <see cref="SessionPlanLibrary"/>.
    /// </summary>
    public static IServiceCollection AddPlanningLibraries(this IServiceCollection services) =>
        services.AddScoped<MealPlanLibrary>().AddScoped<SessionPlanLibrary>().AddScoped<WorkdayLibrary>().AddScoped<WeekReviewLibrary>().AddScoped<PlannedTaskLibrary>()
            .AddScoped<IPlanningReadData, PlanningReadData>().AddScoped<PlanningReadContract>()
            .AddScoped<CalendarFeedLibrary>()
            .AddScoped<OutlookSyncLibrary>().AddSingleton<OutlookTokenCache>().AddSingleton<OutlookSyncSignal>()
            .AddHostedService<OutlookSyncWorker>();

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
        meals.MapPost("/{id:guid}/skipped", async (Guid id, MealSkippedRequest request, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Found(await library.MarkSkippedAsync(household.HouseholdId, id, request.Skipped, ct)))
            .Produces<PlannedMealDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        meals.MapPost("/{id:guid}/refuse", async (Guid id, MealRefuseRequest request, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Found(await library.RefuseMealAsync(household.HouseholdId, id, request.Reason, ct)))
            .Produces<PlannedMealDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Prices of a meal being edited (ADR 0047): nothing is saved
        app.MapGroup("/api/planning/meal-prices").RequireAuthorization().WithTags("Semainier").AddRequestValidation().MapPost("/", async (MealPricesRequest request, HouseholdContext household, MealPlanLibrary library, CancellationToken ct) =>
            Results.Ok(await library.PricesAsync(household.HouseholdId, request, ct)))
            .Produces<List<MealElementCostDto>>().ProducesValidationProblem();

        // Sport sessions of the planner (ADR 0036)
        var sessions = app.MapGroup("/api/planning/sessions").RequireAuthorization().WithTags("Semainier").AddRequestValidation();
        sessions.MapGet("/", async (DateOnly from, DateOnly to, bool? decided, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
            Results.Ok(await library.ListAsync(household.HouseholdId, from, to, decided == true, ct)))
            .Produces<List<PlannedSessionDto>>().ProducesValidationProblem();
        sessions.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
            Found(await library.GetAsync(household.HouseholdId, id, ct)))
            .Produces<PlannedSessionDto>().ProducesProblem(StatusCodes.Status404NotFound);
        sessions.MapPost("/", async (PlannedSessionRequest request, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
        {
            var session = await library.CreateAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/planning/sessions/{session.Id}", session);
        }).Produces<PlannedSessionDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        sessions.MapPut("/{id:guid}", async (Guid id, PlannedSessionRequest request, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
            Found(await library.UpdateAsync(household.HouseholdId, id, request, ct)))
            .Produces<PlannedSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        sessions.MapPost("/{id:guid}/move", async (Guid id, SessionMoveRequest request, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
            Found(await library.MoveAsync(household.HouseholdId, id, request, ct)))
            .Produces<PlannedSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        sessions.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
            await library.DeleteAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        sessions.MapPost("/{id:guid}/accept", async (Guid id, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
            Found(await library.AcceptAsync(household.HouseholdId, id, ct)))
            .Produces<PlannedSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        sessions.MapPost("/{id:guid}/refuse", async (Guid id, SessionRefuseRequest request, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
            Found(await library.RefuseAsync(household.HouseholdId, id, request.Reason, ct)))
            .Produces<PlannedSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        sessions.MapPost("/{id:guid}/done", async (Guid id, SessionDoneRequest request, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
            Found(await library.MarkDoneAsync(household.HouseholdId, id, request, ct)))
            .Produces<PlannedSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        sessions.MapPost("/{id:guid}/not-done", async (Guid id, SessionNotDoneRequest request, HouseholdContext household, SessionPlanLibrary library,
                CancellationToken ct) =>
            Found(await library.MarkNotDoneAsync(household.HouseholdId, id, request.Reason, ct)))
            .Produces<PlannedSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        sessions.MapDelete("/{id:guid}/outcome", async (Guid id, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
            Found(await library.ClearOutcomeAsync(household.HouseholdId, id, ct)))
            .Produces<PlannedSessionDto>().ProducesProblem(StatusCodes.Status404NotFound);
        // Tasks of the planner (ADR 0050): read here, ticked, moved and edited through the Tasks endpoints
        app.MapGroup("/api/planning/tasks").RequireAuthorization().WithTags("Semainier").MapGet("/", async (DateOnly from, DateOnly to,
                HouseholdContext household, PlannedTaskLibrary library, CancellationToken ct) =>
            Results.Ok(await library.ListAsync(household.HouseholdId, from, to, ct)))
            .Produces<List<PlannedTaskDto>>().ProducesValidationProblem();

        // The week's review (ADR 0048): figures computed on read, the account's note and Claude's comment
        var reviews = app.MapGroup("/api/planning/reviews").RequireAuthorization().WithTags("Semainier").AddRequestValidation();
        reviews.MapGet("/{monday}", async (DateOnly monday, HouseholdContext household, WeekReviewLibrary library, CancellationToken ct) =>
            Results.Ok(await library.GetAsync(household, monday, ct)))
            .Produces<WeekReviewDto>().ProducesValidationProblem();
        reviews.MapPut("/{monday}/note", async (DateOnly monday, WeekNoteRequest request, HouseholdContext household, WeekReviewLibrary library,
                CancellationToken ct) =>
            Results.Ok(await library.SetNoteAsync(household, monday, request.Note, ct)))
            .Produces<WeekReviewDto>().ProducesValidationProblem();
        app.MapGet("/api/planning/sport-weeks/{day}", async (DateOnly day, HouseholdContext household, SessionPlanLibrary library, CancellationToken ct) =>
            Results.Ok(await library.WeekAsync(household.HouseholdId, day, ct)))
            .RequireAuthorization().WithTags("Semainier").Produces<PlannerSportWeekDto>().ProducesValidationProblem();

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

        // Workdays (ADR 0039): where each profile works on a day
        var workdays = app.MapGroup("/api/planning/workdays").RequireAuthorization().WithTags("Semainier").AddRequestValidation();
        workdays.MapGet("/", async (DateOnly from, DateOnly to, Guid? profileId, HouseholdContext household, WorkdayLibrary library, CancellationToken ct) =>
            Results.Ok(await library.ListAsync(household.HouseholdId, from, to, profileId, ct)))
            .Produces<List<WorkdayDto>>().ProducesValidationProblem();
        workdays.MapPut("/", async (WorkdayRequest request, HouseholdContext household, WorkdayLibrary library, CancellationToken ct) =>
            Results.Ok(await library.SetAsync(household.HouseholdId, request, ct)))
            .Produces<WorkdayDto>().ProducesValidationProblem();
        workdays.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, WorkdayLibrary library, CancellationToken ct) =>
            await library.DeleteAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        // The calendar feed (ADR 0037): managed by the signed-in household, read anonymously by Outlook with its secret token.
        var feeds = app.MapGroup("/api/planning/calendar-feeds").WithTags("Semainier");
        feeds.MapGet("/", async (HouseholdContext household, CalendarFeedLibrary library, CancellationToken ct) =>
            await library.GetAsync(household.HouseholdId, ct) is { } feed ? Results.Ok(new List<CalendarFeedDto> { feed }) : Results.Ok(new List<CalendarFeedDto>()))
            .RequireAuthorization().Produces<List<CalendarFeedDto>>();
        feeds.MapPost("/", async (HouseholdContext household, CalendarFeedLibrary library, CancellationToken ct) =>
            Results.Ok(await library.RenewAsync(household.HouseholdId, ct)))
            .RequireAuthorization().Produces<CalendarFeedDto>();
        feeds.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, CalendarFeedLibrary library, CancellationToken ct) =>
            await library.DisableAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .RequireAuthorization().Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        feeds.MapGet("/{token}", async (string token, CalendarFeedLibrary library, CancellationToken ct) =>
            await library.CalendarAsync(token, ct) is { } calendar
                ? Results.Text(calendar, "text/calendar; charset=utf-8")
                : Results.NotFound())
            .AllowAnonymous().Produces<string>(contentType: "text/calendar").Produces(StatusCodes.Status404NotFound);

        // The planner written to an Outlook.com calendar (ADR 0038): one connection per household, signed in with a device code.
        var outlook = app.MapGroup("/api/planning/outlook-connection").RequireAuthorization().WithTags("Semainier");
        outlook.MapGet("/", async (HouseholdContext household, OutlookSyncLibrary library, CancellationToken ct) =>
            Results.Ok(await library.GetAsync(household.HouseholdId, ct))).Produces<OutlookConnectionDto>();
        outlook.MapDelete("/", async (HouseholdContext household, OutlookSyncLibrary library, CancellationToken ct) =>
            await library.DisconnectAsync(household.HouseholdId, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        outlook.MapPost("/sign-in", async (HouseholdContext household, OutlookSyncLibrary library, CancellationToken ct) =>
            Results.Ok(await library.StartSignInAsync(household.HouseholdId, ct)))
            .Produces<OutlookConnectionDto>().ProducesProblem(StatusCodes.Status400BadRequest);
        outlook.MapPost("/sign-in/poll", async (HouseholdContext household, OutlookSyncLibrary library, CancellationToken ct) =>
            Results.Ok(await library.PollSignInAsync(household.HouseholdId, ct))).Produces<OutlookConnectionDto>();
        outlook.MapDelete("/sign-in", async (HouseholdContext household, OutlookSyncLibrary library, CancellationToken ct) =>
            await library.CancelSignInAsync(household.HouseholdId, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }

    private static IResult Found<T>(T? value) where T : class => value is null ? Results.NotFound() : Results.Ok(value);
}
