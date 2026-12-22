using LifeOS.Domain.Sports;

namespace LifeOS.Application.Sports.Contracts;

/// <param name="Effort">Perceived effort, 1 (very easy) to 10 (maximal).</param>
/// <param name="Feel">very_weak, weak, normal, strong or very_strong.</param>
/// <param name="Source">manual or garmin.</param>
/// <param name="HeartRateZoneSeconds">Seconds in zones 1 to 5; Garmin only.</param>
/// <param name="PhotoCount">Photos of the session (ADR 0036); the list itself comes with one session only.</param>
/// <param name="Aftermath">« Suites de la séance », the one sheet of the session, if noted.</param>
/// <param name="Photos">Only when one session is read.</param>
/// <param name="Loads">Loads and results, with the last time; only when one session is read.</param>
/// <param name="Wod">The WOD of a CrossFit session (ADR 0040) with its history; only when one session is read.</param>
public sealed record SportSessionDto(
    Guid Id, Guid MemberProfileId, DateOnly Date, DateTimeOffset StartedAt, DateTimeOffset EndedAt, string Sport, string SportLabel,
    Guid? TemplateId, string? TemplateName, int DurationMinutes, decimal? DistanceKm, int? Calories,
    int? Effort, string? Feel, string? FeelLabel, int? AverageHeartRate, int? MaxHeartRate, string Notes, string Source,
    int? ElevationGainMeters, decimal? AverageSpeedKmh, decimal? AerobicTrainingEffect, decimal? AnaerobicTrainingEffect,
    IReadOnlyList<int>? HeartRateZoneSeconds, long? GarminActivityId, string? GarminType, string? GarminName, bool SportOverridden,
    int PhotoCount, int LoadCount, SessionAftermathDto? Aftermath,
    IReadOnlyList<SessionPhotoDto>? Photos = null, IReadOnlyList<SessionLoadDto>? Loads = null, SessionWodDto? Wod = null)
{
    public static SportSessionDto From(SportSession s, IReadOnlyDictionary<Guid, string> templateNames) => new(
        s.Id, s.MemberProfileId, s.Date, s.StartedAt, s.EndedAt, s.Sport, SportCatalog.Sports[s.Sport],
        s.TemplateId, s.TemplateId is { } id ? templateNames.GetValueOrDefault(id) : null,
        s.DurationMinutes, s.DistanceKm, s.Calories, s.Effort, s.Feel, s.Feel is { } f ? SportSession.Feels[f] : null,
        s.AverageHeartRate, s.MaxHeartRate, s.Notes, s.Source,
        s.ElevationGainMeters, s.AverageSpeedKmh, s.AerobicTrainingEffect, s.AnaerobicTrainingEffect,
        s.HeartRateZoneSeconds, s.GarminActivityId, s.GarminType, s.GarminName, s.SportOverridden,
        s.Photos.Count, s.Loads.Count, s.Aftermath is { } a ? SessionAftermathDto.From(a, s.Date) : null);
}

/// <summary>A photo of a session, served by <c>/api/sport/sessions/{id}/photos/{photoId}</c>.</summary>
public sealed record SessionPhotoDto(Guid Id, int Position, string ContentType, DateTimeOffset AddedAt)
{
    public static SessionPhotoDto From(SportSessionPhoto p) => new(p.Id, p.Position, p.ImageContentType, p.AddedAt);
}

/// <param name="Last">The same exercise in the profile's previous session that has it.</param>
/// <param name="LoadDeltaKg">Load minus the last time's load, when both are known.</param>
public sealed record SessionLoadDto(Guid Id, Guid ExerciseId, string ExerciseName, decimal? LoadKg, int? Sets, int? Reps, string? Note,
    SessionLoadLastDto? Last, decimal? LoadDeltaKg);

public sealed record SessionLoadLastDto(Guid SessionId, DateOnly Date, decimal? LoadKg, int? Sets, int? Reps, string? Note);

/// <param name="Rx">Every movement done as prescribed (at least one movement, none scaled).</param>
/// <param name="ScoreLabel">The score as one line (« 5:12 », « 6 tours + 12 »), null when none is noted.</param>
/// <param name="History">The profile's earlier sessions with a WOD of the same name, latest first, ten at most.</param>
/// <param name="Comparison">The latest of them, with whether the two can be compared and which is better.</param>
public sealed record SessionWodDto(string Name, string Format, string FormatLabel, int? TimeCapMinutes, bool Rx, int? ScoreSeconds,
    int? ScoreRounds, int? ScoreReps, decimal? ScoreLoadKg, string? ScoreText, string? ScoreLabel, string? Note,
    IReadOnlyList<WodMovementDto> Movements, IReadOnlyList<WodHistoryDto> History, WodComparisonDto? Comparison);

public sealed record WodMovementDto(Guid Id, Guid ExerciseId, string ExerciseName, IReadOnlyList<string> Aliases, string? Reps, decimal? LoadKg, bool Scaled);

public sealed record WodHistoryDto(Guid SessionId, DateOnly Date, string Format, string? ScoreLabel, bool Rx);

/// <param name="Comparable">Same format and same Rx or scaled; otherwise no trend is given.</param>
/// <param name="Trend">better, worse or same, only when comparable.</param>
public sealed record WodComparisonDto(Guid SessionId, DateOnly Date, string? ScoreLabel, bool Rx, bool Comparable, string? Trend);

/// <param name="Zones">Zone codes of the exercise card (ADR 0028).</param>
/// <param name="Days">Days it bothered, from the day after the session to <paramref name="LastDay"/>.</param>
public sealed record SessionAftermathDto(IReadOnlyList<string> Zones, IReadOnlyList<string> ZoneLabels, int MaxIntensity, int Days,
    DateOnly LastDay, bool PreventedTraining, string? Note, DateTimeOffset NotedAt)
{
    public static SessionAftermathDto From(SessionAftermath a, DateOnly sessionDay) => new(a.Zones,
        a.Zones.Select(z => ExerciseCatalog.Zones[z]).ToList(), a.MaxIntensity, a.Days, sessionDay.AddDays(a.Days),
        a.PreventedTraining, a.Note, a.NotedAt);
}

/// <param name="Target">The fixed target, or for a growing volume goal the target of the week of <paramref name="GrowthFrom"/>.</param>
/// <param name="GrowthPercent">Weekly growth of a volume goal in percent (ADR 0036); each week's target is in <see cref="GoalProgressDto"/>.</param>
public sealed record WeeklyGoalDto(
    Guid Id, Guid MemberProfileId, string Kind, string KindLabel, Guid? TemplateId, string? TemplateName,
    string? Sport, string? Unit, decimal Target, string Label, DateOnly ValidFrom, DateOnly? ValidUntil,
    IReadOnlyList<string> ExcludedSports, decimal? GrowthPercent, DateOnly? GrowthFrom)
{
    public static WeeklyGoalDto From(WeeklyGoal g, IReadOnlyDictionary<Guid, string> templateNames)
    {
        var templateName = g.TemplateId is { } id ? templateNames.GetValueOrDefault(id, "Séance type archivée") : null;
        var except = g.ExcludedSports.Length == 0 ? "" : " (hors " + string.Join(", ", g.ExcludedSports.Select(x => SportCatalog.Sports[x].ToLowerInvariant())) + ")";
        var label = g.Kind switch
        {
            "template" => $"{templateName} ×{g.Target:0}",
            "sport" => $"{SportCatalog.Sports[g.Sport!]} ×{g.Target:0}",
            "sessions" => g.ExcludedSports.Length == 0 ? $"{g.Target:0} séances, tous sports" : $"{g.Target:0} séances{except}",
            _ => (g.Sport is { } sport ? SportCatalog.Sports[sport] + " · " : "")
                + g.Unit switch { "kcal" => $"{g.Target:0.##} kcal", "km" => $"{g.Target:0.##} km", _ => $"{g.Target:0.##} h" } + except
                + (g.GrowthPercent is { } growth ? $", +{growth:0.#} % par semaine" : ""),
        };
        return new(g.Id, g.MemberProfileId, g.Kind, WeeklyGoal.Kinds[g.Kind], g.TemplateId, templateName,
            g.Sport, g.Unit, g.Target, label, g.ValidFrom, g.ValidUntil, g.ExcludedSports, g.GrowthPercent, g.GrowthFrom);
    }
}

/// <param name="Target">The goal's target for this week, computed on read for a growing volume goal (ADR 0036).</param>
public sealed record GoalProgressDto(WeeklyGoalDto Goal, decimal Target, decimal Achieved, bool Reached, bool Partial);

public sealed record WeekReportDto(
    DateOnly Monday, DateOnly Sunday, int SessionCount, int DurationMinutes, decimal DistanceKm,
    int Calories, int SessionsWithoutCalories, bool CaloriesComplete, int GoalsReached,
    IReadOnlyList<GoalProgressDto> Goals, IReadOnlyList<SportSessionDto> Sessions);

public sealed record DailyChallengeDto(
    Guid Id, Guid MemberProfileId, string Name, string Unit, int DailyTarget, int JokersPerWeek,
    DateOnly StartedOn, DateOnly? StoppedOn, bool IsActive, IReadOnlyList<int> WeeklyLevels)
{
    public static DailyChallengeDto From(DailyChallenge c, DateOnly today)
    {
        var rule = c.RuleOn(today);
        return new(c.Id, c.MemberProfileId, c.Name, c.Unit, rule.DailyTarget, rule.JokersPerWeek, c.StartedOn, c.StoppedOn, c.IsActive, c.WeeklyLevels);
    }
}

public sealed record ChallengeEntryDto(Guid Id, DateOnly Date, int Quantity, DateTimeOffset LoggedAt)
{
    public static ChallengeEntryDto From(ChallengeEntry e) => new(e.Id, e.Date, e.Quantity, e.LoggedAt);
}

/// <param name="Status">not_counted, reached, joker, missed, paused or in_progress.</param>
public sealed record ChallengeDayDto(DateOnly Date, int Total, int Target, int Percent, string Status);

/// <summary>The weekly level of a challenge (ADR 0045).</summary>
/// <param name="Level">Rank of this week's target among the levels, from 1; 0 when it is no longer in the list.</param>
/// <param name="NextWeekTarget">A level already chosen that starts next Monday.</param>
/// <param name="ProposedTarget">The next level, once a week is won at the current one: the user accepts it or stays.</param>
public sealed record ChallengeWeekDto(DateOnly Monday, int Total, int Target, bool Reached, int Level,
    IReadOnlyList<ChallengeLevelDto> Levels, int WeeksWon, int? NextWeekTarget, int? ProposedTarget)
{
    public static ChallengeWeekDto From(ChallengeWeek w) => new(w.Monday, w.Total, w.Target, w.Reached, w.Level,
        w.Levels.Select(l => new ChallengeLevelDto(l.Target, l.Won)).ToList(), w.WeeksWon, w.NextWeekTarget, w.ProposedTarget);
}

/// <param name="Won">Reached in a week once: it stays won.</param>
public sealed record ChallengeLevelDto(int Target, bool Won);

/// <param name="PausedSince">First day of the pause in progress; null when the challenges are not paused.</param>
/// <param name="Week">Null when the challenge has no weekly levels.</param>
public sealed record ChallengeReportDto(
    DailyChallengeDto Challenge, DateOnly Today, int TodayTotal, int TodayTarget, bool ReachedToday,
    int Streak, int Record, int JokersPerWeek, int JokersLeftThisWeek, int Total, int TotalThisYear,
    int? NextMilestone, IReadOnlyList<int> Milestones, IReadOnlyList<ChallengeEntryDto> TodayEntries,
    IReadOnlyList<ChallengeDayDto> Calendar, DateOnly? PausedSince, ChallengeWeekDto? Week);

/// <param name="Measure">hold (seconds) or reps.</param>
/// <param name="DefaultLoadKg">Usual load offered as the target in a routine; null means bodyweight.</param>
/// <param name="MeasureLocked">The exercise has been done: its measure no longer changes.</param>
/// <param name="PerSide">Done on the left then on the right; a set's target applies to each side.</param>
/// <param name="Photos">Ordered photos; the first is the thumbnail served by <c>/image</c>.</param>
/// <param name="PrimaryMuscles">Muscle codes (ADR 0028), disjoint from <paramref name="SecondaryMuscles"/>.</param>
public sealed record ExerciseDto(Guid Id, string Name, string? Instructions, string Measure, decimal? DefaultLoadKg, bool HasImage,
    bool IsArchived, bool MeasureLocked, bool PerSide, string? Kind, string? Contraction, string? Level, bool AtHome, bool AtGym,
    IReadOnlyList<string> Equipment, IReadOnlyList<string> PrimaryMuscles, IReadOnlyList<string> SecondaryMuscles,
    string? Indications, string? Precautions, string? HomeAlternative, string? VideoUrl, Guid? EasierExerciseId, Guid? HarderExerciseId,
    IReadOnlyList<ExercisePhotoDto> Photos, string? CatalogId = null, bool Shared = false,
    IReadOnlyList<string>? Aliases = null, string? RxStandard = null, string? Scaling = null, bool Favorite = false)
{
    /// <param name="measureLocked">The household did it already; a shared exercise's measure never changes.</param>
    public static ExerciseDto From(Exercise e, bool measureLocked, bool favorite = false) =>
        new(e.Id, e.Name, e.Instructions, e.Measure, e.DefaultLoadKg, e.HasImage, e.IsArchived, measureLocked || e.IsShared, e.PerSide,
            e.Kind, e.Contraction, e.Level, e.AtHome, e.AtGym, e.Equipment, e.PrimaryMuscles, e.SecondaryMuscles,
            e.Indications, e.Precautions, e.HomeAlternative, e.VideoUrl, e.EasierExerciseId, e.HarderExerciseId,
            e.OrderedPhotos.Select(p => new ExercisePhotoDto(p.Id, p.Caption)).ToList(), e.CatalogId, e.IsShared,
            e.Aliases, e.RxStandard, e.Scaling, favorite);
}

public sealed record ExercisePhotoDto(Guid Id, string? Caption);

/// <summary>An exercise in a search, without its instructions and notes.</summary>
public sealed record ExerciseSummaryDto(Guid Id, string Name, bool Shared, string Measure, string? Kind, string? Contraction, string? Level,
    bool AtHome, bool AtGym, IReadOnlyList<string> Equipment, IReadOnlyList<string> PrimaryMuscles, IReadOnlyList<string> SecondaryMuscles,
    bool HasImage, IReadOnlyList<string>? Aliases = null, bool Favorite = false)
{
    public static ExerciseSummaryDto From(ExerciseDto e) => new(e.Id, e.Name, e.Shared, e.Measure, e.Kind, e.Contraction, e.Level, e.AtHome,
        e.AtGym, e.Equipment, e.PrimaryMuscles, e.SecondaryMuscles, e.HasImage, e.Aliases is { Count: > 0 } ? e.Aliases : null, e.Favorite);
}

/// <summary>Sets done by a profile over the last 7 days, per exercise (routines and exercises done alone).</summary>
public sealed record ExerciseWeekSetsDto(Guid ExerciseId, int Sets);

/// <param name="Target">Seconds or repetitions per set.</param>
/// <param name="LoadKg">Null means bodyweight.</param>
/// <param name="PerSide">The exercise is done on the left then on the right; Target applies to each side.</param>
public sealed record RoutineLineDto(Guid ExerciseId, string ExerciseName, string? Instructions, string Measure,
    bool HasImage, int Sets, int Target, decimal? LoadKg, bool PerSide);

/// <param name="Days">Days of the week, 1 (Monday) to 7 (Sunday).</param>
/// <param name="Moment">matin, midi or soir; null for « dans la journée ».</param>
public sealed record RoutineDto(Guid Id, Guid MemberProfileId, string Name, IReadOnlyList<int> Days, int JokersPerWeek,
    IReadOnlyList<RoutineLineDto> Lines, DateOnly StartedOn, string? Moment)
{
    public static RoutineDto From(Routine r, DateOnly today, IReadOnlyDictionary<Guid, Exercise> exercises)
    {
        var version = r.VersionOn(today);
        return new(r.Id, r.MemberProfileId, r.Name,
            Enumerable.Range(1, 7).Where(day => (version.Days & (1 << (day - 1))) != 0).ToList(), version.JokersPerWeek,
            version.OrderedLines.Select(line =>
            {
                var e = exercises[line.ExerciseId];
                return new RoutineLineDto(e.Id, e.Name, e.Instructions, e.Measure, e.HasImage, line.Sets, line.Target, line.LoadKg, e.PerSide);
            }).ToList(),
            r.StartedOn, r.Moment);
    }
}

/// <param name="SessionId">The pass it was ticked in; null when done alone or once its routine was deleted.</param>
/// <param name="SetsDone">Sets done, each at <paramref name="Value"/> and <paramref name="LoadKg"/>.</param>
public sealed record ExerciseCompletionDto(Guid Id, Guid? SessionId, Guid ExerciseId, DateOnly Date, int SetsDone, int Value, decimal? LoadKg,
    DateTimeOffset LoggedAt)
{
    public static ExerciseCompletionDto From(ExerciseCompletion c) =>
        new(c.Id, c.SessionId, c.ExerciseId, c.Date, c.SetsDone, c.Value, c.LoadKg, c.LoggedAt);
}

/// <summary>One pass of a routine (ADR 0015); finished when every exercise has all its sets.</summary>
/// <param name="FinishedAt">Time of the last tick once finished; null while in progress.</param>
public sealed record RoutineSessionDto(Guid Id, DateOnly Date, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, bool Finished,
    int ExercisesDone, int ExercisesTotal, string? Comment, IReadOnlyList<ExerciseCompletionDto> Completions);

/// <param name="Done">Exercises done in the best pass of the day.</param>
/// <param name="Passes">Passes finished that day.</param>
/// <param name="Status">not_counted, not_planned, done, joker, missed or in_progress.</param>
public sealed record RoutineDayDto(DateOnly Date, int Done, int Planned, int Percent, string Status, int Passes);

/// <param name="DoneToday">Exercises done in today's best pass.</param>
/// <param name="CompletedToday">At least one pass finished today.</param>
/// <param name="PassesToday">Passes finished today.</param>
/// <param name="TodaySessions">Today's passes, oldest first; at most one in progress.</param>
/// <param name="NextPlannedDay">Next day of the routine after today.</param>
public sealed record RoutineReportDto(
    RoutineDto Routine, DateOnly Today, bool PlannedToday, int DoneToday, int TotalToday, bool CompletedToday, int PassesToday,
    DateOnly? NextPlannedDay, int Streak, int Record, int JokersPerWeek, int JokersLeftThisWeek,
    IReadOnlyList<RoutineSessionDto> TodaySessions, IReadOnlyList<RoutineDayDto> Calendar);

public sealed record ExerciseWeekDto(DateOnly Monday, int? BestValue, decimal? BestLoadKg);

/// <summary>Follow-up of one exercise for a profile: records, the best of each week and the latest ticks.</summary>
public sealed record ExerciseProgressDto(Guid ExerciseId, int? BestValue, decimal? BestLoadKg, int DaysDone,
    IReadOnlyList<ExerciseWeekDto> Weeks, IReadOnlyList<ExerciseCompletionDto> Recent);

/// <summary>Published read contract (ADR 0009): what one profile did in sport on one day.</summary>
public sealed record SportDayDto(DateOnly Date, Guid MemberProfileId, IReadOnlyList<SportDaySessionDto> Sessions,
    int Calories, bool CaloriesComplete);

public sealed record SportDaySessionDto(Guid Id, string Sport, int DurationMinutes, int? Calories, DateTimeOffset StartedAt, DateTimeOffset EndedAt);
