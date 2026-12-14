// src/web/src/components/Dialogs.tsx
// The four actions a prescriber takes on a child's plan (rule 3: nobody else can). Each shows the API's refusal in the reader's language.
"use client";

import { AcuityTest, ConsolidationFilter, PatchingRegime, type ChildDetailDto } from "@lynxi/api-client";
import { useEffect, useId, useRef, useState, type FormEvent, type ReactNode } from "react";
import { useChangeRegime, useCompleteTreatment, useRecordVisit, useStartConsolidation } from "@/lib/api";
import { formatDay } from "@/lib/format";
import { codeKey, useI18n } from "@/lib/i18n";
import { errorKey } from "@/lib/text";

type Props = { child: ChildDetailDto; onClose: () => void };
type Action = { mutate: (input: never, options: { onSuccess: () => void }) => void; isPending: boolean; error: unknown };

function Dialog({ title, help, save, action, onSubmit, onClose, canSave = true, notice, children }: { title: string; help: string; save: string; action: Pick<Action, "isPending" | "error">; onSubmit: () => void; onClose: () => void; canSave?: boolean; notice?: string; children?: ReactNode }) {
  const { t } = useI18n();
  const heading = useId();
  const box = useRef<HTMLFormElement>(null);
  const closeRef = useRef(onClose);
  useEffect(() => {
    closeRef.current = onClose;
  });
  // Once, when the dialog opens: a page refresh behind it (a live update) must never move the cursor while someone is typing.
  useEffect(() => {
    const opener = document.activeElement as HTMLElement | null;
    box.current?.querySelector<HTMLElement>("select, textarea, input, button")?.focus();
    const onKey = (event: KeyboardEvent) => event.key === "Escape" && closeRef.current();
    window.addEventListener("keydown", onKey);
    return () => {
      window.removeEventListener("keydown", onKey);
      opener?.focus?.();
    };
  }, []);
  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (canSave && !action.isPending) onSubmit();
  };
  const message = action.error ? t(errorKey(action.error)) : notice;
  return (
    <div className="w-modal" onMouseDown={(event) => event.target === event.currentTarget && onClose()}>
      <form ref={box} className="dialog" role="dialog" aria-modal="true" aria-labelledby={heading} onSubmit={submit}>
        <h3 id={heading}>{title}</h3>
        <p className="muted small">{help}</p>
        {children}
        <p className="err" role="alert">
          {message}
        </p>
        <div className="row">
          <button type="button" className="btn ghost" onClick={onClose}>
            {t("common.cancel")}
          </button>
          <button type="submit" className="btn primary" disabled={!canSave || action.isPending}>
            {save}
          </button>
        </div>
      </form>
    </div>
  );
}

export function RegimeDialog({ child, onClose }: Props) {
  const { t } = useI18n();
  const action = useChangeRegime(child.summary.id);
  const current = child.summary.regime;
  const regimes = Object.values(PatchingRegime);
  const [regime, setRegime] = useState(""); // nothing is prescribed that the clinician did not pick
  const [message, setMessage] = useState("");
  const [asked, setAsked] = useState(false);
  return (
    <Dialog title={t("dlg.regime.title", { name: child.summary.firstName })} help={t("dlg.regime.help")} save={t("dlg.regime.save")} action={action}
      onClose={onClose}
      notice={asked && !regime ? t("dlg.chooseFirst") : undefined}
      onSubmit={() => {
        setAsked(true);
        if (regime) action.mutate({ regime: regime as PatchingRegime, messageToFamily: message.trim() || null }, { onSuccess: onClose });
      }}
    >
      <label>
        {t("dlg.regime.field")}
        <select value={regime} onChange={(event) => setRegime(event.target.value)}>
          <option value="">{t("common.choose")}</option>
          {regimes.map((r) => (
            <option key={r} value={r} disabled={r === current}>
              {r === current ? t("dlg.regime.current", { regime: t(codeKey("regime", r, "common.none")) }) : t(codeKey("regime", r, "common.none"))}
            </option>
          ))}
        </select>
      </label>
      <label>
        {t("dlg.regime.message")}
        <textarea rows={3} maxLength={500} placeholder={t("dlg.regime.messageHint")} value={message} onChange={(event) => setMessage(event.target.value)} />
      </label>
    </Dialog>
  );
}

/** The acuity choices of every control: tenths, or "not measurable" for a child too young to answer. */
export function AcuityFields({ acuity, onAcuity, test, onTest, label }: { acuity: string; onAcuity: (value: string) => void; test: string; onTest: (value: string) => void; label: string }) {
  const { t } = useI18n();
  return (
    <>
      <label>
        {label}
        <select value={acuity} onChange={(event) => onAcuity(event.target.value)}>
          <option value="">{t("common.choose")}</option>
          {Array.from({ length: 10 }, (_, i) => i + 1).map((n) => (
            <option key={n} value={n}>
              {t("acuity.tenths", { n })}
            </option>
          ))}
          <option value="none">{t("acuity.notMeasurable")}</option>
        </select>
      </label>
      <label>
        {t("dlg.control.test")}
        <select value={test} onChange={(event) => onTest(event.target.value)}>
          {Object.values(AcuityTest).map((x) => (
            <option key={x} value={x}>
              {t(codeKey("test", x, "common.none"))}
            </option>
          ))}
        </select>
      </label>
    </>
  );
}

export function ControlDialog({ child, onClose }: Props) {
  const { t, lang } = useI18n();
  const action = useRecordVisit(child.summary.id);
  const open = child.controls.filter((c) => c.state !== "Done" && c.kind !== "First" && c.kind !== "Final");
  const finalOpen = child.summary.phase === "Consolidation" && !child.visits.some((v) => v.kind === "Final");
  const kinds = [...open.map((c) => c.kind as string), ...(finalOpen ? ["Final"] : [])];
  const [kind, setKind] = useState(child.summary.phase === "Consolidation" && finalOpen ? "Final" : (kinds[0] ?? ""));
  const [acuity, setAcuity] = useState("");
  const [test, setTest] = useState<string>(AcuityTest.Symbols);
  const [asked, setAsked] = useState(false);
  const missing = acuity === "";
  return (
    <Dialog
      title={t("dlg.control.title", { name: child.summary.firstName })}
      help={t("dlg.control.help", { eye: t(codeKey("eye", child.amblyopicEye, "common.none")) })}
      save={t("dlg.control.save")}
      action={action}
      onClose={onClose}
      canSave={kinds.length > 0}
      notice={kinds.length === 0 ? t("dlg.control.allDone") : asked && missing ? t("refusal.AcuityRequired") : undefined}
      onSubmit={() => {
        setAsked(true);
        if (missing) return;
        action.mutate({ kind: kind as never, acuityTenths: acuity === "none" ? null : Number(acuity), notMeasurable: acuity === "none", test: test as never }, { onSuccess: onClose });
      }}
    >
      <label>
        {t("dlg.control.field")}
        <select value={kind} onChange={(event) => setKind(event.target.value)}>
          {open.map((c) => (
            <option key={c.kind} value={c.kind ?? ""}>
              {t("dlg.control.option", { control: t(codeKey("control", c.kind, "common.none")), date: formatDay(c.dueDate, lang) })}
            </option>
          ))}
          {finalOpen ? <option value="Final">{t("control.Final")}</option> : null}
        </select>
      </label>
      <AcuityFields acuity={acuity} onAcuity={setAcuity} test={test} onTest={setTest} label={t("dlg.control.acuity")} />
    </Dialog>
  );
}

export function ConsolidationDialog({ child, onClose }: Props) {
  const { t } = useI18n();
  const action = useStartConsolidation(child.summary.id);
  const [filter, setFilter] = useState("");
  const [asked, setAsked] = useState(false);
  return (
    <Dialog
      title={t("dlg.consolidation.title", { name: child.summary.firstName })}
      help={t("dlg.consolidation.help")}
      save={t("dlg.consolidation.save")}
      action={action}
      onClose={onClose}
      notice={asked && !filter ? t("dlg.chooseFirst") : undefined}
      onSubmit={() => {
        setAsked(true);
        if (filter) action.mutate({ filter: filter as never }, { onSuccess: onClose });
      }}
    >
      <label>
        {t("dlg.consolidation.field")}
        <select value={filter} onChange={(event) => setFilter(event.target.value)}>
          <option value="">{t("common.choose")}</option>
          {Object.values(ConsolidationFilter).map((f) => (
            <option key={f} value={f}>
              {t(codeKey("filter", f, "common.none"))}
            </option>
          ))}
        </select>
      </label>
    </Dialog>
  );
}

export function CompleteDialog({ child, onClose }: Props) {
  const { t } = useI18n();
  const action = useCompleteTreatment(child.summary.id);
  return <Dialog title={t("dlg.complete.title", { name: child.summary.firstName })} help={t("dlg.complete.help")} save={t("dlg.complete.save")} action={action} onClose={onClose} onSubmit={() => action.mutate(undefined, { onSuccess: onClose })} />;
}
