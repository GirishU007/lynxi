// src/api/tests/Lynxi.Api.Tests/DemoSeedTests.cs
// Port of test 11 in reference/prototype/tests/domain.test.js ("demo data tells the intended stories"),
// plus a check that the C# seed reproduces the prototype's seed record for record.
// Fixtures/prototype-seed-2026-11-24.json is Seed.build("2026-11-24") from reference/prototype/app/src/mocks/seed.js, dumped with Node.
using System.Text.Json;
using Lynxi.Domain;
using Lynxi.Infrastructure.Demo;
using Xunit;

namespace Lynxi.Api.Tests;

public class DemoSeedTests
{
    private static readonly DateOnly Today = new(2026, 11, 24);
    private static readonly DemoData Seed = DemoSeed.Build(Today);

    [Fact(DisplayName = "demo data tells the intended stories")]
    public void DemoDataTellsTheIntendedStories()
    {
        var status = Seed.Children.ToDictionary(c => c.FirstName, c => Status.For(c.ToSnapshot(), Today));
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
            status);

        var lea = Seed.Children[0].ToSnapshot();
        Assert.Equal(60, Adherence.PrescribedMinutes(lea, Today) - Adherence.LoggedMinutes(lea, Today)); // Léa starts the demo one hour from the alarm

        foreach (var c in Seed.Children)
        {
            var p = c.ToSnapshot();
            Assert.Equal(c.Sessions.Count, c.Sessions.Select(s => s.Key).Distinct().Count()); // session ids are unique
            Assert.All(c.Sessions, s => Assert.Null(Treatment.ValidateSession(s.Minutes)));
            Assert.All(c.Visits, v => Assert.Contains(c.Acuity, a => a.Day == v.Day && a.Eye == c.AmblyopicEye)); // every visit records acuity for the amblyopic eye
            Assert.All(c.Sessions.Select(s => s.Day).Distinct(), day => Assert.True(Adherence.LoggedMinutes(p, day) <= 1440)); // no day exceeds 24 hours
        }
    }

    [Fact(DisplayName = "the C# seed reproduces the prototype's seed record for record")]
    public void SeedMatchesThePrototype()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "prototype-seed-2026-11-24.json")));
        var patients = doc.RootElement.GetProperty("patients").EnumerateArray().ToList();
        Assert.Equal(patients.Count, Seed.Children.Count);

        for (var i = 0; i < patients.Count; i++)
        {
            var js = patients[i];
            var cs = Seed.Children[i];
            Assert.Equal(js.GetProperty("id").GetString(), cs.Key);
            Assert.Equal(js.GetProperty("firstName").GetString(), cs.FirstName);
            Assert.Equal(js.GetProperty("lastName").GetString(), cs.LastName);
            Assert.Equal(Day(js.GetProperty("dob")), cs.DateOfBirth);
            Assert.Equal(Day(js.GetProperty("firstVisitDate")), cs.FirstVisitDate);
            Assert.Equal(js.GetProperty("amblyopicEye").GetString(), cs.AmblyopicEye.ToString().ToLowerInvariant());
            Assert.Equal(js.GetProperty("prescription").GetProperty("regime").GetString(), Regimes.Code(cs.Current.Regime));
            Assert.Equal(Day(js.GetProperty("prescription").GetProperty("startDate")), cs.Current.StartDate);
            Assert.Equal(js.GetProperty("rewards").GetProperty("stickers").EnumerateArray().Select(s => s.GetString()), cs.Stickers);

            Assert.Equal(
                js.GetProperty("sessions").EnumerateArray().Select(s => (
                    s.GetProperty("id").GetString(),
                    Day(s.GetProperty("date")),
                    s.GetProperty("startMin").GetInt32(),
                    s.GetProperty("minutes").GetInt32(),
                    s.GetProperty("activity").GetString())),
                cs.Sessions.Select(s => ((string?)s.Key, s.Day, s.StartMinute, s.Minutes, (string?)s.Activity)));

            Assert.Equal(
                js.GetProperty("visits").EnumerateArray().Select(v => (Day(v.GetProperty("date")), v.GetProperty("control").GetString())),
                cs.Visits.Select(v => (v.Day, (string?)ControlCode(v.Kind))));

            Assert.Equal(
                js.GetProperty("acuity").EnumerateArray().Select(a => (
                    Day(a.GetProperty("date")),
                    a.GetProperty("eye").GetString(),
                    a.GetProperty("value").GetString())),
                cs.Acuity.Select(a => (a.Day, (string?)a.Eye.ToString().ToLowerInvariant(), (string?)(a.Tenths is { } t ? t + "/10" : "Not measurable"))));

            Assert.Equal(
                js.GetProperty("dayReports").EnumerateArray().Select(r => (Day(r.GetProperty("date")), r.GetProperty("reason").GetString())),
                cs.DayReports.Select(r => (r.Day, (string?)r.Reason.ToString().ToLowerInvariant())));
        }
    }

    private static DateOnly Day(JsonElement e) => DateOnly.ParseExact(e.GetString()!, "yyyy-MM-dd");

    private static string ControlCode(VisitKind kind) => kind switch
    {
        VisitKind.First => "first",
        VisitKind.Day10 => "d10",
        VisitKind.Month1 => "m1",
        VisitKind.Month2 => "m2",
        VisitKind.Month3 => "m3",
        _ => "final",
    };
}
