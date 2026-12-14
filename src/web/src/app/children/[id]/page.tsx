// src/web/src/app/children/[id]/page.tsx
// W2 to W5: one child's file, and the actions a prescriber takes on the plan.
"use client";

import type { ChildDetailDto } from "@lynxi/api-client";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useCallback, useState, type FormEvent } from "react";
import { InviteCode, StatusBadge } from "@/components/Bits";
import { Chart } from "@/components/Chart";
import { CompleteDialog, ConsolidationDialog, ControlDialog, RegimeDialog } from "@/components/Dialogs";
import { Pathway } from "@/components/Pathway";
import { useAddNote, useChild, useNewInvite } from "@/lib/api";
import { useSession } from "@/lib/auth";
import { WINDOW_DAYS, formatDay, formatMinutes, formatMoment, num } from "@/lib/format";
import { codeKey, useI18n } from "@/lib/i18n";
import { acuityText, ageText, errorKey, flagText, fullName, historyText } from "@/lib/text";

type Modal = "regime" | "control" | "consolidation" | "complete" | null;

export default function ChildPage() {
  const { t } = useI18n();
  const { id } = useParams<{ id: string }>();
  const child = useChild(id);
  return (
    <>
      <Link href="/" className="link">
        {t("child.back")}
      </Link>
      {child.isPending ? <p className="muted">{t("common.loading")}</p> : null}
      {child.isError ? (
        <p className="alert High" role="alert">
          {t(errorKey(child.error))}
        </p>
      ) : null}
      {child.data ? <ChildFile child={child.data} /> : null}
    </>
  );
}

function ChildFile({ child }: { child: ChildDetailDto }) {
  const { t, lang } = useI18n();
  const { me } = useSession();
  const [modal, setModal] = useState<Modal>(null);
  const s = child.summary;
  const patching = s.phase === "Patching";
  const rx = child.currentPrescription;
  const today = child.last28Days.find((d) => d.day === child.today);
  const eye = (code: string) => t(codeKey("eye", code, "common.none"));
  const percent = (value: number | string | null | undefined) => (num(value) === null ? t("common.none") : t("common.percent", { n: num(value) ?? 0 }));
  const close = useCallback(() => setModal(null), []);

  return (
    <>
      <div className="w-top">
        <div>
          <h1>
            {fullName(s)} <StatusBadge status={s.status} />
          </h1>
          <p className="muted">
            {[
              ageText(s.ageYears, t),
              t("child.sub.eye", { cause: t(codeKey("cause", s.cause, "common.none")), eye: eye(child.amblyopicEye) }),
              t(child.wearsGlasses ? "child.glasses.yes" : "child.glasses.no"),
              child.guardianName ? t("child.guardian", { relation: child.guardianRelation ?? "", name: child.guardianName }) : t("child.noGuardian"),
              t("child.followedBy", { name: s.leadClinicianName }),
            ].join(t("common.sep"))}
          </p>
        </div>
        {me.isPrescriber ? (
          <div className="actions">
            {s.phase !== "Completed" ? (
              <button className="btn ghost" onClick={() => setModal("control")}>
                {t("child.action.control")}
              </button>
            ) : null}
            {patching ? (
              <>
                <button className="btn ghost" onClick={() => setModal("consolidation")}>
                  {t("child.action.consolidation")}
                </button>
                <button className="btn primary" onClick={() => setModal("regime")}>
                  {t("child.action.regime")}
                </button>
              </>
            ) : null}
            {s.phase === "Consolidation" ? (
              <button className="btn primary" onClick={() => setModal("complete")}>
                {t("child.action.complete")}
              </button>
            ) : null}
          </div>
        ) : (
          <p className="muted small readonly">{t("readOnly")}</p>
        )}
      </div>

      {s.flags.length > 0 ? (
        <div className="alerts">
          {s.flags.map((flag, i) => (
            <div key={i} className={`alert ${flag.severity}`}>
              {flagText(flag, t, lang)}
            </div>
          ))}
        </div>
      ) : null}

      <div className="kpis">
        <div className="kpi">
          <strong>{patching ? percent(s.windowAdherencePercent) : t("common.none")}</strong>
          <span>{t("child.kpi.window", { window: WINDOW_DAYS })}</span>
        </div>
        <div className="kpi">
          <strong>{percent(s.adherence28Percent)}</strong>
          <span>{t("child.kpi.days28")}</span>
        </div>
        <div className="kpi">
          <strong>{patching ? (num(child.streakDays) ?? 0) : t("common.none")}</strong>
          <span>{t("child.kpi.streak")}</span>
        </div>
        <div className="kpi">
          <strong>{patching ? formatMinutes(num(today?.loggedMinutes) ?? 0) : t("common.none")}</strong>
          <span>{t("child.kpi.today")}</span>
        </div>
        <div className="kpi">
          <strong className="sm">{t(codeKey("phase", s.phase, "common.none"))}</strong>
          <span>{t("child.kpi.phase")}</span>
        </div>
      </div>

      <div className="grid">
        <section className="panel wide">
          <h2>{t("child.pathway")}</h2>
          <Pathway child={child} />
        </section>

        <section className="panel wide">
          <h2>{t("child.chart.title")}</h2>
          <Chart days={child.last28Days} label={t("child.chart.title")} />
        </section>

        <section className="panel">
          <h2>{t("child.rx")}</h2>
          <dl>
            {patching && rx ? (
              <>
                <dt>{t("child.rx.regime")}</dt>
                <dd>{t("child.rx.regimeValue", { regime: t(codeKey("regime", rx.regime, "common.none")), duration: formatMinutes(num(rx.dailyMinutes) ?? 0) })}</dd>
                <dt>{t("child.rx.eye")}</dt>
                <dd>{eye(child.amblyopicEye === "Left" ? "Right" : "Left")}</dd>
                <dt>{t("child.rx.patch")}</dt>
                <dd>{t(codeKey("patch", rx.patchType, "common.none"))}</dd>
                <dt>{t("child.rx.since")}</dt>
                <dd>{formatDay(rx.startDate, lang)}</dd>
                {rx.clinicianComment ? (
                  <>
                    <dt>{t("child.rx.comment")}</dt>
                    <dd>{rx.clinicianComment}</dd>
                  </>
                ) : null}
              </>
            ) : child.consolidation ? (
              <>
                <dt>{t("child.rx.stopped")}</dt>
                <dd>{formatDay(child.consolidation.startDate, lang)}</dd>
                <dt>{t("child.rx.filter")}</dt>
                <dd>{t(codeKey("filter", child.consolidation.filter, "common.none"))}</dd>
              </>
            ) : null}
            <dt>{t("child.rx.notified")}</dt>
            <dd data-testid="family-notified">{child.instruction ? (child.instruction.acknowledged ? t("child.rx.seen") : t("child.rx.sent", { date: formatDay(child.instruction.sentDay, lang) })) : t("child.rx.nothingPending")}</dd>
          </dl>
          {child.instruction?.message ? <p className="quote">{child.instruction.message}</p> : null}
          {child.earlierPrescriptions.length > 0 ? (
            <p className="muted small">
              {t("child.rx.earlier", {
                list: child.earlierPrescriptions.map((p) => t("child.rx.earlierItem", { regime: t(codeKey("regime.short", p.regime, "common.none")), from: formatDay(p.startDate, lang), to: p.endDate ? formatDay(p.endDate, lang) : "" })).join("; "),
              })}
            </p>
          ) : null}
        </section>

        <section className="panel">
          <h2>{t("child.first")}</h2>
          <dl>
            <dt>{t("child.first.date")}</dt>
            <dd>{formatDay(child.firstVisitDate, lang)}</dd>
            <dt>{t("child.first.lang")}</dt>
            <dd>{num(child.langScore) === null ? t("child.first.notDone") : t("child.first.langValue", { n: num(child.langScore) ?? 0 })}</dd>
            <dt>{t("child.first.tno")}</dt>
            <dd>{child.tnoResult || t("child.first.notDone")}</dd>
          </dl>
          {!child.guardianName && me.isPrescriber ? <Invite id={s.id} /> : null}
        </section>

        <section className="panel">
          <h2>{t("child.acuity")}</h2>
          <table className="mini">
            <thead>
              <tr>
                <th>{t("child.acuity.date")}</th>
                <th>{t("child.acuity.eye")}</th>
                <th>{t("child.acuity.value")}</th>
                <th>{t("child.acuity.test")}</th>
              </tr>
            </thead>
            <tbody>
              {[...child.acuity].reverse().map((a, i) => (
                <tr key={i}>
                  <td>{formatDay(a.date, lang)}</td>
                  <td>{a.eye === child.amblyopicEye ? t("child.acuity.eyeAmblyopic", { eye: eye(a.eye), amblyopic: t("eye.amblyopic") }) : eye(a.eye)}</td>
                  <td>
                    <strong>{acuityText(a.tenths, t)}</strong>
                  </td>
                  <td>{t(codeKey("test", a.test, "common.none"))}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>

        <section className="panel">
          <h2>{t("child.reports")}</h2>
          {child.dayReports.length === 0 ? <p className="muted">{t("child.reports.empty")}</p> : null}
          {child.dayReports.map((r, i) => (
            <div className="li" key={i}>
              <div>
                <strong>{t(codeKey("reason", r.reason, "reason.Other"))}</strong>
                <span>{[formatDay(r.day, lang), r.note, r.reason === "Skin" ? t("child.reports.skinTips") : null, r.bonusArmed ? t("child.reports.bonus") : null].filter(Boolean).join(t("common.sep"))}</span>
              </div>
            </div>
          ))}
          <h2 className="second">{t("child.late")}</h2>
          <p className="muted small">{t("child.late.help")}</p>
          {child.lateSynced.length === 0 ? <p className="muted">{t("child.late.empty")}</p> : null}
          <ul className="late" data-testid="late-synced">
            {child.lateSynced.map((l, i) => (
              <li key={i}>{t("child.late.item", { duration: formatMinutes(num(l.minutes) ?? 0), day: formatDay(l.day, lang), synced: formatDay(l.syncedDay, lang) })}</li>
            ))}
          </ul>
        </section>

        <Notes child={child} canWrite={me.isPrescriber} />

        <section className="panel wide">
          <h2>{t("child.history")}</h2>
          {child.history.length === 0 ? <p className="muted">{t("child.history.empty")}</p> : null}
          {child.history.map((event, i) => (
            <div className="li" key={i}>
              <div>
                <strong>{historyText(event, t)}</strong>
                <span>{t("child.history.item", { actor: event.actor, date: formatMoment(event.at, lang) })}</span>
              </div>
            </div>
          ))}
        </section>
      </div>

      {modal === "regime" ? <RegimeDialog child={child} onClose={close} /> : null}
      {modal === "control" ? <ControlDialog child={child} onClose={close} /> : null}
      {modal === "consolidation" ? <ConsolidationDialog child={child} onClose={close} /> : null}
      {modal === "complete" ? <CompleteDialog child={child} onClose={close} /> : null}
    </>
  );
}

function Notes({ child, canWrite }: { child: ChildDetailDto; canWrite: boolean }) {
  const { t, lang } = useI18n();
  const add = useAddNote(child.summary.id);
  const [text, setText] = useState("");
  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (text.trim()) add.mutate({ text: text.trim() }, { onSuccess: () => setText("") });
  };
  return (
    <section className="panel wide">
      <h2>{t("child.notes")}</h2>
      {canWrite ? (
        <form className="noteadd" onSubmit={submit}>
          <input type="text" maxLength={2000} aria-label={t("child.notes.placeholder")} placeholder={t("child.notes.placeholder")} value={text} onChange={(event) => setText(event.target.value)} />
          <button className="btn ghost" disabled={add.isPending || !text.trim()}>
            {t("common.add")}
          </button>
        </form>
      ) : null}
      {add.error ? (
        <p className="err" role="alert">
          {t(errorKey(add.error))}
        </p>
      ) : null}
      {child.notes.length === 0 ? <p className="muted">{t("child.notes.empty")}</p> : null}
      {child.notes.map((note, i) => (
        <div className="li" key={i}>
          <div>
            <strong>{t("child.notes.item", { author: note.author, date: formatMoment(note.writtenAt, lang) })}</strong>
            <span>{note.text}</span>
          </div>
        </div>
      ))}
    </section>
  );
}

function Invite({ id }: { id: string }) {
  const { t } = useI18n();
  const invite = useNewInvite(id);
  return (
    <>
      <h2 className="second">{t("child.invite")}</h2>
      {invite.data ? (
        <InviteCode invite={invite.data} />
      ) : (
        <button className="btn ghost" disabled={invite.isPending} onClick={() => invite.mutate()}>
          {t("child.invite.new")}
        </button>
      )}
      {invite.error ? (
        <p className="err" role="alert">
          {t(errorKey(invite.error))}
        </p>
      ) : null}
    </>
  );
}
