using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Files;
using LifeOS.Api.Households;
using LifeOS.Api.Validation;
using LifeOS.Application.Sports;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Persistence;
using LifeOS.Infrastructure.Sports;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Sports;

/// <param name="MemberProfileId">Profile who did the session; the main profile when omitted. Ignored on update.</param>
/// <param name="Date">Paris day of the start; today when omitted on creation, unchanged on update.</param>
/// <param name="StartTime">Paris start time (HH:mm); required on creation, unchanged on update when omitted.</param>
/// <param name="EndTime">Paris end time; an end before the start is on the next day.</param>
/// <param name="DurationMinutes">Active time; end minus start when omitted.</param>
/// <param name="Effort">Perceived effort, 1 (very easy) to 10 (maximal).</param>
/// <param name="Feel">very_weak, weak, normal, strong or very_strong.</param>
public sealed record SportSessionRequest(
    Guid? MemberProfileId,
    DateOnly? Date,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    [property: Required] string Sport,
    Guid? TemplateId,
    [property: Range(1, 1440)] int? DurationMinutes,
    [property: Range(0, 1000)] decimal? DistanceKm,
    [property: Range(0, 20000)] int? Calories,
    [property: Range(1, 10)] int? Effort,
    string? Feel,
    [property: Range(30, 250)] int? AverageHeartRate,
    [property: Range(30, 250)] int? MaxHeartRate,
    [property: StringLength(4000)] string? Notes);

public sealed record SportSessionNotesRequest([property: StringLength(4000)] string? Notes);

/// <param name="ExerciseId">An exercise of the library (the household's own or a shared one).</param>
public sealed record SessionLoadRequest(
    Guid ExerciseId,
    [property: Range(0, 1000)] decimal? LoadKg,
    [property: Range(1, 50)] int? Sets,
    [property: Range(1, 1000)] int? Reps,
    [property: StringLength(SportSessionLoad.MaxNoteLength)] string? Note);

public sealed record SessionLoadsRequest([property: Required] IReadOnlyList<SessionLoadRequest> Loads);

/// <param name="ExerciseId">An exercise of the library (the household's own or a shared one).</param>
/// <param name="Reps">As the board writes them: « 21-15-9 », « 10 ».</param>
public sealed record WodMovementRequest(
    Guid ExerciseId,
    [property: StringLength(WodMovement.MaxRepsLength)] string? Reps,
    [property: Range(0, 1000)] decimal? LoadKg,
    bool Scaled = false);

/// <param name="Format">fortime, amrap, emom, tabata, force or other.</param>
/// <param name="TimeCapMinutes">For an AMRAP, its duration.</param>
/// <param name="ScoreSeconds">For Time: the time.</param>
/// <param name="ScoreRounds">AMRAP: complete rounds; EMOM: minutes done.</param>
/// <param name="ScoreReps">AMRAP: repetitions after the rounds; Tabata: the worst round; Force: repetitions of the load.</param>
/// <param name="ScoreLoadKg">Force: the heaviest load.</param>
/// <param name="ScoreText">Other: free text. A score field outside the format is refused.</param>
public sealed record SessionWodRequest(
    [property: Required, StringLength(SessionWod.MaxNameLength)] string Name,
    [property: Required] string Format,
    [property: Range(1, 240)] int? TimeCapMinutes = null,
    [property: Range(1, 86400)] int? ScoreSeconds = null,
    [property: Range(0, 1000)] int? ScoreRounds = null,
    [property: Range(0, 10000)] int? ScoreReps = null,
    [property: Range(0, 1000)] decimal? ScoreLoadKg = null,
    [property: StringLength(SessionWod.MaxTextLength)] string? ScoreText = null,
    [property: StringLength(SessionWod.MaxNoteLength)] string? Note = null,
    IReadOnlyList<WodMovementRequest>? Movements = null);

/// <param name="Zones">Zone codes of the exercise card (ADR 0028), at least one.</param>
/// <param name="Days">Days it bothered after the session, 1 to 14.</param>
public sealed record SessionAftermathRequest(
    [property: Required] IReadOnlyList<string> Zones,
    [property: Range(1, 10)] int MaxIntensity,
    [property: Range(1, SessionAftermath.MaxDays)] int Days,
    bool PreventedTraining,
    [property: StringLength(SessionAftermath.MaxNoteLength)] string? Note);

public static class SportSessionsEndpoints
{
    public static IEndpointRouteBuilder MapSportSessionsEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sport/sessions").RequireAuthorization().WithTags("Sport").AddRequestValidation();
        g.MapGet("/", async (DateOnly from, DateOnly to, Guid? profileId, HouseholdContext household, SportSessionLibrary sessions, CancellationToken ct) =>
            Results.Ok(await sessions.ListAsync(household.HouseholdId, profileId, from, to, ct))).Produces<List<SportSessionDto>>();
        g.MapGet("/{id:guid}", async (Guid id, HouseholdContext household, SportSessionLibrary sessions, CancellationToken ct) =>
            await sessions.GetAsync(household.HouseholdId, id, ct) is { } session ? Results.Ok(session) : Results.NotFound())
            .Produces<SportSessionDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPost("/", async (SportSessionRequest request, HouseholdContext household, SportSessionLibrary sessions, CancellationToken ct) =>
        {
            var session = await sessions.CreateAsync(household.HouseholdId, request, ct);
            return Results.Created($"/api/sport/sessions/{session.Id}", session);
        }).Produces<SportSessionDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        g.MapPut("/{id:guid}", async (Guid id, SportSessionRequest request, HouseholdContext household, SportSessionLibrary sessions, CancellationToken ct) =>
            await sessions.UpdateAsync(household.HouseholdId, id, request, ct) is { } session ? Results.Ok(session) : Results.NotFound())
            .Produces<SportSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/{id:guid}", async (Guid id, HouseholdContext household, SportSessionLibrary sessions, CancellationToken ct) =>
            await sessions.DeleteAsync(household.HouseholdId, id, ct) ? Results.NoContent() : Results.NotFound())
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        // Follow-up of a done session (ADR 0036): notes, photos, loads and results, « Suites de la séance ».
        g.MapPut("/{id:guid}/notes", async (Guid id, SportSessionNotesRequest request, HouseholdContext household, SportSessionLibrary sessions,
                CancellationToken ct) =>
            await sessions.SetNotesAsync(household.HouseholdId, id, request.Notes, ct) is { } session ? Results.Ok(session) : Results.NotFound())
            .Produces<SportSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapGet("/{id:guid}/photos/{photoId:guid}", async (Guid id, Guid photoId, HouseholdContext household, HttpContext context,
            SportSessionLibrary sessions, SportImageStorage storage, CancellationToken ct) =>
        {
            var photo = await sessions.PhotoAsync(household.HouseholdId, id, photoId, ct);
            return storage.Serve(context, photo?.ImagePath, photo?.ImageContentType);
        });
        g.MapPost("/{id:guid}/photos", async (Guid id, HttpRequest request, HouseholdContext household, SportSessionLibrary sessions, CancellationToken ct) =>
        {
            var file = await request.ReadFileAsync("image", "Sélectionnez une image.", ct);
            await using var content = file.OpenReadStream();
            return await sessions.AddPhotoAsync(household.HouseholdId, id, content, file.Length, file.ContentType, ct) is { } session
                ? Results.Ok(session) : Results.NotFound();
        }).WithUploadLimit().Produces<SportSessionDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/{id:guid}/photos/{photoId:guid}", async (Guid id, Guid photoId, HouseholdContext household, SportSessionLibrary sessions,
                CancellationToken ct) =>
            await sessions.RemovePhotoAsync(household.HouseholdId, id, photoId, ct) is { } session ? Results.Ok(session) : Results.NotFound())
            .Produces<SportSessionDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/{id:guid}/loads", async (Guid id, SessionLoadsRequest request, HouseholdContext household, SportSessionLibrary sessions,
                CancellationToken ct) =>
            await sessions.SetLoadsAsync(household.HouseholdId, id, request.Loads, ct) is { } session ? Results.Ok(session) : Results.NotFound())
            .Produces<SportSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/{id:guid}/wod", async (Guid id, SessionWodRequest request, HouseholdContext household, SportSessionLibrary sessions,
                CancellationToken ct) =>
            await sessions.SetWodAsync(household.HouseholdId, id, request, ct) is { } session ? Results.Ok(session) : Results.NotFound())
            .Produces<SportSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/{id:guid}/wod", async (Guid id, HouseholdContext household, SportSessionLibrary sessions, CancellationToken ct) =>
            await sessions.ClearWodAsync(household.HouseholdId, id, ct) is { } session ? Results.Ok(session) : Results.NotFound())
            .Produces<SportSessionDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/{id:guid}/aftermath", async (Guid id, SessionAftermathRequest request, HouseholdContext household, SportSessionLibrary sessions,
                CancellationToken ct) =>
            await sessions.SetAftermathAsync(household.HouseholdId, id, request, ct) is { } session ? Results.Ok(session) : Results.NotFound())
            .Produces<SportSessionDto>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/{id:guid}/aftermath", async (Guid id, HouseholdContext household, SportSessionLibrary sessions, CancellationToken ct) =>
            await sessions.ClearAftermathAsync(household.HouseholdId, id, ct) is { } session ? Results.Ok(session) : Results.NotFound())
            .Produces<SportSessionDto>().ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}

/// <summary>Logged sessions, shared by the endpoints and the assistant tools; rules in <see cref="SportSession"/>.</summary>
public sealed class SportSessionLibrary(LifeOSDbContext db, SportProfiles profiles, TimeProvider clock, SportImageStorage images,
    ILogger<SportSessionLibrary> logger)
{
    public async Task<List<SportSessionDto>> ListAsync(Guid householdId, Guid? profileId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 3660) throw new ArgumentException("Période invalide.");
        var profile = await profiles.ResolveAsync(householdId, profileId, ct);
        var sessions = await db.SportSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.MemberProfileId == profile && s.Date >= from && s.Date <= to)
            .OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.CreatedAt).ToListAsync(ct);
        var names = await TemplateNamesAsync(householdId, ct);
        return sessions.Select(s => SportSessionDto.From(s, names)).ToList();
    }

    /// <summary>One session with its photos and its loads, each with the last time the profile did that exercise in a session.</summary>
    public async Task<SportSessionDto?> GetAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var session = await db.SportSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.HouseholdId == householdId, ct);
        return session is null ? null : await DetailAsync(householdId, session, ct);
    }

    public async Task<SportSessionDto> CreateAsync(Guid householdId, SportSessionRequest r, CancellationToken ct)
    {
        var profile = await profiles.ResolveAsync(householdId, r.MemberProfileId, ct);
        var today = SportClock.Today(clock);
        await CheckTemplateAsync(householdId, r.TemplateId, ct);
        if (r.StartTime is null || r.EndTime is null) throw new ArgumentException("Indique l'heure de début et l'heure de fin.");
        var session = SportSession.Create(householdId, profile, Values(r, r.Date ?? today, r.StartTime.Value, r.EndTime.Value), today, clock.GetUtcNow());
        db.SportSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return SportSessionDto.From(session, await TemplateNamesAsync(householdId, ct));
    }

    public async Task<SportSessionDto?> UpdateAsync(Guid householdId, Guid id, SportSessionRequest r, CancellationToken ct)
    {
        var session = await db.SportSessions.SingleOrDefaultAsync(s => s.Id == id && s.HouseholdId == householdId, ct);
        if (session is null) return null;
        var today = SportClock.Today(clock);
        await CheckTemplateAsync(householdId, r.TemplateId, ct);
        var values = Values(r, r.Date ?? session.Date, r.StartTime ?? SportClock.TimeOf(session.StartedAt),
            r.EndTime ?? SportClock.TimeOf(session.EndedAt));
        session.Update(values, today, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return SportSessionDto.From(session, await TemplateNamesAsync(householdId, ct));
    }

    public async Task<bool> DeleteAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var session = await db.SportSessions.SingleOrDefaultAsync(s => s.Id == id && s.HouseholdId == householdId, ct);
        if (session is null) return false;
        db.SportSessions.Remove(session);
        await db.SaveChangesAsync(ct);
        foreach (var photo in session.Photos)
            images.DeleteQuietly(photo.ImagePath, e => logger.LogError(e, "Unable to remove a photo of a deleted session"));
        return true;
    }

    public async Task<SportSessionDto?> SetNotesAsync(Guid householdId, Guid id, string? notes, CancellationToken ct)
    {
        var session = await FindAsync(householdId, id, ct);
        if (session is null) return null;
        session.SetNotes(notes, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await DetailAsync(householdId, session, ct);
    }

    public async Task<SportSessionPhoto?> PhotoAsync(Guid householdId, Guid id, Guid photoId, CancellationToken ct)
    {
        var session = await db.SportSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.HouseholdId == householdId, ct);
        return session?.Photos.SingleOrDefault(p => p.Id == photoId);
    }

    public async Task<SportSessionDto?> AddPhotoAsync(Guid householdId, Guid id, Stream content, long length, string? contentType, CancellationToken ct)
    {
        var session = await FindAsync(householdId, id, ct);
        if (session is null) return null;
        if (session.Photos.Count >= SportSessionPhoto.MaxPhotos)
            throw new ArgumentException($"{SportSessionPhoto.MaxPhotos} photos au plus par séance.");
        await images.ReplaceImageAsync(content, length, contentType, null,
            stored => session.AddPhoto(stored.FileName, stored.ContentType, clock.GetUtcNow()), () => db.SaveChangesAsync(ct), logger, ct);
        return await DetailAsync(householdId, session, ct);
    }

    public async Task<SportSessionDto?> RemovePhotoAsync(Guid householdId, Guid id, Guid photoId, CancellationToken ct)
    {
        var session = await FindAsync(householdId, id, ct);
        if (session is null) return null;
        var oldPath = session.RemovePhoto(photoId, clock.GetUtcNow());
        if (oldPath is null) return null;
        await db.SaveChangesAsync(ct);
        images.DeleteQuietly(oldPath, e => logger.LogError(e, "Unable to remove a deleted session photo"));
        return await DetailAsync(householdId, session, ct);
    }

    /// <summary>
    /// Replaces the loads and results. Each line takes an exercise the household sees; a new line takes an active one, an
    /// archived exercise already on the session stays.
    /// </summary>
    public async Task<SportSessionDto?> SetLoadsAsync(Guid householdId, Guid id, IReadOnlyList<SessionLoadRequest> lines, CancellationToken ct)
    {
        var session = await FindAsync(householdId, id, ct);
        if (session is null) return null;
        var ids = lines.Select(l => l.ExerciseId).Distinct().ToList();
        var exercises = await db.Exercises.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, ct);
        var kept = session.Loads.Select(l => l.ExerciseId).ToHashSet();
        foreach (var exerciseId in ids)
        {
            if (!exercises.TryGetValue(exerciseId, out var exercise) || !exercise.IsVisibleTo(householdId))
                throw new ArgumentException("Exercice introuvable dans ta bibliothèque : crée-le d'abord.");
            if (exercise.IsArchived && !kept.Contains(exerciseId)) throw new ArgumentException($"L'exercice « {exercise.Name} » est archivé.");
        }
        session.SetLoads(lines.Select(l => new SessionLoadValues(l.ExerciseId, l.LoadKg, l.Sets, l.Reps, l.Note)).ToList(), clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await DetailAsync(householdId, session, ct);
    }

    /// <summary>
    /// Writes the WOD of a session. Each movement takes an exercise the household sees; a new movement takes an active one, an
    /// archived exercise already on the WOD stays.
    /// </summary>
    public async Task<SportSessionDto?> SetWodAsync(Guid householdId, Guid id, SessionWodRequest r, CancellationToken ct)
    {
        var session = await FindAsync(householdId, id, ct);
        if (session is null) return null;
        var movements = r.Movements ?? [];
        var ids = movements.Select(m => m.ExerciseId).Distinct().ToList();
        var exercises = await db.Exercises.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, ct);
        var kept = session.WodMovements.Select(m => m.ExerciseId).ToHashSet();
        foreach (var exerciseId in ids)
        {
            if (!exercises.TryGetValue(exerciseId, out var exercise) || !exercise.IsVisibleTo(householdId))
                throw new ArgumentException("Exercice introuvable dans ta bibliothèque : crée-le d'abord.");
            if (exercise.IsArchived && !kept.Contains(exerciseId)) throw new ArgumentException($"L'exercice « {exercise.Name} » est archivé.");
        }
        session.SetWod(new WodValues(r.Name, r.Format, r.TimeCapMinutes, r.ScoreSeconds, r.ScoreRounds, r.ScoreReps, r.ScoreLoadKg, r.ScoreText, r.Note),
            movements.Select(m => new WodMovementValues(m.ExerciseId, m.Reps, m.LoadKg, m.Scaled)).ToList(), clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await DetailAsync(householdId, session, ct);
    }

    public async Task<SportSessionDto?> ClearWodAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var session = await FindAsync(householdId, id, ct);
        if (session is null) return null;
        if (session.ClearWod(clock.GetUtcNow())) await db.SaveChangesAsync(ct);
        return await DetailAsync(householdId, session, ct);
    }

    public async Task<SportSessionDto?> SetAftermathAsync(Guid householdId, Guid id, SessionAftermathRequest r, CancellationToken ct)
    {
        var session = await FindAsync(householdId, id, ct);
        if (session is null) return null;
        session.SetAftermath(new SessionAftermathValues(r.Zones, r.MaxIntensity, r.Days, r.PreventedTraining, r.Note), clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await DetailAsync(householdId, session, ct);
    }

    public async Task<SportSessionDto?> ClearAftermathAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var session = await FindAsync(householdId, id, ct);
        if (session is null) return null;
        if (session.ClearAftermath(clock.GetUtcNow())) await db.SaveChangesAsync(ct);
        return await DetailAsync(householdId, session, ct);
    }

    private Task<SportSession?> FindAsync(Guid householdId, Guid id, CancellationToken ct) =>
        db.SportSessions.SingleOrDefaultAsync(s => s.Id == id && s.HouseholdId == householdId, ct);

    /// <summary>The session with its photos and loads; the last time of a load is the profile's latest earlier session with that exercise.</summary>
    private async Task<SportSessionDto> DetailAsync(Guid householdId, SportSession session, CancellationToken ct)
    {
        var dto = SportSessionDto.From(session, await TemplateNamesAsync(householdId, ct));
        var lines = session.OrderedLoads.ToList();
        var ids = lines.Select(l => l.ExerciseId).Distinct().ToList();
        var names = ids.Count == 0 ? [] : await db.Exercises.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.Name, ct);
        var earlier = ids.Count == 0 ? [] : await db.SportSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.MemberProfileId == session.MemberProfileId && s.Id != session.Id
                && s.StartedAt < session.StartedAt)
            .SelectMany(s => s.Loads.Where(l => ids.Contains(l.ExerciseId)).Select(l => new
            {
                SessionId = s.Id, s.Date, s.StartedAt, l.ExerciseId, l.Position, l.LoadKg, l.Sets, l.Reps, l.Note,
            }))
            .ToListAsync(ct);
        var last = earlier.GroupBy(l => l.ExerciseId).ToDictionary(g => g.Key, g =>
        {
            var latest = g.Max(l => l.StartedAt);
            var best = g.Where(l => l.StartedAt == latest).OrderByDescending(l => l.LoadKg ?? -1).ThenBy(l => l.Position).First();
            return new SessionLoadLastDto(best.SessionId, best.Date, best.LoadKg, best.Sets, best.Reps, best.Note);
        });
        return dto with
        {
            Wod = await WodAsync(householdId, session, ct),
            Photos = session.OrderedPhotos.Select(SessionPhotoDto.From).ToList(),
            Loads = lines.Select(l =>
            {
                var previous = last.GetValueOrDefault(l.ExerciseId);
                return new SessionLoadDto(l.Id, l.ExerciseId, names.GetValueOrDefault(l.ExerciseId, "Exercice"), l.LoadKg, l.Sets, l.Reps,
                    l.Note, previous, l.LoadKg is { } kg && previous?.LoadKg is { } before ? kg - before : null);
            }).ToList(),
        };
    }

    /// <summary>The WOD with its movements and the profile's earlier sessions with a WOD of the same name (ignoring case).</summary>
    private async Task<SessionWodDto?> WodAsync(Guid householdId, SportSession session, CancellationToken ct)
    {
        if (session.Wod is not { } wod) return null;
        var lines = session.OrderedWodMovements.ToList();
        var ids = lines.Select(m => m.ExerciseId).Distinct().ToList();
        var exercises = ids.Count == 0 ? [] : await db.Exercises.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, ct);
        var name = wod.Name.ToLower();
        var earlier = await db.SportSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.MemberProfileId == session.MemberProfileId && s.Id != session.Id
                && s.StartedAt < session.StartedAt && s.Wod != null && s.Wod.Name.ToLower() == name)
            .OrderByDescending(s => s.StartedAt).Take(10).ToListAsync(ct);
        static bool IsRx(SportSession s) => s.WodMovements.Count > 0 && s.WodMovements.All(m => !m.Scaled);
        var rx = IsRx(session);
        var history = earlier.Select(s => new WodHistoryDto(s.Id, s.Date, s.Wod!.Format, s.Wod.ScoreLabel(), IsRx(s))).ToList();
        WodComparisonDto? comparison = null;
        if (earlier.Count > 0)
        {
            var last = earlier[0];
            var better = wod.Better(last.Wod!);
            var comparable = better is not null && IsRx(last) == rx;
            comparison = new WodComparisonDto(last.Id, last.Date, last.Wod!.ScoreLabel(), IsRx(last), comparable,
                comparable ? better > 0 ? "better" : better < 0 ? "worse" : "same" : null);
        }
        return new SessionWodDto(wod.Name, wod.Format, SessionWod.Formats[wod.Format], wod.TimeCapMinutes, rx, wod.ScoreSeconds, wod.ScoreRounds,
            wod.ScoreReps, wod.ScoreLoadKg, wod.ScoreText, wod.ScoreLabel(), wod.Note,
            lines.Select(m => new WodMovementDto(m.Id, m.ExerciseId, exercises.GetValueOrDefault(m.ExerciseId)?.Name ?? "Exercice",
                exercises.GetValueOrDefault(m.ExerciseId)?.Aliases ?? [], m.Reps, m.LoadKg, m.Scaled)).ToList(),
            history, comparison);
    }

    private static SportSessionValues Values(SportSessionRequest r, DateOnly date, TimeOnly start, TimeOnly end)
    {
        var startedAt = SportClock.At(date, start);
        var endedAt = SportClock.At(end > start ? date : date.AddDays(1), end);
        var duration = r.DurationMinutes ?? (int)Math.Round((endedAt - startedAt).TotalMinutes);
        return new SportSessionValues(date, startedAt, endedAt, r.Sport, r.TemplateId, duration, r.DistanceKm, r.Calories,
            r.Effort, string.IsNullOrWhiteSpace(r.Feel) ? null : r.Feel.Trim(), r.AverageHeartRate, r.MaxHeartRate, r.Notes);
    }

    private async Task CheckTemplateAsync(Guid householdId, Guid? templateId, CancellationToken ct)
    {
        if (templateId is { } id && !await db.SportTemplates.AnyAsync(t => t.Id == id && t.HouseholdId == householdId, ct))
            throw new ArgumentException("Séance type introuvable dans ton foyer.");
    }

    private async Task<Dictionary<Guid, string>> TemplateNamesAsync(Guid householdId, CancellationToken ct) =>
        await db.SportTemplates.AsNoTracking().Where(t => t.HouseholdId == householdId).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
}
