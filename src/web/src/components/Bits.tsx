// src/web/src/components/Bits.tsx
// Small display pieces shared by the list and the child's page.
"use client";

import type { ChildStatus, FlagDto, InviteDto } from "@lynxi/api-client";
import { formatMoment, num } from "@/lib/format";
import { codeKey, useI18n } from "@/lib/i18n";
import { flagText } from "@/lib/text";

export function StatusBadge({ status }: { status: ChildStatus }) {
  const { t } = useI18n();
  return <span className={`badge ${status}`}>{t(codeKey("status", status, "common.none"))}</span>;
}

export function FlagChips({ flags }: { flags: FlagDto[] }) {
  const { t, lang } = useI18n();
  if (flags.length === 0) return null;
  return (
    <div className="flags">
      {flags.map((flag, i) => (
        <span key={i} className={`flag ${flag.severity}`}>
          {flagText(flag, t, lang)}
        </span>
      ))}
    </div>
  );
}

/**
 * Adherence as a bar: red under 50, amber under 80, green from 80. Assumption: these mirror DomainRules.LowAdherencePercent and
 * OnTrackPercent, themselves assumptions Chrysanthi has not confirmed. Colour only; the figure is always shown beside it.
 */
export function PercentBar({ value }: { value: number | string | null | undefined }) {
  const { t } = useI18n();
  const percent = num(value);
  if (percent === null) return <span className="muted">{t("common.notAvailable")}</span>;
  const level = percent < 50 ? "low" : percent < 80 ? "mid" : "high";
  return (
    <div className="pct">
      <div className="track">
        <div className={level} style={{ width: `${Math.min(100, percent)}%` }} />
      </div>
      <b>{t("common.percent", { n: percent })}</b>
    </div>
  );
}

/** A one-time code the parent types into the app to link their account to this child. Shown once: only its hash is stored. */
export function InviteCode({ invite }: { invite: InviteDto }) {
  const { t, lang } = useI18n();
  return (
    <div className="invite">
      <span>{t("child.invite.code")}</span>
      <code data-testid="invite-code">{invite.code}</code>
      <span className="muted small">{t("child.invite.expires", { date: formatMoment(invite.expiresAt, lang) })}</span>
    </div>
  );
}
