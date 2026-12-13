// src/api/tests/Lynxi.Domain.Tests/TimerAndAlertTests.cs
// Rules that the prototype did not need because it had no server: turning a timer's start and stop into per-day sessions (ADR 0005),
// and deciding when a "needs attention" flag is new enough to alert the clinician again.
using Xunit;

namespace Lynxi.Domain.Tests;

public class TimerAndAlertTests
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    private static readonly Guid Id = Guid.Parse("11111111-2222-3333-4444-555555555555");

    /// <summary>A Paris wall-clock time in November 2026 (UTC+1).</summary>
    private static DateTimeOffset At(int day, int hour, int minute, int second = 0) => new(2026, 11, day, hour, minute, second, TimeSpan.FromHours(1));

    [Fact(DisplayName = "a session inside one day is one row with the phone's id, in whole minutes")]
    public void OneDay()
    {
        var part = Assert.Single(TimerSessions.Split(Id, At(24, 8, 0), At(24, 9, 30, 29), Paris));
        Assert.Equal((Id, new DateOnly(2026, 11, 24), 90), (part.Id, part.Day, part.Minutes));
    }

    [Fact(DisplayName = "a few seconds still count as one minute, as in the prototype")]
    public void MinimumOneMinute() =>
        Assert.Equal(1, Assert.Single(TimerSessions.Split(Id, At(24, 8, 0), At(24, 8, 0, 10), Paris)).Minutes);

    [Fact(DisplayName = "a session across midnight is split so each day gets its own minutes")]
    public void SplitAtMidnight()
    {
        var parts = TimerSessions.Split(Id, At(24, 23, 30), At(25, 0, 45), Paris);
        Assert.Equal([(new DateOnly(2026, 11, 24), 30), (new DateOnly(2026, 11, 25), 45)], parts.Select(p => (p.Day, p.Minutes)));
        Assert.Equal(Id, parts[0].Id);
        Assert.NotEqual(Id, parts[1].Id);
        Assert.Equal(At(25, 0, 0), parts[1].StartedAt);
        Assert.Equal(parts.Select(p => p.Id), TimerSessions.Split(Id, At(24, 23, 30), At(25, 0, 45), Paris).Select(p => p.Id)); // a retried sync gives the same ids
    }

    [Fact(DisplayName = "midnight is the practice's midnight, not the server's")]
    public void PracticeMidnight()
    {
        // 23:30 UTC on the 24th is already 00:30 on the 25th in Paris.
        var part = Assert.Single(TimerSessions.Split(Id, new DateTimeOffset(2026, 11, 24, 23, 30, 0, TimeSpan.Zero), new DateTimeOffset(2026, 11, 24, 23, 50, 0, TimeSpan.Zero), Paris));
        Assert.Equal(new DateOnly(2026, 11, 25), part.Day);
    }

    [Fact(DisplayName = "a timer forgotten for days is capped at 24 hours from its start")]
    public void CappedAtADay()
    {
        var parts = TimerSessions.Split(Id, At(20, 18, 0), At(24, 9, 0), Paris);
        Assert.Equal([(new DateOnly(2026, 11, 20), 360), (new DateOnly(2026, 11, 21), 1080)], parts.Select(p => (p.Day, p.Minutes)));
    }

    [Fact(DisplayName = "a stop before the start gives nothing")]
    public void StopBeforeStart() => Assert.Empty(TimerSessions.Split(Id, At(24, 9, 0), At(24, 8, 0), Paris));

    private static TreatmentSnapshot Silent(DateOnly lastSession) => new()
    {
        FirstVisitDate = new DateOnly(2026, 10, 1),
        AmblyopicEye = Eye.Left,
        Current = new PrescriptionPeriod(PatchingRegime.SixHours, new DateOnly(2026, 10, 1)),
        Sessions = [new LoggedSession(lastSession, 360)],
        Visits = [new RecordedVisit(VisitKind.First, new DateOnly(2026, 10, 1)), new RecordedVisit(VisitKind.Day10, new DateOnly(2026, 10, 11)), new RecordedVisit(VisitKind.Month1, new DateOnly(2026, 10, 31))],
    };

    [Fact(DisplayName = "a high flag's episode starts on the first day it showed without a break")]
    public void EpisodeStart()
    {
        var today = new DateOnly(2026, 11, 24);
        var p = Silent(new DateOnly(2026, 11, 18)); // silent on 19, 20, 21: flagged from the 22nd
        Assert.Equal(new DateOnly(2026, 11, 22), Alerts.EpisodeStart(p, today, FlagCode.NoLogs));
        Assert.Null(Alerts.EpisodeStart(Silent(new DateOnly(2026, 11, 23)), today, FlagCode.NoLogs)); // not flagged today
    }
}
