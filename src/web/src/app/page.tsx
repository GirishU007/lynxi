// src/web/src/app/page.tsx
// W1: every child of the practice, those needing attention first (the API sorts), with counters, filters and search.
"use client";

import { ChildStatus } from "@lynxi/api-client";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { FlagChips, PercentBar, StatusBadge } from "@/components/Bits";
import { Bell } from "@/components/Shell";
import { useChildren, useClinicians } from "@/lib/api";
import { useSession } from "@/lib/auth";
import { WINDOW_DAYS, formatDay } from "@/lib/format";
import { codeKey, useI18n } from "@/lib/i18n";
import { ageText, errorKey, fullName, lastSessionText, nextControlText, plain, regimeColumn } from "@/lib/text";

const FILTERS = [ChildStatus.Attention, ChildStatus.Watch, ChildStatus.OnTrack, ChildStatus.New, ChildStatus.Consolidation, ChildStatus.Completed];

export default function ChildrenPage() {
  const { t, lang } = useI18n();
  const { me } = useSession();
  const router = useRouter();
  const children = useChildren();
  const clinicians = useClinicians();
  const [status, setStatus] = useState<ChildStatus | "all">("all");
  const [clinician, setClinician] = useState("all");
  const [search, setSearch] = useState("");

  const all = children.data ?? [];
  const count = (s: ChildStatus) => all.filter((c) => c.status === s).length;
  const q = plain(search.trim());
  const shown = all.filter((c) => (status === "all" || c.status === status) && (clinician === "all" || c.leadClinicianId === clinician) && (!q || plain(fullName(c)).includes(q)));

  return (
    <>
      <div className="w-top">
        <div>
          <h1>{t("list.title")}</h1>
          <p className="muted">{[me.practiceName, me.today ? formatDay(me.today, lang) : ""].filter(Boolean).join(t("common.sep"))}</p>
        </div>
        <Bell />
      </div>
      <div className="kpis">
        <div className="kpi red">
          <strong>{count("Attention")}</strong>
          <span>{t("list.kpi.attention")}</span>
        </div>
        <div className="kpi amber">
          <strong>{count("Watch")}</strong>
          <span>{t("list.kpi.watch")}</span>
        </div>
        <div className="kpi green">
          <strong>{count("OnTrack")}</strong>
          <span>{t("list.kpi.onTrack")}</span>
        </div>
        <div className="kpi purple">
          <strong>{count("Consolidation")}</strong>
          <span>{t("list.kpi.consolidation")}</span>
        </div>
      </div>
      <div className="toolbar">
        <div className="seg" role="group" aria-label={t("list.filter.status")}>
          <button className={status === "all" ? "on" : ""} aria-pressed={status === "all"} onClick={() => setStatus("all")}>
            {t("list.filter.all")} <i>{all.length}</i>
          </button>
          {FILTERS.map((s) => (
            <button key={s} className={status === s ? "on" : ""} aria-pressed={status === s} onClick={() => setStatus(s)}>
              {t(codeKey("status", s, "common.none"))} <i>{count(s)}</i>
            </button>
          ))}
        </div>
        <select aria-label={t("list.filter.clinician")} value={clinician} onChange={(event) => setClinician(event.target.value)}>
          <option value="all">{t("list.allClinicians")}</option>
          {(clinicians.data ?? [])
            .filter((c) => c.role !== "PracticeAdmin")
            .map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
        </select>
        <input type="search" aria-label={t("list.search")} placeholder={t("list.search")} value={search} onChange={(event) => setSearch(event.target.value)} />
      </div>
      {children.isError ? (
        <p className="alert High" role="alert">
          {t(errorKey(children.error))}
        </p>
      ) : null}
      <div className="tablewrap">
        <table>
          <thead>
            <tr>
              <th>{t("list.col.child")}</th>
              <th>{t("list.col.status")}</th>
              <th>{t("list.col.regime")}</th>
              <th>{t("list.col.window", { window: WINDOW_DAYS })}</th>
              <th>{t("list.col.days28")}</th>
              <th>{t("list.col.lastSession")}</th>
              <th>{t("list.col.nextControl")}</th>
            </tr>
          </thead>
          <tbody>
            {children.isPending ? (
              <tr>
                <td colSpan={7} className="empty">
                  {t("common.loading")}
                </td>
              </tr>
            ) : shown.length === 0 ? (
              <tr>
                <td colSpan={7} className="empty">
                  {t("list.empty")}
                </td>
              </tr>
            ) : (
              shown.map((child) => (
                <tr key={child.id} className="rowlink" onClick={() => router.push(`/children/${child.id}`)}>
                  <td>
                    <Link href={`/children/${child.id}`} onClick={(event) => event.stopPropagation()}>
                      <strong>{fullName(child)}</strong>
                    </Link>
                    <span className="sub">{t("list.child.sub", { age: ageText(child.ageYears, t), cause: t(codeKey("cause", child.cause, "common.none")) })}</span>
                  </td>
                  <td>
                    <StatusBadge status={child.status} />
                    <FlagChips flags={child.flags} />
                  </td>
                  <td className="nw">{regimeColumn(child, t)}</td>
                  <td>{child.phase === "Patching" ? <PercentBar value={child.windowAdherencePercent} /> : <span className="muted">{t("common.none")}</span>}</td>
                  <td>
                    <PercentBar value={child.adherence28Percent} />
                  </td>
                  <td className="nw">{lastSessionText(child, me.today ?? child.lastSessionDay ?? "", t)}</td>
                  <td className="nw">{nextControlText(child, t, lang)}</td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>
    </>
  );
}
