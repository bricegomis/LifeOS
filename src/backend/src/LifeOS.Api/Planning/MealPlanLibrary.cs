using System.ComponentModel.DataAnnotations;
using LifeOS.Application.Food.Contracts;
using LifeOS.Application.Planning;
using LifeOS.Domain.Planning;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Planning;

/// <summary>
/// A meal as the app or Claude sends it. The slot is <paramref name="Start"/> (15-min steps, 6:00-21:00) or, without it, the
/// default time of <paramref name="Moment"/> (8:00, 12:30, 18:30); the time decides the moment. Without
/// <paramref name="Nothing"/>, at least one element.
/// </summary>
/// <param name="DurationMinutes">60 by default.</param>
/// <param name="Place">home (default), work or away.</param>
/// <param name="ProfileIds">Profiles present; none = the household's main profile.</param>
public sealed record PlannedMealRequest(
    DateOnly Date,
    string? Moment = null,
    TimeOnly? Start = null,
    [property: Range(15, 900)] int? DurationMinutes = null,
    string? Place = null,
    List<Guid>? ProfileIds = null,
    bool Nothing = false,
    [property: StringLength(PlannedMeal.MaxNothingNoteLength)] string? NothingNote = null,
    [property: StringLength(PlannedMeal.MaxNoteLength)] string? Note = null,
    List<MealElementInput>? Elements = null);

public sealed record MealMoveRequest(DateOnly Date, TimeOnly Start, [property: Range(15, 900)] int DurationMinutes);

public sealed record MealSkippedRequest(bool Skipped);

public sealed record MealRefuseRequest([property: StringLength(PlannedMeal.MaxReasonLength)] string? Reason = null);

/// <param name="MealIds">The proposal's meals to decide.</param>
/// <param name="SessionIds">The proposal's sport sessions to decide (ADR 0036); with no ids at all, every meal and session still waiting.</param>
public sealed record ProposalDecisionRequest(List<Guid>? MealIds = null,
    [property: StringLength(PlannedMeal.MaxReasonLength)] string? Reason = null, List<Guid>? SessionIds = null);

/// <summary>Claude's proposal: meals, sport sessions (ADR 0036) or both, at least one.</summary>
public sealed record MealProposalRequest(
    [property: Required, StringLength(MealProposal.MaxExplanationLength)] string Explanation,
    List<PlannedMealRequest>? Meals = null,
    List<PlannedSessionRequest>? Sessions = null);

public sealed record PlannerRulesRequest([property: StringLength(PlannerRules.MaxTextLength)] string? Text);

/// <param name="State">planned (in the plan), pending (proposed, waiting), refused or expired.</param>
/// <param name="Skipped">« Pas pris »: noted by the user; otherwise a planned meal counts as eaten.</param>
/// <param name="SessionOverlaps">Sport sessions of the plan whose time overlaps this meal (ADR 0036): a warning, nothing is moved.</param>
/// <param name="Workday">The status of the meal's day for the main profile (ADR 0039): office, remote, travel, off, or null.</param>
/// <param name="Cost">What the meal costs, computed or estimated element by element (ADR 0047); null for « Rien à prévoir ».</param>
/// <param name="DishUses">The other meals that share a dish with this one, in time order (ADR 0049).</param>
public sealed record PlannedMealDto(Guid Id, DateOnly Date, string Moment, TimeOnly Start, TimeOnly End, int DurationMinutes,
    string Place, IReadOnlyList<Guid> ProfileIds, bool Nothing, string? NothingNote, string? Note,
    IReadOnlyList<MealElementDto> Elements, string State, Guid? ProposalId, string? RefuseReason, bool Skipped,
    IReadOnlyList<Guid> SessionOverlaps, string? Workday, MealCostDto? Cost, IReadOnlyList<DishUseDto> DishUses);

/// <summary>Another meal eating a dish of this one, in the plan or proposed (ADR 0049).</summary>
public sealed record DishUseDto(Guid DishId, Guid MealId, DateOnly Date, string Moment, decimal? Share);

/// <summary>Elements of a meal being edited, to price without saving (ADR 0047).</summary>
public sealed record MealPricesRequest([property: Required] List<MealElementInput> Elements);

/// <summary>A proposal with its meals and sport sessions; the counts cover both.</summary>
public sealed record MealProposalDto(Guid Id, string Explanation, DateTimeOffset CreatedAt, DateOnly From, DateOnly To,
    int Pending, int Accepted, int Refused, int Expired, IReadOnlyList<PlannedMealDto> Meals, IReadOnlyList<PlannedSessionDto> Sessions);

public sealed record PlannerRulesDto(string Text, DateTimeOffset? UpdatedAt);

/// <summary>
/// Management code of the planner (ADR 0035), shared by the endpoints and the assistant tools: planned meals, Claude's
/// proposals decided meal by meal, and the planner rules. The meal's content is Food's, written and read through
/// <see cref="MealContentContract"/> in the same unit of work.
/// </summary>
public sealed class MealPlanLibrary(LifeOSDbContext db, MealContentContract contents, SessionPlanLibrary sessions, TimeProvider clock)
{
    public const int MaxRangeDays = 62;

    private DateOnly Today => PlanningClock.Today(clock);

    // Meals

    /// <summary>The meals of these days: the plan and the proposed meals still waiting; refused and expired ones too with <paramref name="decided"/>.</summary>
    public async Task<List<PlannedMealDto>> ListAsync(Guid householdId, DateOnly from, DateOnly to, bool decided, CancellationToken ct)
    {
        if (to < from) throw new ArgumentException("La fin de la période est avant son début.");
        if (to.DayNumber - from.DayNumber >= MaxRangeDays) throw new ArgumentException($"Au plus {MaxRangeDays} jours à la fois.");
        var today = Today;
        var meals = await db.PlannedMeals.AsNoTracking()
            .Where(m => m.HouseholdId == householdId && m.Date >= from && m.Date <= to).ToListAsync(ct);
        var shown = meals.Where(m => decided || m.IsInPlan || m.IsPendingOn(today))
            .OrderBy(m => m.Date).ThenBy(m => m.Start).ThenBy(m => m.CreatedAt).ToList();
        return await ToDtosAsync(householdId, shown, ct);
    }

    public async Task<PlannedMealDto?> GetAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var meal = await db.PlannedMeals.AsNoTracking().SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == id, ct);
        return meal is null ? null : (await ToDtosAsync(householdId, [meal], ct))[0];
    }

    /// <summary>A meal the user plans; its moment must be free in the plan.</summary>
    public async Task<PlannedMealDto> CreateAsync(Guid householdId, PlannedMealRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var start = StartOf(request);
        var meal = PlannedMeal.Plan(householdId, request.Date, start, request.DurationMinutes ?? MealMoments.DefaultDuration, now);
        if (await InPlanAtAsync(householdId, meal.Date, meal.Moment, null, ct) is not null)
            throw new ArgumentException($"Un repas est déjà prévu ce jour-là au {MealMoments.Labels[meal.Moment].ToLowerInvariant()} : modifie-le ou déplace-le.");
        await DescribeAsync(householdId, meal, request, null, now, ct);
        db.PlannedMeals.Add(meal);
        await db.SaveChangesAsync(ct);
        return (await GetAsync(householdId, meal.Id, ct))!;
    }

    /// <summary>Replaces a meal of the plan, or a proposed meal still waiting. A meal of the plan moved onto a taken moment swaps with it.</summary>
    public async Task<PlannedMealDto?> UpdateAsync(Guid householdId, Guid id, PlannedMealRequest request, CancellationToken ct)
    {
        var meal = await db.PlannedMeals.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == id, ct);
        if (meal is null) return null;
        meal.CheckEditable(Today);
        var now = clock.GetUtcNow();
        await MoveAsync(householdId, meal, request.Date, StartOf(request), request.DurationMinutes ?? meal.DurationMinutes, now, ct);
        await DescribeAsync(householdId, meal, request, null, now, ct);
        await SaveAsync(householdId, ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>Drag and drop: a new day, start or duration; onto a taken moment of the plan, the two meals swap.</summary>
    public async Task<PlannedMealDto?> MoveAsync(Guid householdId, Guid id, MealMoveRequest request, CancellationToken ct)
    {
        var meal = await db.PlannedMeals.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == id, ct);
        if (meal is null) return null;
        meal.CheckEditable(Today);
        await MoveAsync(householdId, meal, request.Date, request.Start, request.DurationMinutes, clock.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>Removes a meal of the plan with its content; a proposed meal is refused, not deleted.</summary>
    public async Task<bool> DeleteAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var meal = await db.PlannedMeals.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == id, ct);
        if (meal is null) return false;
        if (!meal.IsInPlan) throw new ArgumentException("Un repas proposé se refuse, il ne se supprime pas.");
        await RemoveAsync(householdId, meal, ct);
        await SaveAsync(householdId, ct);
        return true;
    }

    /// <summary>The price each element would have, in order, without saving (ADR 0047).</summary>
    public Task<IReadOnlyList<MealElementCostDto>> PricesAsync(Guid householdId, MealPricesRequest request, CancellationToken ct) =>
        contents.PriceAsync(householdId, request.Elements, ct);

    // Proposals

    /// <summary>
    /// Claude's proposal: each meal and each sport session waits for the user. A newer proposal expires the waiting meals of the
    /// same moments and the waiting sessions of the same days.
    /// </summary>
    public async Task<MealProposalDto> ProposeAsync(Guid householdId, MealProposalRequest request, CancellationToken ct)
    {
        var items = request.Meals ?? [];
        var planned = request.Sessions ?? [];
        if (items.Count == 0 && planned.Count == 0) throw new ArgumentException("Une proposition propose au moins un repas ou une séance.");
        if (items.Count > MealProposal.MaxMeals) throw new ArgumentException($"Au plus {MealProposal.MaxMeals} repas par proposition.");
        if (planned.Count > MealProposal.MaxSessions) throw new ArgumentException($"Au plus {MealProposal.MaxSessions} séances par proposition.");
        var now = clock.GetUtcNow();
        var today = Today;
        var proposal = MealProposal.Create(householdId, request.Explanation, now);
        db.MealProposals.Add(proposal);
        await sessions.StageProposalAsync(householdId, proposal.Id, planned, ct);
        var meals = new List<PlannedMeal>();
        var dishes = new MealDishRefs();
        foreach (var item in items)
        {
            var meal = PlannedMeal.Propose(householdId, proposal.Id, item.Date, StartOf(item), item.DurationMinutes ?? MealMoments.DefaultDuration, today, now);
            if (meals.Any(m => m.Date == meal.Date && m.Moment == meal.Moment))
                throw new ArgumentException($"Deux repas proposés le {meal.Date:dd/MM} au même moment ({MealMoments.Labels[meal.Moment]}).");
            await DescribeAsync(householdId, meal, item, dishes, now, ct);
            meals.Add(meal);
        }
        var dates = meals.Select(m => m.Date).ToHashSet();
        var older = await db.PlannedMeals.Where(m => m.HouseholdId == householdId && m.Decision == PlannedMeal.Pending && dates.Contains(m.Date))
            .ToListAsync(ct);
        foreach (var old in older.Where(o => meals.Any(m => m.Date == o.Date && m.Moment == o.Moment))) old.Expire(now);
        db.PlannedMeals.AddRange(meals);
        await db.SaveChangesAsync(ct);
        return (await ProposalsAsync(householdId, [proposal.Id], ct))[0];
    }

    /// <summary>The proposals with a meal still waiting, newest first; every proposal with <paramref name="all"/> (the last 20).</summary>
    public async Task<List<MealProposalDto>> ListProposalsAsync(Guid householdId, bool all, CancellationToken ct)
    {
        var today = Today;
        var ids = all
            ? await db.MealProposals.Where(p => p.HouseholdId == householdId).OrderByDescending(p => p.CreatedAt).Take(20).Select(p => p.Id).ToListAsync(ct)
            : (await db.PlannedMeals.Where(m => m.HouseholdId == householdId && m.Decision == PlannedMeal.Pending && m.Date >= today)
                .Select(m => m.ProposalId!.Value).Distinct().ToListAsync(ct))
                .Union(await db.PlannedSessions.Where(s => s.HouseholdId == householdId && s.Decision == PlannedMeal.Pending && s.Date >= today)
                    .Select(s => s.ProposalId!.Value).Distinct().ToListAsync(ct)).ToList();
        return await ProposalsAsync(householdId, ids, ct);
    }

    /// <summary>Accepts a proposed meal: it enters the plan and replaces the meal of its moment.</summary>
    public async Task<PlannedMealDto?> AcceptMealAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var meal = await db.PlannedMeals.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == id, ct);
        if (meal is null) return null;
        await AcceptAsync(householdId, meal, ct);
        await SaveAsync(householdId, ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>Notes a meal of the plan « pas pris », or takes it back.</summary>
    public async Task<PlannedMealDto?> MarkSkippedAsync(Guid householdId, Guid id, bool skipped, CancellationToken ct)
    {
        var meal = await db.PlannedMeals.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == id, ct);
        if (meal is null) return null;
        meal.MarkSkipped(skipped, Today, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>Refuses a proposed meal, with an optional reason Claude reads; the meal of its moment stays.</summary>
    public async Task<PlannedMealDto?> RefuseMealAsync(Guid householdId, Guid id, string? reason, CancellationToken ct)
    {
        var meal = await db.PlannedMeals.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == id, ct);
        if (meal is null) return null;
        meal.Refuse(reason, Today, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>
    /// « Tout accepter » or « Tout refuser »: the given meals and sessions of the proposal, else every meal and session still waiting.
    /// </summary>
    public async Task<MealProposalDto?> DecideAsync(Guid householdId, Guid proposalId, bool accept, ProposalDecisionRequest request, CancellationToken ct)
    {
        if (!await db.MealProposals.AnyAsync(p => p.HouseholdId == householdId && p.Id == proposalId, ct)) return null;
        var today = Today;
        var now = clock.GetUtcNow();
        var meals = await db.PlannedMeals.Where(m => m.HouseholdId == householdId && m.ProposalId == proposalId).ToListAsync(ct);
        var planned = await db.PlannedSessions.Where(s => s.HouseholdId == householdId && s.ProposalId == proposalId).ToListAsync(ct);
        List<PlannedMeal> chosen;
        List<PlannedSession> chosenSessions;
        if (request.MealIds is { Count: > 0 } || request.SessionIds is { Count: > 0 })
        {
            var ids = request.MealIds ?? [];
            var sessionIds = request.SessionIds ?? [];
            chosen = meals.Where(m => ids.Contains(m.Id)).ToList();
            if (chosen.Count != ids.Distinct().Count()) throw new ArgumentException("Repas introuvable dans cette proposition.");
            chosenSessions = planned.Where(s => sessionIds.Contains(s.Id)).ToList();
            if (chosenSessions.Count != sessionIds.Distinct().Count()) throw new ArgumentException("Séance introuvable dans cette proposition.");
        }
        else
        {
            chosen = meals.Where(m => m.IsPendingOn(today)).ToList();
            chosenSessions = planned.Where(s => s.IsPendingOn(today)).ToList();
            if (chosen.Count == 0 && chosenSessions.Count == 0)
                throw new ArgumentException("Plus aucun repas ni aucune séance de cette proposition n'attend de réponse.");
        }
        foreach (var meal in chosen.OrderBy(m => m.Date).ThenBy(m => m.Start))
        {
            if (accept) await AcceptAsync(householdId, meal, ct);
            else meal.Refuse(request.Reason, today, now);
        }
        foreach (var session in chosenSessions)
        {
            if (accept) session.Accept(today, now);
            else session.Refuse(request.Reason, today, now);
        }
        await SaveAsync(householdId, ct);
        return (await ProposalsAsync(householdId, [proposalId], ct))[0];
    }

    // Rules

    public async Task<PlannerRulesDto> RulesAsync(Guid householdId, CancellationToken ct)
    {
        var rules = await db.PlannerRules.AsNoTracking().SingleOrDefaultAsync(r => r.HouseholdId == householdId, ct);
        return new PlannerRulesDto(rules?.Text ?? "", rules?.UpdatedAt);
    }

    public async Task<PlannerRulesDto> WriteRulesAsync(Guid householdId, string? text, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var rules = await db.PlannerRules.SingleOrDefaultAsync(r => r.HouseholdId == householdId, ct);
        if (rules is null)
        {
            rules = PlannerRules.Create(householdId, now);
            db.PlannerRules.Add(rules);
        }
        rules.Write(text, now);
        await db.SaveChangesAsync(ct);
        return new PlannerRulesDto(rules.Text, rules.UpdatedAt);
    }

    // Helpers

    /// <summary>Saves, then drops the dishes no meal holds any more.</summary>
    private async Task SaveAsync(Guid householdId, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        await contents.CleanDishesAsync(householdId, ct);
    }

    /// <summary>
    /// The meals still counting for each of these dishes: those of the plan, except where a proposal waits at the same moment, and
    /// the proposed ones; a refused or expired meal eats nothing.
    /// </summary>
    private async Task<ILookup<Guid, DishUseDto>> DishUsesAsync(Guid householdId, IEnumerable<MealContentDto> read, CancellationToken ct)
    {
        var uses = await contents.DishUsesAsync(householdId, read.SelectMany(c => c.Elements).Select(e => e.Dish?.Id).OfType<Guid>().ToHashSet(), ct);
        var ids = uses.Select(u => u.ContentId).ToHashSet();
        var today = Today;
        var meals = (await db.PlannedMeals.AsNoTracking().Where(m => m.HouseholdId == householdId && m.ContentId != null && ids.Contains(m.ContentId.Value))
            .ToListAsync(ct)).Where(m => m.IsInPlan || m.IsPendingOn(today)).ToList();
        var waiting = meals.Where(m => !m.IsInPlan).Select(m => (m.Date, m.Moment)).ToHashSet();
        return meals.Where(m => !m.IsInPlan || !waiting.Contains((m.Date, m.Moment))).OrderBy(m => m.Date).ThenBy(m => m.Start)
            .SelectMany(m => uses.Where(u => u.ContentId == m.ContentId).Select(u => new DishUseDto(u.DishId, m.Id, m.Date, m.Moment, u.Share)))
            .ToLookup(u => u.DishId);
    }

    private static TimeOnly StartOf(PlannedMealRequest request)
    {
        if (request.Start is { } start)
        {
            if (request.Moment is not null && MealMoments.Parse(request.Moment) != MealMoments.At(start))
                throw new ArgumentException("L'heure ne correspond pas au moment : avant 10 h 30 petit-déjeuner, jusqu'à 16 h midi, ensuite soir.");
            return start;
        }
        if (request.Moment is null) throw new ArgumentException("Donne le moment (breakfast, lunch, dinner) ou l'heure de début.");
        return MealMoments.DefaultStart(MealMoments.Parse(request.Moment));
    }

    private async Task<PlannedMeal?> InPlanAtAsync(Guid householdId, DateOnly date, string moment, Guid? except, CancellationToken ct) =>
        await db.PlannedMeals.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Date == date && m.Moment == moment
            && (m.Decision == null || m.Decision == PlannedMeal.Accepted) && m.Id != except, ct);

    private async Task MoveAsync(Guid householdId, PlannedMeal meal, DateOnly date, TimeOnly start, int duration, DateTimeOffset now, CancellationToken ct)
    {
        meal.CheckEditable(Today);
        if (meal.Decision == PlannedMeal.Pending && date < Today) throw new ArgumentException("Un repas proposé n'est pas dans le passé.");
        var (oldDate, oldStart, oldDuration, oldMoment) = (meal.Date, meal.Start, meal.DurationMinutes, meal.Moment);
        meal.Move(date, start, duration, now);
        if (meal.Date == oldDate && meal.Moment == oldMoment) return;
        if (meal.IsInPlan)
        {
            // A moment of the plan already taken: the other meal takes the moved meal's former day, time and duration.
            if (await InPlanAtAsync(householdId, meal.Date, meal.Moment, meal.Id, ct) is { } other)
                other.Move(oldDate, oldStart, oldDuration, now);
        }
        else if (await db.PlannedMeals.AnyAsync(m => m.HouseholdId == householdId && m.ProposalId == meal.ProposalId && m.Id != meal.Id
                     && m.Decision == PlannedMeal.Pending && m.Date == meal.Date && m.Moment == meal.Moment, ct))
        {
            throw new ArgumentException("Un autre repas de la proposition attend déjà à ce moment.");
        }
    }

    private async Task DescribeAsync(Guid householdId, PlannedMeal meal, PlannedMealRequest request,
        MealDishRefs? dishes, DateTimeOffset now, CancellationToken ct)
    {
        var profiles = await db.MemberProfiles.Where(p => p.HouseholdId == householdId)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(p => p.Id).ToListAsync(ct);
        var present = request.ProfileIds?.Distinct().ToList() ?? [];
        if (present.Any(id => !profiles.Contains(id))) throw new ArgumentException("Profil introuvable dans ton foyer.");
        if (present.Count == 0 && profiles.Count > 0) present = [profiles[0]];
        meal.Describe(request.Place, present, request.Note, now);
        if (request.Nothing)
        {
            if (meal.ContentId is { } old) await contents.DeleteAsync(householdId, [old], ct);
            meal.MarkNothing(request.NothingNote, now);
            return;
        }
        meal.SetContent(await contents.SaveAsync(householdId, meal.ContentId, request.Elements ?? [], dishes, ct), now);
    }

    private async Task AcceptAsync(Guid householdId, PlannedMeal meal, CancellationToken ct)
    {
        meal.Accept(Today, clock.GetUtcNow());
        if (await InPlanAtAsync(householdId, meal.Date, meal.Moment, meal.Id, ct) is { } replaced)
            await RemoveAsync(householdId, replaced, ct);
    }

    private async Task RemoveAsync(Guid householdId, PlannedMeal meal, CancellationToken ct)
    {
        if (meal.ContentId is { } content) await contents.DeleteAsync(householdId, [content], ct);
        db.PlannedMeals.Remove(meal);
    }

    private async Task<List<MealProposalDto>> ProposalsAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var today = Today;
        var proposals = await db.MealProposals.AsNoTracking().Where(p => p.HouseholdId == householdId && ids.Contains(p.Id)).ToListAsync(ct);
        var meals = await db.PlannedMeals.AsNoTracking().Where(m => m.HouseholdId == householdId && m.ProposalId != null && ids.Contains(m.ProposalId.Value))
            .OrderBy(m => m.Date).ThenBy(m => m.Start).ToListAsync(ct);
        var dtos = await ToDtosAsync(householdId, meals, ct);
        var planned = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.ProposalId != null && ids.Contains(s.ProposalId.Value))
            .OrderBy(s => s.Date).ThenBy(s => s.Start).ToListAsync(ct);
        var sessionDtos = await sessions.ToDtosAsync(householdId, planned, ct);
        return proposals.OrderByDescending(p => p.CreatedAt).Select(p =>
        {
            var own = dtos.Where(d => d.ProposalId == p.Id).ToList();
            var ownSessions = sessionDtos.Where(d => d.ProposalId == p.Id).ToList();
            var states = own.Select(d => d.State).Concat(ownSessions.Select(d => d.State)).ToList();
            var days = own.Select(d => d.Date).Concat(ownSessions.Select(d => d.Date)).ToList();
            return new MealProposalDto(p.Id, p.Explanation, p.CreatedAt, days.Min(), days.Max(),
                states.Count(s => s == PlannedMeal.Pending), states.Count(s => s is not (PlannedMeal.Pending or PlannedMeal.Refused or PlannedMeal.Expired)),
                states.Count(s => s == PlannedMeal.Refused), states.Count(s => s == PlannedMeal.Expired), own, ownSessions);
        }).ToList();
    }

    private async Task<List<PlannedMealDto>> ToDtosAsync(Guid householdId, IReadOnlyList<PlannedMeal> meals, CancellationToken ct)
    {
        var today = Today;
        var profiles = (await db.MemberProfiles.Where(p => p.HouseholdId == householdId).Select(p => p.Id).ToListAsync(ct)).ToHashSet();
        var read = await contents.ReadPricedAsync(householdId, meals.Where(m => m.ContentId is not null).Select(m => m.ContentId!.Value).ToList(), ct);
        var uses = await DishUsesAsync(householdId, read.Values, ct);
        var dates = meals.Select(m => m.Date).ToHashSet();
        var planned = dates.Count == 0 ? [] : await db.PlannedSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && dates.Contains(s.Date) && (s.Decision == null || s.Decision == PlannedMeal.Accepted)
                && (s.Outcome == null || s.Outcome != PlannedSession.NotDone))
            .Select(s => new { s.Id, s.Date, s.Start, s.DurationMinutes }).ToListAsync(ct);
        var workdays = await WorkdayLibrary.StatusesAsync(db, householdId, dates, ct);
        var main = dates.Count == 0 ? null : await WorkdayLibrary.MainProfileAsync(db, householdId, ct);
        return meals.Select(m => new PlannedMealDto(m.Id, m.Date, m.Moment, m.Start, m.End, m.DurationMinutes, m.Place,
            m.ProfileIds.Where(profiles.Contains).ToList(), m.Nothing, m.NothingNote, m.Note,
            m.ContentId is { } c && read.TryGetValue(c, out var content) ? content.Elements : [],
            m.StateOn(today), m.ProposalId, m.RefuseReason, m.Skipped,
            m.IsInPlan ? planned.Where(s => s.Date == m.Date && SessionPlanLibrary.Overlap(m.Start, m.DurationMinutes, s.Start, s.DurationMinutes))
                .Select(s => s.Id).ToList() : [],
            main is { } p ? workdays.GetValueOrDefault((p, m.Date)) : null,
            m.ContentId is { } id && read.TryGetValue(id, out var priced) ? MealCostDto.Of(priced.Elements) : null,
            m.ContentId is { } held && read.TryGetValue(held, out var eaten)
                ? eaten.Elements.SelectMany(e => e.Dish is { } dish ? uses[dish.Id] : []).Where(u => u.MealId != m.Id).ToList() : [])).ToList();
    }
}
