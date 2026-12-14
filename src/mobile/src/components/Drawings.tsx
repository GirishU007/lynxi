// src/mobile/src/components/Drawings.tsx
// The three drawings carried over from the prototype: the lynx, the progress ring and the "imaginary child".
import type { Eye } from "@lynxi/api-client";
import { StyleSheet, Text, View } from "react-native";
import Svg, { Circle, Ellipse, G, Path, Rect, Text as SvgText } from "react-native-svg";
import { useI18n } from "../lib/i18n";
import { colour } from "./theme";

/** Lynxi: an original lynx cub wearing an eye patch. */
export function Mascot({ size }: { size: number }) {
  return (
    <Svg width={size} height={size} viewBox="0 0 64 64" accessibilityElementsHidden importantForAccessibility="no">
      <Path d="M10 6l10 14M54 6L44 20" stroke="#3b2a1a" strokeWidth={3} strokeLinecap="round" />
      <Path d="M12 10l12 12H10zM52 10L40 22h14z" fill="#e8a24a" />
      <Ellipse cx={32} cy={36} rx={22} ry={20} fill="#f3b765" />
      <Path d="M10 40l-6 6 9-1zM54 40l6 6-9-1z" fill="#fbe3bd" />
      <Ellipse cx={32} cy={44} rx={11} ry={8} fill="#fff4e0" />
      <Rect x={15} y={27} width={15} height={11} rx={4} fill={colour.teal} />
      <Path d="M12 25l40 6" stroke={colour.teal} strokeWidth={2} />
      <Circle cx={42} cy={33} r={3.4} fill="#3b2a1a" />
      <Circle cx={43} cy={32} r={1} fill="#fff" />
      <Path d="M30 42h4l-2 3z" fill="#3b2a1a" />
      <Path d="M32 45c-2 3-5 3-6 1M32 45c2 3 5 3 6 1" stroke="#3b2a1a" strokeWidth={1.4} fill="none" strokeLinecap="round" />
    </Svg>
  );
}

/** Today's time as a ring: how much is done of the daily time. */
export function Ring({ percent, label, sub }: { percent: number; label: string; sub: string }) {
  const r = 62;
  const around = 2 * Math.PI * r;
  const shown = Math.max(0, Math.min(percent, 100));
  return (
    <View style={s.ring} accessible accessibilityLabel={`${label} ${sub}`}>
      <Svg width={176} height={176} viewBox="0 0 160 160">
        <Circle cx={80} cy={80} r={r} fill="none" stroke="#e3eef0" strokeWidth={14} />
        <Circle
          cx={80}
          cy={80}
          r={r}
          fill="none"
          stroke={percent >= 100 ? colour.green : colour.teal}
          strokeWidth={14}
          strokeLinecap="round"
          strokeDasharray={`${around}`}
          strokeDashoffset={around * (1 - shown / 100)}
          transform="rotate(-90 80 80)"
        />
      </Svg>
      <View style={s.ringText}>
        <Text style={s.ringLabel} testID="ring-done">
          {label}
        </Text>
        <Text style={s.ringSub}>{sub}</Text>
      </View>
    </View>
  );
}

/**
 * Rule (SME Q2): an "imaginary child" showing which eye is the right eye and which the left.
 * Drawn facing us, so the child's right eye is on the left of the picture.
 */
export function Avatar({ patched }: { patched: Eye }) {
  const { t } = useI18n();
  const eye = (cx: number, side: Eye) =>
    patched === side ? (
      <G>
        <Ellipse cx={cx} cy={74} rx={19} ry={15} fill={colour.teal} stroke={colour.tealDark} strokeWidth={2.5} />
        <Path d={`M${cx - 5} 74l4 4 7-8`} stroke="#fff" strokeWidth={3} fill="none" strokeLinecap="round" strokeLinejoin="round" />
      </G>
    ) : (
      <G>
        <Ellipse cx={cx} cy={74} rx={11} ry={9} fill="#fff" />
        <Circle cx={cx} cy={74} r={5.5} fill="#3b2a1a" />
        <Circle cx={cx + 2} cy={72} r={1.6} fill="#fff" />
      </G>
    );
  const tag = (x: number, side: Eye) => {
    const on = patched === side;
    const text = t(side === "Right" ? "eye.tag.Right" : "eye.tag.Left");
    return (
      <G>
        <Rect x={x - 38} y={128} width={76} height={24} rx={12} fill={on ? colour.teal : "#e3eef0"} />
        <SvgText x={x} y={144.5} textAnchor="middle" fontSize={12} fontWeight="700" fontFamily="sans-serif" fill={on ? "#fff" : colour.muted}>
          {on ? t("eye.tagPatch", { tag: text }) : text}
        </SvgText>
      </G>
    );
  };
  return (
    <View accessible accessibilityRole="image" accessibilityLabel={t("today.eye.picture", { eye: t(patched === "Right" ? "eye.Right" : "eye.Left") })} testID={`avatar-${patched}`}>
      <Svg width={230} height={182} viewBox="0 0 200 158">
        <Path d="M44 70c0-40 28-58 56-58s56 18 56 58c-8-14-20-22-30-24-14 6-52 8-66 0-8 4-14 12-16 24z" fill="#6b4226" />
        <Ellipse cx={100} cy={76} rx={50} ry={48} fill="#f6cfa8" />
        <Path d="M50 62c8-22 30-30 50-30s42 8 50 30c-10-10-22-14-30-14-14 5-40 5-56 0-6 2-10 6-14 14z" fill="#6b4226" />
        <Ellipse cx={50} cy={80} rx={6} ry={9} fill="#f6cfa8" />
        <Ellipse cx={150} cy={80} rx={6} ry={9} fill="#f6cfa8" />
        {eye(80, "Right")}
        {eye(120, "Left")}
        <Path d="M88 100c7 7 17 7 24 0" stroke="#b5533c" strokeWidth={3} fill="none" strokeLinecap="round" />
        <Circle cx={72} cy={94} r={5} fill="#f4a9a0" opacity={0.6} />
        <Circle cx={128} cy={94} r={5} fill="#f4a9a0" opacity={0.6} />
        {tag(60, "Right")}
        {tag(140, "Left")}
      </Svg>
    </View>
  );
}

const s = StyleSheet.create({
  ring: { width: 176, height: 176, alignItems: "center", justifyContent: "center" },
  ringText: { position: "absolute", alignItems: "center" },
  ringLabel: { fontSize: 26, fontWeight: "800", color: colour.navy },
  ringSub: { fontSize: 13, color: colour.muted },
});
