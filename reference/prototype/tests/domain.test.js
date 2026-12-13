// tests/domain.test.js
// Checks the domain rules and the demo data. Run with `npm test`.
const test = require("node:test");
const assert = require("node:assert/strict");
const D = require("../app/src/core/domain.js");
const Seed = require("../app/src/mocks/seed.js");

const TODAY = "2026-11-24";
const child = (regime, sessions, extra) =>
  Object.assign(
    { firstVisitDate: "2026-10-01", prescription: { regime, startDate: "2026-10-01" }, prescriptionHistory: [], consolidation: null, completedDate: null, sessions, dayReports: [], pendingUpdate: null, visits: [{ date: "2026-10-01", control: "first" }, { date: "2026-10-11", control: "d10" }, { date: "2026-10-31", control: "m1" }], acuity: [], amblyopicEye: "left" },
    extra
  );
const s = (date, minutes) => ({ date, minutes });
const days = (n, minutes) => Array.from({ length: n }, (_, i) => s(D.addDays(TODAY, -(i + 1)), minutes));

test("dates and formats follow the house style", () => {
  assert.equal(D.addDays("2026-11-23", -23), "2026-10-31");
  assert.equal(D.daysBetween("2026-10-31", "2026-11-23"), 23);
  assert.equal(D.formatDate("2026-11-03"), "3 Nov 2026");
  assert.equal(D.formatMinutes(105), "1 h 45");
});

test("SME: the four regimes and their daily time", () => {
  assert.deepEqual(Object.keys(D.REGIMES), ["six-hours", "school-hours", "all-day", "day-and-night"]);
  assert.equal(D.regimeMinutes("six-hours"), 360);
  assert.equal(D.regimeMinutes("school-hours"), 480);
  assert.equal(D.regimeMinutes("all-day"), 720);
  assert.equal(D.regimeMinutes("day-and-night"), 1440);
  assert.throws(() => D.regimeMinutes("two-hours"));
});

test("SME Q1: split sessions add up; a day is capped at 100%", () => {
  const p = child("six-hours", [s(TODAY, 180), s(TODAY, 120), s("2026-11-23", 700)]);
  assert.equal(D.loggedMinutes(p, TODAY), 300);
  assert.equal(D.dayAdherencePct(p, TODAY), 83);
  assert.equal(D.goalMet(p, TODAY), false);
  assert.equal(D.dayAdherencePct(p, "2026-11-23"), 100);
});

test("SME Q14: adherence is judged over 5 completed days, today excluded", () => {
  const p = child("six-hours", [s(TODAY, 360), ...days(5, 180), s(D.addDays(TODAY, -6), 0.0001)]);
  assert.equal(D.RULES.adherenceWindowDays, 5);
  assert.equal(D.adherencePct(p, TODAY), 50);
  const one = child("six-hours", [s(D.addDays(TODAY, -1), 1440)]);
  assert.equal(D.adherencePct(one, TODAY), 20, "one long day cannot make up for four missed days");
});

test("flags: silence, low adherence, kept on past the alarm, skin, unseen change, overdue control", () => {
  const codes = (p) => D.flags(p, TODAY).map((f) => f.code);
  assert.deepEqual(codes(child("six-hours", [s(D.addDays(TODAY, -5), 360)])), ["no-logs"]);
  assert.deepEqual(codes(child("six-hours", days(5, 120))), ["low-adherence"]);
  assert.deepEqual(codes(child("six-hours", days(5, 360))), []);
  assert.deepEqual(codes(child("six-hours", [...days(4, 360), s(D.addDays(TODAY, -5), 420)])), ["over-time"]);
  assert.deepEqual(codes(child("six-hours", [...days(4, 360), s(D.addDays(TODAY, -5), 400)])), [], "under an hour past the alarm is not flagged");
  assert.deepEqual(codes(child("six-hours", days(5, 360), { dayReports: [{ date: "2026-11-21", reason: "skin" }] })), ["skin"]);
  assert.deepEqual(codes(child("six-hours", days(5, 360), { pendingUpdate: { sentDate: "2026-11-20", acknowledged: false } })), ["unacknowledged"]);
  assert.deepEqual(codes(child("six-hours", days(5, 360), { visits: [{ date: "2026-10-01", control: "first" }, { date: "2026-10-11", control: "d10" }] })), ["control-overdue"]);
});

test("SME: controls fall 10 days, 1, 2 and 3 months after the first visit", () => {
  const p = child("six-hours", []);
  const c = D.controls(p, TODAY);
  assert.deepEqual(c.map((x) => x.dueDate), ["2026-10-11", "2026-10-31", "2026-12-01", "2026-12-31"]);
  assert.deepEqual(c.map((x) => x.state), ["done", "done", "upcoming", "upcoming"]);
  assert.equal(D.nextControl(p, TODAY).code, "m2");
});

test("SME: lifecycle is patching, then consolidation with a filter, then a final control", () => {
  const p = child("six-hours", days(5, 360));
  assert.equal(D.phase(p), "patching");
  assert.ok(D.validateCompletion(p), "cannot complete from patching");
  assert.ok(D.validateConsolidation(p, "glue"), "only Ryser or Press-On");
  assert.equal(D.validateConsolidation(p, "ryser"), null);
  p.consolidation = { filter: "ryser", startDate: TODAY };
  assert.equal(D.phase(p), "consolidation");
  assert.equal(D.prescribedMinutes(p, TODAY), 0, "nothing to time in consolidation");
  assert.equal(D.prescribedMinutes(p, D.addDays(TODAY, -1)), 360, "earlier days keep their regime");
  assert.ok(D.validateRegimeChange(p, "all-day"), "no regime change after patching");
  assert.ok(D.validateCompletion(p), "needs the final control first");
  p.visits.push({ date: TODAY, control: "final" });
  assert.equal(D.validateCompletion(p), null);
  p.completedDate = TODAY;
  assert.equal(D.status(p, TODAY), "completed");
});

test("regime history scores earlier days against the regime in force then", () => {
  const p = child("all-day", [], { prescription: { regime: "all-day", startDate: "2026-11-20" }, prescriptionHistory: [{ regime: "six-hours", startDate: "2026-10-01", endDate: "2026-11-20" }] });
  assert.equal(D.prescribedMinutes(p, "2026-11-19"), 360);
  assert.equal(D.prescribedMinutes(p, "2026-11-20"), 720);
  assert.equal(D.prescribedMinutes(p, "2026-09-01"), 0);
  assert.ok(D.validateRegimeChange(p, "all-day"), "same regime is rejected");
  assert.equal(D.validateRegimeChange(p, "day-and-night"), null);
});

test("SME Q3: game tier comes from the baseline acuity of the amblyopic eye", () => {
  const tier = (v) => (D.gameTier(child("six-hours", [], { acuity: [{ date: "2026-10-01", eye: "left", value: v }, { date: "2026-11-01", eye: "left", value: "9/10" }] })) || {}).code;
  assert.equal(tier("1/10"), "A");
  assert.equal(tier("2/10"), "A");
  assert.equal(tier("3/10"), "B");
  assert.equal(tier("5/10"), "B");
  assert.equal(tier("6/10"), "C");
  assert.equal(tier("Not measurable"), undefined);
});

test("session validation: whole minutes, at most 24 hours", () => {
  assert.equal(D.validateSession(30), null);
  assert.equal(D.validateSession(1440), null);
  assert.ok(D.validateSession(0));
  assert.ok(D.validateSession(12.5));
  assert.ok(D.validateSession(1441));
});

test("demo data tells the intended stories", () => {
  const db = Seed.build(TODAY);
  const status = Object.fromEntries(db.patients.map((p) => [p.firstName, D.status(p, TODAY)]));
  assert.deepEqual(status, { Léa: "on-track", Noah: "attention", Inès: "watch", Gabriel: "attention", Jade: "consolidation", Louis: "on-track", Chloé: "new", Adam: "watch" });
  const lea = db.patients[0];
  assert.equal(D.prescribedMinutes(lea, TODAY) - D.loggedMinutes(lea, TODAY), 60, "Léa starts the demo one hour from the alarm");
  for (const p of db.patients) {
    assert.equal(new Set(p.sessions.map((x) => x.id)).size, p.sessions.length, "session ids are unique");
    for (const x of p.sessions) assert.equal(D.validateSession(x.minutes), null);
    for (const v of p.visits) assert.ok(p.acuity.some((a) => a.date === v.date && a.eye === p.amblyopicEye), p.firstName + ": every visit records acuity for the amblyopic eye");
    for (const day of new Set(p.sessions.map((x) => x.date))) assert.ok(D.loggedMinutes(p, day) <= 1440, "no day exceeds 24 hours");
  }
});
