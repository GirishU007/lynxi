// src/api/Lynxi.Domain/TimerSessions.cs
// Two rules the prototype did not need because it had no server and no clock but the browser's.
// Both are Assumptions or Decisions, not clinical rules from Chrysanthi (ADR 0005).
using System.Security.Cryptography;

namespace Lynxi.Domain;

/// <summary>The minutes of one timer run that fall on one calendar day of the practice.</summary>
public sealed record SessionPart(Guid Id, DateOnly Day, DateTimeOffset StartedAt, int Minutes);

public static class TimerSessions
{
    /// <summary>
    /// Turns a timer's start and stop into one session per calendar day in the practice's time zone.
    /// Decision: a run is capped at 24 hours from its start. Whole minutes, rounded to the nearest, at least 1 in all.
    /// The first part keeps the phone's id; later parts get an id worked out from it and the day, so sending the same run twice changes nothing.
    /// Returns an empty list when the stop is not after the start.
    /// </summary>
    public static IReadOnlyList<SessionPart> Split(Guid id, DateTimeOffset start, DateTimeOffset stop, TimeZoneInfo zone)
    {
        if (stop <= start) return [];
        var cap = start.AddMinutes(DomainRules.MaxSessionMinutes);
        if (stop > cap) stop = cap;
        var total = Math.Max(1, Rounding.HalfUp((stop - start).TotalMinutes));

        var slices = new List<(DateOnly Day, DateTimeOffset From, DateTimeOffset To)>();
        for (var cursor = start; cursor < stop;)
        {
            var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(cursor, zone).DateTime);
            var midnight = day.AddDays(1).ToDateTime(TimeOnly.MinValue);
            var next = new DateTimeOffset(midnight, zone.GetUtcOffset(midnight));
            var to = next < stop ? next : stop;
            slices.Add((day, cursor, to));
            cursor = to;
        }

        var parts = new List<SessionPart>();
        var left = total;
        for (var i = 0; i < slices.Count; i++)
        {
            var (day, from, to) = slices[i];
            var minutes = i == slices.Count - 1 ? left : Math.Min(left, Rounding.HalfUp((to - from).TotalMinutes));
            left -= minutes;
            if (minutes <= 0) continue;
            parts.Add(new SessionPart(parts.Count == 0 ? id : PartId(id, day), day, from, minutes));
        }
        return parts;
    }

    private static Guid PartId(Guid id, DateOnly day)
    {
        Span<byte> input = stackalloc byte[20];
        id.TryWriteBytes(input);
        BitConverter.TryWriteBytes(input[16..], day.DayNumber);
        return new Guid(MD5.HashData(input)); // a stable label, not a secret
    }
}

public static class Alerts
{
    /// <summary>
    /// The first day of the unbroken run of days, ending today, on which the child carried this flag. Null when the flag is not raised today.
    /// The clinician is alerted once per run: a new alert is due only when none was raised since this day. Looks back at most 28 days,
    /// so a flag that never clears alerts again about every four weeks. Decision: that repeat is wanted as a reminder.
    /// </summary>
    public static DateOnly? EpisodeStart(TreatmentSnapshot p, DateOnly today, FlagCode code)
    {
        DateOnly? start = null;
        for (var i = 0; i < 28; i++)
        {
            var day = today.AddDays(-i);
            if (Flags.For(p, day).All(f => f.Code != code)) break;
            start = day;
        }
        return start;
    }
}
