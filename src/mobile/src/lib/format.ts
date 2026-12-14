// src/mobile/src/lib/format.ts
// Numbers, dates and durations as the app shows them. Days arrive from the API as "2026-12-14": calendar days, never moments.
import type { Lang } from "./i18n";

/** The contract types whole numbers as "number or string"; the API sends numbers. */
export function num(value: number | string | null | undefined): number | null {
  if (value === null || value === undefined || value === "") return null;
  const n = Number(value);
  return Number.isFinite(n) ? n : null;
}

const MONTHS: Record<Lang, string[]> = {
  fr: ["janv.", "févr.", "mars", "avr.", "mai", "juin", "juil.", "août", "sept.", "oct.", "nov.", "déc."],
  en: ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"],
};
const WEEKDAYS: Record<Lang, string[]> = { fr: ["D", "L", "M", "M", "J", "V", "S"], en: ["S", "M", "T", "W", "T", "F", "S"] };

/** "2026-12-14" shown as 14 Dec 2026 (14 déc. 2026). Written by hand: not every phone carries both languages' date rules. */
export function formatDay(day: string, lang: Lang): string {
  const [year, month, date] = day.slice(0, 10).split("-").map(Number);
  return `${date} ${MONTHS[lang][(month ?? 1) - 1]} ${year}`;
}

/** The weekday's first letter for a calendar day. */
export function weekdayLetter(day: string, lang: Lang): string {
  return WEEKDAYS[lang][new Date(`${day.slice(0, 10)}T00:00:00Z`).getUTCDay()] ?? "";
}

/** 360 gives "6 h", 395 gives "6 h 35", 45 gives "45 min". */
export function formatMinutes(minutes: number): string {
  const h = Math.floor(minutes / 60);
  const m = Math.round(minutes % 60);
  if (h === 0) return `${m} min`;
  return m === 0 ? `${h} h` : `${h} h ${String(m).padStart(2, "0")}`;
}

/** "08:30:00" shown as 08:30. */
export const formatTime = (time: string): string => time.slice(0, 5);

/** A day's share of its prescribed time, capped at 100 (Assumption Q10). Null when nothing was prescribed. */
export function dayPercent(logged: number, prescribed: number): number | null {
  return prescribed > 0 ? Math.min(100, Math.round((logged / prescribed) * 100)) : null;
}
