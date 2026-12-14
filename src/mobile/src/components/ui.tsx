// src/mobile/src/components/ui.tsx
// The few building blocks every screen uses.
import type { ReactNode } from "react";
import { Modal, Pressable, ScrollView, StyleSheet, Text, type TextStyle, View, type ViewStyle } from "react-native";
import { colour } from "./theme";

export function Card({ children, centre, style }: { children: ReactNode; centre?: boolean; style?: ViewStyle }) {
  return <View style={[s.card, centre && s.centre, style]}>{children}</View>;
}

export function Heading({ children, level = 3 }: { children: ReactNode; level?: 2 | 3 }) {
  return (
    <Text accessibilityRole="header" style={level === 2 ? s.h2 : s.h3}>
      {children}
    </Text>
  );
}

export function Body({ children, muted, small, centre, bold, style }: { children: ReactNode; muted?: boolean; small?: boolean; centre?: boolean; bold?: boolean; style?: TextStyle }) {
  return <Text style={[s.body, muted && s.muted, small && s.small, centre && s.textCentre, bold && s.bold, style]}>{children}</Text>;
}

type Kind = "primary" | "amber" | "danger" | "ghost";

export function Button({ label, onPress, kind = "primary", big, disabled, testID }: { label: string; onPress: () => void; kind?: Kind; big?: boolean; disabled?: boolean; testID?: string }) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityState={{ disabled: !!disabled }}
      disabled={disabled}
      onPress={onPress}
      testID={testID}
      style={({ pressed }) => [s.btn, s[kind], big && s.btnBig, (pressed || disabled) && s.dim]}
    >
      <Text style={[s.btnText, kind === "ghost" && s.ghostText, kind === "amber" && s.amberText]}>{label}</Text>
    </Pressable>
  );
}

export function LinkButton({ label, onPress }: { label: string; onPress: () => void }) {
  return (
    <Pressable accessibilityRole="button" onPress={onPress} hitSlop={10}>
      <Text style={s.link}>{label}</Text>
    </Pressable>
  );
}

export function Chip({ label, on, onPress }: { label: string; on: boolean; onPress: () => void }) {
  return (
    <Pressable accessibilityRole="button" accessibilityState={{ selected: on }} onPress={onPress} style={[s.chip, on && s.chipOn]}>
      <Text style={[s.chipText, on && s.chipTextOn]}>{label}</Text>
    </Pressable>
  );
}

export function Pill({ label, amber }: { label: string; amber?: boolean }) {
  return (
    <View style={[s.pill, amber && s.pillAmber]}>
      <Text style={s.pillText}>{label}</Text>
    </View>
  );
}

export function Row({ children }: { children: ReactNode }) {
  return <View style={s.row}>{children}</View>;
}

export function Notice({ children, kind = "info" }: { children: ReactNode; kind?: "info" | "warn" }) {
  return (
    <View accessibilityRole="alert" style={[s.notice, kind === "warn" && s.noticeWarn]}>
      {children}
    </View>
  );
}

/** A panel that slides up from the bottom, for the hard-day form and the like. */
export function Sheet({ visible, onClose, children }: { visible: boolean; onClose: () => void; children: ReactNode }) {
  return (
    <Modal visible={visible} transparent animationType="slide" onRequestClose={onClose}>
      <View style={s.backdrop}>
        <View style={s.sheet}>
          <ScrollView contentContainerStyle={s.sheetBody}>{children}</ScrollView>
        </View>
      </View>
    </Modal>
  );
}

export function ListLine({ title, sub, right }: { title: string; sub?: string; right?: ReactNode }) {
  return (
    <View style={s.line}>
      <View style={s.lineText}>
        <Text style={[s.body, s.bold]}>{title}</Text>
        {sub ? <Text style={[s.body, s.muted, s.small]}>{sub}</Text> : null}
      </View>
      {right}
    </View>
  );
}

const s = StyleSheet.create({
  card: { backgroundColor: colour.white, borderRadius: 14, padding: 16, marginBottom: 12, gap: 8, borderWidth: 1, borderColor: colour.line },
  centre: { alignItems: "center" },
  h2: { fontSize: 20, fontWeight: "700", color: colour.navy },
  h3: { fontSize: 16, fontWeight: "700", color: colour.navy },
  body: { fontSize: 15, lineHeight: 21, color: colour.ink },
  muted: { color: colour.muted },
  small: { fontSize: 13, lineHeight: 18 },
  bold: { fontWeight: "700" },
  textCentre: { textAlign: "center" },
  btn: { borderRadius: 12, paddingVertical: 12, paddingHorizontal: 16, alignItems: "center", minHeight: 46, justifyContent: "center", flexGrow: 1 },
  btnBig: { paddingVertical: 16, alignSelf: "stretch" },
  primary: { backgroundColor: colour.teal },
  amber: { backgroundColor: colour.amber },
  danger: { backgroundColor: colour.coral },
  ghost: { backgroundColor: colour.white, borderWidth: 1, borderColor: colour.line },
  dim: { opacity: 0.6 },
  btnText: { color: colour.white, fontWeight: "700", fontSize: 16 },
  ghostText: { color: colour.tealDark },
  amberText: { color: "#3b2a00" },
  link: { color: colour.tealDark, fontWeight: "700", fontSize: 15 },
  chip: { borderRadius: 999, paddingVertical: 8, paddingHorizontal: 14, borderWidth: 1, borderColor: colour.line, backgroundColor: colour.white },
  chipOn: { backgroundColor: colour.tealLight, borderColor: colour.teal },
  chipText: { color: colour.ink, fontSize: 14 },
  chipTextOn: { color: colour.tealDark, fontWeight: "700" },
  pill: { borderRadius: 999, backgroundColor: colour.tealLight, paddingVertical: 4, paddingHorizontal: 12 },
  pillAmber: { backgroundColor: "#fdecc4" },
  pillText: { color: colour.navy, fontWeight: "600", fontSize: 13 },
  row: { flexDirection: "row", gap: 8, flexWrap: "wrap" },
  notice: { backgroundColor: colour.tealLight, borderRadius: 12, padding: 12, marginBottom: 12, gap: 6 },
  noticeWarn: { backgroundColor: "#fdecc4" },
  backdrop: { flex: 1, backgroundColor: "rgba(20,33,61,0.45)", justifyContent: "flex-end" },
  sheet: { backgroundColor: colour.white, borderTopLeftRadius: 18, borderTopRightRadius: 18, maxHeight: "88%" },
  sheetBody: { padding: 20, gap: 10 },
  line: { flexDirection: "row", alignItems: "center", justifyContent: "space-between", paddingVertical: 8, borderTopWidth: 1, borderTopColor: colour.line, gap: 8 },
  lineText: { flex: 1 },
});
