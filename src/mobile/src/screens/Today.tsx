// src/mobile/src/screens/Today.tsx
// Today (M1 to M4): the plan, which eye, the timer and its alarm, today's sessions, and the hard-day report.
import { HardDayReason, type HardDayResponse, type SkinTip, TreatmentPhase } from "@lynxi/api-client";
import { useState } from "react";
import { Pressable, StyleSheet, Text, TextInput, View } from "react-native";
import { Avatar, Mascot, Ring } from "../components/Drawings";
import { colour } from "../components/theme";
import { Body, Button, Card, Chip, Heading, LinkButton, ListLine, Notice, Pill, Row, Sheet } from "../components/ui";
import { failureKey, useApp } from "../lib/app";
import { formatDay, formatMinutes, num } from "../lib/format";
import type { Key } from "../lib/fr";
import { codeKey, useI18n } from "../lib/i18n";
import { todayView, waitingRuns } from "../lib/store";
import { clockText, minutesOn } from "../lib/timer";

const ACTIVITIES: Key[] = ["activity.drawing", "activity.screen", "activity.reading", "activity.play", "activity.outside", "activity.school"];
const REASONS = [HardDayReason.Refused, HardDayReason.Skin, HardDayReason.Ill, HardDayReason.Forgot, HardDayReason.Other];

export function Header({ title, sub, mascot = 44 }: { title: string; sub: string; mascot?: number }) {
  return (
    <View style={s.head}>
      <Mascot size={mascot} />
      <View style={s.headText}>
        <Heading level={2}>{title}</Heading>
        <Body muted small>
          {sub}
        </Body>
      </View>
    </View>
  );
}

/** Shown on every tab: what the phone could not send or the server would not keep. */
export function Notices() {
  const { t } = useI18n();
  const { state, store } = useApp();
  return (
    <>
      {state.offline ? (
        <Notice>
          <Body small>{t("offline.notice")}</Body>
        </Notice>
      ) : null}
      {state.refused.length > 0 ? (
        <Notice kind="warn">
          <Body bold>{t("refused.title")}</Body>
          {[...new Set(state.refused.map((r) => r.reason))].map((reason) => (
            <Body small key={reason}>
              {t(codeKey("refused", reason, "refused.other"))}
            </Body>
          ))}
          <LinkButton label={t("refused.ok")} onPress={() => store.dismissRefused()} />
        </Notice>
      ) : null}
    </>
  );
}

export function Today() {
  const { t, lang } = useI18n();
  const { state, store, now, go } = useApp();
  const child = state.child!;
  const view = todayView(state, now);
  const [activity, setActivity] = useState<Key | null>(null);
  const [sheet, setSheet] = useState<"hard" | "skin" | "bonus" | null>(null);
  const [tips, setTips] = useState<SkinTip[]>([]);
  const [error, setError] = useState<Key | null>(null);

  const instruction = child.instruction && !child.instruction.acknowledged ? child.instruction : null;
  const banner = instruction ? (
    <Pressable accessibilityRole="button" style={s.banner} onPress={() => go("care")} testID="instruction-banner">
      <Text style={s.bannerTitle}>{t("today.banner.title", { clinician: instruction.clinicianName })}</Text>
      <Text style={s.bannerText}>
        {instruction.regime ? t("today.banner.regime", { regime: t(codeKey("regime", instruction.regime, "common.none")).toLowerCase() }) : t("today.banner.consolidation")}
      </Text>
    </Pressable>
  ) : null;

  const head = <Header title={t("today.title", { name: child.firstName })} sub={formatDay(view.today, lang)} />;

  if (child.phase !== TreatmentPhase.Patching) {
    const completed = child.phase === TreatmentPhase.Completed;
    return (
      <>
        {head}
        <Notices />
        {banner}
        <Card centre>
          <Text style={s.emoji}>{completed ? "🏆" : "👓"}</Text>
          <Heading>{t(completed ? "today.completed.title" : "today.consolidation.title")}</Heading>
          <Body muted centre>
            {completed
              ? t("today.completed.text", { name: child.firstName })
              : t("today.consolidation.text", { filter: t(codeKey("filter", child.consolidation?.filter, "common.none")) })}
          </Body>
        </Card>
      </>
    );
  }

  const percent = view.dailyMinutes > 0 ? Math.round((view.doneMinutes / view.dailyMinutes) * 100) : 0;
  const saved = view.fresh ? child.sessionsToday : [];
  const waiting = waitingRuns(state)
    .map((run) => ({ id: run.id, minutes: minutesOn(view.today, new Date(run.startedAt), new Date(run.stoppedAt), child.timeZone), activity: run.activity }))
    .filter((run) => run.minutes > 0);
  const eyeKey: Key = child.eyeToCover === "Right" ? "eye.Right" : "eye.Left";
  const tagKey: Key = child.eyeToCover === "Right" ? "eye.tag.Right" : "eye.tag.Left";

  const run = (action: () => Promise<unknown>) => {
    setError(null);
    action().catch((e: unknown) => setError(failureKey(e)));
  };

  return (
    <>
      {head}
      <Notices />
      {banner}
      <Card centre>
        <Ring percent={percent} label={formatMinutes(view.doneMinutes)} sub={t("today.ring.of", { total: formatMinutes(view.dailyMinutes) })} />
        <Pill label={t(codeKey("regime", child.prescription?.regime, "common.none"))} />
        {view.goalMet && !view.running ? (
          <>
            <Body centre style={s.ok}>
              {t("today.done", { name: child.firstName })}
            </Body>
            <Button kind="amber" label={t("today.toGift")} onPress={() => go("rewards")} />
          </>
        ) : (
          <Body muted centre>
            {view.goalMet ? t("today.timer.finished") : t("today.toGo", { left: formatMinutes(view.dailyMinutes - view.doneMinutes) })}
          </Body>
        )}
      </Card>

      <Card centre>
        <Heading>{t("today.eye.title")}</Heading>
        <Avatar patched={child.eyeToCover} />
        <Body muted small centre>
          {t("today.eye.text", { name: child.firstName, eye: t(eyeKey), tag: t(tagKey) })}
        </Body>
        {child.prescription?.clinicianComment ? (
          <Body small centre>
            {t("today.practical")}
            {" : "}
            {child.prescription.clinicianComment}
          </Body>
        ) : null}
      </Card>

      <Card>
        <Heading>{t("today.timer.title")}</Heading>
        {view.running ? (
          <>
            <Text style={s.clock} testID="clock">
              {clockText(view.elapsedMs)}
            </Text>
            {state.timer?.activity ? (
              <Body muted small centre>
                {t("today.timer.activity", { activity: state.timer.activity })}
              </Body>
            ) : null}
            <Button kind="danger" big label={t("today.timer.stop")} onPress={() => run(() => store.stopTimer())} testID="timer-stop" />
          </>
        ) : view.goalMet ? (
          <Body muted>{t("today.timer.finished")}</Body>
        ) : (
          <>
            <Row>
              {ACTIVITIES.map((key) => (
                <Chip key={key} label={t(key)} on={activity === key} onPress={() => setActivity(activity === key ? null : key)} />
              ))}
            </Row>
            <Button
              big
              label={t(saved.length + waiting.length > 0 ? "today.timer.again" : "today.timer.start")}
              onPress={() => run(() => store.startTimer(activity ? t(activity) : null))}
              testID="timer-start"
            />
          </>
        )}
        <Button kind="ghost" label={t("today.hardDay")} onPress={() => setSheet("hard")} />
        {error ? (
          <Body small style={s.error}>
            {t(error)}
          </Body>
        ) : null}
        <Body muted small>
          {t("today.timer.trust")}
        </Body>
      </Card>

      <Card>
        <Heading>{t("today.sessions.title")}</Heading>
        {saved.length + waiting.length === 0 ? (
          <Body muted small>
            {t("today.sessions.none")}
          </Body>
        ) : null}
        {saved.map((session) => (
          <ListLine
            key={session.id}
            title={formatMinutes(num(session.minutes) ?? 0)}
            sub={session.activity ?? t("today.sessions.noActivity")}
            right={<LinkButton label={t("today.sessions.remove")} onPress={() => run(() => store.removeSession(session.id))} />}
          />
        ))}
        {waiting.map((session) => (
          <ListLine
            key={session.id}
            title={formatMinutes(session.minutes)}
            sub={`${session.activity ?? t("today.sessions.noActivity")} · ${t("offline.waiting")}`}
            right={<LinkButton label={t("today.sessions.remove")} onPress={() => run(() => store.removeSession(session.id))} />}
          />
        ))}
      </Card>

      <HardDay
        visible={sheet === "hard"}
        onClose={() => setSheet(null)}
        onSent={(answer) => {
          setTips(answer.skinTips);
          setSheet(answer.skinTips.length > 0 ? "skin" : answer.bonusArmed ? "bonus" : null);
        }}
      />
      <Sheet visible={sheet === "skin"} onClose={() => setSheet(null)}>
        <Heading>{t("skin.title")}</Heading>
        <Body muted small>
          {t("skin.lead")}
        </Body>
        {/* Rule (SME Q4): Chrysanthi's three tips, in her order, which is the order the server sends. No brand is named (N5 open). */}
        {tips.map((tip, i) => (
          <Body key={tip}>{t("skin.item", { n: i + 1, text: t(codeKey("skin.tip", tip, "common.none")) })}</Body>
        ))}
        <Body muted small>
          {t("skin.after")}
        </Body>
        <Button label={t("skin.ok")} onPress={() => setSheet(null)} />
      </Sheet>
      <Sheet visible={sheet === "bonus"} onClose={() => setSheet(null)}>
        <Text style={s.emoji}>{"🦸"}</Text>
        <Heading>{t("bonus.title")}</Heading>
        <Body>{t("bonus.text", { name: child.firstName })}</Body>
        <Body muted small>
          {t("bonus.after")}
        </Body>
        <Button label={t("bonus.ok")} onPress={() => setSheet(null)} />
      </Sheet>
    </>
  );
}

function HardDay({ visible, onClose, onSent }: { visible: boolean; onClose: () => void; onSent: (answer: HardDayResponse) => void }) {
  const { t } = useI18n();
  const { store } = useApp();
  const [reason, setReason] = useState<HardDayReason | null>(null);
  const [note, setNote] = useState("");
  const [error, setError] = useState<Key | null>(null);
  const [busy, setBusy] = useState(false);

  const send = () => {
    if (!reason) return;
    setBusy(true);
    setError(null);
    store
      .hardDay(reason, note.trim() || null)
      .then((answer) => {
        setNote("");
        setReason(null);
        onSent(answer);
      })
      .catch((e: unknown) => setError(failureKey(e)))
      .finally(() => setBusy(false));
  };

  return (
    <Sheet visible={visible} onClose={onClose}>
      <Heading>{t("hard.title")}</Heading>
      <Body muted small>
        {t("hard.lead")}
      </Body>
      <View accessibilityRole="radiogroup" style={s.reasons}>
        {REASONS.map((code) => (
          <Pressable key={code} accessibilityRole="radio" accessibilityState={{ checked: reason === code }} onPress={() => setReason(code)} style={[s.reason, reason === code && s.reasonOn]}>
            <Body bold={reason === code}>{t(codeKey("hard.reason", code, "hard.reason.Other"))}</Body>
          </Pressable>
        ))}
      </View>
      <Body small>{t("hard.note")}</Body>
      <TextInput accessibilityLabel={t("hard.note")} style={s.input} value={note} onChangeText={setNote} maxLength={120} placeholder={t("hard.noteHint")} />
      {error ? (
        <Body small style={s.error}>
          {t(error)}
        </Body>
      ) : null}
      <Row>
        <Button kind="ghost" label={t("common.cancel")} onPress={onClose} />
        <Button label={t("common.send")} onPress={send} disabled={!reason || busy} testID="hard-send" />
      </Row>
    </Sheet>
  );
}

export const s = StyleSheet.create({
  head: { flexDirection: "row", alignItems: "center", gap: 12, marginBottom: 12 },
  headText: { flex: 1 },
  banner: { backgroundColor: colour.purple, borderRadius: 14, padding: 14, marginBottom: 12 },
  bannerTitle: { color: colour.white, fontWeight: "700", fontSize: 15 },
  bannerText: { color: colour.white, fontSize: 14 },
  emoji: { fontSize: 48, textAlign: "center" },
  ok: { color: colour.green, fontWeight: "700" },
  clock: { fontSize: 44, fontWeight: "800", textAlign: "center", color: colour.navy, fontVariant: ["tabular-nums"] },
  error: { color: "#b3261e" },
  reasons: { gap: 6 },
  reason: { borderWidth: 1, borderColor: colour.line, borderRadius: 10, padding: 12 },
  reasonOn: { borderColor: colour.teal, backgroundColor: colour.tealLight },
  input: { borderWidth: 1, borderColor: colour.line, borderRadius: 10, padding: 12, fontSize: 15, color: colour.ink, backgroundColor: colour.white },
});
