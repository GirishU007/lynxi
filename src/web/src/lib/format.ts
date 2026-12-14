// src/web/src/lib/format.ts
// Numbers, dates and durations as the dashboard shows them. Days arrive from the API as "2026-12-14": they are calendar days, never moments.
import type { Lang } from "./i18n";

/** Rule (SME Q14): adherence is judged over the last five days. Mirrors DomainRules.AdherenceWindowDays; used for wording only. */
export const WINDOW_DAYS = 5;

/** The contract types whole numbers as "number or string"; the API sends numbers. */
export function num(value: number | string | null | undefined): number | null {
  if (value === null || value === undefined || value === "") return null;
  const n = Number(value);
  return Number.isFinite(n) ? n : null;
}

const formats = new Map<string, Intl.DateTimeFormat>();

function formatter(lang: Lang, withYear: boolean): Intl.DateTimeFormat {
  const id = `${lang}${withYear}`;
  let format = formats.get(id);
  if (!format) {
    format = new Intl.DateTimeFormat(lang === "fr" ? "fr-FR" : "en-GB", { day: "numeric", month: "short", year: withYear ? "numeric" : undefined, timeZone: "UTC" });
    formats.set(id, format);
  }
  return format;
}

/** "2026-12-14" or a full timestamp, shown as 14 Dec 2026 (14 déc. 2026). A timestamp is shown as its UTC day. */
export function formatDay(value: string, lang: Lang, withYear = true): string {
  return formatter(lang, withYear).format(new Date(value.length === 10 ? `${value}T00:00:00Z` : value));
}

/** A timestamp shown as the day it falls on in the practice's country. Assumption: the demo practice is in France. */
export function formatMoment(value: string, lang: Lang): string {
  return new Intl.DateTimeFormat(lang === "fr" ? "fr-FR" : "en-GB", { day: "numeric", month: "short", year: "numeric", timeZone: "Europe/Paris" }).format(new Date(value));
}

/** 360 gives "6 h", 395 gives "6 h 35", 45 gives "45 min". */
export function formatMinutes(minutes: number): string {
  const h = Math.floor(minutes / 60);
  const m = Math.round(minutes % 60);
  if (h === 0) return `${m} min`;
  return m === 0 ? `${h} h` : `${h} h ${String(m).padStart(2, "0")}`;
}

/** Whole days from one calendar day to another. */
export function daysBetween(from: string, to: string): number {
  return Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000);
}
