using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Sports;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Sports;

/// <param name="Kind">template, sport, sessions or volume.</param>
/// <param name="Unit">For volume goals: kcal, km or hours.</param>
/// <param name="MemberProfileId">The main profile when omitted. Ignored on update.</param>
/// <param name="Sport">Required for a sport goal; optional for a volume goal, which then counts that sport only.</param>
/// <param name="ExcludedSports">Sports left out of a global goal (sessions or volume), e.g. walking.</param>
/// <param name="GrowthPercent">Volume goals: weekly growth in percent (0 &lt; g ≤ 20); null or 0 for a fixed target.</param>
/// <param name="GrowthFrom">A day of the week whose target is <paramref name="Target"/>; the current week when omitted.</param>
public sealed record WeeklyGoalRequest(
    Guid? MemberProfileId,
    [property: Required] string Kind,
    Guid? TemplateId,
    string? Sport,
    string? Unit,
    [property: Range(0.01, 100000)] decimal Target,
    IReadOnlyList<string>? ExcludedSports = null,
    [property: Range(0, 20)] decimal? GrowthPercent = null,
    DateOnly? GrowthFrom = null);

public sealed record SportGuidelinesRequest(Guid? MemberProfileId, [property: StringLength(SportGuidelines.MaxTextLength)] string? Text);

/// <param name="UpdatedBy">user or assistant; null when never written.</param>
public sealed record SportGuidelinesDto(Guid MemberProfileId, string Text, string? UpdatedBy, DateTimeOffset? UpdatedAt);

public static class WeeklyGoalsEndpoints
{
    public static IEndpointRouteBuilder MapWeeklyGoalsEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sport/goals").RequireAuthorization().WithTags("Sport").AddRequestValidation();
        g.MapGet("/", async (Guid? profileId, HouseholdContext household, WeeklyGoalLibrary goals, CancellationToken ct) =>
            Results.Ok(await goals.ListActiveAsync(household.HouseholdId, profileId, ct))).Produces<List<WeeklyGoalDto>>();
        g.MapPost("/", async (WeeklyGoalRequest request, HouseholdContext household, WeeklyGoalLibrary goals, CancellationToken ct) =>
        {
            var goal = await goals.CreateAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/sport/goals/{goal.Id}", goal);
        }).Produces<WeeklyGoalDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        g.MapPut("/{id:guid}", async (Guid id, WeeklyGoalRequest request, HouseholdContext household, WeeklyGoalLibrary goals, CancellationToken ct) =>
            await goals.ChangeAsync(household.HouseholdId, id, request, ct) is { } goal ? Results.Ok(goal) : Results.NotFound())
            .Produces<WeeklyGoalDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, WeeklyGoalLibrary goals, CancellationToken ct) =>
            await goals.StopAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        var rules = app.MapGroup("/api/sport/guidelines").RequireAuthorization().WithTags("Sport").AddRequestValidation();
        rules.MapGet("/", async (Guid? profileId, HouseholdContext household, SportGuidelinesLibrary guidelines, CancellationToken ct) =>
            Results.Ok(await guidelines.GetAsync(household.HouseholdId, profileId, ct))).Produces<SportGuidelinesDto>();
        rules.MapPut("/", async (SportGuidelinesRequest request, HouseholdContext household, SportGuidelinesLibrary guidelines, CancellationToken ct) =>
            Results.Ok(await guidelines.WriteAsync(household.HouseholdId, request.MemberProfileId, request.Text, SportGuidelines.ByUser, ct)))
            .Produces<SportGuidelinesDto>().ProducesValidationProblem();
        return app;
    }
}

/// <summary>« Consignes pour Claude » of a profile (ADR 0036), written in the app or by Claude.</summary>
public sealed class SportGuidelinesLibrary(LifeOSDbContext db, SportProfiles profiles, TimeProvider clock)
{
    public async Task<SportGuidelinesDto> GetAsync(Guid householdId, Guid? profileId, CancellationToken ct)
    {
        var profile = await profiles.ResolveAsync(householdId, profileId, ct);
        var row = await db.SportGuidelines.AsNoTracking().SingleOrDefaultAsync(g => g.HouseholdId == householdId && g.MemberProfileId == profile, ct);
        return row is null ? new SportGuidelinesDto(profile, "", null, null) : Dto(row);
    }

    public async Task<SportGuidelinesDto> WriteAsync(Guid householdId, Guid? profileId, string? text, string by, CancellationToken ct)
    {
        var profile = await profiles.ResolveAsync(householdId, profileId, ct);
        var now = clock.GetUtcNow();
        var row = await db.SportGuidelines.SingleOrDefaultAsync(g => g.HouseholdId == householdId && g.MemberProfileId == profile, ct);
        if (row is null)
        {
            row = SportGuidelines.Create(householdId, profile, now);
            db.SportGuidelines.Add(row);
        }
        row.Write(text, by, now);
        await db.SaveChangesAsync(ct);
        return Dto(row);
    }

    private static SportGuidelinesDto Dto(SportGuidelines g) => new(g.MemberProfileId, g.Text, g.UpdatedBy, g.UpdatedAt);
}

/// <summary>Weekly goals, shared by the endpoints and the assistant tools; rules in <see cref="WeeklyGoal"/>.</summary>
public sealed class WeeklyGoalLibrary(LifeOSDbContext db, SportProfiles profiles, TimeProvider clock)
{
    public async Task<List<WeeklyGoalDto>> ListActiveAsync(Guid householdId, Guid? profileId, CancellationToken ct)
    {
        var profile = await profiles.ResolveAsync(householdId, profileId, ct);
        var goals = await db.WeeklyGoals.AsNoTracking()
            .Where(g => g.HouseholdId == householdId && g.MemberProfileId == profile && g.ValidUntil == null)
            .OrderBy(g => g.ValidFrom).ToListAsync(ct);
        var names = await TemplateNamesAsync(householdId, ct);
        return goals.Select(g => WeeklyGoalDto.From(g, names)).ToList();
    }

    public async Task<WeeklyGoalDto> CreateAsync(Guid householdId, WeeklyGoalRequest r, CancellationToken ct)
    {
        var profile = await profiles.ResolveAsync(householdId, r.MemberProfileId, ct);
        await CheckTemplateAsync(householdId, r, ct);
        var goal = WeeklyGoal.Create(householdId, profile, Values(r), SportClock.Today(clock));
        db.WeeklyGoals.Add(goal);
        await db.SaveChangesAsync(ct);
        return WeeklyGoalDto.From(goal, await TemplateNamesAsync(householdId, ct));
    }

    /// <summary>Changes a goal from the current week; past weeks keep the previous goal.</summary>
    public async Task<WeeklyGoalDto?> ChangeAsync(Guid householdId, Guid id, WeeklyGoalRequest r, CancellationToken ct)
    {
        var goal = await db.WeeklyGoals.SingleOrDefaultAsync(g => g.Id == id && g.HouseholdId == householdId, ct);
        if (goal is null) return null;
        await CheckTemplateAsync(householdId, r, ct);
        var replacement = goal.ChangeFrom(SportClock.Today(clock), Values(r));
        if (replacement is not null) db.WeeklyGoals.Add(replacement);
        await db.SaveChangesAsync(ct);
        return WeeklyGoalDto.From(replacement ?? goal, await TemplateNamesAsync(householdId, ct));
    }

    /// <summary>Stops a goal after the current week; a goal created this week is simply deleted.</summary>
    public async Task<bool> StopAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var goal = await db.WeeklyGoals.SingleOrDefaultAsync(g => g.Id == id && g.HouseholdId == householdId, ct);
        if (goal is null) return false;
        if (!goal.Stop(SportClock.Today(clock))) db.WeeklyGoals.Remove(goal);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static WeeklyGoalValues Values(WeeklyGoalRequest r) =>
        new(r.Kind, r.TemplateId, r.Sport, r.Unit, r.Target, r.ExcludedSports, r.GrowthPercent, r.GrowthFrom);

    private async Task CheckTemplateAsync(Guid householdId, WeeklyGoalRequest r, CancellationToken ct)
    {
        if (r.Kind == "template" && r.TemplateId is { } id
            && !await db.SportTemplates.AnyAsync(t => t.Id == id && t.HouseholdId == householdId && !t.IsArchived, ct))
            throw new ArgumentException("Séance type introuvable dans ton foyer.");
    }

    private async Task<Dictionary<Guid, string>> TemplateNamesAsync(Guid householdId, CancellationToken ct) =>
        await db.SportTemplates.AsNoTracking().Where(t => t.HouseholdId == householdId).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
}
