// src/api/Lynxi.Domain/DomainRules.cs
// Thresholds, regimes and small helpers. Port of RULES, REGIMES, CONTROLS and GAME_TIERS in
// reference/prototype/app/src/core/domain.js. Change a number here, nowhere else.
// "SME" = confirmed by Chrysanthi on 24 Nov 2026. "Assumption" = still to confirm.
namespace Lynxi.Domain;

public static class DomainRules
{
    /// <summary>SME (Q14): adherence is judged over the last 5 completed days.</summary>
    public const int AdherenceWindowDays = 5;

    /// <summary>Assumption (N9): window adherence below this is "needs attention".</summary>
    public const int LowAdherencePercent = 50;

    /// <summary>Assumption (N9): window adherence at or above this, with no flags, is "on track".</summary>
    public const int OnTrackPercent = 80;

    /// <summary>Assumption: full days without a session before "needs attention".</summary>
    public const int NoLogDays = 3;

    /// <summary>Assumption (N1): minutes past the end-of-time alarm that raise a flag.</summary>
    public const int OverTimeMinutes = 60;

    /// <summary>Assumption: days before an unconfirmed regime change raises a flag.</summary>
    public const int UnacknowledgedDays = 3;

    /// <summary>SME (N18, 13 Dec 2026): days past its due date at which a control is overdue, on the pathway and as a flag alike. The prototype used 4 on the pathway.</summary>
    public const int ControlOverdueDays = 7;

    /// <summary>Assumption: a control shows as due from this many days before its date, until it is recorded or turns overdue.</summary>
    public const int ControlDueMarginDays = 3;

    /// <summary>SME (N17, 13 Dec 2026): a skin report keeps its flag for this many days in all, the day of the report included. The prototype kept it for 8.</summary>
    public const int SkinFlagDays = 7;

    /// <summary>Decision: a single timer session cannot exceed 24 hours.</summary>
    public const int MaxSessionMinutes = 1440;

    /// <summary>SME for the intervals, Assumption for the day counts (N16): days after the first visit at which each control is due.</summary>
    public static readonly IReadOnlyList<(VisitKind Kind, int Days)> ControlOffsets =
    [
        (VisitKind.Day10, 10),
        (VisitKind.Month1, 30),
        (VisitKind.Month2, 61),
        (VisitKind.Month3, 91),
    ];

    /// <summary>SME (Q3): game tier for a baseline acuity in tenths. Returns null outside 1 to 10.</summary>
    public static GameTier? TierForTenths(int tenths) => tenths switch
    {
        >= 1 and <= 2 => GameTier.A,
        >= 3 and <= 5 => GameTier.B,
        >= 6 and <= 10 => GameTier.C,
        _ => null,
    };
}

/// <summary>SME: the four regimes, their prototype codes and their daily time.</summary>
public static class Regimes
{
    /// <summary>The four regimes in the order the prototype lists them.</summary>
    public static readonly IReadOnlyList<PatchingRegime> All =
        [PatchingRegime.SixHours, PatchingRegime.SchoolHours, PatchingRegime.AllDay, PatchingRegime.DayAndNight];

    /// <summary>Daily patching time in minutes. Throws ArgumentOutOfRangeException for a value that is not one of the four regimes.</summary>
    public static int DailyMinutes(PatchingRegime regime) => regime switch
    {
        PatchingRegime.SixHours => 360,     // SME
        PatchingRegime.SchoolHours => 480,  // SME
        PatchingRegime.AllDay => 720,       // SME regime; Assumption (N2): 12 waking hours
        PatchingRegime.DayAndNight => 1440, // SME regime; timer-tracked by Decision (N3)
        _ => throw new ArgumentOutOfRangeException(nameof(regime), regime, "Unknown regime"),
    };

    /// <summary>The prototype's code for a regime, for example "six-hours". Throws for an unknown value.</summary>
    public static string Code(PatchingRegime regime) => regime switch
    {
        PatchingRegime.SixHours => "six-hours",
        PatchingRegime.SchoolHours => "school-hours",
        PatchingRegime.AllDay => "all-day",
        PatchingRegime.DayAndNight => "day-and-night",
        _ => throw new ArgumentOutOfRangeException(nameof(regime), regime, "Unknown regime"),
    };

    /// <summary>Reads a prototype regime code. Throws ArgumentException for anything else.</summary>
    public static PatchingRegime Parse(string code) =>
        All.Where(r => Code(r) == code).Cast<PatchingRegime?>().FirstOrDefault()
        ?? throw new ArgumentException("Unknown regime: " + code, nameof(code));
}

public static class Days
{
    /// <summary>Whole days from a to b, positive when b is later.</summary>
    public static int Between(DateOnly a, DateOnly b) => b.DayNumber - a.DayNumber;

    /// <summary>Age in completed years on the given day.</summary>
    public static int AgeYears(DateOnly dateOfBirth, DateOnly today)
    {
        var age = today.Year - dateOfBirth.Year;
        if (today.Month < dateOfBirth.Month || (today.Month == dateOfBirth.Month && today.Day < dateOfBirth.Day)) age--;
        return age;
    }
}

public static class Rounding
{
    /// <summary>Rounds to the nearest whole number with halves going up, as JavaScript's Math.round does (C# rounds halves to even by default).</summary>
    public static int HalfUp(double value) => (int)Math.Floor(value + 0.5);
}

/// <summary>House-style text for dates and durations, in English. The apps format for the user's locale themselves; this is for notes and logs.</summary>
public static class Formats
{
    private static readonly string[] Months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

    /// <summary>Formats a day as "24 Nov 2026".</summary>
    public static string Date(DateOnly day) => $"{day.Day} {Months[day.Month - 1]} {day.Year}";

    /// <summary>Formats minutes as "1 h 45", "2 h" or "45 min".</summary>
    public static string Minutes(double minutes)
    {
        var min = Rounding.HalfUp(minutes);
        if (min < 60) return min + " min";
        int h = min / 60, m = min % 60;
        return h + " h" + (m > 0 ? " " + m.ToString("00") : "");
    }
}
