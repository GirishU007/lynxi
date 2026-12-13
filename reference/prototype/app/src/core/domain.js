// app/src/core/domain.js
// Pure domain rules for Lynxi. No DOM, no storage, no network.
// Loaded as a classic script in the browser (window.LynxiDomain) and via require() in tests.
// Each rule is marked SME (confirmed by Chrysanthi, 24 Nov 2026) or ASSUMPTION (still to confirm).
// The same enums and rules are mirrored in backend-contracts/ for the .NET API.
(function (root, factory) {
  if (typeof module === "object" && module.exports) module.exports = factory();
  else root.LynxiDomain = factory();
})(typeof self !== "undefined" ? self : this, function () {
  "use strict";

  /** SME: a prescription is one of four regimes, not a free number of hours. */
  var REGIMES = {
    "six-hours": { label: "6 hours a day", short: "6 h / day", minutes: 360 }, // SME
    "school-hours": { label: "School hours (8 h)", short: "School hours, 8 h", minutes: 480 }, // SME
    "all-day": { label: "All day, off at night", short: "All day", minutes: 720 }, // SME regime; ASSUMPTION: counted as 12 waking hours
    "day-and-night": { label: "Day and night", short: "Day and night", minutes: 1440 }, // SME regime; counted as 24 hours
  };

  /** SME: control visits after the first visit, each with a visual acuity test. */
  var CONTROLS = [
    { code: "d10", label: "10 days", days: 10 },
    { code: "m1", label: "1 month", days: 30 },
    { code: "m2", label: "2 months", days: 61 },
    { code: "m3", label: "3 months", days: 91 },
  ];

  /** SME: consolidation uses a filter on the glasses in place of the patch. */
  var FILTERS = { ryser: "Ryser filter", "press-on": "Press-On filter" };

  /** SME (answer to Q3): game tiers follow the child's baseline acuity in the amblyopic eye. Content not yet defined. */
  var GAME_TIERS = [
    { code: "A", label: "1 to 2/10", min: 1, max: 2 },
    { code: "B", label: "3 to 5/10", min: 3, max: 5 },
    { code: "C", label: "6/10 and more", min: 6, max: 10 },
  ];

  /** Thresholds. Change here, nowhere else. */
  var RULES = {
    adherenceWindowDays: 5, // SME (Q14): adherence is judged over 5 days
    lowAdherencePct: 50, // ASSUMPTION: below this over the window = needs attention
    onTrackPct: 80, // ASSUMPTION: at or above this over the window = on track
    noLogDays: 3, // ASSUMPTION: this many full days without any session = needs attention
    overTimeMinutes: 60, // ASSUMPTION: patched this long past the end-of-time alarm on any day in the window raises a flag
    unacknowledgedDays: 3, // ASSUMPTION: a regime change not confirmed by the family after this many days raises a flag
    controlOverdueDays: 7, // ASSUMPTION: a control visit not recorded this many days after its due date raises a flag
    maxSessionMinutes: 1440, // a single session cannot exceed 24 hours
  };

  /** Formats a Date as a local YYYY-MM-DD key. */
  function dateKey(d) {
    var m = d.getMonth() + 1,
      day = d.getDate();
    return d.getFullYear() + "-" + (m < 10 ? "0" : "") + m + "-" + (day < 10 ? "0" : "") + day;
  }

  /** Parses a YYYY-MM-DD key into a local Date at noon (avoids daylight-saving edge cases). */
  function parseKey(key) {
    var p = key.split("-");
    return new Date(+p[0], +p[1] - 1, +p[2], 12, 0, 0);
  }

  /** Returns the key n days after (or before, if negative) the given key. */
  function addDays(key, n) {
    var d = parseKey(key);
    d.setDate(d.getDate() + n);
    return dateKey(d);
  }

  /** Whole days from key a to key b (positive when b is later). */
  function daysBetween(a, b) {
    return Math.round((parseKey(b) - parseKey(a)) / 86400000);
  }

  /** Formats a key as "24 Nov 2026" (house style). */
  function formatDate(key) {
    var M = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
    var d = parseKey(key);
    return d.getDate() + " " + M[d.getMonth()] + " " + d.getFullYear();
  }

  /** Age in completed years on the given day. */
  function ageYears(dobKey, todayKey) {
    var b = parseKey(dobKey),
      t = parseKey(todayKey);
    var age = t.getFullYear() - b.getFullYear();
    if (t.getMonth() < b.getMonth() || (t.getMonth() === b.getMonth() && t.getDate() < b.getDate())) age--;
    return age;
  }

  /** Formats minutes as "1 h 45" or "45 min". */
  function formatMinutes(min) {
    min = Math.round(min);
    if (min < 60) return min + " min";
    var h = Math.floor(min / 60),
      m = min % 60;
    return h + " h" + (m ? " " + (m < 10 ? "0" : "") + m : "");
  }

  /** Daily target in minutes for a regime code. Throws on an unknown regime. */
  function regimeMinutes(code) {
    if (!REGIMES[code]) throw new Error("Unknown regime: " + code);
    return REGIMES[code].minutes;
  }

  /** Minutes prescribed for a day. Zero outside the patching phase (before the first visit, or from the start of consolidation). */
  function prescribedMinutes(patient, key) {
    if (patient.consolidation && key >= patient.consolidation.startDate) return 0;
    var rx = patient.prescription;
    if (rx && key >= rx.startDate) return regimeMinutes(rx.regime);
    var hist = patient.prescriptionHistory || [];
    for (var i = hist.length - 1; i >= 0; i--) if (key >= hist[i].startDate && key < hist[i].endDate) return regimeMinutes(hist[i].regime);
    return 0;
  }

  /** Minutes logged for a day across all sessions. SME (Q1): split sessions count in full. */
  function loggedMinutes(patient, key) {
    var total = 0;
    for (var i = 0; i < patient.sessions.length; i++) if (patient.sessions[i].date === key) total += patient.sessions[i].minutes;
    return total;
  }

  /** Day adherence as a whole percentage, capped at 100. Returns null when nothing is prescribed. */
  function dayAdherencePct(patient, key) {
    var rx = prescribedMinutes(patient, key);
    if (!rx) return null;
    return Math.round((Math.min(loggedMinutes(patient, key), rx) / rx) * 100);
  }

  /** True when the day's logged time reaches the prescribed time. This is also when the timer alarm fires. */
  function goalMet(patient, key) {
    var rx = prescribedMinutes(patient, key);
    return rx > 0 && loggedMinutes(patient, key) >= rx;
  }

  /**
   * Adherence over the last n completed days (today excluded, because it is still in progress).
   * Each day is capped at its prescribed minutes so one long day cannot hide a missed day.
   * Returns null when nothing was prescribed in the window.
   */
  function windowAdherencePct(patient, todayKey, n) {
    var logged = 0,
      rx = 0;
    for (var i = 1; i <= n; i++) {
      var k = addDays(todayKey, -i),
        p = prescribedMinutes(patient, k);
      rx += p;
      logged += Math.min(loggedMinutes(patient, k), p);
    }
    return rx ? Math.round((logged / rx) * 100) : null;
  }

  /** Adherence over the clinical window (SME: 5 days). */
  function adherencePct(patient, todayKey) {
    return windowAdherencePct(patient, todayKey, RULES.adherenceWindowDays);
  }

  /** Consecutive goal-met days ending yesterday, plus today if today's goal is already met. */
  function streak(patient, todayKey) {
    var n = goalMet(patient, todayKey) ? 1 : 0;
    for (var i = 1; i < 400; i++) {
      if (goalMet(patient, addDays(todayKey, -i))) n++;
      else break;
    }
    return n;
  }

  /** Key of the most recent day with a session, or null. */
  function lastLogDate(patient) {
    var last = null;
    for (var i = 0; i < patient.sessions.length; i++) if (!last || patient.sessions[i].date > last) last = patient.sessions[i].date;
    return last;
  }

  /** Treatment phase: "patching", "consolidation" or "completed". */
  function phase(patient) {
    if (patient.completedDate) return "completed";
    return patient.consolidation ? "consolidation" : "patching";
  }

  /**
   * The control schedule for a child: one entry per planned control with its due date and state.
   * State is "done" (a visit is recorded for it), "overdue", "due" (within 3 days either side) or "upcoming".
   */
  function controls(patient, todayKey) {
    return CONTROLS.map(function (c) {
      var due = addDays(patient.firstVisitDate, c.days),
        done = null;
      for (var i = 0; i < patient.visits.length; i++) if (patient.visits[i].control === c.code) done = patient.visits[i];
      var late = daysBetween(due, todayKey);
      return { code: c.code, label: c.label, dueDate: due, visit: done, state: done ? "done" : late > 3 ? "overdue" : late >= -3 ? "due" : "upcoming" };
    });
  }

  /** The next control that is not yet done, or null when all four are recorded. */
  function nextControl(patient, todayKey) {
    var list = controls(patient, todayKey);
    for (var i = 0; i < list.length; i++) if (!list[i].visit) return list[i];
    return null;
  }

  /** Game tier (A, B or C) from the baseline acuity of the amblyopic eye, or null if it cannot be read as tenths. */
  function gameTier(patient) {
    var base = null;
    for (var i = 0; i < patient.acuity.length; i++) {
      var a = patient.acuity[i];
      if (a.eye === patient.amblyopicEye && (!base || a.date < base.date)) base = a;
    }
    var m = base && /^(\d+)\/10$/.exec(base.value);
    if (!m) return null;
    for (var j = 0; j < GAME_TIERS.length; j++) if (+m[1] >= GAME_TIERS[j].min && +m[1] <= GAME_TIERS[j].max) return GAME_TIERS[j];
    return null;
  }

  /** Flags a clinician should see. Each flag has a code, a label and a severity ("high" or "medium"). */
  function flags(patient, todayKey) {
    var out = [],
      i,
      k;
    var ph = phase(patient);
    if (ph === "patching") {
      var daysOnRx = daysBetween(patient.firstVisitDate, todayKey);
      var last = lastLogDate(patient);
      var silent = last ? daysBetween(last, todayKey) - 1 : daysOnRx;
      if (daysOnRx >= RULES.noLogDays && silent >= RULES.noLogDays) out.push({ code: "no-logs", severity: "high", label: "No patching recorded for " + silent + " days" });
      var a = adherencePct(patient, todayKey);
      if (a !== null && daysOnRx >= RULES.adherenceWindowDays && a < RULES.lowAdherencePct && !out.length)
        out.push({ code: "low-adherence", severity: "high", label: RULES.adherenceWindowDays + "-day adherence " + a + "%" });
      for (i = 1; i <= RULES.adherenceWindowDays; i++) {
        k = addDays(todayKey, -i);
        var p = prescribedMinutes(patient, k);
        if (p && loggedMinutes(patient, k) >= p + RULES.overTimeMinutes) {
          out.push({ code: "over-time", severity: "medium", label: "Patch kept on " + formatMinutes(loggedMinutes(patient, k) - p) + " past the alarm (" + formatDate(k) + ")" });
          break;
        }
      }
      var pu = patient.pendingUpdate;
      if (pu && !pu.acknowledged && daysBetween(pu.sentDate, todayKey) >= RULES.unacknowledgedDays) out.push({ code: "unacknowledged", severity: "medium", label: "Regime change not yet seen by the family" });
    }
    var reports = patient.dayReports || [];
    for (i = reports.length - 1; i >= 0; i--) {
      if (reports[i].reason === "skin" && daysBetween(reports[i].date, todayKey) <= 7) {
        out.push({ code: "skin", severity: "medium", label: "Skin irritation reported (" + formatDate(reports[i].date) + ")" });
        break;
      }
    }
    if (ph !== "completed") {
      var list = controls(patient, todayKey);
      for (i = 0; i < list.length; i++) {
        if (!list[i].visit && daysBetween(list[i].dueDate, todayKey) >= RULES.controlOverdueDays) {
          out.push({ code: "control-overdue", severity: "medium", label: list[i].label + " control overdue (due " + formatDate(list[i].dueDate) + ")" });
          break;
        }
      }
    }
    return out;
  }

  /** Status for the patient list: "attention", "watch", "on-track", "new", "consolidation" or "completed". */
  function status(patient, todayKey) {
    var ph = phase(patient);
    if (ph === "completed") return "completed";
    var f = flags(patient, todayKey);
    for (var i = 0; i < f.length; i++) if (f[i].severity === "high") return "attention";
    if (ph === "consolidation") return f.length ? "watch" : "consolidation";
    if (f.length) return "watch";
    if (daysBetween(patient.firstVisitDate, todayKey) < RULES.adherenceWindowDays) return "new";
    var a = adherencePct(patient, todayKey);
    if (a !== null && a < RULES.onTrackPct) return "watch";
    return "on-track";
  }

  /** Validates a timer session before saving. Returns an error message or null. */
  function validateSession(minutes) {
    if (!(minutes > 0) || Math.round(minutes) !== minutes) return "A session must be a whole number of minutes above zero.";
    if (minutes > RULES.maxSessionMinutes) return "A single session cannot be longer than 24 hours.";
    return null;
  }

  /** Validates a regime change. Returns an error message or null. */
  function validateRegimeChange(patient, regime) {
    if (!REGIMES[regime]) return "Choose one of the four patching regimes.";
    if (phase(patient) !== "patching") return "The regime can only be changed during the patching phase.";
    if (patient.prescription.regime === regime) return "This is already the current regime.";
    return null;
  }

  /** Validates the move to consolidation. Returns an error message or null. */
  function validateConsolidation(patient, filter) {
    if (phase(patient) !== "patching") return "Consolidation can only start from the patching phase.";
    if (!FILTERS[filter]) return "Choose a Ryser or a Press-On filter.";
    return null;
  }

  /** Validates the end of treatment. SME: a final control with visual acuity closes the course. */
  function validateCompletion(patient) {
    if (phase(patient) !== "consolidation") return "Treatment can only be completed from the consolidation phase.";
    for (var i = 0; i < patient.visits.length; i++) if (patient.visits[i].control === "final") return null;
    return "Record the final control with visual acuity first.";
  }

  return {
    REGIMES: REGIMES,
    CONTROLS: CONTROLS,
    FILTERS: FILTERS,
    GAME_TIERS: GAME_TIERS,
    RULES: RULES,
    dateKey: dateKey,
    parseKey: parseKey,
    addDays: addDays,
    daysBetween: daysBetween,
    formatDate: formatDate,
    ageYears: ageYears,
    formatMinutes: formatMinutes,
    regimeMinutes: regimeMinutes,
    prescribedMinutes: prescribedMinutes,
    loggedMinutes: loggedMinutes,
    dayAdherencePct: dayAdherencePct,
    goalMet: goalMet,
    windowAdherencePct: windowAdherencePct,
    adherencePct: adherencePct,
    streak: streak,
    lastLogDate: lastLogDate,
    phase: phase,
    controls: controls,
    nextControl: nextControl,
    gameTier: gameTier,
    flags: flags,
    status: status,
    validateSession: validateSession,
    validateRegimeChange: validateRegimeChange,
    validateConsolidation: validateConsolidation,
    validateCompletion: validateCompletion,
  };
});
