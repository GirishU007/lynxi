// src/mobile/src/lib/timer.ts
// Timer arithmetic. Nothing here counts ticks: every figure is "now minus the stored start", so it is right after the app
// was closed or the phone locked. The day and the alarm follow the same rules as the server (ADR 0005), because the phone
// has to work with no connection: the practice's time zone defines the day, wherever the phone is.

const MINUTE = 60_000;
const HOUR = 60 * MINUTE;

/** Decision: a session is capped at 24 hours (functional specifications, section 2.2). Mirrors DomainRules.MaxSessionMinutes. */
export const MAX_SESSION_MS = 24 * HOUR;

/** The practice's IANA time zone, for example "Europe/Paris". Null means the phone's own clock, used only before a child is loaded. */
export type Zone = string | null;

/** Time since the start; never negative, even if the phone's clock was moved back. */
export function elapsedMs(startedAt: Date, now: Date): number {
  return Math.max(0, now.getTime() - startedAt.getTime());
}

type Wall = { year: number; month: number; day: number; hour: number; minute: number; second: number };

const formats = new Map<string, Intl.DateTimeFormat | null>();

function formatFor(zone: string): Intl.DateTimeFormat | null {
  if (!formats.has(zone)) {
    let format: Intl.DateTimeFormat | null = null;
    try {
      format = new Intl.DateTimeFormat("en-CA", { timeZone: zone, hourCycle: "h23", year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", second: "2-digit" });
    } catch {
      // A phone that does not know the zone falls back to its own clock.
    }
    formats.set(zone, format);
  }
  return formats.get(zone) ?? null;
}

/** The date and time a clock on the practice's wall shows at this moment. */
function wall(moment: Date, zone: Zone): Wall {
  const format = zone ? formatFor(zone) : null;
  if (!format) return { year: moment.getFullYear(), month: moment.getMonth() + 1, day: moment.getDate(), hour: moment.getHours(), minute: moment.getMinutes(), second: moment.getSeconds() };
  const read: Record<string, number> = {};
  for (const part of format.formatToParts(moment)) if (part.type !== "literal") read[part.type] = Number(part.value);
  return { year: read.year ?? 0, month: read.month ?? 1, day: read.day ?? 1, hour: (read.hour ?? 0) % 24, minute: read.minute ?? 0, second: read.second ?? 0 };
}

/** The calendar day of a moment in the practice's time zone, as "2026-12-14". */
export function dayKey(moment: Date, zone: Zone = null): string {
  const w = wall(moment, zone);
  return `${w.year}-${String(w.month).padStart(2, "0")}-${String(w.day).padStart(2, "0")}`;
}

/** The first midnight after a moment, in the practice's time zone. Right on the two days a year the clocks change. */
export function nextMidnight(moment: Date, zone: Zone = null): Date {
  const w = wall(moment, zone);
  const sinceMidnight = ((w.hour * 60 + w.minute) * 60 + w.second) * 1000 + moment.getMilliseconds();
  let candidate = new Date(moment.getTime() - sinceMidnight + 24 * HOUR);
  const landed = wall(candidate, zone);
  // A 23- or 25-hour day leaves the first guess an hour off; step onto the wall clock's 00:00.
  if (landed.hour !== 0 || landed.minute !== 0) {
    const off = (landed.hour * 60 + landed.minute) * MINUTE;
    candidate = new Date(candidate.getTime() + (landed.hour >= 12 ? 24 * HOUR - off : -off));
  }
  return candidate;
}

/** A session is saved in whole minutes, rounded to the nearest, never less than 1 (ADR 0005). */
export function sessionMinutes(ms: number): number {
  return Math.max(1, Math.round(ms / MINUTE));
}

export type DayPart = { day: string; minutes: number };

/**
 * One run as the server will save it: capped at 24 hours, whole minutes in all, split at each midnight of the practice.
 * The last day takes what is left of the total, so the parts always add up to it. A port of TimerSessions.Split in the API.
 * Empty when the stop is not after the start.
 */
export function splitByDay(startedAt: Date, stoppedAt: Date, zone: Zone = null): DayPart[] {
  if (stoppedAt <= startedAt) return [];
  const cap = new Date(startedAt.getTime() + MAX_SESSION_MS);
  const stop = stoppedAt > cap ? cap : stoppedAt;
  const slices: { day: string; ms: number }[] = [];
  for (let from = startedAt; from < stop; ) {
    const midnight = nextMidnight(from, zone);
    const to = midnight < stop ? midnight : stop;
    slices.push({ day: dayKey(from, zone), ms: to.getTime() - from.getTime() });
    from = to;
  }
  const parts: DayPart[] = [];
  let left = sessionMinutes(stop.getTime() - startedAt.getTime());
  slices.forEach((slice, i) => {
    const minutes = i === slices.length - 1 ? left : Math.min(left, Math.round(slice.ms / MINUTE));
    left -= minutes;
    if (minutes > 0) parts.push({ day: slice.day, minutes });
  });
  return parts;
}

/** Minutes of one run that fall on one day; 0 when none do. */
export function minutesOn(day: string, startedAt: Date, stoppedAt: Date, zone: Zone = null): number {
  return splitByDay(startedAt, stoppedAt, zone)
    .filter((part) => part.day === day)
    .reduce((sum, part) => sum + part.minutes, 0);
}

/**
 * Rule (SME Q15): the alarm fires when the time already saved today plus the running session reaches the daily time.
 * If midnight comes first, the day starts again from zero, so the alarm is the daily time after midnight.
 * Returns null when nothing is prescribed.
 */
export function alarmAt(startedAt: Date, savedTodayMinutes: number, dailyMinutes: number, zone: Zone = null): Date | null {
  if (!(dailyMinutes > 0)) return null;
  const remaining = Math.max(0, dailyMinutes - savedTodayMinutes);
  const sameDay = new Date(startedAt.getTime() + remaining * MINUTE);
  const midnight = nextMidnight(startedAt, zone);
  if (sameDay <= midnight) return sameDay;
  return new Date(midnight.getTime() + dailyMinutes * MINUTE);
}

/** "01:05:09" for the running clock. */
export function clockText(ms: number): string {
  const total = Math.floor(ms / 1000);
  const two = (n: number) => String(n).padStart(2, "0");
  return `${two(Math.floor(total / 3600))}:${two(Math.floor((total % 3600) / 60))}:${two(total % 60)}`;
}
