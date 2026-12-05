using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Sports;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Sports;

/// <param name="ExerciseId">An exercise the household sees: its own or a shared one.</param>
/// <param name="Target">Seconds or repetitions per set (per side for a per-side exercise).</param>
/// <param name="LoadKg">Null or 0 = bodyweight.</param>
public sealed record ExerciseProposalLineRequest(Guid ExerciseId, int Sets, int Target, decimal? LoadKg = null, string? Why = null);

/// <param name="RoutineId">Exercises to add to this routine; null with <paramref name="RoutineName"/> for a new routine.</param>
/// <param name="Days">Days of a new routine, 1 (Monday) to 7; every day when omitted.</param>
/// <param name="Moment">matin, midi or soir for a new routine.</param>
public sealed record ExerciseProposalRequest(
    [property: Required, StringLength(100)] string Title,
    [property: Required, StringLength(2000)] string Reason,
    [property: Required] IReadOnlyList<ExerciseProposalLineRequest> Lines,
    Guid? RoutineId = null,
    [property: StringLength(100)] string? RoutineName = null,
    IReadOnlyList<int>? Days = null,
    string? Moment = null,
    [property: StringLength(500)] string? Warning = null,
    Guid? MemberProfileId = null);

public sealed record ExerciseProposalLineDto(Guid ExerciseId, string Name, bool HasImage, string Measure,
    bool PerSide, bool AtHome, bool AtGym, int Sets, int Target, decimal? LoadKg, string? Why);

/// <param name="RoutineName">The new routine's name, or the name of the routine the exercises go to.</param>
public sealed record ExerciseProposalDto(Guid Id, Guid MemberProfileId, string Title, string Reason, string? Warning, Guid? RoutineId,
    string RoutineName, IReadOnlyList<int> Days, string? Moment, DateTimeOffset CreatedAt, IReadOnlyList<ExerciseProposalLineDto> Lines);

public static class ExerciseProposalsEndpoints
{
    public static IEndpointRouteBuilder MapExerciseProposalsEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sport/proposals").RequireAuthorization().WithTags("Sport").AddRequestValidation();
        g.MapGet("/", async (HouseholdContext household, ExerciseProposalLibrary proposals, CancellationToken ct) =>
            Results.Ok(await proposals.ListAsync(household.HouseholdId, ct)))
            .Produces<List<ExerciseProposalDto>>();
        g.MapPost("/", async (ExerciseProposalRequest request, HouseholdContext household, ExerciseProposalLibrary proposals, CancellationToken ct) =>
        {
            var proposal = await proposals.CreateAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/sport/proposals/{proposal.Id}", proposal);
        }).Produces<ExerciseProposalDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        g.MapPost("/{id:guid}/accept", async (Guid id, HouseholdContext household, ExerciseProposalLibrary proposals, CancellationToken ct) =>
            await proposals.AcceptAsync(household.HouseholdId, id, ct) is { } report ? Results.Ok(report) : Results.NotFound())
            .Produces<RoutineReportDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, ExerciseProposalLibrary proposals, CancellationToken ct) =>
            await proposals.RefuseAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}

/// <summary>
/// The assistant's proposals (ADR 0028): created by Claude, accepted or refused by the user. Accepting creates the
/// routine or adds the exercises to it (from today, ADR 0014), in one transaction; the proposal is then deleted, as
/// when it is refused.
/// </summary>
public sealed class ExerciseProposalLibrary(LifeOSDbContext db, SportProfiles profiles, RoutineLibrary routines, TimeProvider clock)
{
    public async Task<List<ExerciseProposalDto>> ListAsync(Guid householdId, CancellationToken ct)
    {
        var proposals = await db.ExerciseProposals.AsNoTracking().Where(p => p.HouseholdId == householdId)
            .OrderByDescending(p => p.CreatedAt).ToListAsync(ct);
        return await DescribeAsync(householdId, proposals, ct);
    }

    public async Task<ExerciseProposalDto> CreateAsync(Guid householdId, ExerciseProposalRequest r, CancellationToken ct)
    {
        Guid profile;
        if (r.RoutineId is { } routineId)
        {
            profile = await db.Routines.Where(x => x.Id == routineId && x.HouseholdId == householdId).Select(x => (Guid?)x.MemberProfileId)
                .SingleOrDefaultAsync(ct) ?? throw new ArgumentException("Routine introuvable dans le foyer.");
        }
        else profile = await profiles.ResolveAsync(householdId, r.MemberProfileId, ct);
        foreach (var line in r.Lines)
        {
            if (!await db.Exercises.AnyAsync(e => e.Id == line.ExerciseId && (e.HouseholdId == householdId || e.HouseholdId == null) && !e.IsArchived, ct))
                throw new ArgumentException("Exercice introuvable parmi les exercices du foyer.");
        }
        var proposal = ExerciseProposal.Create(householdId, profile, r.Title, r.Reason, r.Warning, r.RoutineId, r.RoutineName,
            r.RoutineId is null ? RoutineLibrary.DayBits(r.Days) : 0, r.Moment,
            r.Lines.Select(l => new ExerciseProposalLineInput(l.ExerciseId, l.Sets, l.Target, l.LoadKg, l.Why)).ToList(),
            clock.GetUtcNow());
        db.ExerciseProposals.Add(proposal);
        await db.SaveChangesAsync(ct);
        return (await DescribeAsync(householdId, [proposal], ct))[0];
    }

    /// <summary>Creates the routine or adds the exercises to it; null when the proposal is not in this household.</summary>
    public async Task<RoutineReportDto?> AcceptAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var proposal = await db.ExerciseProposals.SingleOrDefaultAsync(p => p.Id == id && p.HouseholdId == householdId, ct);
        if (proposal is null) return null;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // 0 rather than null: the proposed load, or bodyweight, never the exercise's usual load.
        var lines = proposal.OrderedLines.Select(line => new RoutineLineRequest(line.ExerciseId, line.Sets, line.Target, line.LoadKg ?? 0)).ToList();

        RoutineReportDto report;
        if (proposal.RoutineId is { } routineId)
        {
            var routine = await db.Routines.AsNoTracking().SingleOrDefaultAsync(r => r.Id == routineId && r.HouseholdId == householdId, ct)
                ?? throw new ArgumentException("La routine de cette proposition n'existe plus.");
            var version = routine.VersionOn(SportClock.Today(clock));
            var current = version.OrderedLines.Select(l => new RoutineLineRequest(l.ExerciseId, l.Sets, l.Target, l.LoadKg ?? 0)).ToList();
            current.AddRange(lines.Where(l => current.All(c => c.ExerciseId != l.ExerciseId)));
            report = (await routines.UpdateAsync(householdId, routineId, new RoutineRequest(null, routine.Name, DaysOf(version.Days),
                version.JokersPerWeek, current, routine.Moment), ct))!;
        }
        else
        {
            report = await routines.CreateAsync(householdId, new RoutineRequest(proposal.MemberProfileId, proposal.RoutineName!,
                DaysOf(proposal.Days), 1, lines, proposal.Moment), ct);
        }
        db.ExerciseProposals.Remove(proposal);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return report;
    }

    public async Task<bool> RefuseAsync(Guid householdId, Guid id, CancellationToken ct) =>
        await db.ExerciseProposals.Where(p => p.Id == id && p.HouseholdId == householdId).ExecuteDeleteAsync(ct) > 0;

    private static List<int> DaysOf(int bits) => Enumerable.Range(1, 7).Where(day => (bits & (1 << (day - 1))) != 0).ToList();

    private async Task<List<ExerciseProposalDto>> DescribeAsync(Guid householdId, IReadOnlyList<ExerciseProposal> proposals, CancellationToken ct)
    {
        var exerciseIds = proposals.SelectMany(p => p.Lines).Select(l => l.ExerciseId).Distinct().ToList();
        var exercises = await db.Exercises.AsNoTracking()
            .Where(e => (e.HouseholdId == householdId || e.HouseholdId == null) && exerciseIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, ct);
        var routineIds = proposals.Select(p => p.RoutineId).OfType<Guid>().Distinct().ToList();
        var routineNames = await db.Routines.AsNoTracking().Where(r => r.HouseholdId == householdId && routineIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.Name, ct);
        return proposals.Select(p => new ExerciseProposalDto(p.Id, p.MemberProfileId, p.Title, p.Reason, p.Warning, p.RoutineId,
            p.RoutineId is { } rid ? routineNames.GetValueOrDefault(rid, "") : p.RoutineName!, DaysOf(p.Days), p.Moment, p.CreatedAt,
            p.OrderedLines.Select(l => exercises.TryGetValue(l.ExerciseId, out var e)
                ? new ExerciseProposalLineDto(l.ExerciseId, e.Name, e.HasImage, e.Measure, e.PerSide, e.AtHome, e.AtGym, l.Sets, l.Target, l.LoadKg, l.Why)
                : new ExerciseProposalLineDto(l.ExerciseId, "Exercice introuvable", false, "reps", false, true, false, l.Sets, l.Target, l.LoadKg, l.Why))
            .ToList())).ToList();
    }
}
