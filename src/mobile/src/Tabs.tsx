// src/mobile/src/Tabs.tsx
// The four tabs, the bar under them, and the alarm, which belongs to the whole app and not to one tab.
import { useEffect, useState } from "react";
import { AccessibilityInfo, Pressable, ScrollView, StyleSheet, Text, View } from "react-native";
import { colour } from "./components/theme";
import { AppContext, failureKey, type Tab, useNow, useStoreState } from "./lib/app";
import type { Key } from "./lib/fr";
import { useI18n } from "./lib/i18n";
import { startAlarmSound, stopAlarmSound } from "./lib/sound";
import { type State, type Store, todayView } from "./lib/store";
import { Care } from "./screens/Care";
import { Progress } from "./screens/Progress";
import { Rewards } from "./screens/Rewards";
import { Today } from "./screens/Today";

const TABS: { id: Tab; label: Key; icon: string }[] = [
  { id: "today", label: "tab.today", icon: "⏱️" },
  { id: "rewards", label: "tab.rewards", icon: "🎁" },
  { id: "progress", label: "tab.progress", icon: "📊" },
  { id: "care", label: "tab.care", icon: "🩺" },
];

const SCREENS = { today: Today, rewards: Rewards, progress: Progress, care: Care };

export function Tabs({ store, clock, signOut }: { store: Store; clock: () => Date; signOut: () => void }) {
  const state = useStoreState(store);
  const now = useNow(clock, state.timer !== null);
  return <Frame store={store} state={state} now={now} signOut={signOut} />;
}

/** The app once a child is loaded, for one state and one moment. */
export function Frame({ store, state, now, signOut }: { store: Store; state: State; now: Date; signOut: () => void }) {
  const { t } = useI18n();
  const [tab, setTab] = useState<Tab>("today");
  const [still, setStill] = useState(false);
  const [error, setError] = useState<Key | null>(null);
  const view = todayView(state, now);

  useEffect(() => {
    void AccessibilityInfo.isReduceMotionEnabled().then(setStill);
  }, []);

  // Rule (SME Q15): beep and flash until the parent stops the timer, whichever tab is open.
  useEffect(() => {
    if (view.alarmDue) startAlarmSound();
    else stopAlarmSound();
  }, [view.alarmDue]);
  useEffect(() => stopAlarmSound, []);

  // A new day: yesterday's figures no longer describe today, so ask the server again.
  useEffect(() => {
    void store.refresh();
  }, [store, view.today]);

  if (!state.child) return null;
  const Screen = SCREENS[tab];
  const flash = !still && now.getSeconds() % 2 === 1;
  const stop = () => {
    setError(null);
    store.stopTimer().catch((e: unknown) => setError(failureKey(e)));
  };

  return (
    <AppContext.Provider value={{ store, state, now, go: setTab, signOut }}>
      <View style={s.app}>
        {view.alarmDue ? (
          <View accessibilityRole="alert" style={[s.alarm, flash && s.alarmFlash]} testID="alarm">
            <Text style={s.alarmTitle}>{t("today.alarm.title")}</Text>
            <Text style={s.alarmText}>{t("today.alarm.text")}</Text>
            <Pressable accessibilityRole="button" onPress={stop} style={s.alarmStop} testID="alarm-stop">
              <Text style={s.alarmStopText}>{t("today.alarm.stop")}</Text>
            </Pressable>
            {error ? <Text style={s.alarmText}>{t(error)}</Text> : null}
          </View>
        ) : null}
        <ScrollView contentContainerStyle={s.screen} keyboardShouldPersistTaps="handled">
          <Screen />
        </ScrollView>
        <View style={s.bar} accessibilityRole="tablist">
          {TABS.map((item) => (
            <Pressable key={item.id} accessibilityRole="tab" accessibilityState={{ selected: tab === item.id }} onPress={() => setTab(item.id)} style={s.tab} testID={`tab-${item.id}`}>
              <Text style={s.icon}>{item.icon}</Text>
              <Text style={[s.label, tab === item.id && s.on]}>{t(item.label)}</Text>
            </Pressable>
          ))}
        </View>
      </View>
    </AppContext.Provider>
  );
}

const s = StyleSheet.create({
  app: { flex: 1, backgroundColor: colour.bg },
  screen: { padding: 16, paddingBottom: 32, maxWidth: 520, width: "100%", alignSelf: "center" },
  bar: { flexDirection: "row", backgroundColor: colour.white, borderTopWidth: 1, borderTopColor: colour.line },
  tab: { flex: 1, alignItems: "center", paddingVertical: 8, minHeight: 54 },
  icon: { fontSize: 20 },
  label: { fontSize: 12, color: colour.muted },
  on: { color: colour.tealDark, fontWeight: "700" },
  alarm: { backgroundColor: colour.coral, padding: 14, alignItems: "center", gap: 6 },
  alarmFlash: { backgroundColor: "#9c1c24" },
  alarmTitle: { color: colour.white, fontWeight: "800", fontSize: 22 },
  alarmText: { color: colour.white, fontSize: 15, textAlign: "center" },
  alarmStop: { backgroundColor: colour.white, borderRadius: 12, paddingVertical: 10, paddingHorizontal: 28, minHeight: 44, justifyContent: "center" },
  alarmStopText: { color: "#9c1c24", fontWeight: "800", fontSize: 16 },
});
