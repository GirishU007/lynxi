// src/web/src/components/Pathway.tsx
// The fixed steps of a treatment: first visit, four controls, consolidation, final control (SME).
"use client";

import type { ChildDetailDto } from "@lynxi/api-client";
import { formatDay } from "@/lib/format";
import { codeKey, useI18n } from "@/lib/i18n";
import { acuityText } from "@/lib/text";

export function Pathway({ child }: { child: ChildDetailDto }) {
  const { t, lang } = useI18n();
  const phase = child.summary.phase;
  const done = (date: string, tenths: number | string | null | undefined) => t("child.pathway.done", { date: formatDay(date, lang), acuity: t("acuity.short", { value: acuityText(tenths, t) }) });
  const first = child.visits.find((v) => v.kind === "First");
  const final = child.visits.find((v) => v.kind === "Final");

  const steps: { state: string; title: string; detail: string }[] = [
    { state: "Done", title: t("control.First"), detail: first ? done(first.date, first.acuityTenths) : formatDay(child.firstVisitDate, lang) },
    ...child.controls
      .filter((c) => c.kind !== "First" && c.kind !== "Final")
      .map((c) => ({
        state: c.state,
        title: t(codeKey("control", c.kind, "common.none")),
        detail: c.visitDate ? done(c.visitDate, c.acuityTenths) : t(c.state === "Overdue" ? "child.pathway.overdue" : "child.pathway.due", { date: formatDay(c.dueDate, lang) }),
      })),
    {
      state: phase === "Patching" ? "Upcoming" : phase === "Consolidation" ? "Due" : "Done",
      title: t("child.pathway.consolidation"),
      detail: child.consolidation
        ? t("child.pathway.consolidation.since", { filter: t(codeKey("filter", child.consolidation.filter, "common.none")), date: formatDay(child.consolidation.startDate, lang) })
        : t("child.pathway.consolidation.planned"),
    },
    { state: final ? "Done" : "Upcoming", title: t("control.Final"), detail: final ? done(final.date, final.acuityTenths) : t("child.pathway.final.planned") },
  ];

  return (
    <ol className="path">
      {steps.map((step, i) => (
        <li key={i} className={`step ${step.state}`}>
          <i />
          <strong>{step.title}</strong>
          <span>{step.detail}</span>
        </li>
      ))}
    </ol>
  );
}
