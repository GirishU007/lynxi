// src/mobile/src/lib/store.ts
// Everything the screens show, in one place: the child's day from the server, the running timer, the runs waiting to be sent.
// The phone, the server, the clock and the notifications come in as parameters, so the rules here are tested without a phone.
import {
  ApiError,
  type GiftResponse,
  type HardDayReason,
  type HardDayResponse,
  type ParentTodayDto,
  type SyncSessionsResponse,
  TreatmentPhase,
} from "@lynxi/api-client";
import { alarmTimes } from "./alarm";
import { finishedSession, flush, type QueuedSession, type Refusal } from "./queue";
import { alarmAt, dayKey, elapsedMs, MAX_SESSION_MS, minutesOn } from "./timer";

export type Timer = { startedAt: string; activity: string | null; childId: string };

export type State = {
  /** loading: first read. ready: a child to show. invite: signed in, no child linked yet. failed: nothing to show and no connection. */
  stage: "loading" | "ready" | "invite" | "failed";
  child: ParentTodayDto | null;
  /** True when something could not reach the server: the screen shows what the phone remembers. */
  offline: boolean;
  timer: Timer | null;
  /** Every run waiting on this phone. A run belongs to one child; only the signed-in family's runs are counted or sent. */
  queue: QueuedSession[];
  refused: Refusal[];
};

/** The server, as the store needs it. Each call throws ApiError when the server refuses, anything else when it cannot be reached. */
export type Api = {
  child(): Promise<ParentTodayDto | null>;
  sync(childId: string, sessions: QueuedSession[]): Promise<SyncSessionsResponse>;
  removeSession(childId: string, sessionId: string): Promise<void>;
  hardDay(childId: string, reason: HardDayReason, note: string | null): Promise<HardDayResponse>;
  openGift(childId: string): Promise<GiftResponse>;
  acknowledge(childId: string): Promise<void>;
  setTreat(childId: string, treat: string): Promise<void>;
  setReminder(childId: string, enabled: boolean, atTime: string): Promise<void>;
};

export type Storage = { get(key: string): Promise<string | null>; set(key: string, value: string | null): Promise<void> };

export type Notifier = {
  /** Replaces any alarm already booked. An empty list cancels it and clears alarm notifications already shown. */
  bookAlarm(times: Date[]): Promise<void>;
  /** Books the daily reminder, or cancels it when time is null. */
  bookReminder(time: string | null): Promise<void>;
};

export type Deps = { api: Api; storage: Storage; notifier: Notifier; now: () => Date; newId: () => string };

const KEYS = { child: "lynxi.child", timer: "lynxi.timer", queue: "lynxi.queue" };

function read<T>(text: string | null): T | null {
  if (!text) return null;
  try {
    return JSON.parse(text) as T;
  } catch {
    return null;
  }
}

/** This child's runs still waiting on the phone. A run the server already lists is left out, so it is never counted twice. */
export function waitingRuns(state: State): QueuedSession[] {
  const child = state.child;
  if (!child) return [];
  const saved = new Set(child.sessionsToday.map((session) => session.id));
  return state.queue.filter((run) => run.childId === child.childId && !saved.has(run.id));
}

/** What the Today screen needs, worked out from the state and the clock. */
export type TodayView = {
  /** Today in the practice's time zone. */
  today: string;
  /** False when what the phone remembers is from an earlier day: its "today" figures say nothing about today. */
  fresh: boolean;
  dailyMinutes: number;
  /** Saved today: on the server, plus runs still waiting on the phone. */
  savedMinutes: number;
  /** Saved plus the part of the running session that falls today. */
  doneMinutes: number;
  goalMet: boolean;
  running: boolean;
  elapsedMs: number;
  alarm: Date | null;
  /** True from the alarm until the parent stops the timer (SME Q15). */
  alarmDue: boolean;
};

export function todayView(state: State, now: Date): TodayView {
  const child = state.child;
  const zone = child?.timeZone ?? null;
  const today = dayKey(now, zone);
  const fresh = child?.today === today;
  const dailyMinutes = Number(child?.dailyMinutes ?? 0);
  const waiting = waitingRuns(state);
  // What the server had saved for a day: today's figure, or that day's line in the last four weeks.
  const onServer = (day: string) => {
    if (!child) return 0;
    if (child.today === day) return Number(child.loggedMinutesToday);
    return Number(child.last28Days.find((d) => d.day === day)?.loggedMinutes ?? 0);
  };
  const savedOn = (day: string) => onServer(day) + waiting.reduce((sum, run) => sum + minutesOn(day, new Date(run.startedAt), new Date(run.stoppedAt), zone), 0);
  const savedMinutes = savedOn(today);
  let doneMinutes = savedMinutes;
  let elapsed = 0;
  let alarm: Date | null = null;
  const timer = child && state.timer?.childId === child.childId ? state.timer : null;
  if (timer) {
    const startedAt = new Date(timer.startedAt);
    elapsed = Math.min(elapsedMs(startedAt, now), MAX_SESSION_MS);
    // Judged on the day the timer started, so a refresh after midnight does not move an alarm that is already ringing.
    alarm = alarmAt(startedAt, savedOn(dayKey(startedAt, zone)), dailyMinutes, zone);
    doneMinutes += minutesOn(today, startedAt, new Date(startedAt.getTime() + elapsed), zone);
  }
  return {
    today,
    fresh,
    dailyMinutes,
    savedMinutes,
    doneMinutes,
    goalMet: dailyMinutes > 0 && doneMinutes >= dailyMinutes,
    running: timer !== null,
    elapsedMs: elapsed,
    alarm,
    alarmDue: alarm !== null && now >= alarm,
  };
}

export class Store {
  private state: State = { stage: "loading", child: null, offline: false, timer: null, queue: [], refused: [] };
  private readonly listeners = new Set<() => void>();
  private refreshing: Promise<void> | null = null;
  private again = false;
  private booking: Promise<void> = Promise.resolve();
  /** Goes up at each sign-out, so an answer that arrives late for the previous family is thrown away. */
  private generation = 0;

  constructor(private readonly deps: Deps) {}

  subscribe = (listener: () => void): (() => void) => {
    this.listeners.add(listener);
    return () => void this.listeners.delete(listener);
  };

  get = (): State => this.state;

  private set(patch: Partial<State>): void {
    this.state = { ...this.state, ...patch };
    this.listeners.forEach((listener) => listener());
  }

  /** Reads what the phone remembers, shows it at once, then asks the server. */
  async start(): Promise<void> {
    const { storage } = this.deps;
    const [child, timer, queue] = await Promise.all([storage.get(KEYS.child), storage.get(KEYS.timer), storage.get(KEYS.queue)]);
    const remembered = read<ParentTodayDto>(child);
    this.set({ child: remembered, timer: read<Timer>(timer), queue: read<QueuedSession[]>(queue) ?? [], stage: remembered ? "ready" : "loading" });
    await this.refresh();
  }

  /**
   * Sends what is waiting, then reads the child's day. One runs at a time; a call made while one is running asks for
   * another pass straight after, so a run stopped in the meantime is not left waiting.
   */
  refresh(): Promise<void> {
    if (this.refreshing) {
      this.again = true;
      return this.refreshing;
    }
    this.refreshing = (async () => {
      do {
        this.again = false;
        await this.doRefresh();
      } while (this.again);
    })().finally(() => {
      this.refreshing = null;
    });
    return this.refreshing;
  }

  private async doRefresh(): Promise<void> {
    const generation = this.generation;
    const current = () => generation === this.generation;
    try {
      let left = this.state.child ? await this.send(current) : 0;
      const child = await this.deps.api.child();
      if (!current()) return;
      if (!child) {
        this.set({ stage: "invite", child: null, offline: false });
        await this.deps.storage.set(KEYS.child, null);
        return;
      }
      const known = this.state.child !== null;
      await this.keep(child);
      // First read on this phone for this sign-in: now that the child is known, its waiting runs can go.
      if (!known && waitingRuns(this.state).length > 0) {
        left = await this.send(current);
        if (!current()) return;
      }
      this.set({ stage: "ready", offline: left > 0 });
    } catch {
      if (!current()) return;
      this.set({ offline: true, stage: this.state.child ? "ready" : "failed" });
    }
    await this.book();
  }

  private async keep(child: ParentTodayDto): Promise<void> {
    this.set({ child });
    await this.deps.storage.set(KEYS.child, JSON.stringify(child));
  }

  private async saveQueue(queue: QueuedSession[]): Promise<void> {
    this.set({ queue });
    await this.deps.storage.set(KEYS.queue, JSON.stringify(queue));
  }

  /** Sends this child's waiting runs and returns how many are still waiting. Runs of another family stay on the phone, untouched. */
  private async send(current: () => boolean): Promise<number> {
    const child = this.state.child;
    if (!child) return 0;
    const sent = this.state.queue.filter((run) => run.childId === child.childId);
    if (sent.length === 0) return 0;
    const result = await flush(child.childId, sent, this.deps.api.sync);
    if (!current()) return 0;
    // Runs added while the request was in the air stay in the queue, as do the ones that did not get through.
    await this.saveQueue([...this.state.queue.filter((run) => !sent.includes(run)), ...result.left]);
    if (result.refused.length > 0) this.set({ refused: [...this.state.refused, ...result.refused] });
    if (result.today) await this.keep(result.today);
    return result.left.length;
  }

  /** Books the alarm for the running timer and the daily reminder, from what is known when its turn comes. One at a time. */
  private book(): Promise<void> {
    this.booking = this.booking.then(async () => {
      const { notifier, now } = this.deps;
      const child = this.state.child;
      const patching = child?.phase === TreatmentPhase.Patching;
      const view = todayView(this.state, now());
      try {
        await notifier.bookAlarm(patching && view.alarm ? alarmTimes(view.alarm, now()) : []);
        await notifier.bookReminder(patching && child?.reminder?.enabled ? child.reminder.atTime : null);
      } catch {
        // A phone that refuses notifications must not stop the timer from working; the in-app alarm still shows.
      }
    });
    return this.booking;
  }

  /** The patch goes on. The start is written to the phone before anything else, so closing the app loses nothing. */
  async startTimer(activity: string | null): Promise<void> {
    const child = this.state.child;
    if (!child || this.state.timer || child.phase !== TreatmentPhase.Patching) return;
    const timer: Timer = { startedAt: this.deps.now().toISOString(), activity, childId: child.childId };
    await this.deps.storage.set(KEYS.timer, JSON.stringify(timer));
    this.set({ timer });
    await this.book();
  }

  /** Ends the running timer and keeps its run on the phone. */
  private async endTimer(): Promise<void> {
    const timer = this.state.timer;
    if (!timer) return;
    const run = finishedSession(this.deps.newId(), timer.childId, new Date(timer.startedAt), this.deps.now(), timer.activity);
    if (run) await this.saveQueue([...this.state.queue, run]);
    await this.deps.storage.set(KEYS.timer, null);
    this.set({ timer: null });
  }

  /** The patch comes off. The run is kept on the phone first, then sent. */
  async stopTimer(): Promise<void> {
    if (!this.state.timer) return;
    await this.endTimer();
    await this.book();
    await this.refresh();
  }

  /** Removes a session of today: one still waiting on the phone, or one the server has. */
  async removeSession(id: string): Promise<void> {
    if (waitingRuns(this.state).some((run) => run.id === id)) {
      await this.saveQueue(this.state.queue.filter((run) => run.id !== id));
      await this.book();
      return;
    }
    await this.change((childId) => this.deps.api.removeSession(childId, id));
  }

  async hardDay(reason: HardDayReason, note: string | null): Promise<HardDayResponse> {
    const answer = await this.deps.api.hardDay(this.childId(), reason, note);
    await this.refresh();
    return answer;
  }

  async openGift(): Promise<GiftResponse> {
    // The gift is judged on the server, so today's time has to be there first.
    await this.refresh();
    const answer = await this.deps.api.openGift(this.childId());
    await this.refresh();
    return answer;
  }

  acknowledge = (): Promise<void> => this.change((childId) => this.deps.api.acknowledge(childId));
  setTreat = (treat: string): Promise<void> => this.change((childId) => this.deps.api.setTreat(childId, treat));
  setReminder = (enabled: boolean, atTime: string): Promise<void> => this.change((childId) => this.deps.api.setReminder(childId, enabled, atTime));

  dismissRefused(): void {
    this.set({ refused: [] });
  }

  /**
   * Sign-out, by the parent or because the sign-in ran out. A running timer is stopped and its run kept: that is patching
   * the family did. Runs not yet sent stay on the phone for this family's next sign-in. Everything else is forgotten, so the
   * next person to sign in on this phone sees nothing of this child.
   */
  async signedOut(): Promise<void> {
    this.generation++;
    await this.endTimer();
    await this.deps.storage.set(KEYS.child, null);
    this.set({ stage: "loading", child: null, refused: [], offline: false });
    await this.book();
  }

  private childId(): string {
    const child = this.state.child;
    if (!child) throw new Error("No child loaded");
    return child.childId;
  }

  /** Makes one change on the server, then reads the day again so the screen shows what the server kept. */
  private async change(call: (childId: string) => Promise<void>): Promise<void> {
    await call(this.childId());
    await this.refresh();
  }
}

/** What went wrong with an action: the rule's code when the server refused it, "server" for any other answer, "network" when none came. */
export function failure(error: unknown): { kind: "rule"; code: string } | { kind: "server" } | { kind: "network" } {
  if (!(error instanceof ApiError)) return { kind: "network" };
  return error.status === 422 && error.code ? { kind: "rule", code: error.code } : { kind: "server" };
}
