// src/api/tests/Lynxi.Api.Tests/ApiHostTests.cs
// Hosts the API in memory against the test database: it starts, reaches the database as the application role,
// publishes its OpenAPI document and refuses an unsigned request.
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Lynxi.Api.Tests;

[Collection(DatabaseCollection.Name)]
public class ApiHostTests(DatabaseFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client() => new WebApplicationFactory<Program>()
        .WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:App", fixture.AppConnection))
        .CreateClient();

    [Fact(DisplayName = "GET /health answers ok when the database is reachable")]
    public async Task HealthIsOk()
    {
        var body = await Client().GetFromJsonAsync<HealthResponse>("/health", Ct);
        Assert.Equal("ok", body!.Status);
    }

    [Fact(DisplayName = "GET /api/me without a token is refused")]
    public async Task MeNeedsAToken()
    {
        var response = await Client().GetAsync("/api/me", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "the OpenAPI document is published")]
    public async Task OpenApiIsPublished()
    {
        var json = await Client().GetStringAsync("/openapi/v1.json", Ct);
        Assert.Contains("/api/me", json);
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}
