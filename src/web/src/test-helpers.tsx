// src/web/src/test-helpers.tsx
// Shared by the component tests: a made-up child's page and a render function with the providers a screen needs.
import type { ChildDetailDto } from "@lynxi/api-client";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render } from "@testing-library/react";
import type { ReactElement } from "react";
import { LanguageProvider, type Lang } from "@/lib/i18n";

export function renderIn(ui: ReactElement, lang: Lang = "en") {
  const queries = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  const wrap = (node: ReactElement) => (
    <QueryClientProvider client={queries}>
      <LanguageProvider initial={lang}>{node}</LanguageProvider>
    </QueryClientProvider>
  );
  const view = render(wrap(ui));
  return { ...view, rerender: (next: ReactElement) => view.rerender(wrap(next)) };
}

/** Léa as the demo seed has her: patching six hours a day, the 10-day control done, one month due. */
export function lea(change: Partial<ChildDetailDto> = {}): ChildDetailDto {
  return {
    summary: {
      id: "11111111-1111-1111-1111-111111111111",
      firstName: "Léa",
      lastName: "Martin",
      ageYears: 5,
      cause: "Strabismic",
      status: "OnTrack",
      flags: [],
      phase: "Patching",
      regime: "SixHours",
      filter: null,
      windowAdherencePercent: 92,
      adherence28Percent: 88,
      lastSessionDay: "2026-11-24",
      nextControl: null,
      leadClinicianId: "c1",
      leadClinicianName: "Dr Claire Vasseur",
    },
    today: "2026-11-24",
    dateOfBirth: "2021-03-02",
    amblyopicEye: "Left",
    wearsGlasses: true,
    guardianName: "Camille Martin",
    guardianRelation: "Mother",
    firstVisitDate: "2026-10-20",
    langScore: 2,
    tnoResult: null,
    currentPrescription: { regime: "SixHours", dailyMinutes: 360, patchType: "Adhesive", startDate: "2026-10-20", endDate: null, clinicianComment: null },
    earlierPrescriptions: [],
    instruction: null,
    consolidation: null,
    completedDate: null,
    controls: [
      { kind: "Day10", dueDate: "2026-10-30", state: "Done", visitDate: "2026-10-30", acuityTenths: 4, notMeasurable: false },
      { kind: "Month1", dueDate: "2026-11-19", state: "Due", visitDate: null, acuityTenths: null, notMeasurable: false },
      { kind: "Month2", dueDate: "2026-12-20", state: "Upcoming", visitDate: null, acuityTenths: null, notMeasurable: false },
      { kind: "Month3", dueDate: "2027-01-19", state: "Upcoming", visitDate: null, acuityTenths: null, notMeasurable: false },
    ],
    visits: [{ kind: "First", date: "2026-10-20", clinicianName: "Dr Claire Vasseur", acuityTenths: 3, notMeasurable: false, test: "Symbols" }],
    acuity: [],
    last28Days: [],
    streakDays: 4,
    lateSynced: [],
    dayReports: [],
    notes: [],
    history: [],
    ...change,
  };
}
