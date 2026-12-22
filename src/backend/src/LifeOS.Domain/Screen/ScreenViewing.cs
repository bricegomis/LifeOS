using LifeOS.Domain.Common;

namespace LifeOS.Domain.Screen;

/// <summary>A profile who saw a viewing, with their optional rating 0..10 and review.</summary>
public sealed record ViewerInput(Guid MemberProfileId, int? Rating, string? Review);

/// <summary>
/// One time the title is seen in full, in order: in progress (a series only), watched or abandoned. Dates are optional for
/// a past viewing, a reason belongs to an abandoned one. It lists the profiles who saw it (a series viewing has one), each
/// with a rating 0..10 and a review when it was watched to the end. A series viewing keeps its dated episode ticks and its
/// season ratings.
/// </summary>
public sealed class ScreenViewing
{
    public const int MaxReviewLength = 4000;

    private readonly List<EpisodeTick> _ticks = [];
    private readonly List<SeasonRating> _seasonRatings = [];
    private readonly List<ScreenViewer> _viewers = [];

    public Guid Id { get; private set; }
    public int Position { get; private set; }
    public string Outcome { get; private set; } = "watching";
    public DateOnly? StartedOn { get; private set; }
    public DateOnly? FinishedOn { get; private set; }
    public string? AbandonReason { get; private set; }
    public IReadOnlyList<EpisodeTick> Ticks => _ticks;
    public IReadOnlyList<SeasonRating> SeasonRatings => _seasonRatings;
    public IReadOnlyList<ScreenViewer> Viewers => _viewers;

    private ScreenViewing() { }

    internal static ScreenViewing Begin(int position, DateOnly startedOn, Guid viewerId, Guid householdId)
    {
        var viewing = new ScreenViewing { Id = Guid.NewGuid(), Position = position, Outcome = "watching", StartedOn = startedOn };
        viewing.SetViewers([new ViewerInput(viewerId, null, null)], householdId, true);
        return viewing;
    }

    internal static ScreenViewing Past(int position, string outcome, DateOnly? startedOn, DateOnly? finishedOn, string? reason,
        IReadOnlyList<ViewerInput> viewers, Guid householdId, bool series, DateOnly today)
    {
        var viewing = new ScreenViewing { Id = Guid.NewGuid(), Position = position, Outcome = outcome };
        viewing.Correct(startedOn, finishedOn, reason, today);
        viewing.SetViewers(viewers, householdId, series);
        return viewing;
    }

    public bool HasTick(Guid episodeId) => _ticks.Any(t => t.EpisodeId == episodeId);

    public bool HasViewer(Guid profileId) => _viewers.Any(v => v.MemberProfileId == profileId);

    public ScreenViewer? ViewerOf(Guid profileId) => _viewers.SingleOrDefault(v => v.MemberProfileId == profileId);

    internal void Tick(Guid episodeId, DateOnly? day)
    {
        var tick = _ticks.SingleOrDefault(t => t.EpisodeId == episodeId);
        if (tick is null) _ticks.Add(new EpisodeTick(episodeId, day));
    }

    internal bool RemoveTick(Guid episodeId) => _ticks.RemoveAll(t => t.EpisodeId == episodeId) > 0;

    internal void RateSeason(int season, int? rating)
    {
        _seasonRatings.RemoveAll(r => r.Season == season);
        if (rating is { } value) _seasonRatings.Add(new SeasonRating(season, value));
    }

    /// <summary>Ends the viewing in progress; <paramref name="viewers"/> (null = unchanged) gives the ratings and reviews.</summary>
    internal void Close(string outcome, DateOnly finishedOn, DateOnly today, string? reason, IReadOnlyList<ViewerInput>? viewers,
        Guid householdId, bool series)
    {
        var previous = Outcome;
        Outcome = outcome;
        try
        {
            Correct(StartedOn, finishedOn, reason, today);
            if (viewers is not null) SetViewers(viewers, householdId, series);
        }
        catch (ArgumentException)
        {
            Outcome = previous;
            FinishedOn = null;
            AbandonReason = null;
            throw;
        }
    }

    internal void Reopen()
    {
        Outcome = "watching";
        FinishedOn = null;
        AbandonReason = null;
        StartedOn ??= _ticks.Min(t => t.WatchedOn);
        if (StartedOn is null) throw new ArgumentException("Ce visionnage n'a pas de date de début : corrige-le avant de le reprendre.");
    }

    internal void Correct(DateOnly? startedOn, DateOnly? finishedOn, string? reason, DateOnly today)
    {
        if (Outcome == "watching")
        {
            if (startedOn is null) throw new ArgumentException("Un visionnage en cours a une date de début.");
            if (finishedOn is not null) throw new ArgumentException("Un visionnage en cours n'a pas de date de fin.");
        }
        if (startedOn > today || finishedOn > today) throw new ArgumentException("Un visionnage ne se date pas dans le futur.");
        if (startedOn is { } s && finishedOn is { } f && f < s) throw new ArgumentException("La fin d'un visionnage vient après son début.");
        StartedOn = startedOn;
        FinishedOn = finishedOn;
        AbandonReason = Outcome == "abandoned" ? ScreenTitle.Clean(reason, ScreenTitle.MaxReasonLength, "Raison") : null;
    }

    /// <summary>
    /// Replaces who saw the viewing: at least one profile, each once, one only for a series; a rating and a review only when
    /// it was watched to the end. A profile already there keeps its row.
    /// </summary>
    internal void SetViewers(IReadOnlyList<ViewerInput> viewers, Guid householdId, bool series)
    {
        if (viewers.Count == 0) throw new ArgumentException("Dis qui a vu ce visionnage : au moins un profil.");
        if (viewers.Any(v => v.MemberProfileId == Guid.Empty)) throw new ArgumentException("Profil obligatoire.");
        if (viewers.Select(v => v.MemberProfileId).Distinct().Count() != viewers.Count)
            throw new ArgumentException("Un profil figure deux fois dans ce visionnage.");
        if (series && viewers.Count != 1) throw new ArgumentException("Une série se suit pour un seul profil.");
        var clean = viewers.Select(v =>
        {
            if (v.Rating is < 0 or > 10) throw new ArgumentException("Note : un entier de 0 à 10.");
            var review = ScreenTitle.Clean(v.Review, MaxReviewLength, "Avis");
            if (Outcome != "watched" && (v.Rating is not null || review is not null))
                throw new ArgumentException(Outcome == "watching"
                    ? "La note et l'avis se donnent en terminant le visionnage."
                    : "Un visionnage abandonné n'est pas noté.");
            return v with { Review = review };
        }).ToList();
        _viewers.RemoveAll(v => clean.All(c => c.MemberProfileId != v.MemberProfileId));
        foreach (var input in clean)
        {
            if (ViewerOf(input.MemberProfileId) is { } existing) existing.Update(input.Rating, input.Review);
            else _viewers.Add(new ScreenViewer(householdId, input.MemberProfileId, input.Rating, input.Review));
        }
    }

    internal void RemoveViewer(Guid profileId) => _viewers.RemoveAll(v => v.MemberProfileId == profileId);
}

/// <summary>A profile of the household who saw a viewing, with their own rating 0..10 and review.</summary>
public sealed class ScreenViewer
{
    public Guid Id { get; private set; }
    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public int? Rating { get; private set; }
    public string? Review { get; private set; }

    private ScreenViewer() { }

    internal ScreenViewer(Guid householdId, Guid memberProfileId, int? rating, string? review)
    {
        Id = Guid.NewGuid();
        HouseholdId = householdId;
        MemberProfileId = memberProfileId;
        Update(rating, review);
    }

    internal void Update(int? rating, string? review)
    {
        Rating = rating;
        Review = review;
    }
}

/// <summary>An episode seen in a viewing, on a day (unknown for an old viewing).</summary>
public sealed class EpisodeTick
{
    public Guid Id { get; private set; }
    public Guid EpisodeId { get; private set; }
    public DateOnly? WatchedOn { get; private set; }

    private EpisodeTick() { }

    internal EpisodeTick(Guid episodeId, DateOnly? watchedOn)
    {
        Id = Guid.NewGuid();
        EpisodeId = episodeId;
        WatchedOn = watchedOn;
    }
}

/// <summary>A season's 0..10 rating within one viewing.</summary>
public sealed class SeasonRating
{
    public Guid Id { get; private set; }
    public int Season { get; private set; }
    public int Rating { get; private set; }

    private SeasonRating() { }

    internal SeasonRating(int season, int rating)
    {
        Id = Guid.NewGuid();
        Season = season;
        Rating = rating;
    }
}
