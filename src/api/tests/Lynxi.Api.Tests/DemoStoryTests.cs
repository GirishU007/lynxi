// src/api/tests/Lynxi.Api.Tests/DemoStoryTests.cs
// The Phase 2 exit test: the demo story over HTTP, start to finish, with the live update the dashboard relies on.
using System.Net;
using Lynxi.Api.Common;
using Lynxi.Api.Features;
using Lynxi.Api.Features.Clinic;
using Lynxi.Api.Features.Family;
using Lynxi.Domain;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace Lynxi.Api.Tests;

[Collection(ApiCollection.Name)]
public class DemoStoryTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "demo story: parent syncs a session, the list updates, the clinician changes the regime, the parent confirms, the clinician sees it")]
    public async Task TheDemoStory()
    {
        await api.ResetAsync();
        var parent = api.Parent();
        var doctor = api.Ophthalmologist();

        // The dashboard is open and listening.
        var updates = new List<Guid>();
        await using var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(api.Server.BaseAddress, DashboardHub.Path), o =>
            {
                o.HttpMessageHandlerFactory = _ => api.Server.CreateHandler();
                o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
                o.AccessTokenProvider = () => Task.FromResult<string?>(api.Token(ApiFixture.Vasseur, "Ophthalmologist"));
            })
            .Build();
        hub.On<Guid>(nameof(IDashboardClient.ChildUpdated), id => { lock (updates) updates.Add(id); });
        await hub.StartAsync(Ct);

        // Léa starts the day one hour from her six hours.
        var before = await parent.GetAsync<ParentTodayDto>("/api/me/child");
        Assert.Equal((ApiFixture.Lea, 360, 300, false), (before.ChildId, before.DailyMinutes, before.LoggedMinutesToday, before.GoalMetToday));
        await parent.PostAsync("/api/me/devices", new RegisterDeviceRequest("ExponentPushToken[test]", "ios", "fr")).StatusAsync(HttpStatusCode.NoContent);

        // The timer runs for the last hour and the session syncs.
        var session = new TimerSessionInput(Guid.NewGuid(), TestClock.Start.AddHours(-1), TestClock.Start, "Puzzle");
        var after = (await parent.PostAsync($"/api/children/{ApiFixture.Lea}/sessions", new SyncSessionsRequest([session])).ReadAsync<SyncSessionsResponse>()).Today;
        Assert.Equal((360, true), (after.LoggedMinutesToday, after.GoalMetToday));

        // The clinician's list shows today's session, and the open dashboard was told.
        var row = (await doctor.GetAsync<List<ChildSummaryDto>>("/api/children")).Single(c => c.Id == ApiFixture.Lea);
        Assert.Equal((ChildStatus.OnTrack, ApiFixture.Today), (row.Status, row.LastSessionDay));
        await Eventually(() => { lock (updates) return updates.Contains(ApiFixture.Lea); });

        // The clinician moves Léa to school hours with a message.
        var changed = await doctor.PostAsync($"/api/children/{ApiFixture.Lea}/prescriptions", new ChangeRegimeRequest(PatchingRegime.SchoolHours, "Bravo Léa, on passe à 8 heures.")).ReadAsync<ChildDetailDto>();
        Assert.Equal(PatchingRegime.SchoolHours, changed.CurrentPrescription!.Regime);
        Assert.Equal(ApiFixture.Today, changed.CurrentPrescription.StartDate);
        Assert.Equal((PatchingRegime.SixHours, (DateOnly?)ApiFixture.Today), (changed.EarlierPrescriptions[^1].Regime, changed.EarlierPrescriptions[^1].EndDate));
        Assert.False(changed.Instruction!.Acknowledged);
        Assert.Contains(changed.History, h => h.Action == "RegimeChanged" && h.Actor == "Dr Claire Vasseur" && h.Data.Contains("\"from\""));
        Assert.Contains(changed.History, h => h.Action == "FirstVisit" && h.Data.Contains("\"regime\"")); // seeded lines carry the same details as live ones
        Assert.Equal([new PushTarget("ExponentPushToken[test]", "fr")], api.Push.Sent); // the phone is told, with no health detail in the message

        // The parent sees the new plan and the message, and confirms.
        var plan = await parent.GetAsync<ParentTodayDto>("/api/me/child");
        Assert.Equal((480, PatchingRegime.SchoolHours), (plan.DailyMinutes, plan.Prescription!.Regime)); // applies to the whole day of the change
        Assert.Equal((InstructionKind.RegimeChange, false, "Bravo Léa, on passe à 8 heures.", "Dr Claire Vasseur"),
            (plan.Instruction!.Kind, plan.Instruction.Acknowledged, plan.Instruction.Message, plan.Instruction.ClinicianName));
        await parent.PostAsync($"/api/children/{ApiFixture.Lea}/instructions/current/acknowledge", new { }).StatusAsync(HttpStatusCode.NoContent);

        // "Seen by the family".
        var seen = await doctor.GetAsync<ChildDetailDto>($"/api/children/{ApiFixture.Lea}");
        Assert.True(seen.Instruction!.Acknowledged);
        Assert.Equal(api.Clock.GetUtcNow(), seen.Instruction.ReadAt);
    }

    private static async Task Eventually(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++) await Task.Delay(50, Ct);
        Assert.True(condition(), "The dashboard did not receive the live update within 5 seconds.");
    }
}
