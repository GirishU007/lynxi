// src/mobile/src/screens/Rewards.tsx
// The child's screen (M5): the gift of the day, the streak and the sticker book.
import { type GiftResponse, TreatmentPhase } from "@lynxi/api-client";
import { useState } from "react";
import { StyleSheet, Text, View } from "react-native";
import { colour } from "../components/theme";
import { Body, Button, Card, Heading, Pill } from "../components/ui";
import { failureKey, useApp } from "../lib/app";
import { formatMinutes, num } from "../lib/format";
import type { Key } from "../lib/fr";
import { useI18n } from "../lib/i18n";
import { todayView } from "../lib/store";
import { Header, Notices } from "./Today";

export function Rewards() {
  const { t } = useI18n();
  const { state, store, now } = useApp();
  const child = state.child!;
  const view = todayView(state, now);
  const [won, setWon] = useState<GiftResponse | null>(null);
  const [error, setError] = useState<Key | null>(null);
  const [busy, setBusy] = useState(false);
  const patching = child.phase === TreatmentPhase.Patching;
  const stickers = child.rewards.stickers;
  const slots = Math.ceil((stickers.length + 1) / 5) * 5;

  const open = () => {
    setBusy(true);
    setError(null);
    store
      .openGift()
      .then(setWon)
      .catch((e: unknown) => setError(failureKey(e)))
      .finally(() => setBusy(false));
  };

  return (
    <>
      <Header mascot={56} title={t("rewards.hello", { name: child.firstName })} sub={t("rewards.proud")} />
      <Notices />
      <Card centre style={view.goalMet ? s.ready : undefined}>
        {view.fresh && child.rewards.openedToday ? (
          <>
            <Text style={s.big} testID="gift-open">
              {won ? won.newStickers.join(" ") : "🎉"}
            </Text>
            <Heading>{won ? t(won.newStickers.length > 1 ? "rewards.new.two" : "rewards.new.one") : t("rewards.opened")}</Heading>
            <Body centre>{t("rewards.treat", { treat: child.rewards.treat })}</Body>
          </>
        ) : !patching ? (
          <>
            <Text style={s.big}>{"🌟"}</Text>
            <Heading>{t("rewards.over.title")}</Heading>
            <Body muted>{t("rewards.over.text")}</Body>
          </>
        ) : view.goalMet && !view.running ? (
          <>
            <Text style={s.big}>{"🎁"}</Text>
            <Heading>{t("rewards.ready")}</Heading>
            <Button kind="amber" big label={t("rewards.open")} onPress={open} disabled={busy} testID="gift-button" />
          </>
        ) : (
          <>
            <Text style={[s.big, s.locked]}>{"🎁"}</Text>
            <Heading>{t("rewards.locked.title")}</Heading>
            <Body muted centre>
              {t("rewards.locked.text", { left: formatMinutes(Math.max(0, view.dailyMinutes - view.doneMinutes)) })}
            </Body>
            {view.fresh && child.rewards.bonusArmedToday ? <Pill amber label={t("rewards.bonus")} /> : null}
          </>
        )}
        {error ? (
          <Body small style={s.error}>
            {t(error)}
          </Body>
        ) : null}
      </Card>
      {patching ? (
        <Card centre>
          <Text style={s.streak}>{num(child.streakDays) ?? 0}</Text>
          <Body muted>{t("rewards.streak")}</Body>
        </Card>
      ) : null}
      <Card>
        <Heading>{t("rewards.book", { count: stickers.length })}</Heading>
        <View style={s.book}>
          {Array.from({ length: slots }, (_, i) => (
            <View key={i} style={[s.slot, i >= stickers.length && s.empty]}>
              {i < stickers.length ? <Text style={s.sticker}>{stickers[i]}</Text> : null}
            </View>
          ))}
        </View>
      </Card>
    </>
  );
}

const s = StyleSheet.create({
  ready: { borderColor: colour.amber, borderWidth: 2 },
  big: { fontSize: 64, textAlign: "center" },
  locked: { opacity: 0.4 },
  streak: { fontSize: 44, fontWeight: "800", color: colour.teal },
  book: { flexDirection: "row", flexWrap: "wrap", gap: 8 },
  slot: { width: 52, height: 52, borderRadius: 12, alignItems: "center", justifyContent: "center", backgroundColor: colour.tealLight },
  empty: { backgroundColor: colour.bg, borderWidth: 1, borderColor: colour.line, borderStyle: "dashed" },
  sticker: { fontSize: 28 },
  error: { color: "#b3261e" },
});
