// src/api/Lynxi.Infrastructure/Demo/DemoSeed.cs
// Deterministic demo data, ported from reference/prototype/app/src/mocks/seed.js with the same generator and the same seeds.
// All people, practices and records here are fictional. Dates are relative to "today" so the demo always looks current.
// This file only builds the data in memory; writing it to the database is Phase 2.
using Lynxi.Domain;

namespace Lynxi.Infrastructure.Demo;

public sealed record DemoSession(string Key, DateOnly Day, int StartMinute, int Minutes, string Activity);

public sealed record DemoReport(DateOnly Day, HardDayReason Reason, string Note);

public sealed record DemoVisit(DateOnly Day, VisitKind Kind, string ClinicianKey);

public sealed record DemoAcuity(DateOnly Day, Eye Eye, int? Tenths, AcuityTest Test);

public sealed record DemoNote(DateOnly Day, string ClinicianKey, string Text);

public sealed record DemoPending(DateOnly SentDay, bool Acknowledged, PatchingRegime? Regime, string ClinicianKey, string Message);

public sealed record DemoConsolidation(ConsolidationFilter Filter, DateOnly StartDay, string ClinicianKey);

public sealed record DemoClinician(string Key, string Name, ClinicianRole Role);

public sealed record DemoChild
{
    public required string Key { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required DateOnly DateOfBirth { get; init; }
    public required string GuardianName { get; init; }
    public required string GuardianRelation { get; init; }
    public required Eye AmblyopicEye { get; init; }
    public required AmblyopiaCause Cause { get; init; }
    public required bool WearsGlasses { get; init; }
    public required string ClinicianKey { get; init; }
    public required DateOnly FirstVisitDate { get; init; }
    public int? LangScore { get; init; }
    public required string TnoResult { get; init; }
    public required PrescriptionPeriod Current { get; init; }
    public PatchType PatchType { get; init; } = PatchType.Adhesive;
    public string PrescriptionNote { get; init; } = "";
    public IReadOnlyList<PrescriptionPeriod> Earlier { get; init; } = [];
    public DemoConsolidation? Consolidation { get; init; }
    public DemoPending? Pending { get; init; }
    public required IReadOnlyList<DemoVisit> Visits { get; init; }
    public required IReadOnlyList<DemoSession> Sessions { get; init; }
    public IReadOnlyList<DemoReport> DayReports { get; init; } = [];
    public required IReadOnlyList<DemoAcuity> Acuity { get; init; }
    public IReadOnlyList<DemoNote> Notes { get; init; } = [];
    public required string Treat { get; init; }
    public required IReadOnlyList<string> Stickers { get; init; }
    public required bool ReminderEnabled { get; init; }
    public required TimeOnly ReminderTime { get; init; }

    /// <summary>The facts the domain rules need about this child.</summary>
    public TreatmentSnapshot ToSnapshot() => new()
    {
        FirstVisitDate = FirstVisitDate,
        AmblyopicEye = AmblyopicEye,
        Current = Current,
        Earlier = Earlier,
        Consolidation = Consolidation is null ? null : new ConsolidationStart(Consolidation.Filter, Consolidation.StartDay),
        Sessions = Sessions.Select(s => new LoggedSession(s.Day, s.Minutes)).ToList(),
        DayReports = DayReports.Select(r => new HardDay(r.Day, r.Reason)).ToList(),
        Pending = Pending is null ? null : new PendingInstruction(Pending.SentDay, Pending.Acknowledged),
        Visits = Visits.Select(v => new RecordedVisit(v.Kind, v.Day)).ToList(),
        Acuity = Acuity.Select(a => new AcuityReading(a.Day, a.Eye, a.Tenths)).ToList(),
    };
}

public sealed record DemoData(
    DateOnly Today,
    string PracticeName,
    string PracticeCity,
    IReadOnlyList<DemoClinician> Clinicians,
    IReadOnlyList<DemoChild> Children,
    IReadOnlyList<string> Activities,
    IReadOnlyList<string> Stickers);

public static class DemoSeed
{
    public static readonly IReadOnlyList<string> Activities =
        ["Drawing", "Puzzle", "Picture book", "Building blocks", "Colouring", "Outdoor play", "At school", "Cartoon"];

    public static readonly IReadOnlyList<string> Stickers =
        ["🦊", "🚀", "🌈", "🦄", "🐙", "🏴‍☠️", "🦖", "🍓", "⚽", "🎈", "🐢", "🌟", "🦋", "🚲", "🐳", "🍦", "🎨", "🦁", "🛸", "🐞"];

    private const string V = "c-vasseur";
    private const string M = "c-delmas";

    /// <summary>The prototype's linear congruential generator. Integer arithmetic here gives the same sequence as its double arithmetic.</summary>
    private sealed class Rng(uint seed)
    {
        private ulong _s = seed;

        public double Next()
        {
            _s = (_s * 1664525UL + 1013904223UL) % 4294967296UL;
            return _s / 4294967296.0;
        }
    }

    private delegate double Profile(int offset, Rng r);

    /// <summary>A family that mostly reaches the daily time: some skipped days, some partial days, the rest complete.</summary>
    private static Profile Good(double skip, double partial) => (_, r) =>
    {
        var x = r.Next();
        if (x < skip) return 0;
        if (x < skip + partial) return 0.6 + r.Next() * 0.3;
        return 1 + r.Next() * 0.04;
    };

    /// <summary>Timer sessions for one child between two day offsets (inclusive). The profile gives the share of the daily time done each day.</summary>
    private static List<DemoSession> BuildSessions(string id, PatchingRegime regime, int from, int to, DateOnly today, uint seed, Profile profile)
    {
        var rand = new Rng(seed);
        var sessions = new List<DemoSession>();
        var n = 0;
        var target = Regimes.DailyMinutes(regime);
        for (var off = from; off <= to; off++)
        {
            var share = profile(off, rand);
            if (share <= 0) continue;
            var total = Math.Min(1440, Rounding.HalfUp(target * share / 5) * 5);
            var first = total > 90 ? Rounding.HalfUp(total * (0.4 + rand.Next() * 0.2) / 5) * 5 : total;
            int[] minutes = first < total ? [first, total - first] : [total];
            for (var p = 0; p < minutes.Length; p++)
            {
                var start = p == 0 ? 7 * 60 + Rounding.HalfUp(rand.Next() * 6) * 10 : 14 * 60 + Rounding.HalfUp(rand.Next() * 9) * 10;
                var activity = Activities[(int)Math.Floor(rand.Next() * Activities.Count)];
                sessions.Add(new DemoSession($"{id}-{Regimes.Code(regime)}-s{++n}", today.AddDays(off), start, minutes[p], activity));
            }
        }
        return sessions;
    }

    /// <summary>Builds the full demo data set for the given day.</summary>
    public static DemoData Build(DateOnly today)
    {
        DateOnly D(int n) => today.AddDays(n);
        DemoVisit Visit(int offset, VisitKind kind, string by) => new(D(offset), kind, by);
        DemoAcuity A(int offset, Eye eye, int? tenths, AcuityTest test) => new(D(offset), eye, tenths, test);

        var children = new List<DemoChild>
        {
            new()
            {
                Key = "p-lea", FirstName = "Léa", LastName = "Martin", DateOfBirth = D(-365 * 5 - 140),
                GuardianName = "Camille Martin", GuardianRelation = "Mother",
                AmblyopicEye = Eye.Left, Cause = AmblyopiaCause.Anisometropic, WearsGlasses = true, ClinicianKey = V,
                FirstVisitDate = D(-34), LangScore = 2, TnoResult = "240 arcsec",
                Current = new PrescriptionPeriod(PatchingRegime.SixHours, D(-34)),
                Visits = [Visit(-34, VisitKind.First, V), Visit(-24, VisitKind.Day10, V), Visit(-4, VisitKind.Month1, V)],
                Sessions =
                [
                    .. BuildSessions("p-lea", PatchingRegime.SixHours, -34, -1, today, 11, (off, r) => off >= -4 ? 1.02 : Good(0.04, 0.12)(off, r)),
                    new DemoSession("p-lea-today1", today, 7 * 60 + 40, 180, "At school"),
                    new DemoSession("p-lea-today2", today, 13 * 60 + 30, 120, "Drawing"),
                ],
                DayReports = [new DemoReport(D(-17), HardDayReason.Ill, "Fever, stayed in bed.")],
                Acuity =
                [
                    A(-34, Eye.Left, 4, AcuityTest.Symbols), A(-34, Eye.Right, 10, AcuityTest.Symbols),
                    A(-24, Eye.Left, 5, AcuityTest.Symbols), A(-4, Eye.Left, 6, AcuityTest.Symbols),
                ],
                Notes = [new DemoNote(D(-4), V, "Good progress at 1 month, family well organised. Keep 6 h a day.")],
                Treat = "Choose the bedtime story", Stickers = Stickers.Take(9).ToList(),
                ReminderEnabled = true, ReminderTime = new TimeOnly(7, 30),
            },
            new()
            {
                Key = "p-noah", FirstName = "Noah", LastName = "Bernard", DateOfBirth = D(-365 * 4 - 60),
                GuardianName = "Thomas Bernard", GuardianRelation = "Father",
                AmblyopicEye = Eye.Right, Cause = AmblyopiaCause.Strabismic, WearsGlasses = true, ClinicianKey = M,
                FirstVisitDate = D(-48), LangScore = 0, TnoResult = "Not achieved",
                Current = new PrescriptionPeriod(PatchingRegime.SchoolHours, D(-48)),
                Visits = [Visit(-48, VisitKind.First, M), Visit(-38, VisitKind.Day10, M), Visit(-18, VisitKind.Month1, M)],
                Sessions = BuildSessions("p-noah", PatchingRegime.SchoolHours, -48, -1, today, 23, (off, r) =>
                {
                    var b = off < -21 ? 0.75 : off < -10 ? 0.5 : 0.28;
                    return r.Next() < 0.15 ? 0 : b + r.Next() * 0.2;
                }),
                DayReports =
                [
                    new DemoReport(D(-6), HardDayReason.Refused, "Takes the patch off at nursery after an hour."),
                    new DemoReport(D(-2), HardDayReason.Refused, "Cried, we stopped."),
                ],
                Acuity =
                [
                    A(-48, Eye.Right, 2, AcuityTest.Symbols), A(-48, Eye.Left, 9, AcuityTest.Symbols),
                    A(-38, Eye.Right, 2, AcuityTest.Symbols), A(-18, Eye.Right, 3, AcuityTest.Symbols),
                ],
                Treat = "Ten minutes of football in the garden", Stickers = Stickers.Skip(3).Take(4).ToList(),
                ReminderEnabled = true, ReminderTime = new TimeOnly(7, 30),
            },
            new()
            {
                Key = "p-ines", FirstName = "Inès", LastName = "Roux", DateOfBirth = D(-365 * 6 - 20),
                GuardianName = "Sofia Roux", GuardianRelation = "Mother",
                AmblyopicEye = Eye.Left, Cause = AmblyopiaCause.Mixed, WearsGlasses = true, ClinicianKey = M,
                FirstVisitDate = D(-20), LangScore = 1, TnoResult = "Not achieved",
                Current = new PrescriptionPeriod(PatchingRegime.SixHours, D(-20)),
                Visits = [Visit(-20, VisitKind.First, M), Visit(-10, VisitKind.Day10, M)],
                Sessions = BuildSessions("p-ines", PatchingRegime.SixHours, -20, -1, today, 37, (off, r) => off >= -2 ? 0.55 + r.Next() * 0.1 : Good(0.04, 0.1)(off, r)),
                DayReports = [new DemoReport(D(-2), HardDayReason.Skin, "Red skin around the eye after removing the patch.")],
                Acuity = [A(-20, Eye.Left, 3, AcuityTest.Letters), A(-10, Eye.Left, 4, AcuityTest.Letters)],
                Notes = [new DemoNote(D(-10), M, "Gain of one line at 10 days. Continue 6 h a day.")],
                Treat = "Extra bedtime song", Stickers = Stickers.Take(14).ToList(),
                ReminderEnabled = true, ReminderTime = new TimeOnly(17, 0),
            },
            new()
            {
                Key = "p-gabriel", FirstName = "Gabriel", LastName = "Petit", DateOfBirth = D(-365 * 3 - 200),
                GuardianName = "Julie Petit", GuardianRelation = "Mother",
                AmblyopicEye = Eye.Right, Cause = AmblyopiaCause.Strabismic, WearsGlasses = false, ClinicianKey = V,
                FirstVisitDate = D(-38), LangScore = null, TnoResult = "Not testable at this age",
                Current = new PrescriptionPeriod(PatchingRegime.AllDay, D(-38)),
                Visits = [Visit(-38, VisitKind.First, V), Visit(-28, VisitKind.Day10, V)],
                Sessions = BuildSessions("p-gabriel", PatchingRegime.AllDay, -38, -6, today, 41, Good(0.08, 0.15)),
                Acuity = [A(-38, Eye.Right, null, AcuityTest.PreferentialLooking), A(-28, Eye.Right, null, AcuityTest.PreferentialLooking)],
                Treat = "A turn on the scooter", Stickers = Stickers.Skip(5).Take(4).ToList(),
                ReminderEnabled = false, ReminderTime = new TimeOnly(8, 0),
            },
            new()
            {
                Key = "p-jade", FirstName = "Jade", LastName = "Moreau", DateOfBirth = D(-365 * 7 - 90),
                GuardianName = "Nicolas Moreau", GuardianRelation = "Father",
                AmblyopicEye = Eye.Left, Cause = AmblyopiaCause.Anisometropic, WearsGlasses = true, ClinicianKey = V,
                FirstVisitDate = D(-120), LangScore = 2, TnoResult = "480 arcsec",
                Current = new PrescriptionPeriod(PatchingRegime.SixHours, D(-120)), PatchType = PatchType.ClothOnGlasses,
                Consolidation = new DemoConsolidation(ConsolidationFilter.Ryser, D(-29), V),
                Visits =
                [
                    Visit(-120, VisitKind.First, V), Visit(-110, VisitKind.Day10, V), Visit(-90, VisitKind.Month1, V),
                    Visit(-59, VisitKind.Month2, V), Visit(-29, VisitKind.Month3, V),
                ],
                Sessions = BuildSessions("p-jade", PatchingRegime.SixHours, -120, -30, today, 53, Good(0.03, 0.08)),
                Acuity =
                [
                    A(-120, Eye.Left, 5, AcuityTest.Letters), A(-110, Eye.Left, 6, AcuityTest.Letters), A(-90, Eye.Left, 7, AcuityTest.Letters),
                    A(-59, Eye.Left, 8, AcuityTest.Letters), A(-29, Eye.Left, 9, AcuityTest.Letters),
                ],
                Notes = [new DemoNote(D(-29), V, "9/10 at 3 months. Patch stopped, Ryser filter on the right lens for consolidation.")],
                Treat = "Pick the film on Saturday", Stickers = Stickers.Take(18).ToList(),
                ReminderEnabled = false, ReminderTime = new TimeOnly(18, 0),
            },
            new()
            {
                Key = "p-louis", FirstName = "Louis", LastName = "Fournier", DateOfBirth = D(-365 * 5 - 300),
                GuardianName = "Élodie Fournier", GuardianRelation = "Mother",
                AmblyopicEye = Eye.Right, Cause = AmblyopiaCause.Anisometropic, WearsGlasses = true, ClinicianKey = M,
                FirstVisitDate = D(-75), LangScore = 3, TnoResult = "120 arcsec",
                Current = new PrescriptionPeriod(PatchingRegime.SchoolHours, D(-75)),
                Visits = [Visit(-75, VisitKind.First, M), Visit(-65, VisitKind.Day10, M), Visit(-45, VisitKind.Month1, M), Visit(-14, VisitKind.Month2, M)],
                Sessions = BuildSessions("p-louis", PatchingRegime.SchoolHours, -75, -1, today, 67, Good(0.03, 0.1)),
                Acuity =
                [
                    A(-75, Eye.Right, 5, AcuityTest.Symbols), A(-65, Eye.Right, 6, AcuityTest.Symbols),
                    A(-45, Eye.Right, 7, AcuityTest.Symbols), A(-14, Eye.Right, 8, AcuityTest.Symbols),
                ],
                Treat = "Bake a cake together", Stickers = Stickers.Take(16).ToList(),
                ReminderEnabled = true, ReminderTime = new TimeOnly(8, 0),
            },
            new()
            {
                Key = "p-chloe", FirstName = "Chloé", LastName = "Girard", DateOfBirth = D(-365 * 4 - 250),
                GuardianName = "Amandine Girard", GuardianRelation = "Mother",
                AmblyopicEye = Eye.Left, Cause = AmblyopiaCause.Strabismic, WearsGlasses = true, ClinicianKey = V,
                FirstVisitDate = D(-4), LangScore = 0, TnoResult = "Not achieved",
                Current = new PrescriptionPeriod(PatchingRegime.DayAndNight, D(-4)), PrescriptionNote = "Change the patch morning and evening.",
                Visits = [Visit(-4, VisitKind.First, V)],
                Sessions = BuildSessions("p-chloe", PatchingRegime.DayAndNight, -4, -1, today, 71, (_, r) => 0.8 + r.Next() * 0.18),
                Acuity = [A(-4, Eye.Left, 1, AcuityTest.Symbols)],
                Treat = "Sticker on the fridge chart", Stickers = Stickers.Take(2).ToList(),
                ReminderEnabled = true, ReminderTime = new TimeOnly(9, 0),
            },
            new()
            {
                Key = "p-adam", FirstName = "Adam", LastName = "Lefèvre", DateOfBirth = D(-365 * 6 - 180),
                GuardianName = "Karim Lefèvre", GuardianRelation = "Father",
                AmblyopicEye = Eye.Right, Cause = AmblyopiaCause.Mixed, WearsGlasses = true, ClinicianKey = V,
                FirstVisitDate = D(-65), LangScore = 1, TnoResult = "Not achieved",
                Current = new PrescriptionPeriod(PatchingRegime.AllDay, D(-4)),
                Earlier = [new PrescriptionPeriod(PatchingRegime.SixHours, D(-65), D(-4))],
                Pending = new DemoPending(D(-4), false, PatchingRegime.AllDay, V, "Vision has stopped improving, so we are moving from 6 hours to all day."),
                Visits = [Visit(-65, VisitKind.First, V), Visit(-55, VisitKind.Day10, V), Visit(-35, VisitKind.Month1, V), Visit(-4, VisitKind.Month2, V)],
                Sessions =
                [
                    .. BuildSessions("p-adam", PatchingRegime.SixHours, -65, -5, today, 83, Good(0.1, 0.25)),
                    .. BuildSessions("p-adam", PatchingRegime.AllDay, -4, -1, today, 89, (_, r) => 0.5 + r.Next() * 0.06),
                ],
                Acuity =
                [
                    A(-65, Eye.Right, 4, AcuityTest.Letters), A(-55, Eye.Right, 4, AcuityTest.Letters),
                    A(-35, Eye.Right, 5, AcuityTest.Letters), A(-4, Eye.Right, 5, AcuityTest.Letters),
                ],
                Notes = [new DemoNote(D(-4), V, "Plateau at 5/10 at 2 months. Moved to all day; check the family has seen the change.")],
                Treat = "Card game with Dad", Stickers = Stickers.Take(11).ToList(),
                ReminderEnabled = true, ReminderTime = new TimeOnly(8, 0),
            },
        };

        return new DemoData(
            today,
            "Cabinet d'ophtalmologie des Arceaux",
            "Montpellier",
            [new DemoClinician(V, "Dr Claire Vasseur", ClinicianRole.Ophthalmologist), new DemoClinician(M, "Marion Delmas", ClinicianRole.Orthoptist)],
            children,
            Activities,
            Stickers);
    }
}
