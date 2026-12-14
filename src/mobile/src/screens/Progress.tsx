// src/mobile/src/screens/Progress.tsx
// Progress (M6): adherence over 5 and 28 days, the week, the last four weeks, the next control.
// Rule (rule 4, Assumption Q9): visual acuity is never shown to the family; the API does not send it to this app.
import { ControlState, TreatmentPhase } from "@lynxi/api-client";
import { StyleSheet, Text, View } from "react-native";
import { colour } from "../components/theme";
import { Body, Card, Heading } from "../components/ui";
import { useApp } from "../lib/app";
import { dayPercent, formatDay, formatMinutes, num, weekdayLetter } from "../lib/format";
import { codeKey, useI18n } from "../lib/i18n";
import { Notices } from "./Today";

/** The colour band of one day in the grid: done, half or more, a little, none, or nothing prescribed. */
export function band(percent: number | null): "none" | "full" | "part" | "low" | "zero" {
  if (percent === null) return "none";
  if (percent >= 100) return "full";
  if (percent >= 50) return "part";
  return percent > 0 ? "low" : "zero";
}

const BAND = { none: colour.line, full: colour.green, part: "#8fd0c8", low: colour.amber, zero: "#f4b9bc" };

export function Progress() {
  const { t, lang } = useI18n();
  const { state } = useApp();
  const child = state.child!;
  const percent = (value: number | string | null) => (num(value) === null ? t("common.none") : t("common.percent", { value: num(value)! }));
  const days = child.last28Days.map((d) => ({ day: d.day, logged: num(d.loggedMinutes) ?? 0, prescribed: num(d.prescribedMinutes) ?? 0 }));
  const week = days.slice(-7);
  const next = child.controls.find((c) => c.state !== ControlState.Done);
  const label = (d: (typeof days)[number]) => t("progress.day", { day: formatDay(d.day, lang), done: formatMinutes(d.logged), total: formatMinutes(d.prescribed) });

  return (
    <>
      <View style={s.head}>
        <Heading level={2}>{t("progress.title")}</Heading>
        <Body muted small>
          {t("progress.lead")}
        </Body>
      </View>
      <Notices />
      <View style={s.stats}>
        <Stat value={percent(child.windowAdherencePercent)} label={t("progress.window")} />
        <Stat value={percent(child.adherence28Percent)} label={t("progress.month")} />
        <Stat value={String(num(child.streakDays) ?? 0)} label={t("progress.streak")} />
      </View>
      {child.phase !== TreatmentPhase.Patching ? (
        <Card>
          <Body muted>{t("progress.notPatching")}</Body>
        </Card>
      ) : null}
      <Card>
        <Heading>{t("progress.week")}</Heading>
        <View style={s.bars}>
          {week.map((d) => {
            const p = dayPercent(d.logged, d.prescribed) ?? 0;
            return (
              <View key={d.day} style={s.bar} accessible accessibilityLabel={label(d)}>
                <View style={s.track}>
                  <View style={[s.fill, { height: `${Math.max(p, 3)}%` }, p >= 100 && s.fillFull]} />
                </View>
                <Text style={s.letter}>{weekdayLetter(d.day, lang)}</Text>
              </View>
            );
          })}
        </View>
        <Body muted small>
          {t("progress.week.help")}
        </Body>
      </Card>
      <Card>
        <Heading>{t("progress.grid")}</Heading>
        <View style={s.grid}>
          {days.map((d) => (
            <View key={d.day} accessible accessibilityLabel={label(d)} testID={`day-${band(dayPercent(d.logged, d.prescribed))}`} style={[s.cell, { backgroundColor: BAND[band(dayPercent(d.logged, d.prescribed))] }]} />
          ))}
        </View>
        <View style={s.legend}>
          {(["full", "part", "low", "zero"] as const).map((b) => (
            <View key={b} style={s.legendItem}>
              <View style={[s.swatch, { backgroundColor: BAND[b] }]} />
              <Body small muted>
                {t(`progress.legend.${b}`)}
              </Body>
            </View>
          ))}
        </View>
      </Card>
      <Card>
        <Heading>{t("progress.next")}</Heading>
        <Body>
          {next
            ? t("progress.next.text", { date: formatDay(next.dueDate, lang), visit: t(codeKey("visit", next.kind, "common.none")), clinician: child.leadClinicianName })
            : t("progress.next.none")}
        </Body>
        <Body muted small>
          {t("progress.next.help")}
        </Body>
      </Card>
    </>
  );
}

function Stat({ value, label }: { value: string; label: string }) {
  return (
    <View style={s.stat}>
      <Text style={s.statValue}>{value}</Text>
      <Text style={s.statLabel}>{label}</Text>
    </View>
  );
}

const s = StyleSheet.create({
  head: { marginBottom: 12 },
  stats: { flexDirection: "row", gap: 8, marginBottom: 12 },
  stat: { flex: 1, backgroundColor: colour.white, borderRadius: 14, padding: 12, alignItems: "center", borderWidth: 1, borderColor: colour.line },
  statValue: { fontSize: 22, fontWeight: "800", color: colour.navy },
  statLabel: { fontSize: 12, color: colour.muted, textAlign: "center" },
  bars: { flexDirection: "row", gap: 8, height: 130, alignItems: "flex-end" },
  bar: { flex: 1, alignItems: "center", height: "100%" },
  track: { flex: 1, width: "100%", backgroundColor: colour.bg, borderRadius: 8, justifyContent: "flex-end", overflow: "hidden" },
  fill: { width: "100%", backgroundColor: colour.teal, borderRadius: 8 },
  fillFull: { backgroundColor: colour.green },
  letter: { fontSize: 12, color: colour.muted, marginTop: 4 },
  grid: { flexDirection: "row", flexWrap: "wrap", gap: 6 },
  cell: { width: "12.4%", aspectRatio: 1, borderRadius: 7 },
  legend: { flexDirection: "row", flexWrap: "wrap", gap: 12 },
  legendItem: { flexDirection: "row", alignItems: "center", gap: 5 },
  swatch: { width: 12, height: 12, borderRadius: 3 },
});
