// src/mobile/src/lib/timer.test.ts
import { alarmTimes, ALARM_REPEAT_MINUTES, ALARM_REPEAT_SECONDS, parseTimeOfDay } from "./alarm";
import { alarmAt, clockText, dayKey, elapsedMs, minutesOn, nextMidnight, sessionMinutes, splitByDay } from "./timer";

// Local times in the practice's zone (jest.global.js sets Europe/Paris).
const at = (text: string) => new Date(text);

describe("timer arithmetic", () => {
  test("elapsed time is now minus the start, whatever happened in between", () => {
    expect(elapsedMs(at("2026-12-14T08:00:00"), at("2026-12-14T14:00:00"))).toBe(6 * 3600_000);
  });

  test("a clock moved back never gives negative time", () => {
    expect(elapsedMs(at("2026-12-14T08:00:00"), at("2026-12-14T07:00:00"))).toBe(0);
  });

  test("a session is whole minutes, nearest, at least one", () => {
    expect(sessionMinutes(10_000)).toBe(1);
    expect(sessionMinutes(89_000)).toBe(1);
    expect(sessionMinutes(90_000)).toBe(2);
    expect(sessionMinutes(360 * 60_000)).toBe(360);
  });

  test("a run across midnight gives each day its own minutes", () => {
    expect(splitByDay(at("2026-12-14T22:00:00"), at("2026-12-15T01:30:00"))).toEqual([
      { day: "2026-12-14", minutes: 120 },
      { day: "2026-12-15", minutes: 90 },
    ]);
    expect(minutesOn("2026-12-15", at("2026-12-14T22:00:00"), at("2026-12-15T01:30:00"))).toBe(90);
    expect(minutesOn("2026-12-16", at("2026-12-14T22:00:00"), at("2026-12-15T01:30:00"))).toBe(0);
  });

  test("the day is the practice's calendar day, whatever the phone's own clock says (ADR 0005)", () => {
    expect(dayKey(at("2026-12-14T00:30:00"), "Europe/Paris")).toBe("2026-12-14");
    expect(dayKey(at("2026-12-14T00:30:00"), "America/New_York")).toBe("2026-12-13");
    expect(dayKey(at("2026-12-14T23:30:00"), "Asia/Tokyo")).toBe("2026-12-15");
  });

  test("midnight is the practice's midnight, also on the days the clocks change", () => {
    expect(nextMidnight(at("2026-12-14T23:30:00"), "America/New_York")).toEqual(at("2026-12-15T06:00:00"));
    // 25 Oct 2026: clocks go back in Paris, the day lasts 25 hours. 28 Mar 2027: forward, 23 hours.
    expect(nextMidnight(new Date("2026-10-24T22:00:00Z"), "Europe/Paris")).toEqual(new Date("2026-10-25T23:00:00Z"));
    expect(nextMidnight(new Date("2027-03-27T23:00:00Z"), "Europe/Paris")).toEqual(new Date("2027-03-28T22:00:00Z"));
  });

  test("a run across midnight is split as the server splits it: the total is rounded once, the last day takes the rest", () => {
    const zone = "Europe/Paris";
    // 2 h 00 min 20 s: 120 minutes in all, none left for the 20 seconds after midnight.
    expect(splitByDay(at("2026-12-14T22:00:00"), at("2026-12-15T00:00:20"), zone)).toEqual([{ day: "2026-12-14", minutes: 120 }]);
    // 70 seconds across midnight: one minute in all, and it belongs to the second day.
    expect(splitByDay(at("2026-12-14T23:59:40"), at("2026-12-15T00:00:50"), zone)).toEqual([{ day: "2026-12-15", minutes: 1 }]);
    expect(splitByDay(at("2026-12-14T08:00:00"), at("2026-12-14T08:00:00"), zone)).toEqual([]);
    // Never more than 24 hours.
    expect(splitByDay(at("2026-12-14T08:00:00"), at("2026-12-17T08:00:00"), zone).reduce((sum, p) => sum + p.minutes, 0)).toBe(1440);
  });

  test("the running clock shows hours, minutes and seconds", () => {
    expect(clockText(3909_000)).toBe("01:05:09");
  });
});

describe("end-of-time alarm (SME Q15)", () => {
  test("with nothing saved, it fires the daily time after the start", () => {
    expect(alarmAt(at("2026-12-14T08:00:00"), 0, 360)).toEqual(at("2026-12-14T14:00:00"));
  });

  test("time already saved today counts (SME Q1: split sessions add up)", () => {
    expect(alarmAt(at("2026-12-14T15:00:00"), 300, 360)).toEqual(at("2026-12-14T16:00:00"));
  });

  test("with the daily time already done it fires at once", () => {
    expect(alarmAt(at("2026-12-14T15:00:00"), 360, 360)).toEqual(at("2026-12-14T15:00:00"));
  });

  test("when midnight comes first, the new day starts from zero", () => {
    // 6 hours needed, started at 22:00: two hours today, then the count starts again at midnight.
    expect(alarmAt(at("2026-12-14T22:00:00"), 0, 360)).toEqual(at("2026-12-15T06:00:00"));
  });

  test("day and night started at midnight fires at the next midnight", () => {
    expect(alarmAt(at("2026-12-14T00:00:00"), 0, 1440)).toEqual(at("2026-12-15T00:00:00"));
  });

  test("no prescribed time, no alarm", () => {
    expect(alarmAt(at("2026-12-14T08:00:00"), 0, 0)).toBeNull();
  });
});

describe("alarm on a locked phone (Decision, 14 Dec 2026)", () => {
  const alarm = at("2026-12-14T14:00:00");

  test("one notification at the alarm, then every 30 seconds for 10 minutes", () => {
    const times = alarmTimes(alarm, at("2026-12-14T08:00:00"));
    expect(times).toHaveLength((ALARM_REPEAT_MINUTES * 60) / ALARM_REPEAT_SECONDS);
    expect(times[0]).toEqual(alarm);
    expect(times[1]).toEqual(at("2026-12-14T14:00:30"));
    expect(times[times.length - 1]).toEqual(at("2026-12-14T14:09:30"));
  });

  test("moments already past are not booked", () => {
    expect(alarmTimes(alarm, at("2026-12-14T14:08:45"))).toEqual([at("2026-12-14T14:09:00"), at("2026-12-14T14:09:30")]);
    expect(alarmTimes(alarm, at("2026-12-14T15:00:00"))).toEqual([]);
  });

  test("the reminder time is read as hour and minute", () => {
    expect(parseTimeOfDay("08:30")).toEqual({ hour: 8, minute: 30 });
    expect(parseTimeOfDay("08:30:00")).toEqual({ hour: 8, minute: 30 });
    expect(parseTimeOfDay("25:00")).toBeNull();
    expect(parseTimeOfDay("soon")).toBeNull();
  });
});
