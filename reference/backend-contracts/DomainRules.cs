// backend-contracts/DomainRules.cs
// Thresholds and schedules. One place to change them, mirroring RULES in app/src/core/domain.js.
// "SME" = confirmed by Chrysanthi on 24 Nov 2026. "Assumption" = still to confirm.
namespace Lynxi.Contracts;

public static class DomainRules
{
    /// <summary>SME (Q14): adherence is judged over the last 5 completed days.</summary>
    public const int AdherenceWindowDays = 5;

    /// <summary>Assumption: window adherence below this is "needs attention".</summary>
    public const int LowAdherencePercent = 50;

    /// <summary>Assumption: window adherence at or above this, with no flags, is "on track".</summary>
    public const int OnTrackPercent = 80;

    /// <summary>Assumption: full days without a session before "needs attention".</summary>
    public const int NoLogDays = 3;

    /// <summary>Assumption: minutes past the end-of-time alarm that raise a flag.</summary>
    public const int OverTimeMinutes = 60;

    /// <summary>Assumption: days before an unconfirmed regime change raises a flag.</summary>
    public const int UnacknowledgedDays = 3;

    /// <summary>Assumption: days past its due date before a control is flagged.</summary>
    public const int ControlOverdueDays = 7;

    /// <summary>A single timer session cannot exceed 24 hours.</summary>
    public const int MaxSessionMinutes = 1440;

    /// <summary>Daily patching time for a regime, in minutes. Throws for an unknown value.</summary>
    public static int DailyMinutes(PatchingRegime regime) => regime switch
    {
        PatchingRegime.SixHours => 360,
        PatchingRegime.SchoolHours => 480,
        PatchingRegime.AllDay => 720,       // Assumption: 12 waking hours
        PatchingRegime.DayAndNight => 1440,
        _ => throw new ArgumentOutOfRangeException(nameof(regime)),
    };

    /// <summary>SME: days after the first visit at which each control is due. Returns null for First and Final.</summary>
    public static int? ControlOffsetDays(VisitKind kind) => kind switch
    {
        VisitKind.Day10 => 10,
        VisitKind.Month1 => 30,
        VisitKind.Month2 => 61,
        VisitKind.Month3 => 91,
        _ => null,
    };

    /// <summary>SME (Q3): game tier for a baseline acuity in tenths (1 to 10). Returns null outside that range.</summary>
    public static GameTier? TierForTenths(int tenths) => tenths switch
    {
        >= 1 and <= 2 => GameTier.A,
        >= 3 and <= 5 => GameTier.B,
        >= 6 and <= 10 => GameTier.C,
        _ => null,
    };
}
