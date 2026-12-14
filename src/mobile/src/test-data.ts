// src/mobile/src/test-data.ts
// A made-up child for tests, shaped like the API's answer to GET /api/me/child, and a phone and server made of plain objects. No real person.
import type { HardDayResponse, ParentTodayDto, SyncSessionsResponse } from "@lynxi/api-client";
import type { QueuedSession } from "./lib/queue";
import { type Api, type Deps, Store } from "./lib/store";

export const at = (text: string) => new Date(text);

export function lea(over: Partial<ParentTodayDto> = {}): ParentTodayDto {
  return {
    childId: "child-1",
    firstName: "Léa",
    today: "2026-12-14",
    timeZone: "Europe/Paris",
    phase: "Patching",
    eyeToCover: "Right",
    prescription: { regime: "SixHours", dailyMinutes: 360, patchType: "Adhesive", startDate: "2026-11-01", endDate: null, clinicianComment: "Changer le cache matin et soir." },
    consolidation: null,
    dailyMinutes: 360,
    loggedMinutesToday: 0,
    goalMetToday: false,
    sessionsToday: [],
    windowAdherencePercent: 82,
    adherence28Percent: 76,
    streakDays: 3,
    last28Days: Array.from({ length: 28 }, (_, i) => ({ day: `2026-11-${String(17 + i > 30 ? i - 13 : 17 + i).padStart(2, "0")}`, loggedMinutes: i % 4 === 0 ? 0 : 360, prescribedMinutes: 360 })),
    controls: [
      { kind: "Day10", dueDate: "2026-11-11", state: "Done", visitDate: "2026-11-12" },
      { kind: "Month1", dueDate: "2026-12-20", state: "Upcoming", visitDate: null },
    ],
    instruction: null,
    rewards: { treat: "Une histoire en plus", stickers: ["🦊", "🌟"], openedToday: false, bonusArmedToday: false },
    reminder: { enabled: false, atTime: "08:30:00" },
    leadClinicianName: "Dr Claire Vasseur",
    practiceName: "Cabinet d'ophtalmologie pédiatrique",
    ...over,
  };
}

/** A phone and a server made of plain objects. `online` switches the connection. */
export function world(child: ParentTodayDto | null = lea()) {
  const kept = new Map<string, string>();
  const w = {
    online: true,
    now: at("2026-12-14T08:00:00"),
    server: child,
    sent: [] as QueuedSession[][],
    alarms: [] as Date[][],
    reminders: [] as (string | null)[],
    refuse: [] as string[],
    kept,
    ids: 0,
    hardDay: { skinTips: [], bonusArmed: false } as HardDayResponse,
    calls: [] as string[],
  };
  const reach = () => {
    if (!w.online) throw new TypeError("Network request failed");
  };
  const api: Api = {
    child: async () => {
      reach();
      return w.server;
    },
    sync: async (_childId, sessions): Promise<SyncSessionsResponse> => {
      reach();
      w.sent.push(sessions);
      return { today: w.server!, refused: sessions.filter((s) => w.refuse.includes(s.id)).map((s) => ({ id: s.id, reason: "SessionOverlaps" })) };
    },
    removeSession: async () => reach(),
    hardDay: async (_childId, reason) => {
      reach();
      w.calls.push(`hardDay:${reason}`);
      return w.hardDay;
    },
    openGift: async () => {
      reach();
      w.calls.push("openGift");
      if (w.server) w.server = { ...w.server, rewards: { ...w.server.rewards, openedToday: true } };
      return { newStickers: ["🦊"], treat: "" };
    },
    acknowledge: async () => {
      reach();
      w.calls.push("acknowledge");
      if (w.server?.instruction) w.server = { ...w.server, instruction: { ...w.server.instruction, acknowledged: true } };
    },
    setTreat: async () => reach(),
    setReminder: async () => reach(),
  };
  const deps: Deps = {
    api,
    storage: { get: async (key) => kept.get(key) ?? null, set: async (key, value) => void (value === null ? kept.delete(key) : kept.set(key, value)) },
    notifier: { bookAlarm: async (times) => void w.alarms.push(times), bookReminder: async (time) => void w.reminders.push(time) },
    now: () => w.now,
    newId: () => `run-${++w.ids}`,
  };
  return { w, deps, store: new Store(deps) };
}

