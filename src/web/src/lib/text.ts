// src/web/src/lib/text.ts
// Sentences built from what the API sends: codes and numbers in, words out (ADR 0007).
import { ApiError, type ChildSummaryDto, type FileEventDto, type FlagDto } from "@lynxi/api-client";
import type { Key } from "./fr";
import { WINDOW_DAYS, daysBetween, formatDay, formatMinutes, num } from "./format";
import { codeKey, type Lang, type T } from "./i18n";

/** A person's name as written on the file. */
export const fullName = (person: { firstName: string; lastName: string }) => `${person.firstName} ${person.lastName}`;

export function flagText(flag: FlagDto, t: T, lang: Lang): string {
  return t(codeKey("flag", flag.code, "flag.other"), {
    days: num(flag.days) ?? 0,
    percent: num(flag.percent) ?? 0,
    window: WINDOW_DAYS,
    duration: formatMinutes(num(flag.minutes) ?? 0),
    date: flag.day ? formatDay(flag.day, lang) : "",
    control: flag.control ? t(codeKey("control", flag.control, "common.none")) : "",
  });
}

/** "1 year", "5 years": the age line under a child's name. */
export const ageText = (years: number | string | null | undefined, t: T) => ((num(years) ?? 0) === 1 ? t("common.year", { n: 1 }) : t("common.years", { n: num(years) ?? 0 }));

/** Lower case without accents, so "lea" finds "Léa". */
export const plain = (text: string) => text.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase();

export function acuityText(tenths: number | string | null | undefined, t: T): string {
  const n = num(tenths);
  return n === null ? t("acuity.notMeasurable") : t("acuity.tenths", { n });
}

export function regimeColumn(child: ChildSummaryDto, t: T): string {
  if (child.phase === "Completed") return t("regime.finished");
  if (child.phase === "Consolidation") return t(codeKey("filter", child.filter, "common.none"));
  return t(codeKey("regime.short", child.regime, "common.none"));
}

export function lastSessionText(child: ChildSummaryDto, today: string, t: T): string {
  if (child.phase !== "Patching") return t("common.none");
  if (!child.lastSessionDay) return t("list.last.never");
  const days = daysBetween(child.lastSessionDay, today);
  return days <= 0 ? t("list.last.today") : days === 1 ? t("list.last.yesterday") : t("list.last.daysAgo", { n: days });
}

export function nextControlText(child: ChildSummaryDto, t: T, lang: Lang): string {
  if (child.phase === "Completed") return t("common.none");
  const next = child.nextControl;
  if (next) return t("list.next.item", { control: t(codeKey("control", next.kind, "common.none")), date: formatDay(next.dueDate, lang) });
  return child.phase === "Consolidation" ? t("list.next.final") : t("list.next.done");
}

/** One line of the file's history. The API stores the action's code and its details as JSON. */
export function historyText(event: FileEventDto, t: T): string {
  let details: Record<string, unknown> = {};
  try {
    const parsed: unknown = JSON.parse(event.data || "{}");
    if (parsed && typeof parsed === "object") details = parsed as Record<string, unknown>;
  } catch {
    // a line with unreadable details still shows its action
  }
  const word = (prefix: string, value: unknown) => (typeof value === "string" ? t(codeKey(prefix, value, "common.none")) : "");
  return t(codeKey("history", event.action, "history.other"), {
    regime: word("regime.short", details.regime),
    from: word("regime.short", details.from),
    to: word("regime.short", details.to),
    kind: word("control", details.kind),
    filter: word("filter", details.filter),
  });
}

/** The sentence for a failed call. A refused rule (422) has its own wording; the rest are grouped by what the user can do next. */
export function errorKey(error: unknown): Key {
  if (!(error instanceof ApiError)) return "error.network";
  if (error.status === 422) return codeKey("refusal", error.code, "refusal.other");
  if (error.status === 409) return "error.conflict";
  if (error.status === 403) return "error.forbidden";
  if (error.status === 404) return "error.notFound";
  if (error.status === 400) return "error.invalid";
  return "error.generic";
}
