// src/api/tests/Lynxi.Api.Tests/ApiFixture.cs
// Hosts the whole API in memory against a real PostgreSQL, with three stand-ins: a test token issuer in place of Keycloak,
// a clock fixed on the prototype's date (24 Nov 2026, 18:00 in Paris) and a push sender that records instead of sending.
// The database holds the eight demo children plus a second small practice used only to prove isolation.
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Lynxi.Api.Common;
using Lynxi.Domain;
using Lynxi.Domain.Entities;
using Lynxi.Infrastructure;
using Lynxi.Infrastructure.Demo;
using Lynxi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Lynxi.Api.Tests;

public sealed class TestClock : TimeProvider
{
    public static readonly DateTimeOffset Start = new(2026, 11, 24, 18, 0, 0, TimeSpan.FromHours(1));

    public DateTimeOffset Now { get; set; } = Start;

    public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
}

public sealed class RecordingPushSender : IPushSender
{
    public List<PushTarget> Sent { get; } = [];

    public Task NewInstructionAsync(IReadOnlyList<PushTarget> targets, CancellationToken ct)
    {
        Sent.AddRange(targets);
        return Task.CompletedTask;
    }
}

public sealed class ApiFixture : IAsyncLifetime
{
    private const string AppPassword = "test-only";
    private const string Issuer = "https://test-issuer.invalid/realms/lynxi";
    private const string Audience = "lynxi-api";

    public static readonly DateOnly Today = new(2026, 11, 24);
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    // Sign-in names of the demo people, as infra/scripts/New-DemoUsers.ps1 creates them.
    public const string Vasseur = "claire.vasseur@lynxi.example";
    public const string Delmas = "marion.delmas@lynxi.example";
    public const string Admin = "admin@lynxi.example";
    public const string LeaParent = "camille.martin@lynxi.example";
    public const string NoahParent = "thomas.bernard@lynxi.example";
    public const string JadeParent = "nicolas.moreau@lynxi.example";
    public const string OtherDoctor = "dr@practice-b.example";
    public const string OtherParent = "parent@practice-b.example";

    public static readonly Guid Lea = DemoSeeder.Id("p-lea");
    public static readonly Guid Noah = DemoSeeder.Id("p-noah");
    public static readonly Guid Jade = DemoSeeder.Id("p-jade");
    public static readonly Guid PracticeB = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
    public static readonly Guid OtherChild = Guid.Parse("bbbbbbbb-0000-0000-0000-0000000000c1");

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("pgvector/pgvector:pg17").Build();
    private readonly SymmetricSecurityKey _key = new(Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray()).ToArray());
    private WebApplicationFactory<Program> _factory = null!;

    public TestClock Clock { get; } = new();

    public RecordingPushSender Push { get; } = new();

    public IServiceProvider Services => _factory.Services;

    public TestServer Server => _factory.Server;

    private string OwnerConnection => _container.GetConnectionString();

    private string AppConnection => new NpgsqlConnectionStringBuilder(OwnerConnection) { Username = Rls.AppRole, Password = AppPassword }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        var owner = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Owner"] = OwnerConnection }).Build();
        await InfrastructureServices.MigrateAsync(owner); // the same step the "migrate" container runs
        await using (var db = OwnerContext())
            await db.Database.ExecuteSqlRawAsync($"ALTER ROLE {Rls.AppRole} LOGIN PASSWORD '{AppPassword}'");

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:App", AppConnection);
            b.UseSetting("Cors:Origins:0", "http://localhost:3100");
            b.ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(Clock);
                services.AddSingleton<IPushSender>(Push);
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
                {
                    var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                    configuration.SigningKeys.Add(_key);
                    o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
                    o.TokenValidationParameters.ValidIssuer = Issuer;
                    o.TokenValidationParameters.ValidAudience = Audience;
                });
            });
        });
        await ResetAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _container.DisposeAsync();
    }

    /// <summary>Puts the database back to the demo's starting point and the clock back to 24 Nov 2026. Every test that writes calls this first.</summary>
    public async Task ResetAsync()
    {
        Clock.Now = TestClock.Start;
        Push.Sent.Clear();
        await using var db = OwnerContext();
        await DemoSeeder.ResetAsync(db, Today, Clock.GetUtcNow());

        Guid doctor = Guid.Parse("bbbbbbbb-0000-0000-0000-0000000000d1"), guardian = Guid.Parse("bbbbbbbb-0000-0000-0000-0000000000a1"), course = Guid.NewGuid();
        db.Practices.Add(new Practice { Id = PracticeB, Name = "Practice B", City = "Lyon" });
        db.Clinicians.Add(new Clinician { Id = doctor, PracticeId = PracticeB, Name = "Dr Other", Role = ClinicianRole.Ophthalmologist, Login = OtherDoctor });
        db.Children.Add(new Child { Id = OtherChild, PracticeId = PracticeB, LeadClinicianId = doctor, FirstName = "Other", LastName = "Child", DateOfBirth = new DateOnly(2021, 1, 1), AmblyopicEye = Eye.Left });
        db.Guardians.Add(new Guardian { Id = guardian, PracticeId = PracticeB, Name = "Other Parent", Login = OtherParent });
        db.CareLinks.Add(new CareLink { Id = Guid.NewGuid(), PracticeId = PracticeB, ChildId = OtherChild, GuardianId = guardian, Relation = "Father" });
        db.TreatmentCourses.Add(new TreatmentCourse { Id = course, PracticeId = PracticeB, ChildId = OtherChild, FirstVisitDate = Today.AddDays(-2) });
        db.Prescriptions.Add(new Prescription { Id = Guid.NewGuid(), PracticeId = PracticeB, ChildId = OtherChild, CourseId = course, ClinicianId = doctor, Regime = PatchingRegime.SixHours, StartDate = Today.AddDays(-2) });
        db.Visits.Add(new Visit { Id = Guid.NewGuid(), PracticeId = PracticeB, ChildId = OtherChild, CourseId = course, ClinicianId = doctor, Kind = VisitKind.First, VisitDate = Today.AddDays(-2) });
        await db.SaveChangesAsync();
    }

    /// <summary>A context on the owner connection that sees every practice: for arranging and for checking what was stored.</summary>
    public LynxiDbContext OwnerContext() =>
        new(new DbContextOptionsBuilder<LynxiDbContext>().UseNpgsql(OwnerConnection).UseSnakeCaseNamingConvention().Options, new TenantContext());

    /// <summary>A token as Keycloak would issue it: a sign-in name and realm roles, nothing else.</summary>
    public string Token(string login, params string[] roles) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = Issuer,
        Audience = Audience,
        Expires = DateTime.UtcNow.AddMinutes(30),
        Subject = new ClaimsIdentity([new Claim("preferred_username", login), .. roles.Select(r => new Claim("roles", r))]),
        SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256),
    });

    /// <summary>An HTTP client signed in as the given person. With no login, an anonymous client.</summary>
    public HttpClient Client(string? login = null, params string[] roles)
    {
        var client = _factory.CreateClient();
        if (login is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(login, roles));
        return client;
    }

    public HttpClient Ophthalmologist() => Client(Vasseur, "Ophthalmologist");

    public HttpClient Orthoptist() => Client(Delmas, "Orthoptist");

    public HttpClient PracticeAdmin() => Client(Admin, "PracticeAdmin");

    public HttpClient Parent(string login = LeaParent) => Client(login, "Parent");
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}

public static class HttpTestExtensions
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<T> GetAsync<T>(this HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        Assert.True(response.IsSuccessStatusCode, $"GET {url} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return (await response.Content.ReadFromJsonAsync<T>(ApiFixture.Json, Ct))!;
    }

    public static Task<HttpResponseMessage> PostAsync<TBody>(this HttpClient client, string url, TBody body) => client.PostAsJsonAsync(url, body, ApiFixture.Json, Ct);

    public static Task<HttpResponseMessage> PutAsync<TBody>(this HttpClient client, string url, TBody body) => client.PutAsJsonAsync(url, body, ApiFixture.Json, Ct);

    /// <summary>Asserts success and reads the body.</summary>
    public static async Task<T> ReadAsync<T>(this Task<HttpResponseMessage> pending)
    {
        var response = await pending;
        Assert.True(response.IsSuccessStatusCode, $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return (await response.Content.ReadFromJsonAsync<T>(ApiFixture.Json, Ct))!;
    }

    /// <summary>Asserts that the request was refused with HTTP 422 and the given rule code.</summary>
    public static async Task RefusedAsync(this Task<HttpResponseMessage> pending, RuleViolation code)
    {
        var response = await pending;
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.True((int)response.StatusCode == 422, $"Expected 422 {code}, got {(int)response.StatusCode}: {body}");
        Assert.Equal(code.ToString(), JsonDocument.Parse(body).RootElement.GetProperty("code").GetString());
    }

    public static async Task StatusAsync(this Task<HttpResponseMessage> pending, System.Net.HttpStatusCode status)
    {
        var response = await pending;
        Assert.True(response.StatusCode == status, $"Expected {(int)status}, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
    }
}
