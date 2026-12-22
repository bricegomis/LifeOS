using LifeOS.Domain.Common;

namespace LifeOS.Domain.Screen;

/// <summary>Viewings, and the profiles who saw the title (ADR 0025).</summary>
public sealed partial class ScreenTitle
{
    // Viewings

    /// <summary>Starts a new viewing of a series without ticks (watching it again, or from the start); « Revoir ».</summary>
    public ScreenViewing StartViewing(DateOnly? day, Guid viewerId, DateOnly today, DateTimeOffset now)
    {
        RequireSeries();
        if (CurrentViewing is not null) throw new ArgumentException("Un visionnage est déjà en cours.");
        var start = day ?? today;
        if (start > today) throw new ArgumentException("Un visionnage ne commence pas dans le futur.");
        if (LastViewing?.FinishedOn is { } previous && start < previous)
            throw new ArgumentException("Un nouveau visionnage commence après la fin du précédent.");
        var viewing = Begin(start, viewerId, today);
        UpdatedAt = now;
        return viewing;
    }

    /// <summary>Reopens the abandoned last viewing of a series, its ticks and season ratings kept; « Reprendre ».</summary>
    public void Resume(DateTimeOffset now)
    {
        if (!IsSeries) throw new ArgumentException("Un film abandonné se marque « Vu en entier ».");
        if (CurrentViewing is not null) throw new ArgumentException("Un visionnage est déjà en cours.");
        var last = LastViewing;
        if (last?.Outcome != "abandoned") throw new ArgumentException("Seul un visionnage abandonné se reprend.");
        last.Reopen();
        UpdatedAt = now;
    }

    /// <summary>
    /// Seen to the end, each profile with an optional rating 0..10 (0 is a rating) and review: a series closes its viewing in
    /// progress (one profile, the one following it), a film gets a new viewing of that day for the profiles given.
    /// </summary>
    public void Finish(DateOnly? day, IReadOnlyList<ViewerInput> viewers, DateOnly today, DateTimeOffset now)
    {
        var end = day ?? today;
        if (IsSeries)
        {
            var viewing = CurrentViewing ?? throw new ArgumentException("Aucun visionnage en cours pour cette série.");
            viewing.Close("watched", end, today, null, viewers, HouseholdId, IsSeries);
        }
        else
        {
            AddViewing(ScreenViewing.Past(NextPosition(), "watched", end, end, null, viewers, HouseholdId, IsSeries, today));
            ClearMarks();
        }
        UpdatedAt = now;
    }

    /// <summary>
    /// Stopped before the end (« Abandonné »), with an optional reason: a series closes its viewing in progress, a film gets an
    /// abandoned viewing of that day for the profiles given.
    /// </summary>
    public void Abandon(DateOnly? day, IReadOnlyList<Guid> profileIds, string? reason, DateOnly today, DateTimeOffset now)
    {
        var end = day ?? today;
        if (IsSeries)
        {
            var viewing = CurrentViewing ?? throw new ArgumentException("Aucun visionnage en cours pour cette série.");
            viewing.Close("abandoned", end, today, reason, null, HouseholdId, IsSeries);
        }
        else
        {
            AddViewing(ScreenViewing.Past(NextPosition(), "abandoned", end, end, reason, Unrated(profileIds), HouseholdId, IsSeries, today));
            ClearMarks();
        }
        UpdatedAt = now;
    }

    /// <summary>
    /// A viewing already over (« vu en 2020 », an import): watched or abandoned, dates optional, after the other viewings.
    /// For a series, <paramref name="allEpisodes"/> ticks every known episode, on the end day when there is one.
    /// </summary>
    public ScreenViewing AddPastViewing(string outcome, DateOnly? startedOn, DateOnly? finishedOn, IReadOnlyList<ViewerInput> viewers,
        string? reason, bool allEpisodes, DateOnly today, DateTimeOffset now)
    {
        if (CurrentViewing is not null) throw new ArgumentException("Termine ou abandonne d'abord le visionnage en cours.");
        if (outcome is not ("watched" or "abandoned")) throw new ArgumentException("Issue d'un visionnage passé : watched ou abandoned.");
        if (allEpisodes && !IsSeries) throw new ArgumentException("Seule une série a des épisodes à cocher.");
        var viewing = AddViewing(ScreenViewing.Past(NextPosition(), outcome, startedOn, finishedOn, reason, viewers, HouseholdId, IsSeries, today));
        if (allEpisodes) foreach (var episode in _episodes) viewing.Tick(episode.Id, finishedOn);
        ClearMarks();
        UpdatedAt = now;
        return viewing;
    }

    /// <summary>
    /// Corrects the dates or the reason of a viewing and, when <paramref name="viewers"/> is given, who saw it with their
    /// ratings and reviews (the list replaces the previous one); its outcome does not change here.
    /// </summary>
    public void UpdateViewing(Guid viewingId, DateOnly? startedOn, DateOnly? finishedOn, string? reason, IReadOnlyList<ViewerInput>? viewers,
        DateOnly today, DateTimeOffset now)
    {
        var viewing = FindViewing(viewingId);
        viewing.Correct(startedOn, finishedOn, reason, today);
        if (viewers is not null) viewing.SetViewers(viewers, HouseholdId, IsSeries);
        UpdatedAt = now;
    }

    public void RemoveViewing(Guid viewingId, DateTimeOffset now)
    {
        _viewings.Remove(FindViewing(viewingId));
        UpdatedAt = now;
    }

    /// <summary>
    /// The library's quick « Vu » for a film: a viewing of today for the profiles given who never saw it to the end.
    /// </summary>
    public void MarkSeen(IReadOnlyList<Guid> profileIds, DateOnly today, DateTimeOffset now)
    {
        if (IsSeries) throw new ArgumentException("Une série se termine ou se coche épisode par épisode.");
        var missing = profileIds.Distinct().Where(p => !SeenBy(p)).ToList();
        if (missing.Count == 0) throw new ArgumentException("Déjà vu par ces profils.");
        Finish(today, Unrated(missing), today, now);
    }

    /// <summary>
    /// Undoes the quick « Vu » of a film: each profile given leaves their last viewing seen to the end; a viewing left
    /// without anyone is removed.
    /// </summary>
    public void UnmarkSeen(IReadOnlyList<Guid> profileIds, DateTimeOffset now)
    {
        if (IsSeries) throw new ArgumentException("Une série se décoche en retirant son visionnage.");
        var changed = false;
        foreach (var profileId in profileIds.Distinct())
        {
            var viewing = OrderedViewings.LastOrDefault(v => v.Outcome == "watched" && v.HasViewer(profileId));
            if (viewing is null) continue;
            viewing.RemoveViewer(profileId);
            if (viewing.Viewers.Count == 0) _viewings.Remove(viewing);
            changed = true;
        }
        if (!changed) throw new ArgumentException("Aucun de ces profils n'a vu ce film.");
        UpdatedAt = now;
    }

    private static List<ViewerInput> Unrated(IEnumerable<Guid> profileIds) => profileIds.Select(p => new ViewerInput(p, null, null)).ToList();
}
