using LifeOS.Domain.Sports;

namespace LifeOS.Domain.Tests.Sports;

/// <summary>ADR 0040, lot 2: the WOD of a CrossFit session, its movements and its score by format.</summary>
public sealed class SessionWodTests
{
    private static SportSession Session()
    {
        var day = new DateOnly(2026, 12, 20);
        var start = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        return SportSession.Create(Guid.NewGuid(), Guid.NewGuid(),
            new SportSessionValues(day, start, start.AddHours(1), "crossfit", null, 60, null, null, null, null, null, null, ""), day, start);
    }

    private static WodValues Fran(int? seconds = 312) => new("Fran", "fortime", 10, seconds, null, null, null, null, null);

    [Fact]
    public void A_wod_keeps_its_ordered_movements_and_formats_its_score()
    {
        var session = Session();
        var thruster = Guid.NewGuid();
        var pullUp = Guid.NewGuid();
        session.SetWod(Fran(), [new WodMovementValues(thruster, " 21-15-9 ", 43, false), new WodMovementValues(pullUp, "21-15-9", null, true)], DateTimeOffset.UtcNow);
        Assert.Equal("5:12", session.Wod!.ScoreLabel());
        Assert.Equal([thruster, pullUp], session.OrderedWodMovements.Select(m => m.ExerciseId));
        Assert.Equal("21-15-9", session.WodMovements[0].Reps);

        Assert.True(session.ClearWod(DateTimeOffset.UtcNow));
        Assert.Null(session.Wod);
        Assert.Empty(session.WodMovements);
        Assert.False(session.ClearWod(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void The_score_takes_only_the_fields_of_its_format()
    {
        var session = Session();
        var now = DateTimeOffset.UtcNow;
        Assert.Throws<ArgumentException>(() => session.SetWod(new WodValues("Cindy", "amrap", 20, 300, null, null, null, null, null), [], now));
        Assert.Throws<ArgumentException>(() => session.SetWod(new WodValues("Cindy", "bogus", 20, null, null, null, null, null, null), [], now));
        Assert.Throws<ArgumentException>(() => session.SetWod(new WodValues(" ", "amrap", 20, null, null, null, null, null, null), [], now));
        Assert.Throws<ArgumentException>(() => session.SetWod(Fran(), Enumerable.Range(0, 21).Select(_ => new WodMovementValues(Guid.NewGuid(), null, null, false)).ToList(), now));
        Assert.Throws<ArgumentException>(() => session.SetWod(Fran(), [new WodMovementValues(Guid.Empty, null, null, false)], now));

        session.SetWod(new WodValues("Cindy", "amrap", 20, null, 18, 5, null, null, null), [], now);
        Assert.Equal("18 tours + 5", session.Wod!.ScoreLabel());
        session.SetWod(new WodValues("Back squat", "force", null, null, null, 5, 102.5m, null, null), [], now);
        Assert.Equal("102,5 kg × 5", session.Wod!.ScoreLabel());
        session.SetWod(new WodValues("Sans score", "fortime", null, null, null, null, null, null, null), [], now);
        Assert.Null(session.Wod!.ScoreLabel());
    }

    [Fact]
    public void Scores_compare_by_format_and_only_within_a_format()
    {
        var session = Session();
        var now = DateTimeOffset.UtcNow;
        session.SetWod(Fran(300), [], now);
        var fast = session.Wod!;
        session.SetWod(Fran(312), [], now);
        var slow = session.Wod!;
        Assert.True(fast.Better(slow) > 0);
        Assert.True(slow.Better(fast) < 0);
        Assert.Equal(0, slow.Better(slow));

        session.SetWod(new WodValues("Cindy", "amrap", 20, null, 18, 5, null, null, null), [], now);
        var amrap = session.Wod!;
        session.SetWod(new WodValues("Cindy", "amrap", 20, null, 18, 9, null, null, null), [], now);
        Assert.True(session.Wod!.Better(amrap) > 0);
        Assert.Null(amrap.Better(fast));
    }
}
