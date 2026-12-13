// src/api/tests/Lynxi.Api.Tests/SmokeTests.cs
// Checks the running Docker Compose stack end to end: Keycloak signs a demo user in, the API accepts the token and reads the roles.
// Skipped unless LYNXI_DEMO_PASSWORD is set, so the normal test run needs no running stack. To run it:
//   docker compose -f infra/docker-compose.yml up -d --build
//   $env:LYNXI_DEMO_PASSWORD = "..."; .\infra\scripts\New-DemoUsers.ps1 -DevClient
//   dotnet test src/api --nologo
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Lynxi.Api.Features;
using Xunit;

namespace Lynxi.Api.Tests;

public class SmokeTests
{
    private static readonly string? Password = Environment.GetEnvironmentVariable("LYNXI_DEMO_PASSWORD");
    private static readonly string Keycloak = Environment.GetEnvironmentVariable("LYNXI_KEYCLOAK_URL") ?? "http://localhost:8180";
    private static readonly string Api = Environment.GetEnvironmentVariable("LYNXI_API_URL") ?? "http://localhost:5080";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "a demo user signs in through Keycloak and the API reads their role")]
    [InlineData("claire.vasseur@lynxi.example", "Ophthalmologist")]
    [InlineData("marion.delmas@lynxi.example", "Orthoptist")]
    [InlineData("admin@lynxi.example", "PracticeAdmin")]
    [InlineData("camille.martin@lynxi.example", "Parent")]
    public async Task DemoUserReachesTheApi(string login, string role)
    {
        Assert.SkipWhen(string.IsNullOrEmpty(Password), "LYNXI_DEMO_PASSWORD is not set; the Compose stack is not under test.");
        using var http = new HttpClient();

        var token = await http.PostAsync($"{Keycloak}/realms/lynxi/protocol/openid-connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "lynxi-dev",
            ["username"] = login,
            ["password"] = Password!,
        }), Ct);
        Assert.True(token.IsSuccessStatusCode, $"Keycloak refused the sign-in for {login}: {(int)token.StatusCode}");
        var accessToken = (await token.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("access_token").GetString();

        var health = await http.GetFromJsonAsync<HealthResponse>($"{Api}/health", Ct);
        Assert.Equal("ok", health!.Status);

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Api}/api/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var response = await http.SendAsync(request, Ct);
        Assert.True(response.IsSuccessStatusCode, $"The API refused the token: {(int)response.StatusCode} {response.Headers.WwwAuthenticate}");
        var me = await response.Content.ReadFromJsonAsync<MeResponse>(ApiFixture.Json, Ct);
        Assert.Equal(login, me!.Login);
        Assert.Contains(role, me.Roles);
        Assert.NotEqual(Common.UserKind.Unknown, me.Kind); // the seeded practice knows this sign-in

        // The real token reaches real data: the eight demo children for staff, their own child for a parent.
        using var data = new HttpRequestMessage(HttpMethod.Get, Api + (role == "Parent" ? "/api/me/child" : "/api/children"));
        data.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var body = await (await http.SendAsync(data, Ct)).Content.ReadFromJsonAsync<JsonElement>(Ct);
        if (role == "Parent") Assert.Equal("Léa", body.GetProperty("firstName").GetString());
        else Assert.Equal(8, body.GetArrayLength());
    }
}
