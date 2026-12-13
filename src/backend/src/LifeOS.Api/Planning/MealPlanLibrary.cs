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

public sealed record MealEatenRequest(bool Eaten);

public sealed record MealRefuseRequest([property: StringLength(PlannedMeal.MaxReasonLength)] string? Reason = null);

/// <param name="MealIds">The proposal's meals to decide; none = every meal still waiting.</param>
public sealed record ProposalDecisionRequest(List<Guid>? MealIds = null,
    [property: StringLength(PlannedMeal.MaxReasonLength)] string? Reason = null);

public sealed record MealProposalRequest(
    [property: Required, StringLength(MealProposal.MaxExplanationLength)] string Explanation,
    [property: Required] List<PlannedMealRequest> Meals);

public sealed record PlannerRulesRequest([property: StringLength(PlannerRules.MaxTextLength)] string? Text);

/// <param name="State">planned (in the plan), pending (proposed, waiting), refused or expired.</param>
public sealed record PlannedMealDto(Guid Id, DateOnly Date, string Moment, TimeOnly Start, TimeOnly End, int DurationMinutes,
    string Place, IReadOnlyList<Guid> ProfileIds, bool Nothing, string? NothingNote, string? Note,
    IReadOnlyList<MealElementDto> Elements, string State, Guid? ProposalId, string? RefuseReason, bool Eaten);

public sealed record MealProposalDto(Guid Id, string Explanation, DateTimeOffset CreatedAt, DateOnly From, DateOnly To,
    int Pending, int Accepted, int Refused, int Expired, IReadOnlyList<PlannedMealDto> Meals);

public sealed record PlannerRulesDto(string Text, DateTimeOffset? UpdatedAt);

/// <summary>
/// Management code of the planner (ADR 0035), shared by the endpoints and the assistant tools: planned meals, Claude's
/// proposals decided meal by meal, and the planner rules. The meal's content is Food's, written and read through
/// <see cref="MealContentContract"/> in the same unit of work.
/// </summary>
public sealed class MealPlanLibrary(LifeOSDbContext db, MealContentContract contents, TimeProvider clock)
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
        await DescribeAsync(householdId, meal, request, now, ct);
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
        await DescribeAsync(householdId, meal, request, now, ct);
        await db.SaveChangesAsync(ct);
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
        await db.SaveChangesAsync(ct);
        return true;
    }

    // Proposals

    /// <summary>Claude's proposal: each meal waits for the user. A newer proposal expires the waiting meals of the same moments.</summary>
    public async Task<MealProposalDto> ProposeAsync(Guid householdId, MealProposalRequest request, CancellationToken ct)
    {
        if (request.Meals.Count == 0) throw new ArgumentException("Une proposition propose au moins un repas.");
        if (request.Meals.Count > MealProposal.MaxMeals) throw new ArgumentException($"Au plus {MealProposal.MaxMeals} repas par proposition.");
        var now = clock.GetUtcNow();
        var today = Today;
        var proposal = MealProposal.Create(householdId, request.Explanation, now);
        db.MealProposals.Add(proposal);
        var meals = new List<PlannedMeal>();
        foreach (var item in request.Meals)
        {
            var meal = PlannedMeal.Propose(householdId, proposal.Id, item.Date, StartOf(item), item.DurationMinutes ?? MealMoments.DefaultDuration, today, now);
            if (meals.Any(m => m.Date == meal.Date && m.Moment == meal.Moment))
                throw new ArgumentException($"Deux repas proposés le {meal.Date:dd/MM} au même moment ({MealMoments.Labels[meal.Moment]}).");
            await DescribeAsync(householdId, meal, item, now, ct);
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
            : await db.PlannedMeals.Where(m => m.HouseholdId == householdId && m.Decision == PlannedMeal.Pending && m.Date >= today)
                .Select(m => m.ProposalId!.Value).Distinct().ToListAsync(ct);
        return await ProposalsAsync(householdId, ids, ct);
    }

    /// <summary>Accepts a proposed meal: it enters the plan and replaces the meal of its moment.</summary>
    public async Task<PlannedMealDto?> AcceptMealAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var meal = await db.PlannedMeals.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == id, ct);
        if (meal is null) return null;
        await AcceptAsync(householdId, meal, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>Ticks or unticks a meal of the plan (« Aujourd'hui »).</summary>
    public async Task<PlannedMealDto?> MarkEatenAsync(Guid householdId, Guid id, bool eaten, CancellationToken ct)
    {
        var meal = await db.PlannedMeals.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == id, ct);
        if (meal is null) return null;
        meal.MarkEaten(eaten, Today, clock.GetUtcNow());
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

    /// <summary>« Tout accepter » or « Tout refuser »: the given meals of the proposal, else every meal still waiting.</summary>
    public async Task<MealProposalDto?> DecideAsync(Guid householdId, Guid proposalId, bool accept, ProposalDecisionRequest request, CancellationToken ct)
    {
        if (!await db.MealProposals.AnyAsync(p => p.HouseholdId == householdId && p.Id == proposalId, ct)) return null;
        var today = Today;
        var meals = await db.PlannedMeals.Where(m => m.HouseholdId == householdId && m.ProposalId == proposalId).ToListAsync(ct);
        List<PlannedMeal> chosen;
        if (request.MealIds is { Count: > 0 } ids)
        {
            chosen = meals.Where(m => ids.Contains(m.Id)).ToList();
            if (chosen.Count != ids.Distinct().Count()) throw new ArgumentException("Repas introuvable dans cette proposition.");
        }
        else
        {
            chosen = meals.Where(m => m.IsPendingOn(today)).ToList();
            if (chosen.Count == 0) throw new ArgumentException("Plus aucun repas de cette proposition n'attend de réponse.");
        }
        foreach (var meal in chosen.OrderBy(m => m.Date).ThenBy(m => m.Start))
        {
            if (accept) await AcceptAsync(householdId, meal, ct);
            else meal.Refuse(request.Reason, today, clock.GetUtcNow());
        }
        await db.SaveChangesAsync(ct);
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

    private async Task DescribeAsync(Guid householdId, PlannedMeal meal, PlannedMealRequest request, DateTimeOffset now, CancellationToken ct)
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
        var content = await contents.SaveAsync(householdId, meal.ContentId, request.Elements ?? [], ct);
        meal.SetContent(content.Id, now);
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
        return proposals.OrderByDescending(p => p.CreatedAt).Select(p =>
        {
            var own = dtos.Where(d => d.ProposalId == p.Id).ToList();
            return new MealProposalDto(p.Id, p.Explanation, p.CreatedAt, own.Min(d => d.Date), own.Max(d => d.Date),
                own.Count(d => d.State == PlannedMeal.Pending), own.Count(d => d.State == "planned"),
                own.Count(d => d.State == PlannedMeal.Refused), own.Count(d => d.State == PlannedMeal.Expired), own);
        }).ToList();
    }

    private async Task<List<PlannedMealDto>> ToDtosAsync(Guid householdId, IReadOnlyList<PlannedMeal> meals, CancellationToken ct)
    {
        var today = Today;
        var profiles = (await db.MemberProfiles.Where(p => p.HouseholdId == householdId).Select(p => p.Id).ToListAsync(ct)).ToHashSet();
        var read = await contents.ReadAsync(householdId, meals.Where(m => m.ContentId is not null).Select(m => m.ContentId!.Value).ToList(), ct);
        return meals.Select(m => new PlannedMealDto(m.Id, m.Date, m.Moment, m.Start, m.End, m.DurationMinutes, m.Place,
            m.ProfileIds.Where(profiles.Contains).ToList(), m.Nothing, m.NothingNote, m.Note,
            m.ContentId is { } c && read.TryGetValue(c, out var content) ? content.Elements : [],
            m.StateOn(today), m.ProposalId, m.RefuseReason, m.Eaten)).ToList();
    }
}
