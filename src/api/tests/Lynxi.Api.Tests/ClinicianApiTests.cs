// src/api/tests/Lynxi.Api.Tests/ClinicianApiTests.cs
// Acceptance criteria W1 to W5 of docs/01-functional-specifications.md, section 3.2, as far as the API can prove them,
// plus who may do what and the audit trail.
using System.Net;
using Lynxi.Api.Features;
using Lynxi.Api.Features.Clinic;
using Lynxi.Api.Features.Family;
using Lynxi.Api.Jobs;
using Lynxi.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Lynxi.Api.Tests;

[Collection(ApiCollection.Name)]
public class ClinicianApiTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Child(Guid id, string tail = "") => $"/api/children/{id}{tail}";

    [Fact(DisplayName = "W1: the list is sorted by status then lowest 5-day adherence, and the filters combine")]
    public async Task List()
    {
        await api.ResetAsync();
        var doctor = api.Ophthalmologist();
        var all = await doctor.GetAsync<List<ChildSummaryDto>>("/api/children");

        Assert.Equal(8, all.Count); // the eight demo children and nobody from the other practice
        Assert.Equal(
            new Dictionary<string, ChildStatus>
            {
                ["Léa"] = ChildStatus.OnTrack,
                ["Noah"] = ChildStatus.Attention,
                ["Inès"] = ChildStatus.Watch,
                ["Gabriel"] = ChildStatus.Attention,
                ["Jade"] = ChildStatus.Consolidation,
                ["Louis"] = ChildStatus.OnTrack,
                ["Chloé"] = ChildStatus.New,
                ["Adam"] = ChildStatus.Watch,
            },
            all.ToDictionary(c => c.FirstName, c => c.Status));
        Assert.Equal(all.OrderBy(c => c.Status).ThenBy(c => c.WindowAdherencePercent ?? int.MaxValue).Select(c => c.Id), all.Select(c => c.Id));
        Assert.Equal(ChildStatus.Attention, all[0].Status);

        var lea = all.Single(c => c.FirstName == "Léa");
        Assert.Equal((PatchingRegime.SixHours, VisitKind.Month2, "Dr Claire Vasseur"), (lea.Regime, lea.NextControl!.Kind, lea.LeadClinicianName));
        Assert.NotNull(lea.Adherence28Percent);

        var delmas = (await doctor.GetAsync<List<ClinicianDto>>("/api/clinicians")).Single(c => c.Role == ClinicianRole.Orthoptist);
        var filtered = await doctor.GetAsync<List<ChildSummaryDto>>($"/api/children?status=Attention&clinicianId={delmas.Id}");
        Assert.All(filtered, c => Assert.Equal((ChildStatus.Attention, delmas.Id), (c.Status, c.LeadClinicianId)));
        Assert.Equal(all.Count(c => c.Status == ChildStatus.Attention && c.LeadClinicianId == delmas.Id), filtered.Count);
        Assert.Equal(["Léa"], (await doctor.GetAsync<List<ChildSummaryDto>>("/api/children?q=lea")).Select(c => c.FirstName)); // accents and case ignored
        Assert.Empty(await doctor.GetAsync<List<ChildSummaryDto>>("/api/children?q=lea&status=Attention"));
    }

    [Fact(DisplayName = "W2: a child's page carries the pathway with acuity, 28 days, the prescription, first-visit tests, reports and notes")]
    public async Task Detail()
    {
        await api.ResetAsync();
        var lea = await api.Orthoptist().GetAsync<ChildDetailDto>(Child(ApiFixture.Lea));

        Assert.Equal([ControlState.Done, ControlState.Done, ControlState.Upcoming, ControlState.Upcoming], lea.Controls.Select(c => c.State));
        Assert.Equal([5, 6, null, null], lea.Controls.Select(c => c.AcuityTenths));
        Assert.Equal([VisitKind.First, VisitKind.Day10, VisitKind.Month1], lea.Visits.Select(v => v.Kind));
        Assert.Equal(4, lea.Visits[0].AcuityTenths);
        Assert.Equal(4, lea.Acuity.Count); // both eyes at the first visit, the amblyopic eye after
        Assert.Equal((2, "240 arcsec"), (lea.LangScore, lea.TnoResult));
        Assert.Equal(28, lea.Last28Days.Count);
        Assert.Equal((ApiFixture.Today, 300, 360), (lea.Last28Days[^1].Day, lea.Last28Days[^1].LoggedMinutes, lea.Last28Days[^1].PrescribedMinutes));
        Assert.Equal(("Camille Martin", "Mother"), (lea.GuardianName, lea.GuardianRelation));
        Assert.Equal(HardDayReason.Ill, Assert.Single(lea.DayReports).Reason);
        Assert.Equal("Dr Claire Vasseur", Assert.Single(lea.Notes).Author);

        await api.Orthoptist().GetAsync($"/api/children/{Guid.NewGuid()}", Ct).StatusAsync(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "W3: a regime change is refused for the same regime and outside patching; an orthoptist may make it, the admin and a parent may not")]
    public async Task ChangeRegime()
    {
        await api.ResetAsync();
        var orthoptist = api.Orthoptist();
        await orthoptist.PostAsync(Child(ApiFixture.Lea, "/prescriptions"), new ChangeRegimeRequest(PatchingRegime.SixHours, null)).RefusedAsync(RuleViolation.SameRegime);
        await orthoptist.PostAsync(Child(ApiFixture.Jade, "/prescriptions"), new ChangeRegimeRequest(PatchingRegime.SixHours, null)).RefusedAsync(RuleViolation.NotInPatchingPhase);
        await orthoptist.PostAsync(Child(ApiFixture.Lea, "/prescriptions"), new { regime = "TwelveHours" }).StatusAsync(HttpStatusCode.BadRequest);

        await api.PracticeAdmin().PostAsync(Child(ApiFixture.Lea, "/prescriptions"), new ChangeRegimeRequest(PatchingRegime.AllDay, null)).StatusAsync(HttpStatusCode.Forbidden);
        await api.Parent().PostAsync(Child(ApiFixture.Lea, "/prescriptions"), new ChangeRegimeRequest(PatchingRegime.AllDay, null)).StatusAsync(HttpStatusCode.Forbidden);
        await api.Client().PostAsync(Child(ApiFixture.Lea, "/prescriptions"), new ChangeRegimeRequest(PatchingRegime.AllDay, null)).StatusAsync(HttpStatusCode.Unauthorized);

        var changed = await orthoptist.PostAsync(Child(ApiFixture.Lea, "/prescriptions"), new ChangeRegimeRequest(PatchingRegime.AllDay, null)).ReadAsync<ChildDetailDto>(); // SME Q17

        // Two clinicians, or a double click, at the same moment: one change is saved and the child has one plan.
        var doctor = api.Ophthalmologist();
        var race = await Task.WhenAll(
            doctor.PostAsync(Child(ApiFixture.Lea, "/prescriptions"), new ChangeRegimeRequest(PatchingRegime.SchoolHours, null)),
            doctor.PostAsync(Child(ApiFixture.Lea, "/prescriptions"), new ChangeRegimeRequest(PatchingRegime.SchoolHours, null)),
            orthoptist.PostAsync(Child(ApiFixture.Lea, "/prescriptions"), new ChangeRegimeRequest(PatchingRegime.DayAndNight, null)));
        Assert.Contains(race, r => r.IsSuccessStatusCode);
        Assert.All(race.Where(r => !r.IsSuccessStatusCode), r => Assert.Contains((int)r.StatusCode, new[] { 409, 422 }));
        await using var db = api.OwnerContext();
        Assert.Equal(1, await db.Prescriptions.IgnoreQueryFilters().CountAsync(p => p.ChildId == ApiFixture.Lea && p.EndDate == null, Ct));
        Assert.Equal(PatchingRegime.AllDay, changed.Summary.Regime);
        Assert.Equal("Marion Delmas", changed.Instruction!.ClinicianName);
    }

    [Fact(DisplayName = "W4: a control needs acuity or 'not measurable', and cannot be recorded twice")]
    public async Task RecordControl()
    {
        await api.ResetAsync();
        var doctor = api.Ophthalmologist();
        await doctor.PostAsync(Child(ApiFixture.Lea, "/visits"), new RecordVisitRequest(VisitKind.Month2, null, false, AcuityTest.Symbols)).RefusedAsync(RuleViolation.AcuityRequired);
        await doctor.PostAsync(Child(ApiFixture.Lea, "/visits"), new RecordVisitRequest(VisitKind.Month2, 11, false, AcuityTest.Symbols)).StatusAsync(HttpStatusCode.BadRequest);
        await doctor.PostAsync(Child(ApiFixture.Lea, "/visits"), new RecordVisitRequest(VisitKind.Month1, 7, false, AcuityTest.Symbols)).RefusedAsync(RuleViolation.ControlAlreadyRecorded);
        await api.PracticeAdmin().PostAsync(Child(ApiFixture.Lea, "/visits"), new RecordVisitRequest(VisitKind.Month2, 7, false, AcuityTest.Symbols)).StatusAsync(HttpStatusCode.Forbidden);

        var recorded = await doctor.PostAsync(Child(ApiFixture.Lea, "/visits"), new RecordVisitRequest(VisitKind.Month2, 7, false, AcuityTest.Symbols)).ReadAsync<ChildDetailDto>();
        var month2 = recorded.Controls.Single(c => c.Kind == VisitKind.Month2);
        Assert.Equal((ControlState.Done, (DateOnly?)ApiFixture.Today, 7), (month2.State, month2.VisitDate, month2.AcuityTenths));
        Assert.Equal(VisitKind.Month3, recorded.Summary.NextControl!.Kind);

        var tooYoung = await doctor.PostAsync(Child(ApiFixture.Lea, "/visits"), new RecordVisitRequest(VisitKind.Month3, null, true, AcuityTest.PreferentialLooking)).ReadAsync<ChildDetailDto>();
        var month3 = tooYoung.Controls.Single(c => c.Kind == VisitKind.Month3);
        Assert.Equal((ControlState.Done, null, true), (month3.State, month3.AcuityTenths, month3.NotMeasurable));
    }

    [Fact(DisplayName = "W5: consolidation stops the prescribed time and tells the family; completion needs the final control")]
    public async Task ConsolidationAndCompletion()
    {
        await api.ResetAsync();
        var doctor = api.Ophthalmologist();
        await doctor.PostAsync(Child(ApiFixture.Lea, "/complete"), new { }).RefusedAsync(RuleViolation.NotInConsolidationPhase);

        var consolidated = await doctor.PostAsync(Child(ApiFixture.Lea, "/consolidation"), new StartConsolidationRequest(ConsolidationFilter.Ryser)).ReadAsync<ChildDetailDto>();
        Assert.Equal((TreatmentPhase.Consolidation, ChildStatus.Consolidation, null), (consolidated.Summary.Phase, consolidated.Summary.Status, consolidated.Summary.Regime));
        Assert.Equal(0, consolidated.Last28Days[^1].PrescribedMinutes);
        Assert.Equal(360, consolidated.Last28Days[^2].PrescribedMinutes); // yesterday keeps its prescribed time
        await doctor.PostAsync(Child(ApiFixture.Lea, "/consolidation"), new StartConsolidationRequest(ConsolidationFilter.PressOn)).RefusedAsync(RuleViolation.NotInPatchingPhase);

        var family = await api.Parent().GetAsync<ParentTodayDto>("/api/me/child");
        Assert.Equal((TreatmentPhase.Consolidation, 0, ConsolidationFilter.Ryser), (family.Phase, family.DailyMinutes, family.Consolidation!.Filter));
        Assert.Equal((InstructionKind.ConsolidationStart, ConsolidationFilter.Ryser, false), (family.Instruction!.Kind, family.Instruction.Filter, family.Instruction.Acknowledged));

        await doctor.PostAsync(Child(ApiFixture.Lea, "/complete"), new { }).RefusedAsync(RuleViolation.FinalControlMissing);
        await doctor.PostAsync(Child(ApiFixture.Lea, "/visits"), new RecordVisitRequest(VisitKind.Final, 9, false, AcuityTest.Symbols)).ReadAsync<ChildDetailDto>();
        var done = await doctor.PostAsync(Child(ApiFixture.Lea, "/complete"), new { }).ReadAsync<ChildDetailDto>();
        Assert.Equal((ChildStatus.Completed, (DateOnly?)ApiFixture.Today), (done.Summary.Status, done.CompletedDate));

        // Every step left a line in the append-only audit table, with who and when.
        Assert.Equal(["ConsolidationStarted", "ControlRecorded", "TreatmentCompleted"],
            done.History.Where(h => h.At == api.Clock.GetUtcNow()).Select(h => h.Action).Order());
        Assert.All(done.History.Where(h => h.At == api.Clock.GetUtcNow()), h => Assert.Equal("Dr Claire Vasseur", h.Actor)); // the name, not the sign-in address
    }

    [Fact(DisplayName = "a first visit creates the child, the plan and a one-time invitation; a new sign-in redeems it once and sees that child only")]
    public async Task FirstVisitAndInvitation()
    {
        await api.ResetAsync();
        var doctor = api.Ophthalmologist();
        var request = new CreateChildRequest("Zoé", "Lambert", new DateOnly(2022, 3, 14), Eye.Right, AmblyopiaCause.Strabismic, true, null,
            PatchingRegime.SchoolHours, PatchType.Adhesive, null, 3, false, AcuityTest.Symbols, 9, 1, "480 arcsec");
        await doctor.PostAsync("/api/children", request with { AcuityTenths = null }).RefusedAsync(RuleViolation.AcuityRequired);
        await doctor.PostAsync("/api/children", request with { FirstName = "" }).StatusAsync(HttpStatusCode.BadRequest);
        await api.PracticeAdmin().PostAsync("/api/children", request).StatusAsync(HttpStatusCode.Forbidden);

        var created = await doctor.PostAsync("/api/children", request).ReadAsync<ChildCreatedDto>();
        var zoe = created.Child;
        Assert.Equal((ChildStatus.New, PatchingRegime.SchoolHours, ApiFixture.Today, null), (zoe.Summary.Status, zoe.Summary.Regime, zoe.FirstVisitDate, zoe.GuardianName));
        Assert.Equal(2, zoe.Acuity.Count);
        Assert.Equal(8, created.Invite.Code.Length);
        await using (var db = api.OwnerContext())
            Assert.DoesNotContain(created.Invite.Code, await db.Invites.IgnoreQueryFilters().Select(i => i.CodeHash).ToListAsync(Ct)); // only the hash is stored

        // A parent who has signed in at Keycloak but is unknown to Lynxi.
        var newcomer = api.Client("nadia.lambert@lynxi.example", "Parent");
        Assert.Equal(Common.UserKind.Unknown, (await newcomer.GetAsync<MeResponse>("/api/me")).Kind);
        await newcomer.GetAsync("/api/me/child", Ct).StatusAsync(HttpStatusCode.Forbidden);
        await newcomer.PostAsync("/api/invites/redeem", new RedeemInviteRequest("WRONG123", "Nadia Lambert", "Mother")).RefusedAsync(RuleViolation.InviteNotValid);
        await doctor.PostAsync("/api/invites/redeem", new RedeemInviteRequest(created.Invite.Code, "Dr", "None")).StatusAsync(HttpStatusCode.Forbidden);

        await newcomer.PostAsync("/api/invites/redeem", new RedeemInviteRequest(created.Invite.Code.ToLowerInvariant(), "Nadia Lambert", "Mother")).ReadAsync<RedeemInviteResponse>();
        var today = await newcomer.GetAsync<ParentTodayDto>("/api/me/child");
        Assert.Equal((zoe.Summary.Id, "Zoé", Eye.Left, 480), (today.ChildId, today.FirstName, today.EyeToCover, today.DailyMinutes)); // the patch goes on the good eye
        Assert.Equal("Nadia Lambert", (await doctor.GetAsync<ChildDetailDto>(Child(zoe.Summary.Id))).GuardianName);

        await api.Client("someone.else@lynxi.example", "Parent").PostAsync("/api/invites/redeem", new RedeemInviteRequest(created.Invite.Code, "Someone Else", "Father")).RefusedAsync(RuleViolation.InviteNotValid);
        await doctor.PostAsync(Child(zoe.Summary.Id, "/invite"), new { }).StatusAsync(HttpStatusCode.Conflict); // one guardian account per child in this version

        // A second code replaces the first, and a code past its 14 days is refused.
        var second = await doctor.PostAsync("/api/children", request with { FirstName = "Hugo" }).ReadAsync<ChildCreatedDto>();
        var fresh = await doctor.PostAsync(Child(second.Child.Summary.Id, "/invite"), new { }).ReadAsync<InviteDto>();
        var late = api.Client("late.parent@lynxi.example", "Parent");
        await late.PostAsync("/api/invites/redeem", new RedeemInviteRequest(second.Invite.Code, "Late Parent", "Father")).RefusedAsync(RuleViolation.InviteNotValid);
        api.Clock.Now = TestClock.Start.AddDays(15);
        await late.PostAsync("/api/invites/redeem", new RedeemInviteRequest(fresh.Code, "Late Parent", "Father")).RefusedAsync(RuleViolation.InviteNotValid);
        api.Clock.Now = TestClock.Start.AddDays(13);
        await late.PostAsync("/api/invites/redeem", new RedeemInviteRequest(fresh.Code, "Late Parent", "Father")).ReadAsync<RedeemInviteResponse>();
    }

    [Fact(DisplayName = "A1: the bell holds one alert per child needing attention; a new silence raises one more, once; marking it read sticks")]
    public async Task Alerts()
    {
        await api.ResetAsync();
        var evaluator = api.Services.GetRequiredService<AlertEvaluator>();
        var vasseur = api.Ophthalmologist();
        var all = await api.PracticeAdmin().GetAsync<List<AlertDto>>("/api/alerts");
        Assert.Equal(["Gabriel", "Noah"], all.Select(a => a.ChildFirstName).Order());
        var mine = await vasseur.GetAsync<List<AlertDto>>("/api/alerts");
        Assert.Equal(["Gabriel"], mine.Select(a => a.ChildFirstName)); // Noah's lead clinician is the orthoptist

        Assert.Equal(0, await evaluator.RunAsync(Ct)); // nothing new: both were already raised

        api.Clock.Now = TestClock.Start.AddDays(4); // four days pass with no session from anyone
        var raised = await evaluator.RunAsync(Ct);
        Assert.True(raised >= 1);
        Assert.Contains(await vasseur.GetAsync<List<AlertDto>>("/api/alerts"), a => a.ChildFirstName == "Léa" && a.Flag == FlagCode.NoLogs);
        Assert.DoesNotContain(await api.Client(ApiFixture.OtherDoctor, "Ophthalmologist").GetAsync<List<AlertDto>>("/api/alerts"), a => a.ChildFirstName == "Léa");
        Assert.Equal(0, await evaluator.RunAsync(Ct)); // once per run of silent days

        await api.Orthoptist().PostAsync($"/api/alerts/{mine[0].Id}/read", new { }).StatusAsync(HttpStatusCode.NotFound); // not in her bell
        await vasseur.PostAsync($"/api/alerts/{mine[0].Id}/read", new { }).StatusAsync(HttpStatusCode.NoContent);
        Assert.NotNull((await vasseur.GetAsync<List<AlertDto>>("/api/alerts")).Single(a => a.Id == mine[0].Id).ReadAt);
    }

    [Fact(DisplayName = "a note is added by a prescriber and appears on the page")]
    public async Task Notes()
    {
        await api.ResetAsync();
        var page = await api.Orthoptist().PostAsync(Child(ApiFixture.Lea, "/notes"), new AddNoteRequest("Seen with her mother. Patch well tolerated.")).ReadAsync<ChildDetailDto>();
        Assert.Equal(("Marion Delmas", "Seen with her mother. Patch well tolerated."), (page.Notes[0].Author, page.Notes[0].Text));
        await api.Orthoptist().PostAsync(Child(ApiFixture.Lea, "/notes"), new AddNoteRequest("")).StatusAsync(HttpStatusCode.BadRequest);
        await api.PracticeAdmin().PostAsync(Child(ApiFixture.Lea, "/notes"), new AddNoteRequest("x")).StatusAsync(HttpStatusCode.Forbidden);
    }
}
