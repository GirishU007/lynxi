// src/api/tests/Lynxi.Api.Tests/ParentApiTests.cs
// Acceptance criteria M1 to M7 of docs/01-functional-specifications.md, section 3.1, as far as the API can prove them.
// What only a phone can prove (the timer surviving a closed app, the alarm) is tested in Phase 4.
using System.Net;
using Lynxi.Api.Features;
using Lynxi.Api.Features.Family;
using Lynxi.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Lynxi.Api.Tests;

[Collection(ApiCollection.Name)]
public class ParentApiTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string Lea = $"/api/children/{ApiFixture.Lea}";

    /// <summary>A Paris wall-clock time on a day counted from the test's "today" (24 Nov 2026).</summary>
    private static DateTimeOffset At(int dayOffset, int hour, int minute = 0) =>
        new DateTimeOffset(2026, 11, 24, hour, minute, 0, TimeSpan.FromHours(1)).AddDays(dayOffset);

    private static SyncSessionsRequest Run(DateTimeOffset start, DateTimeOffset stop, Guid? id = null) => new([new TimerSessionInput(id ?? Guid.NewGuid(), start, stop, null)]);

    [Fact(DisplayName = "M1, M6: today shows the plan, the eye to cover, adherence and the next control, and never a result")]
    public async Task Today()
    {
        await api.ResetAsync();
        var parent = api.Parent();
        var today = await parent.GetAsync<ParentTodayDto>("/api/me/child");

        Assert.Equal(("Léa", TreatmentPhase.Patching, Eye.Right, PatchingRegime.SixHours), (today.FirstName, today.Phase, today.EyeToCover, today.Prescription!.Regime));
        Assert.Equal(2, today.SessionsToday.Count);
        Assert.NotNull(today.WindowAdherencePercent);
        Assert.NotNull(today.Adherence28Percent);
        Assert.Equal(28, today.Last28Days.Count);
        Assert.Equal(VisitKind.Month2, today.Controls.First(c => c.State != ControlState.Done).Kind);
        Assert.Equal(("Choose the bedtime story", 9, false), (today.Rewards.Treat, today.Rewards.Stickers.Count, today.Rewards.OpenedToday));
        Assert.Equal((true, new TimeOnly(7, 30)), (today.Reminder!.Enabled, today.Reminder.AtTime));

        // Rule 4: nothing that looks like a result anywhere in what the phone receives.
        var raw = (await parent.GetStringAsync("/api/me/child", Ct)).ToLowerInvariant();
        Assert.All(new[] { "acuity", "tenths", "lang", "tno", "note", "flag", "status" }, word => Assert.DoesNotContain(word, raw));

        var jade = await api.Parent(ApiFixture.JadeParent).GetAsync<ParentTodayDto>("/api/me/child");
        Assert.Equal((TreatmentPhase.Consolidation, 0), (jade.Phase, jade.DailyMinutes)); // no timer in consolidation
    }

    [Fact(DisplayName = "M2: sessions add up, a retried sync changes nothing, and only today's session can be removed")]
    public async Task Sessions()
    {
        await api.ResetAsync();
        var parent = api.Parent();
        var id = Guid.NewGuid();
        var first = await parent.PostAsync(Lea + "/sessions", Run(At(0, 16), At(0, 16, 20), id)).ReadAsync<ParentTodayDto>();
        Assert.Equal(320, first.LoggedMinutesToday); // SME Q1: several sessions in a day count in full
        var again = await parent.PostAsync(Lea + "/sessions", Run(At(0, 16), At(0, 16, 20), id)).ReadAsync<ParentTodayDto>();
        Assert.Equal((320, 3), (again.LoggedMinutesToday, again.SessionsToday.Count));

        await parent.DeleteAsync($"{Lea}/sessions/{id}", Ct).StatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(300, (await parent.GetAsync<ParentTodayDto>("/api/me/child")).LoggedMinutesToday);

        Guid yesterday;
        await using (var db = api.OwnerContext())
            yesterday = await db.PatchSessions.IgnoreQueryFilters().Where(s => s.ChildId == ApiFixture.Lea && s.Day == ApiFixture.Today.AddDays(-1)).Select(s => s.Id).FirstAsync(Ct);
        await parent.DeleteAsync($"{Lea}/sessions/{yesterday}", Ct).RefusedAsync(RuleViolation.SessionNotToday);
    }

    [Fact(DisplayName = "sessions are cut at the practice's midnight, refused in the future or before the first visit, and refused outside patching")]
    public async Task SessionEdges()
    {
        await api.ResetAsync();
        var parent = api.Parent();
        await using (var db = api.OwnerContext()) // start from a clean yesterday evening
            await db.PatchSessions.IgnoreQueryFilters().Where(s => s.ChildId == ApiFixture.Lea && s.Day >= ApiFixture.Today.AddDays(-1)).ExecuteDeleteAsync(Ct);

        var today = await parent.PostAsync(Lea + "/sessions", Run(At(-1, 23, 30), At(0, 0, 45))).ReadAsync<ParentTodayDto>();
        Assert.Equal(45, today.LoggedMinutesToday);
        Assert.Equal(30, today.Last28Days[^2].LoggedMinutes);

        await parent.PostAsync(Lea + "/sessions", Run(At(0, 17), At(0, 19))).RefusedAsync(RuleViolation.SessionOutOfRange); // it is 18:00
        await parent.PostAsync(Lea + "/sessions", Run(At(-60, 9), At(-60, 10))).RefusedAsync(RuleViolation.SessionOutOfRange); // before the first visit
        await parent.PostAsync(Lea + "/sessions", Run(At(0, 10), At(0, 9))).StatusAsync(HttpStatusCode.BadRequest);
        await parent.PostAsync(Lea + "/sessions", new SyncSessionsRequest([])).StatusAsync(HttpStatusCode.BadRequest);
        await api.Parent(ApiFixture.JadeParent).PostAsync($"/api/children/{ApiFixture.Jade}/sessions", Run(At(0, 9), At(0, 10))).RefusedAsync(RuleViolation.NotInPatchingPhase);
    }

    [Fact(DisplayName = "M3: a timer left on an hour past the daily time shows the clinician a flag for that day")]
    public async Task KeptOnPastTheAlarm()
    {
        await api.ResetAsync();
        await using (var db = api.OwnerContext())
            await db.PatchSessions.IgnoreQueryFilters().Where(s => s.ChildId == ApiFixture.Lea && s.Day == ApiFixture.Today.AddDays(-1)).ExecuteDeleteAsync(Ct);
        await api.Parent().PostAsync(Lea + "/sessions", Run(At(-1, 8), At(-1, 15, 5))).ReadAsync<ParentTodayDto>(); // 7 h 05 against 6 h

        var lea = (await api.Ophthalmologist().GetAsync<List<ChildSummaryDto>>("/api/children")).Single(c => c.Id == ApiFixture.Lea);
        var flag = Assert.Single(lea.Flags);
        Assert.Equal((FlagCode.OverTime, FlagSeverity.Medium, 65, ApiFixture.Today.AddDays(-1)), (flag.Code, flag.Severity, flag.Minutes, flag.Day));
        Assert.Equal(ChildStatus.Watch, lea.Status);
    }

    [Fact(DisplayName = "M4, M5: skin gives the three tips and a flag; a refusal arms the bonus; the gift opens once, only when the time is done, with two stickers")]
    public async Task HardDayAndGift()
    {
        await api.ResetAsync();
        var parent = api.Parent();
        await parent.PostAsync(Lea + "/gift", new { }).RefusedAsync(RuleViolation.GiftNotAvailable); // an hour still to do

        var skin = await parent.PostAsync(Lea + "/day-reports", new ReportHardDayRequest(HardDayReason.Skin, "Red under the patch")).ReadAsync<HardDayResponse>();
        Assert.Equal([SkinTip.PatchSize, SkinTip.RepairCream, SkinTip.SiliconePatch], skin.SkinTips); // SME Q4, in her order
        Assert.False(skin.BonusArmed);
        var page = await api.Ophthalmologist().GetAsync<ChildDetailDto>(Lea);
        Assert.Contains(page.Summary.Flags, f => f.Code == FlagCode.Skin && f.Day == ApiFixture.Today);
        Assert.Equal((HardDayReason.Skin, "Red under the patch"), (page.DayReports[0].Reason, page.DayReports[0].Note));

        var refusal = await parent.PostAsync(Lea + "/day-reports", new ReportHardDayRequest(HardDayReason.Refused, null)).ReadAsync<HardDayResponse>();
        Assert.Equal((0, true), (refusal.SkinTips.Count, refusal.BonusArmed));

        var done = await parent.PostAsync(Lea + "/sessions", Run(At(0, 17), At(0, 18))).ReadAsync<ParentTodayDto>();
        Assert.True(done.GoalMetToday && done.Rewards.BonusArmedToday && !done.Rewards.OpenedToday);
        var gift = await parent.PostAsync(Lea + "/gift", new { }).ReadAsync<GiftResponse>();
        Assert.Equal((2, "Choose the bedtime story"), (gift.NewStickers.Count, gift.Treat));
        var after = await parent.GetAsync<ParentTodayDto>("/api/me/child");
        Assert.Equal((11, true), (after.Rewards.Stickers.Count, after.Rewards.OpenedToday));
        Assert.Equal(gift.NewStickers, after.Rewards.Stickers.TakeLast(2));
        await parent.PostAsync(Lea + "/gift", new { }).RefusedAsync(RuleViolation.GiftNotAvailable); // once a day
    }

    [Fact(DisplayName = "the treat and the reminder are the parent's to set")]
    public async Task TreatAndReminder()
    {
        await api.ResetAsync();
        var parent = api.Parent();
        await parent.PutAsync(Lea + "/treat", new SetTreatRequest("Crêpes on Sunday")).StatusAsync(HttpStatusCode.NoContent);
        await parent.PutAsync(Lea + "/treat", new SetTreatRequest("")).StatusAsync(HttpStatusCode.BadRequest);
        await parent.PutAsync(Lea + "/reminder", new SetReminderRequest(false, new TimeOnly(8, 15))).StatusAsync(HttpStatusCode.NoContent);
        var today = await parent.GetAsync<ParentTodayDto>("/api/me/child");
        Assert.Equal(("Crêpes on Sunday", false, new TimeOnly(8, 15)), (today.Rewards.Treat, today.Reminder!.Enabled, today.Reminder.AtTime));
    }
}
