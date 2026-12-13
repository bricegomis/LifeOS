using LifeOS.Domain.Planning;

namespace LifeOS.Domain.Tests.Planning;

/// <summary>ADR 0036: planned sport sessions, their states, the matching with done sessions and the goals' planned part.</summary>
public sealed class PlannedSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 13);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Profile = Guid.NewGuid();

    private static PlannedSession Run(DateOnly day, int hour = 7, int duration = 45)
    {
        var session = PlannedSession.Plan(Household, Profile, day, new TimeOnly(hour, 0), duration, Now);
        session.Describe(new PlannedSessionValues("running", DistanceKm: 8.456m), Now);
        return session;
    }

    [Theory]
    [InlineData(5, 45, 60)]
    [InlineData(20, 30, 45)]
    [InlineData(7, 10, 60)]
    [InlineData(7, 0, 10)]
    [InlineData(7, 0, 50)]
    public void A_session_stays_between_6_and_21_by_steps_of_15_minutes(int hour, int minute, int duration) =>
        Assert.Throws<ArgumentException>(() => PlannedSession.Plan(Household, Profile, Today, new TimeOnly(hour, minute), duration, Now));

    [Fact]
    public void A_session_has_a_template_or_a_routine_and_a_known_reminder()
    {
        var session = Run(Today);
        Assert.Equal((8.46m, new TimeOnly(7, 45)), (session.DistanceKm, session.End));
        Assert.Throws<ArgumentException>(() => session.Describe(new PlannedSessionValues("running", Guid.NewGuid(), "Footing", Guid.NewGuid(), "Gainage"), Now));
        Assert.Throws<ArgumentException>(() => session.Describe(new PlannedSessionValues("running", RemindMinutesBefore: 30), Now));
        Assert.Throws<ArgumentException>(() => session.Describe(new PlannedSessionValues(" "), Now));
        session.Describe(new PlannedSessionValues("bodyweight", RoutineId: Guid.NewGuid(), RoutineName: "Gainage", RemindMinutesBefore: 15), Now);
        Assert.Equal(("Gainage", null, 15, false), (session.RoutineName, session.TemplateName, session.RemindMinutesBefore, session.IsMatchable));
    }

    [Fact]
    public void A_session_is_planned_then_to_validate_once_its_day_has_passed_unless_something_did_it()
    {
        var session = Run(Today);
        Assert.Equal("planned", session.StateOn(Today, false));
        Assert.Equal("tovalidate", session.StateOn(Today.AddDays(1), false));
        Assert.Equal("done", session.StateOn(Today.AddDays(1), true));
        Assert.Throws<ArgumentException>(() => Run(Today.AddDays(1)).MarkDone(null, Today, Now));

        session.MarkNotDone("  genou  ", Today.AddDays(1), Now);
        Assert.Equal(("notdone", "genou", false), (session.StateOn(Today.AddDays(1), true), session.OutcomeReason, session.IsMatchable));
        var created = Guid.NewGuid();
        session.MarkDone(created, Today.AddDays(1), Now);
        Assert.Equal(("done", null, created), (session.StateOn(Today.AddDays(1), false), session.OutcomeReason, session.DoneSessionId));
        session.ClearOutcome(Now);
        Assert.Equal(("tovalidate", null, true), (session.StateOn(Today.AddDays(1), false), session.DoneSessionId, session.IsMatchable));
    }

    [Fact]
    public void A_proposed_session_waits_then_is_accepted_refused_or_expired()
    {
        var proposed = PlannedSession.Propose(Household, Profile, Guid.NewGuid(), Today, new TimeOnly(18, 0), 60, Today, Now);
        proposed.Describe(new PlannedSessionValues("crossfit"), Now);
        Assert.Equal(("pending", false), (proposed.StateOn(Today, false), proposed.IsMatchable));
        Assert.Equal("expired", proposed.StateOn(Today.AddDays(1), false));
        Assert.Throws<ArgumentException>(() => proposed.MarkDone(null, Today, Now));
        proposed.Accept(Today, Now);
        Assert.Equal(("planned", true), (proposed.StateOn(Today, false), proposed.IsInPlan));

        var refused = PlannedSession.Propose(Household, Profile, Guid.NewGuid(), Today, new TimeOnly(18, 0), 60, Today, Now);
        refused.Refuse("trop chargé", Today, Now);
        Assert.Equal(("refused", "trop chargé"), (refused.StateOn(Today, false), refused.RefuseReason));
        Assert.Throws<ArgumentException>(() => refused.CheckEditable(Today));
        Assert.Throws<ArgumentException>(() => PlannedSession.Propose(Household, Profile, Guid.NewGuid(), Today.AddDays(-1), new TimeOnly(8, 0), 60, Today, Now));
    }

    [Theory]
    [InlineData("running", "crossfit", true)]
    [InlineData("crossfit", "running", true)]
    [InlineData("swimming", "strength", true)]
    [InlineData("cycling", "cycling", true)]
    [InlineData("crossfit", "cycling", false)]
    [InlineData("cycling", "running", false)]
    [InlineData("running", "walking", false)]
    [InlineData("walking", "walking", false)]
    public void Families_decide_what_a_done_session_validates(string planned, string done, bool compatible) =>
        Assert.Equal(compatible, SessionMatching.Compatible(planned, done));

    [Fact]
    public void A_done_session_validates_the_closest_planned_session_of_its_day_the_same_sport_first()
    {
        var day = Today;
        var morningRide = new PlanSlot(Guid.NewGuid(), day, new TimeOnly(8, 0), "cycling");
        var eveningRide = new PlanSlot(Guid.NewGuid(), day, new TimeOnly(18, 0), "cycling");
        var hiit = new PlanSlot(Guid.NewGuid(), day, new TimeOnly(19, 0), "crossfit");
        var run = new PlanSlot(Guid.NewGuid(), day, new TimeOnly(19, 0), "running");
        var tomorrow = new PlanSlot(Guid.NewGuid(), day.AddDays(1), new TimeOnly(19, 0), "running");
        var doneRide1 = new DoneSlot(Guid.NewGuid(), day, new TimeOnly(8, 10), "cycling");
        var doneRide2 = new DoneSlot(Guid.NewGuid(), day, new TimeOnly(17, 50), "cycling");
        var doneRun = new DoneSlot(Guid.NewGuid(), day, new TimeOnly(19, 30), "running");
        var walk = new DoneSlot(Guid.NewGuid(), day, new TimeOnly(12, 0), "walking");

        var pairs = SessionMatching.Match([morningRide, eveningRide, hiit, run, tomorrow], [doneRide1, doneRide2, doneRun, walk]);

        Assert.Equal(doneRide1.Id, pairs[morningRide.Id]);
        Assert.Equal(doneRide2.Id, pairs[eveningRide.Id]);
        Assert.Equal(doneRun.Id, pairs[run.Id]);
        Assert.False(pairs.ContainsKey(hiit.Id));
        Assert.False(pairs.ContainsKey(tomorrow.Id));
        Assert.DoesNotContain(walk.Id, pairs.Values);
    }

    [Fact]
    public void The_HIIT_done_takes_the_place_of_the_planned_run()
    {
        var run = new PlanSlot(Guid.NewGuid(), Today, new TimeOnly(18, 0), "running");
        var hiit = new DoneSlot(Guid.NewGuid(), Today, new TimeOnly(18, 30), "crossfit");
        Assert.Equal(hiit.Id, SessionMatching.Match([run], [hiit])[run.Id]);
    }

    [Fact]
    public void Planned_sessions_add_to_goals_with_the_goals_own_rules()
    {
        var template = Guid.NewGuid();
        var planned = new List<PlannedAmount>
        {
            new("running", null, 45, 8), new("running", template, 60, 10.5m), new("walking", null, 30, 3), new("crossfit", null, 60, null),
        };
        Assert.Equal(2, PlannedGoals.Amount(new GoalShape("sport", null, "running", null, []), planned));
        Assert.Equal(1, PlannedGoals.Amount(new GoalShape("template", template, null, null, []), planned));
        Assert.Equal(3, PlannedGoals.Amount(new GoalShape("sessions", null, null, null, ["walking"]), planned));
        Assert.Equal(18.5m, PlannedGoals.Amount(new GoalShape("volume", null, "running", "km", []), planned));
        Assert.Equal(2.75m, PlannedGoals.Amount(new GoalShape("volume", null, null, "hours", ["walking"]), planned));
        Assert.Equal(0, PlannedGoals.Amount(new GoalShape("volume", null, null, "kcal", []), planned));
    }
}
