// src/api/tests/Lynxi.Api.Tests/IsolationAndContractTests.cs
// The rules that never bend, proved over HTTP: one practice cannot reach another's children, a parent reaches one child only,
// a parent's endpoints cannot carry acuity (finding F1), and the published contract is the one the apps were generated from.
using System.Net;
using System.Text.Json;
using Lynxi.Api.Features;
using Lynxi.Api.Features.Clinic;
using Lynxi.Api.Features.Family;
using Lynxi.Domain;
using Xunit;

namespace Lynxi.Api.Tests;

[Collection(ApiCollection.Name)]
public class IsolationAndContractTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "a clinician of another practice sees and changes nothing here")]
    public async Task OtherPractice()
    {
        await api.ResetAsync();
        var other = api.Client(ApiFixture.OtherDoctor, "Ophthalmologist");
        Assert.Equal(["Other"], (await other.GetAsync<List<ChildSummaryDto>>("/api/children")).Select(c => c.FirstName));
        Assert.Equal(["Dr Other"], (await other.GetAsync<List<ClinicianDto>>("/api/clinicians")).Select(c => c.Name));
        await other.GetAsync($"/api/children/{ApiFixture.Lea}", Ct).StatusAsync(HttpStatusCode.NotFound);
        await other.PostAsync($"/api/children/{ApiFixture.Lea}/prescriptions", new ChangeRegimeRequest(PatchingRegime.AllDay, null)).StatusAsync(HttpStatusCode.NotFound);
        await other.PostAsync($"/api/children/{ApiFixture.Lea}/notes", new AddNoteRequest("x")).StatusAsync(HttpStatusCode.NotFound);
        await other.PostAsync($"/api/children/{ApiFixture.Lea}/visits", new RecordVisitRequest(VisitKind.Month2, 5, false, AcuityTest.Symbols)).StatusAsync(HttpStatusCode.NotFound);
        Assert.Equal(8, (await api.Ophthalmologist().GetAsync<List<ChildSummaryDto>>("/api/children")).Count);
    }

    [Fact(DisplayName = "a parent reaches their own child only, and none of the clinician's endpoints")]
    public async Task OtherFamily()
    {
        await api.ResetAsync();
        var noahParent = api.Parent(ApiFixture.NoahParent);
        Assert.Equal(ApiFixture.Noah, (await noahParent.GetAsync<ParentTodayDto>("/api/me/child")).ChildId);

        var run = new SyncSessionsRequest([new TimerSessionInput(Guid.NewGuid(), TestClock.Start.AddHours(-2), TestClock.Start.AddHours(-1), null)]);
        await noahParent.PostAsync($"/api/children/{ApiFixture.Lea}/sessions", run).StatusAsync(HttpStatusCode.NotFound);
        await noahParent.PostAsync($"/api/children/{ApiFixture.Lea}/day-reports", new ReportHardDayRequest(HardDayReason.Skin, null)).StatusAsync(HttpStatusCode.NotFound);
        await noahParent.PostAsync($"/api/children/{ApiFixture.Lea}/gift", new { }).StatusAsync(HttpStatusCode.NotFound);
        await noahParent.PostAsync($"/api/children/{ApiFixture.Lea}/instructions/current/acknowledge", new { }).StatusAsync(HttpStatusCode.NotFound);
        await noahParent.PutAsync($"/api/children/{ApiFixture.Lea}/treat", new SetTreatRequest("x")).StatusAsync(HttpStatusCode.NotFound);
        await api.Parent(ApiFixture.OtherParent).PostAsync($"/api/children/{ApiFixture.Lea}/sessions", run).StatusAsync(HttpStatusCode.NotFound);

        foreach (var url in new[] { "/api/children", $"/api/children/{ApiFixture.Noah}", "/api/alerts", "/api/clinicians" })
            await noahParent.GetAsync(url, Ct).StatusAsync(HttpStatusCode.Forbidden);
        await api.Ophthalmologist().GetAsync("/api/me/child", Ct).StatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "the live-update hub admits staff only, and a practice claim inside a token is not believed")]
    public async Task HubIsForStaff()
    {
        await api.ResetAsync();
        var negotiate = Common.DashboardHub.Path + "/negotiate?negotiateVersion=1";
        await api.Client().PostAsync(negotiate, new { }).StatusAsync(HttpStatusCode.Unauthorized);
        await api.Parent().PostAsync(negotiate, new { }).StatusAsync(HttpStatusCode.Forbidden);
        await api.Client("nobody@lynxi.example", "Ophthalmologist").PostAsync(negotiate, new { }).StatusAsync(HttpStatusCode.Forbidden);
        await api.Ophthalmologist().PostAsync(negotiate, new { }).StatusAsync(HttpStatusCode.OK);

        var forged = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim(Common.IdentityMiddleware.PracticeClaim, Lynxi.Infrastructure.Demo.DemoSeeder.PracticeId.ToString())], "Bearer"));
        Assert.Null(Common.IdentityMiddleware.PracticeOf(forged));
    }

    [Fact(DisplayName = "a browser may call the API from the dashboard's address only")]
    public async Task Cors()
    {
        async Task<string?> AllowedFor(string origin)
        {
            using var request = new HttpRequestMessage(HttpMethod.Options, "/api/children");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "GET");
            request.Headers.Add("Access-Control-Request-Headers", "authorization");
            var response = await api.Client().SendAsync(request, Ct);
            return response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;
        }

        Assert.Equal("http://localhost:3100", await AllowedFor("http://localhost:3100"));
        Assert.Null(await AllowedFor("https://elsewhere.example"));
    }

    [Fact(DisplayName = "a token whose role does not match the person's row is treated as unknown")]
    public async Task RoleMustMatch()
    {
        await api.ResetAsync();
        await api.Client(ApiFixture.Admin, "Ophthalmologist").GetAsync("/api/children", Ct).StatusAsync(HttpStatusCode.Forbidden); // the admin claiming to prescribe
        await api.Client(ApiFixture.LeaParent, "Orthoptist").GetAsync("/api/children", Ct).StatusAsync(HttpStatusCode.Forbidden);
        await api.Client("nobody@lynxi.example", "Ophthalmologist").GetAsync("/api/children", Ct).StatusAsync(HttpStatusCode.Forbidden);
        var me = await api.Ophthalmologist().GetAsync<MeResponse>("/api/me");
        Assert.Equal((Common.UserKind.Clinician, "Dr Claire Vasseur", ClinicianRole.Ophthalmologist, true, ApiFixture.Today), (me.Kind, me.Name, me.ClinicianRole, me.IsPrescriber, me.Today!.Value));
    }

    [Fact(DisplayName = "F1: no response of a parent endpoint can reach an acuity, test or note field in the published contract")]
    public async Task ParentContractHasNoResults()
    {
        using var doc = JsonDocument.Parse(await api.Client().GetStringAsync("/openapi/v1.json", Ct));
        var schemas = doc.RootElement.GetProperty("components").GetProperty("schemas");
        var parentOperations = new[] { "GetMyChild", "SyncSessions", "ReportHardDay", "OpenGift", "RedeemInvite" };

        var seen = new HashSet<string>();
        void Walk(JsonElement node)
        {
            if (node.ValueKind == JsonValueKind.Array) { foreach (var item in node.EnumerateArray()) Walk(item); return; }
            if (node.ValueKind != JsonValueKind.Object) return;
            foreach (var property in node.EnumerateObject())
            {
                if (property.Name == "$ref")
                {
                    var name = property.Value.GetString()!.Split('/')[^1];
                    if (seen.Add(name)) Walk(schemas.GetProperty(name));
                }
                else if (property.Name == "properties")
                {
                    foreach (var field in property.Value.EnumerateObject())
                    {
                        Assert.DoesNotMatch("(?i)acuity|tenths|lang|tno|note$|notes|flag|status", field.Name);
                        Walk(field.Value);
                    }
                }
                else
                {
                    Walk(property.Value);
                }
            }
        }

        var found = 0;
        foreach (var path in doc.RootElement.GetProperty("paths").EnumerateObject())
            foreach (var operation in path.Value.EnumerateObject())
            {
                if (!parentOperations.Contains(operation.Value.GetProperty("operationId").GetString())) continue;
                found++;
                foreach (var response in operation.Value.GetProperty("responses").EnumerateObject().Where(r => r.Name.StartsWith('2')))
                    Walk(response.Value); // error bodies are the standard problem format and carry no data
            }
        Assert.Equal(parentOperations.Length, found);
        Assert.Contains("ParentTodayDto", seen);
        Assert.DoesNotContain("ControlDto", seen);
        Assert.DoesNotContain("ChildDetailDto", seen);
    }

    [Fact(DisplayName = "the committed OpenAPI document is the one the API publishes (regenerate with LYNXI_UPDATE_OPENAPI=1)")]
    public async Task ContractIsCurrent()
    {
        var published = JsonSerializer.Serialize(JsonDocument.Parse(await api.Client().GetStringAsync("/openapi/v1.json", Ct)), new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).ReplaceLineEndings("\n") + "\n";
        var root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, ".git")) && !File.Exists(Path.Combine(root, ".git"))) root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("Repository root not found.");
        var file = Path.Combine(root, "src", "shared", "openapi.json");

        if (Environment.GetEnvironmentVariable("LYNXI_UPDATE_OPENAPI") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, published, Ct);
        }
        Assert.True(File.Exists(file), "src/shared/openapi.json is missing. Run the tests once with LYNXI_UPDATE_OPENAPI=1.");
        Assert.True(published == (await File.ReadAllTextAsync(file, Ct)).ReplaceLineEndings("\n"),
            "src/shared/openapi.json is out of date. Run the tests with LYNXI_UPDATE_OPENAPI=1, then regenerate the client (npm run generate in src/shared/api-client).");
    }
}
