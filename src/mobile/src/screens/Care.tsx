// src/mobile/src/screens/Care.tsx
// Care (M7): the clinician's plan, a new instruction and its "I have read this", the reminder and the treat.
// Rule (rule 3): nothing on this screen changes the plan. Only a clinician can.
import { ControlState, TreatmentPhase } from "@lynxi/api-client";
import { useState } from "react";
import { StyleSheet, Switch, Text, TextInput, View } from "react-native";
import { colour } from "../components/theme";
import { Body, Button, Card, Chip, Heading, ListLine, Row, Sheet } from "../components/ui";
import { failureKey, useApp } from "../lib/app";
import { formatDay, formatMinutes, formatTime, num } from "../lib/format";
import type { Key } from "../lib/fr";
import { codeKey, useI18n } from "../lib/i18n";
import { Notices } from "./Today";

export function Care() {
  const { t, lang, setLang } = useI18n();
  const { state, store, signOut } = useApp();
  const child = state.child!;
  const [error, setError] = useState<Key | null>(null);
  const [treat, setTreat] = useState<string | null>(null);
  const patching = child.phase === TreatmentPhase.Patching;
  const completed = child.phase === TreatmentPhase.Completed;
  const instruction = child.instruction;
  const eye = t(child.eyeToCover === "Right" ? "eye.Right" : "eye.Left");
  const regime = t(codeKey("regime", child.prescription?.regime, "common.none"));
  // Assumption: 08:00 until the family has a reminder of its own; the app has no screen to change the hour yet.
  const reminder = child.reminder ?? { enabled: false, atTime: "08:00:00" };
  const filter = child.consolidation ? t(codeKey("filter", child.consolidation.filter, "common.none")) : null;

  const run = (action: () => Promise<unknown>) => {
    setError(null);
    action().catch((e: unknown) => setError(failureKey(e)));
  };

  return (
    <>
      <View style={s.head}>
        <Heading level={2}>{t("care.title")}</Heading>
        <Body muted small>
          {t("care.lead")}
        </Body>
      </View>
      <Notices />
      {error ? (
        <Body small style={s.error}>
          {t(error)}
        </Body>
      ) : null}

      {instruction ? (
        <Card style={instruction.acknowledged ? undefined : s.update}>
          <Heading>{t("care.new.title")}</Heading>
          <Body>
            {t("care.new.from", {
              what: instruction.regime ? t(codeKey("regime", instruction.regime, "common.none")) : t("care.new.consolidation"),
              date: formatDay(instruction.sentDay, lang),
            })}
          </Body>
          <View style={s.quote}>
            <Body>{instruction.message || t("care.new.default")}</Body>
            <Body muted small>
              {instruction.clinicianName}
            </Body>
          </View>
          {instruction.acknowledged ? (
            <Body muted small>
              {t("care.new.read")}
            </Body>
          ) : (
            <Button big label={t("care.new.ack")} onPress={() => run(() => store.acknowledge())} testID="ack" />
          )}
        </Card>
      ) : null}

      <Card>
        <Heading>{t("care.where")}</Heading>
        <Step state={patching ? "now" : "done"} title={t("care.step.patching")} text={patching ? t("care.step.patching.now", { regime, eye }) : t("care.step.finished")} />
        <Step
          state={child.phase === TreatmentPhase.Consolidation ? "now" : completed ? "done" : "later"}
          title={t("care.step.consolidation")}
          text={filter ? t("care.step.consolidation.now", { filter }) : t("care.step.consolidation.later")}
        />
        <Step state={completed ? "done" : "later"} title={t("care.step.final")} text={t("care.step.final.text")} />
      </Card>

      {patching && child.prescription ? (
        <Card>
          <Heading>{t("care.rx.title")}</Heading>
          <ListLine title={t("care.rx.regime")} sub={regime} />
          <ListLine title={t("care.rx.daily")} sub={formatMinutes(num(child.dailyMinutes) ?? 0)} />
          <ListLine title={t("care.rx.eye")} sub={eye} />
          <ListLine title={t("care.rx.patch")} sub={t(codeKey("patch", child.prescription.patchType, "common.none"))} />
          <ListLine title={t("care.rx.since")} sub={formatDay(child.prescription.startDate, lang)} />
          {child.prescription.clinicianComment ? (
            <View style={s.quote}>
              <Body>{child.prescription.clinicianComment}</Body>
            </View>
          ) : null}
        </Card>
      ) : null}

      <Card>
        <Heading>{t("care.controls")}</Heading>
        {child.controls.map((control) => (
          <ListLine
            key={control.kind}
            title={capital(t(codeKey("visit", control.kind, "common.none")))}
            sub={control.visitDate ? t("control.doneOn", { date: formatDay(control.visitDate, lang) }) : t("control.around", { date: formatDay(control.dueDate, lang) })}
            right={
              <Text style={[s.dot, control.state === ControlState.Done && s.dotDone, control.state === ControlState.Overdue && s.dotLate]}>
                {t(codeKey("control", control.state, "common.none"))}
              </Text>
            }
          />
        ))}
      </Card>

      <Card>
        <Heading>{t("care.clinician")}</Heading>
        <Body bold>{child.leadClinicianName}</Body>
        <Body>{child.practiceName}</Body>
        <Body muted small>
          {t("care.clinician.help")}
        </Body>
      </Card>

      {patching ? (
        <Card>
          <Heading>{t("care.reminder")}</Heading>
          <ListLine
            title={reminder.enabled ? t("care.reminder.on", { time: formatTime(reminder.atTime) }) : t("care.reminder.off")}
            sub={t("care.reminder.help")}
            right={
              <Switch
                accessibilityLabel={t("care.reminder.toggle")}
                value={reminder.enabled}
                onValueChange={(on) => run(() => store.setReminder(on, reminder.atTime))}
                testID="reminder"
              />
            }
          />
        </Card>
      ) : null}

      {patching ? (
        <Card>
          <Heading>{t("care.treat")}</Heading>
          <Body>{child.rewards.treat}</Body>
          <Button kind="ghost" label={t("care.treat.change")} onPress={() => setTreat(child.rewards.treat)} />
        </Card>
      ) : null}

      <Card>
        <Heading>{t("care.language")}</Heading>
        <Row>
          <Chip label="Français" on={lang === "fr"} onPress={() => setLang("fr")} />
          <Chip label="English" on={lang === "en"} onPress={() => setLang("en")} />
        </Row>
        <Button kind="ghost" label={t("care.signOut")} onPress={signOut} />
        <Body muted small>
          {t("care.demo")}
        </Body>
      </Card>

      <Sheet visible={treat !== null} onClose={() => setTreat(null)}>
        <Heading>{t("care.treat")}</Heading>
        <Body muted small>
          {t("care.treat.help")}
        </Body>
        <TextInput accessibilityLabel={t("care.treat")} style={s.input} value={treat ?? ""} onChangeText={setTreat} maxLength={60} />
        <Row>
          <Button kind="ghost" label={t("common.cancel")} onPress={() => setTreat(null)} />
          <Button
            label={t("common.save")}
            disabled={!treat?.trim()}
            onPress={() => {
              const value = treat!.trim();
              setTreat(null);
              run(() => store.setTreat(value));
            }}
          />
        </Row>
      </Sheet>
    </>
  );
}

const capital = (text: string) => text.charAt(0).toUpperCase() + text.slice(1);

function Step({ state, title, text }: { state: "done" | "now" | "later"; title: string; text: string }) {
  return (
    <View style={s.step}>
      <View style={[s.mark, state === "now" && s.markNow, state === "done" && s.markDone]} />
      <View style={s.stepText}>
        <Body bold>{title}</Body>
        <Body muted small>
          {text}
        </Body>
      </View>
    </View>
  );
}

const s = StyleSheet.create({
  head: { marginBottom: 12 },
  update: { borderColor: colour.purple, borderWidth: 2 },
  quote: { borderLeftWidth: 3, borderLeftColor: colour.teal, paddingLeft: 10, gap: 2 },
  step: { flexDirection: "row", gap: 10, alignItems: "flex-start" },
  stepText: { flex: 1 },
  mark: { width: 14, height: 14, borderRadius: 7, marginTop: 4, backgroundColor: colour.line },
  markNow: { backgroundColor: colour.teal },
  markDone: { backgroundColor: colour.green },
  dot: { fontSize: 12, fontWeight: "700", color: colour.muted, backgroundColor: colour.bg, borderRadius: 999, paddingVertical: 3, paddingHorizontal: 9, overflow: "hidden" },
  dotDone: { color: colour.green },
  dotLate: { color: "#b3261e" },
  input: { borderWidth: 1, borderColor: colour.line, borderRadius: 10, padding: 12, fontSize: 15, color: colour.ink, backgroundColor: colour.white },
  error: { color: "#b3261e", marginBottom: 8 },
});
