// src/mobile/src/lib/store.test.ts
import { ApiError } from "@lynxi/api-client";
import { finishedSession, flush, type QueuedSession } from "./queue";
import { Store, todayView } from "./store";
import { at, lea, world } from "../test-data";

describe("offline queue", () => {
  const run = (id: string, stop = "2026-12-14T09:00:00"): QueuedSession => finishedSession(id, "child-1", at("2026-12-14T08:00:00"), at(stop), null)!;

  test("with no connection every run stays for the next try", async () => {
    const result = await flush("child-1", [run("a"), run("b")], async () => {
      throw new TypeError("Network request failed");
    });
    expect(result.left.map((s) => s.id)).toEqual(["a", "b"]);
    expect(result.refused).toEqual([]);
  });

  test("a run the server answered about leaves the queue, saved or refused", async () => {
    const result = await flush("child-1", [run("a"), run("b")], async () => ({ today: lea(), refused: [{ id: "b", reason: "SessionOverlaps" }] }));
    expect(result.left).toEqual([]);
    expect(result.refused).toEqual([{ id: "b", reason: "SessionOverlaps" }]);
  });

  test("a server fault or an expired sign-in keeps the runs", async () => {
    for (const status of [500, 401]) {
      const result = await flush("child-1", [run("a")], async () => {
        throw new ApiError(status, undefined, null);
      });
      expect(result.left).toHaveLength(1);
    }
  });

  test("one run the server cannot read is dropped and reported; the others in the same request are still saved", async () => {
    const saved: string[] = [];
    const result = await flush("child-1", [run("a"), run("bad"), run("c")], async (_child, sessions) => {
      if (sessions.some((s) => s.id === "bad")) throw new ApiError(400, undefined, null);
      saved.push(...sessions.map((s) => s.id));
      return { today: lea(), refused: [] };
    });
    expect(saved).toEqual(["a", "c"]);
    expect(result.left).toEqual([]);
    expect(result.refused).toEqual([{ id: "bad", reason: "NotSent" }]);
  });

  test("a long backlog goes in requests the server accepts (at most 200 runs each)", async () => {
    const sizes: number[] = [];
    const many = Array.from({ length: 250 }, (_, i) => run(`r${i}`));
    await flush("child-1", many, async (_child, sessions) => {
      sizes.push(sessions.length);
      return { today: lea(), refused: [] };
    });
    expect(Math.max(...sizes)).toBeLessThanOrEqual(200);
    expect(sizes.reduce((x, y) => x + y, 0)).toBe(250);
  });

  test("a run is capped at 24 hours from its start (Decision)", () => {
    const capped = finishedSession("a", "child-1", at("2026-12-10T08:00:00"), at("2026-12-14T08:00:00"), null);
    expect(capped?.stoppedAt).toBe(at("2026-12-11T08:00:00").toISOString());
  });

  test("a run that stops before it started (clock moved back) is not kept", () => {
    expect(finishedSession("a", "child-1", at("2026-12-14T08:00:00"), at("2026-12-14T07:00:00"), null)).toBeNull();
  });
});

describe("timer", () => {
  test("the start is written to the phone, and the alarm is booked for the right minute", async () => {
    const { w, store } = world(lea({ dailyMinutes: 360, loggedMinutesToday: 300 }));
    await store.start();
    await store.startTimer("Dessin");

    expect(JSON.parse(w.kept.get("lynxi.timer")!).startedAt).toBe(at("2026-12-14T08:00:00").toISOString());
    const booked = w.alarms[w.alarms.length - 1]!;
    expect(booked[0]).toEqual(at("2026-12-14T09:00:00"));
    expect(booked).toHaveLength(20);
  });

  test("a timer started before the app was closed is still running when it opens again", async () => {
    const first = world();
    await first.store.start();
    await first.store.startTimer(null);

    // A new start of the app: same phone storage, six hours later.
    const again = new Store({ ...first.deps, now: () => at("2026-12-14T14:00:00") });
    await again.start();
    const view = todayView(again.get(), at("2026-12-14T14:00:00"));
    expect(view.running).toBe(true);
    expect(view.elapsedMs).toBe(6 * 3600_000);
  });

  test("stopping with no connection keeps the run on the phone and counts it at once (M2)", async () => {
    const { w, store } = world(lea({ dailyMinutes: 360, loggedMinutesToday: 0 }));
    await store.start();
    await store.startTimer("Dessin");
    w.online = false;
    w.now = at("2026-12-14T10:00:00");
    await store.stopTimer();

    expect(store.get().queue).toHaveLength(1);
    expect(JSON.parse(w.kept.get("lynxi.queue")!)).toHaveLength(1);
    expect(w.kept.has("lynxi.timer")).toBe(false);
    expect(store.get().offline).toBe(true);
    expect(todayView(store.get(), w.now).doneMinutes).toBe(120);
    expect(w.alarms[w.alarms.length - 1]).toEqual([]);
  });

  test("when the connection returns the waiting run is sent once, with the id made on the phone", async () => {
    const { w, store } = world(lea({ loggedMinutesToday: 0 }));
    await store.start();
    await store.startTimer(null);
    w.online = false;
    w.now = at("2026-12-14T10:00:00");
    await store.stopTimer();

    w.online = true;
    w.server = lea({ loggedMinutesToday: 120 });
    await store.refresh();
    await store.refresh();

    expect(w.sent).toHaveLength(1);
    expect(w.sent[0]![0]!.id).toBe("run-1");
    expect(store.get().queue).toEqual([]);
    expect(store.get().offline).toBe(false);
    expect(todayView(store.get(), w.now).doneMinutes).toBe(120);
  });

  test("a run the server refuses is shown to the parent, not lost in silence", async () => {
    const { w, store } = world();
    w.refuse = ["run-1"];
    await store.start();
    await store.startTimer(null);
    w.now = at("2026-12-14T09:00:00");
    await store.stopTimer();
    expect(store.get().refused).toEqual([{ id: "run-1", reason: "SessionOverlaps" }]);
  });

  test("the alarm is due from its minute until the timer is stopped (M3)", async () => {
    const { w, store } = world(lea({ dailyMinutes: 360, loggedMinutesToday: 0 }));
    await store.start();
    await store.startTimer(null);
    expect(todayView(store.get(), at("2026-12-14T13:59:59")).alarmDue).toBe(false);
    expect(todayView(store.get(), at("2026-12-14T14:00:00")).alarmDue).toBe(true);
    expect(todayView(store.get(), at("2026-12-14T16:00:00")).alarmDue).toBe(true);
    w.now = at("2026-12-14T16:00:00");
    await store.stopTimer();
    expect(todayView(store.get(), w.now).alarmDue).toBe(false);
  });

  test("what the phone remembers from yesterday does not count as today", async () => {
    const { w, store } = world(lea({ today: "2026-12-13", loggedMinutesToday: 360, dailyMinutes: 360 }));
    await store.start();
    w.online = false;
    expect(todayView(store.get(), at("2026-12-14T08:00:00")).savedMinutes).toBe(0);
  });

  test("no timer outside the patching phase (M1)", async () => {
    const { w, store } = world(lea({ phase: "Consolidation" }));
    await store.start();
    await store.startTimer(null);
    expect(store.get().timer).toBeNull();
    expect(w.reminders[w.reminders.length - 1]).toBeNull();
  });
});

describe("start-up", () => {
  test("with no connection the app shows what the phone remembers", async () => {
    const first = world();
    await first.store.start();
    first.w.online = false;
    const again = new Store(first.deps);
    await again.start();
    expect(again.get().stage).toBe("ready");
    expect(again.get().offline).toBe(true);
    expect(again.get().child?.firstName).toBe("Léa");
  });

  test("a parent with no child linked is asked for the invitation", async () => {
    const { store } = world(null);
    await store.start();
    expect(store.get().stage).toBe("invite");
  });

  test("the daily reminder is booked from the server's setting", async () => {
    const { w, store } = world(lea({ reminder: { enabled: true, atTime: "08:30:00" } }));
    await store.start();
    expect(w.reminders[w.reminders.length - 1]).toBe("08:30:00");
  });
});

describe("more than one family on a phone", () => {
  test("signing out stops the running timer and keeps its run; the next family sees none of it", async () => {
    const first = world(lea({ childId: "child-lea", firstName: "Léa" }));
    await first.store.start();
    await first.store.startTimer(null);
    first.w.online = false; // nothing can be sent before the sign-out
    first.w.now = at("2026-12-14T09:00:00");
    await first.store.signedOut();

    expect(first.w.kept.has("lynxi.timer")).toBe(false);
    expect(first.w.kept.has("lynxi.child")).toBe(false);
    expect(JSON.parse(first.w.kept.get("lynxi.queue")!)).toHaveLength(1);
    expect(first.w.alarms[first.w.alarms.length - 1]).toEqual([]);

    // Adam's father signs in on the same phone.
    first.w.online = true;
    first.w.server = lea({ childId: "child-adam", firstName: "Adam", loggedMinutesToday: 30 });
    const second = new Store(first.deps);
    await second.start();
    const view = todayView(second.get(), first.w.now);
    expect(second.get().child?.firstName).toBe("Adam");
    expect(view.running).toBe(false);
    expect(view.doneMinutes).toBe(30); // Léa's hour is not counted for Adam
    expect(first.w.sent).toEqual([]); // and is not sent under his sign-in
    expect(second.get().queue).toHaveLength(1); // it waits for Léa's family

    // Léa's mother signs in again: her run goes to the server.
    await second.signedOut();
    first.w.server = lea({ childId: "child-lea", firstName: "Léa" });
    const third = new Store(first.deps);
    await third.start();
    expect(first.w.sent).toHaveLength(1);
    expect(first.w.sent[0]![0]!.childId).toBe("child-lea");
    expect(third.get().queue).toEqual([]);
  });

  test("an answer that arrives after sign-out is thrown away", async () => {
    const { w, deps, store } = world();
    await store.start();
    let release = () => {};
    const slow = new Promise<void>((resolve) => (release = resolve));
    const child = deps.api.child;
    deps.api.child = async () => {
      await slow;
      return child();
    };
    const late = store.refresh();
    await store.signedOut();
    release();
    await late;
    expect(store.get().child).toBeNull();
    expect(w.kept.has("lynxi.child")).toBe(false);
  });
});

describe("the practice's day, wherever the phone is", () => {
  test("a phone abroad counts the server's day: saved time does not fall to zero (ADR 0005)", async () => {
    // 23:30 in Paris on the 14th is the 15th in Tokyo; the practice is in Tokyo, the phone's own clock says the 14th.
    const { store } = world(lea({ timeZone: "Asia/Tokyo", today: "2026-12-15", loggedMinutesToday: 200 }));
    await store.start();
    const view = todayView(store.get(), at("2026-12-14T23:30:00"));
    expect(view.today).toBe("2026-12-15");
    expect(view.fresh).toBe(true);
    expect(view.savedMinutes).toBe(200);
  });

  test("a run the server already lists is not counted a second time while it is still on the phone", async () => {
    const { w, deps, store } = world(lea({ loggedMinutesToday: 0 }));
    await store.start();
    await store.startTimer(null);
    // The server saves the run but its answer never arrives.
    deps.api.sync = async (_child, sessions) => {
      w.server = lea({ loggedMinutesToday: 60, sessionsToday: sessions.map((s) => ({ id: s.id, day: "2026-12-14", startedAt: s.startedAt, minutes: 60, activity: null })) });
      throw new ApiError(500, undefined, null);
    };
    w.now = at("2026-12-14T09:00:00");
    await store.stopTimer();
    expect(store.get().queue).toHaveLength(1);
    expect(todayView(store.get(), w.now).doneMinutes).toBe(60);
    expect(store.get().offline).toBe(true);
  });

  test("an alarm that is ringing keeps ringing when the app refreshes after midnight", async () => {
    const days = lea().last28Days.slice(1);
    const { w, store } = world(lea({ dailyMinutes: 360, loggedMinutesToday: 300 }));
    w.now = at("2026-12-14T22:00:00");
    await store.start();
    await store.startTimer(null);
    expect(todayView(store.get(), at("2026-12-14T23:00:00")).alarmDue).toBe(true);
    // Half past midnight: the server's "today" has moved on, and the 14th is now a line in the history.
    w.now = at("2026-12-15T00:30:00");
    w.server = lea({ today: "2026-12-15", loggedMinutesToday: 0, last28Days: [...days, { day: "2026-12-14", loggedMinutes: 300, prescribedMinutes: 360 }] });
    await store.refresh();
    const view = todayView(store.get(), w.now);
    expect(view.alarm).toEqual(at("2026-12-14T23:00:00"));
    expect(view.alarmDue).toBe(true);
  });

  test("a run stopped while a refresh is in the air is sent straight after, not left waiting", async () => {
    const { w, deps, store } = world(lea());
    await store.start();
    await store.startTimer(null);
    let release = () => {};
    const slow = new Promise<void>((resolve) => (release = resolve));
    const child = deps.api.child;
    let first = true;
    deps.api.child = async () => {
      if (first) {
        first = false;
        await slow;
      }
      return child();
    };
    const opening = store.refresh(); // the app comes to the front: nothing to send yet
    w.now = at("2026-12-14T09:00:00");
    const stopping = store.stopTimer();
    release();
    await Promise.all([opening, stopping]);
    expect(w.sent).toHaveLength(1);
    expect(store.get().queue).toEqual([]);
  });

  test("a waiting run can be removed before it is sent; one on the server is removed there", async () => {
    const { w, deps, store } = world(lea());
    const removed: string[] = [];
    deps.api.removeSession = async (_child, id) => void removed.push(id);
    await store.start();
    await store.startTimer(null);
    w.online = false;
    w.now = at("2026-12-14T09:00:00");
    await store.stopTimer();
    await store.removeSession("run-1");
    expect(store.get().queue).toEqual([]);
    expect(removed).toEqual([]);
    w.online = true;
    await store.removeSession("on-server");
    expect(removed).toEqual(["on-server"]);
  });
});
