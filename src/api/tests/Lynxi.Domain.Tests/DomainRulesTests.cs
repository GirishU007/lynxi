// src/api/tests/Lynxi.Domain.Tests/DomainRulesTests.cs
// Port of reference/prototype/tests/domain.test.js, tests 1 to 10, one for one and with the same numbers.
// Test 11 (the demo data) lives in Lynxi.Api.Tests/DemoSeedTests.cs because the seed is not domain code.
using Xunit;

namespace Lynxi.Domain.Tests;

public class DomainRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 24);

    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static LoggedSession S(DateOnly day, int minutes) => new(day, minutes);

    /// <summary>One session of the given length on each of the n days before today.</summary>
    private static IEnumerable<LoggedSession> DaysOf(int n, int minutes) =>
        Enumerable.Range(1, n).Select(i => S(Today.AddDays(-i), minutes));

    private static TreatmentSnapshot Child(PatchingRegime regime, IEnumerable<LoggedSession> sessions) => new()
    {
        FirstVisitDate = D(2026, 10, 1),
        AmblyopicEye = Eye.Left,
        Current = new PrescriptionPeriod(regime, D(2026, 10, 1)),
        Sessions = sessions.ToList(),
        Visits =
        [
            new RecordedVisit(VisitKind.First, D(2026, 10, 1)),
            new RecordedVisit(VisitKind.Day10, D(2026, 10, 11)),
            new RecordedVisit(VisitKind.Month1, D(2026, 10, 31)),
        ],
    };

    private static FlagCode[] Codes(TreatmentSnapshot p) => Flags.For(p, Today).Select(f => f.Code).ToArray();

    [Fact(DisplayName = "dates and formats follow the house style")]
    public void DatesAndFormats()
    {
        Assert.Equal(D(2026, 10, 31), D(2026, 11, 23).AddDays(-23));
        Assert.Equal(23, Days.Between(D(2026, 10, 31), D(2026, 11, 23)));
        Assert.Equal("3 Nov 2026", Formats.Date(D(2026, 11, 3)));
        Assert.Equal("1 h 45", Formats.Minutes(105));
    }

    [Fact(DisplayName = "SME: the four regimes and their daily time")]
    public void FourRegimes()
    {
        Assert.Equal(["six-hours", "school-hours", "all-day", "day-and-night"], Regimes.All.Select(Regimes.Code));
        Assert.Equal(360, Regimes.DailyMinutes(Regimes.Parse("six-hours")));
        Assert.Equal(480, Regimes.DailyMinutes(Regimes.Parse("school-hours")));
        Assert.Equal(720, Regimes.DailyMinutes(Regimes.Parse("all-day")));
        Assert.Equal(1440, Regimes.DailyMinutes(Regimes.Parse("day-and-night")));
        Assert.Throws<ArgumentException>(() => Regimes.DailyMinutes(Regimes.Parse("two-hours")));
        Assert.Throws<ArgumentOutOfRangeException>(() => Regimes.DailyMinutes((PatchingRegime)99));
    }

    [Fact(DisplayName = "SME Q1: split sessions add up; a day is capped at 100%")]
    public void SplitSessionsAndCap()
    {
        var p = Child(PatchingRegime.SixHours, [S(Today, 180), S(Today, 120), S(D(2026, 11, 23), 700)]);
        Assert.Equal(300, Adherence.LoggedMinutes(p, Today));
        Assert.Equal(83, Adherence.DayPercent(p, Today));
        Assert.False(Adherence.GoalMet(p, Today));
        Assert.Equal(100, Adherence.DayPercent(p, D(2026, 11, 23)));
    }

    [Fact(DisplayName = "SME Q14: adherence is judged over 5 completed days, today excluded")]
    public void FiveDayWindow()
    {
        // The prototype adds a 0.0001-minute session six days back to show that days outside the window are ignored.
        // Sessions are whole minutes here, so it is ported as 1 minute; no asserted number changes.
        var p = Child(PatchingRegime.SixHours, [S(Today, 360), .. DaysOf(5, 180), S(Today.AddDays(-6), 1)]);
        Assert.Equal(5, DomainRules.AdherenceWindowDays);
        Assert.Equal(50, Adherence.WindowPercent(p, Today));
        var one = Child(PatchingRegime.SixHours, [S(Today.AddDays(-1), 1440)]);
        Assert.Equal(20, Adherence.WindowPercent(one, Today)); // one long day cannot make up for four missed days
    }

    [Fact(DisplayName = "SME N17: a skin report keeps its flag for 7 days in all, the day of the report included")]
    public void SkinFlagLastsSevenDays()
    {
        TreatmentSnapshot Reported(int daysAgo) => Child(PatchingRegime.SixHours, DaysOf(5, 360)) with { DayReports = [new HardDay(Today.AddDays(-daysAgo), HardDayReason.Skin)] };
        Assert.Equal([FlagCode.Skin], Codes(Reported(0)));
        Assert.Equal([FlagCode.Skin], Codes(Reported(6)));
        Assert.Empty(Codes(Reported(7))); // the prototype still flagged this eighth day
    }

    [Fact(DisplayName = "SME N18: a control turns overdue, on the pathway and as a flag, on the same day: 7 days late")]
    public void ControlOverdueAtSevenDays()
    {
        var p = Child(PatchingRegime.SixHours, []) with
        {
            Visits = [new RecordedVisit(VisitKind.First, D(2026, 10, 1)), new RecordedVisit(VisitKind.Day10, D(2026, 10, 11))],
        };
        var due = Controls.Schedule(p, Today).Single(c => c.Kind == VisitKind.Month1).DueDate;
        ControlState StateAt(int late) => Controls.Schedule(p, due.AddDays(late)).Single(c => c.Kind == VisitKind.Month1).State;
        bool FlaggedAt(int late) => Flags.For(p, due.AddDays(late)).Any(f => f.Code == FlagCode.ControlOverdue);

        Assert.Equal(ControlState.Upcoming, StateAt(-4));
        Assert.Equal(ControlState.Due, StateAt(-3));
        Assert.Equal(ControlState.Due, StateAt(6)); // the prototype called this overdue from 4 days late
        Assert.False(FlaggedAt(6));
        Assert.Equal(ControlState.Overdue, StateAt(7));
        Assert.True(FlaggedAt(7));
    }

    [Fact(DisplayName = "flags: silence, low adherence, kept on past the alarm, skin, unseen change, overdue control")]
    public void AllFlags()
    {
        Assert.Equal([FlagCode.NoLogs], Codes(Child(PatchingRegime.SixHours, [S(Today.AddDays(-5), 360)])));
        Assert.Equal([FlagCode.LowAdherence], Codes(Child(PatchingRegime.SixHours, DaysOf(5, 120))));
        Assert.Empty(Codes(Child(PatchingRegime.SixHours, DaysOf(5, 360))));
        Assert.Equal([FlagCode.OverTime], Codes(Child(PatchingRegime.SixHours, [.. DaysOf(4, 360), S(Today.AddDays(-5), 420)])));
        // under an hour past the alarm is not flagged
        Assert.Empty(Codes(Child(PatchingRegime.SixHours, [.. DaysOf(4, 360), S(Today.AddDays(-5), 400)])));
        Assert.Equal(
            [FlagCode.Skin],
            Codes(Child(PatchingRegime.SixHours, DaysOf(5, 360)) with { DayReports = [new HardDay(D(2026, 11, 21), HardDayReason.Skin)] }));
        Assert.Equal(
            [FlagCode.Unacknowledged],
            Codes(Child(PatchingRegime.SixHours, DaysOf(5, 360)) with { Pending = new PendingInstruction(D(2026, 11, 20), false) }));
        Assert.Equal(
            [FlagCode.ControlOverdue],
            Codes(Child(PatchingRegime.SixHours, DaysOf(5, 360)) with
            {
                Visits = [new RecordedVisit(VisitKind.First, D(2026, 10, 1)), new RecordedVisit(VisitKind.Day10, D(2026, 10, 11))],
            }));
    }

    [Fact(DisplayName = "SME: controls fall 10 days, 1, 2 and 3 months after the first visit")]
    public void ControlSchedule()
    {
        var p = Child(PatchingRegime.SixHours, []);
        var c = Controls.Schedule(p, Today);
        Assert.Equal([D(2026, 10, 11), D(2026, 10, 31), D(2026, 12, 1), D(2026, 12, 31)], c.Select(x => x.DueDate));
        Assert.Equal([ControlState.Done, ControlState.Done, ControlState.Upcoming, ControlState.Upcoming], c.Select(x => x.State));
        Assert.Equal(VisitKind.Month2, Controls.Next(p, Today)!.Kind);
    }

    [Fact(DisplayName = "SME: lifecycle is patching, then consolidation with a filter, then a final control")]
    public void Lifecycle()
    {
        var p = Child(PatchingRegime.SixHours, DaysOf(5, 360));
        Assert.Equal(TreatmentPhase.Patching, Treatment.Phase(p));
        Assert.NotNull(Treatment.ValidateCompletion(p)); // cannot complete from patching
        Assert.NotNull(Treatment.ValidateConsolidation(p, (ConsolidationFilter)99)); // only Ryser or Press-On
        Assert.Null(Treatment.ValidateConsolidation(p, ConsolidationFilter.Ryser));
        p = p with { Consolidation = new ConsolidationStart(ConsolidationFilter.Ryser, Today) };
        Assert.Equal(TreatmentPhase.Consolidation, Treatment.Phase(p));
        Assert.Equal(0, Adherence.PrescribedMinutes(p, Today)); // nothing to time in consolidation
        Assert.Equal(360, Adherence.PrescribedMinutes(p, Today.AddDays(-1))); // earlier days keep their regime
        Assert.NotNull(Treatment.ValidateRegimeChange(p, PatchingRegime.AllDay)); // no regime change after patching
        Assert.Equal(RuleViolation.FinalControlMissing, Treatment.ValidateCompletion(p)); // needs the final control first
        p = p with { Visits = [.. p.Visits, new RecordedVisit(VisitKind.Final, Today)] };
        Assert.Null(Treatment.ValidateCompletion(p));
        p = p with { CompletedDate = Today };
        Assert.Equal(ChildStatus.Completed, Status.For(p, Today));
    }

    [Fact(DisplayName = "regime history scores earlier days against the regime in force then")]
    public void RegimeHistory()
    {
        var p = Child(PatchingRegime.AllDay, []) with
        {
            Current = new PrescriptionPeriod(PatchingRegime.AllDay, D(2026, 11, 20)),
            Earlier = [new PrescriptionPeriod(PatchingRegime.SixHours, D(2026, 10, 1), D(2026, 11, 20))],
        };
        Assert.Equal(360, Adherence.PrescribedMinutes(p, D(2026, 11, 19)));
        Assert.Equal(720, Adherence.PrescribedMinutes(p, D(2026, 11, 20)));
        Assert.Equal(0, Adherence.PrescribedMinutes(p, D(2026, 9, 1)));
        Assert.Equal(RuleViolation.SameRegime, Treatment.ValidateRegimeChange(p, PatchingRegime.AllDay));
        Assert.Null(Treatment.ValidateRegimeChange(p, PatchingRegime.DayAndNight));
    }

    [Theory(DisplayName = "SME Q3: game tier comes from the baseline acuity of the amblyopic eye")]
    [InlineData(1, GameTier.A)]
    [InlineData(2, GameTier.A)]
    [InlineData(3, GameTier.B)]
    [InlineData(5, GameTier.B)]
    [InlineData(6, GameTier.C)]
    [InlineData(null, null)] // "Not measurable"
    public void GameTierFromBaseline(int? baselineTenths, GameTier? expected)
    {
        var p = Child(PatchingRegime.SixHours, []) with
        {
            Acuity = [new AcuityReading(D(2026, 10, 1), Eye.Left, baselineTenths), new AcuityReading(D(2026, 11, 1), Eye.Left, 9)],
        };
        Assert.Equal(expected, GameTiers.For(p));
    }

    [Fact(DisplayName = "session validation: whole minutes, at most 24 hours")]
    public void SessionValidation()
    {
        Assert.Null(Treatment.ValidateSession(30));
        Assert.Null(Treatment.ValidateSession(1440));
        Assert.NotNull(Treatment.ValidateSession(0));
        Assert.NotNull(Treatment.ValidateSession(12.5));
        Assert.NotNull(Treatment.ValidateSession(1441));
    }

    [Theory(DisplayName = "percentages round halves up, as the prototype does")]
    [InlineData(0.5, 1)]
    [InlineData(2.5, 3)]
    [InlineData(82.5, 83)]
    [InlineData(83.33, 83)]
    public void RoundsHalvesUp(double value, int expected) => Assert.Equal(expected, Rounding.HalfUp(value));
}
