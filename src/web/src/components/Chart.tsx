// src/web/src/components/Chart.tsx
// Minutes patched per day against the prescribed time, last 28 days. Drawn as SVG so it prints and scales; each bar carries its figures as a tooltip.
"use client";

import type { DailyMinutesDto } from "@lynxi/api-client";
import { formatDay, formatMinutes, num } from "@/lib/format";
import { useI18n } from "@/lib/i18n";

export type BarLevel = "none" | "low" | "half" | "full" | "over" | "free";

/** Assumption (N1, not yet confirmed): an hour or more past the prescribed time is marked. Mirrors DomainRules.OverTimeMinutes; colour only. */
const OVER_MINUTES = 60;

/** How one day compares with what was prescribed. "free" is time recorded on a day with nothing prescribed. */
export function barLevel(logged: number, prescribed: number): BarLevel {
  if (prescribed === 0) return logged > 0 ? "free" : "none";
  if (logged === 0) return "none";
  if (logged >= prescribed + OVER_MINUTES) return "over";
  if (logged >= prescribed) return "full";
  return logged >= prescribed / 2 ? "half" : "low";
}

const W = 700;
const H = 190;
const PAD = 28;

export function Chart({ days, label }: { days: DailyMinutesDto[]; label: string }) {
  const { t, lang } = useI18n();
  const rows = days.map((d) => ({ day: d.day, logged: num(d.loggedMinutes) ?? 0, prescribed: num(d.prescribedMinutes) ?? 0 }));
  const max = Math.max(60, ...rows.map((r) => Math.max(r.logged, r.prescribed))) * 1.1;
  const width = (W - PAD * 2) / Math.max(1, rows.length);
  const y = (minutes: number) => H - PAD - (minutes / max) * (H - PAD * 1.5);

  let line = "";
  let previous: number | null = null;
  rows.forEach((row, i) => {
    const x = PAD + i * width;
    if (row.prescribed > 0) {
      if (previous !== row.prescribed) line += `M${x} ${y(row.prescribed)}`;
      line += `H${x + width}`;
      previous = row.prescribed;
    } else previous = null;
  });

  return (
    <figure className="chartbox">
      <svg viewBox={`0 0 ${W} ${H}`} className="chart" aria-hidden="true">
        <line x1={PAD} x2={W - PAD} y1={y(0)} y2={y(0)} className="axis" />
        {rows.map((row, i) => {
          const x = PAD + i * width;
          const level = barLevel(row.logged, row.prescribed);
          const date = formatDay(row.day, lang);
          const title =
            row.logged === 0
              ? t("chart.dayNone", { date })
              : row.prescribed > 0
                ? t("chart.day", { date, logged: formatMinutes(row.logged), prescribed: formatMinutes(row.prescribed) })
                : t("chart.dayNoRx", { date, logged: formatMinutes(row.logged) });
          return (
            <g key={row.day}>
              {row.logged > 0 ? (
                <rect data-level={level} className={`bar ${level}`} x={x + 3} y={y(row.logged)} width={width - 6} height={y(0) - y(row.logged)} rx={3}>
                  <title>{title}</title>
                </rect>
              ) : row.prescribed > 0 ? (
                <rect data-level="none" className="bar none" x={x + 3} y={y(0) - 3} width={width - 6} height={3}>
                  <title>{title}</title>
                </rect>
              ) : null}
              {(rows.length - 1 - i) % 7 === 0 ? (
                <text x={x + width / 2} y={H - 8} textAnchor="middle">
                  {formatDay(row.day, lang, false)}
                </text>
              ) : null}
            </g>
          );
        })}
        <path d={line} className="prescribed" data-testid="prescribed-line" />
      </svg>
      <figcaption className="legend">
        <span className="full" />
        {t("chart.legend.full")}
        <span className="half" />
        {t("chart.legend.half")}
        <span className="low" />
        {t("chart.legend.low")}
        <span className="over" />
        {t("chart.legend.over")}
        <span className="free" />
        {t("chart.legend.free")}
        <span className="dash" />
        {t("chart.legend.prescribed")}
      </figcaption>
      <table className="sr-only">
        <caption>{label}</caption>
        <thead>
          <tr>
            <th>{t("chart.table.day")}</th>
            <th>{t("chart.table.logged")}</th>
            <th>{t("chart.table.prescribed")}</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.day}>
              <td>{formatDay(row.day, lang)}</td>
              <td>{formatMinutes(row.logged)}</td>
              <td>{formatMinutes(row.prescribed)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </figure>
  );
}
