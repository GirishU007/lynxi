// app/src/mocks/seed.js
// Deterministic demo data. All people, practices and records here are fictional.
// Dates are generated relative to "today" so the demo always looks current.
// Swap this file (and mocks/api.js) for real API calls later; the UI never reads it directly.
(function (root, factory) {
  if (typeof module === "object" && module.exports) module.exports = factory(require("../core/domain.js"));
  else root.LynxiSeed = factory(root.LynxiDomain);
})(typeof self !== "undefined" ? self : this, function (D) {
  "use strict";

  /** Small seeded random generator so the demo data is identical on every load. */
  function rng(seed) {
    var s = seed;
    return function () {
      s = (s * 1664525 + 1013904223) % 4294967296;
      return s / 4294967296;
    };
  }

  var ACTIVITIES = ["Drawing", "Puzzle", "Picture book", "Building blocks", "Colouring", "Outdoor play", "At school", "Cartoon"];
  var STICKERS = ["🦊", "🚀", "🌈", "🦄", "🐙", "🏴‍☠️", "🦖", "🍓", "⚽", "🎈", "🐢", "🌟", "🦋", "🚲", "🐳", "🍦", "🎨", "🦁", "🛸", "🐞"];

  /**
   * Builds timer sessions for one child between two day offsets (inclusive).
   * profile(dayOffset, rand) returns the share of the regime's daily time done that day (0 = nothing recorded).
   */
  function buildSessions(id, regime, fromOffset, toOffset, today, seed, profile) {
    var rand = rng(seed),
      out = [],
      n = 0,
      target = D.regimeMinutes(regime);
    for (var off = fromOffset; off <= toOffset; off++) {
      var share = profile(off, rand);
      if (share <= 0) continue;
      var total = Math.min(1440, Math.round((target * share) / 5) * 5);
      var first = total > 90 ? Math.round((total * (0.4 + rand() * 0.2)) / 5) * 5 : total;
      var mins = first < total ? [first, total - first] : [total];
      for (var p = 0; p < mins.length; p++) {
        out.push({
          id: id + "-" + regime + "-s" + ++n,
          date: D.addDays(today, off),
          startMin: p === 0 ? 7 * 60 + Math.round(rand() * 6) * 10 : 14 * 60 + Math.round(rand() * 9) * 10,
          minutes: mins[p],
          activity: ACTIVITIES[Math.floor(rand() * ACTIVITIES.length)],
        });
      }
    }
    return out;
  }

  /** Builds the full demo data set for the given day key (YYYY-MM-DD). */
  function build(today) {
    var d = function (n) {
      return D.addDays(today, n);
    };
    // A family that mostly reaches the daily time: some skipped days, some partial days, the rest complete.
    var good = function (skip, partial) {
      return function (off, r) {
        var x = r();
        if (x < skip) return 0;
        if (x < skip + partial) return 0.6 + r() * 0.3;
        return 1 + r() * 0.04;
      };
    };
    var visit = function (offset, control, by) {
      return { date: d(offset), control: control, by: by };
    };
    var V = "Dr Claire Vasseur",
      M = "Marion Delmas";

    var patients = [
      {
        id: "p-lea",
        firstName: "Léa",
        lastName: "Martin",
        dob: d(-365 * 5 - 140),
        guardian: { name: "Camille Martin", relation: "Mother" },
        amblyopicEye: "left",
        cause: "Anisometropic",
        glasses: true,
        clinicianId: "c-vasseur",
        firstVisitDate: d(-34),
        baseline: { lang: 2, tno: "240 arcsec" },
        prescription: { regime: "six-hours", startDate: d(-34), patchType: "Adhesive patch", note: "" },
        prescriptionHistory: [],
        consolidation: null,
        completedDate: null,
        pendingUpdate: null,
        visits: [visit(-34, "first", V), visit(-24, "d10", V), visit(-4, "m1", V)],
        sessions: buildSessions("p-lea", "six-hours", -34, -1, today, 11, function (off, r) {
          return off >= -4 ? 1.02 : good(0.04, 0.12)(off, r);
        }).concat([
          { id: "p-lea-today1", date: today, startMin: 7 * 60 + 40, minutes: 180, activity: "At school" },
          { id: "p-lea-today2", date: today, startMin: 13 * 60 + 30, minutes: 120, activity: "Drawing" },
        ]),
        dayReports: [{ date: d(-17), reason: "ill", note: "Fever, stayed in bed." }],
        acuity: [
          { date: d(-34), eye: "left", value: "4/10", test: "Symbols" },
          { date: d(-34), eye: "right", value: "10/10", test: "Symbols" },
          { date: d(-24), eye: "left", value: "5/10", test: "Symbols" },
          { date: d(-4), eye: "left", value: "6/10", test: "Symbols" },
        ],
        notes: [{ date: d(-4), author: V, text: "Good progress at 1 month, family well organised. Keep 6 h a day." }],
        rewards: { treat: "Choose the bedtime story", stickers: STICKERS.slice(0, 9), openedToday: false, bonusToday: false },
        reminders: { enabled: true, time: "07:30" },
      },
      {
        id: "p-noah",
        firstName: "Noah",
        lastName: "Bernard",
        dob: d(-365 * 4 - 60),
        guardian: { name: "Thomas Bernard", relation: "Father" },
        amblyopicEye: "right",
        cause: "Strabismic",
        glasses: true,
        clinicianId: "c-delmas",
        firstVisitDate: d(-48),
        baseline: { lang: 0, tno: "Not achieved" },
        prescription: { regime: "school-hours", startDate: d(-48), patchType: "Adhesive patch", note: "" },
        prescriptionHistory: [],
        consolidation: null,
        completedDate: null,
        pendingUpdate: null,
        visits: [visit(-48, "first", M), visit(-38, "d10", M), visit(-18, "m1", M)],
        sessions: buildSessions("p-noah", "school-hours", -48, -1, today, 23, function (off, r) {
          var base = off < -21 ? 0.75 : off < -10 ? 0.5 : 0.28;
          return r() < 0.15 ? 0 : base + r() * 0.2;
        }),
        dayReports: [
          { date: d(-6), reason: "refused", note: "Takes the patch off at nursery after an hour." },
          { date: d(-2), reason: "refused", note: "Cried, we stopped." },
        ],
        acuity: [
          { date: d(-48), eye: "right", value: "2/10", test: "Symbols" },
          { date: d(-48), eye: "left", value: "9/10", test: "Symbols" },
          { date: d(-38), eye: "right", value: "2/10", test: "Symbols" },
          { date: d(-18), eye: "right", value: "3/10", test: "Symbols" },
        ],
        notes: [],
        rewards: { treat: "Ten minutes of football in the garden", stickers: STICKERS.slice(3, 7), openedToday: false, bonusToday: false },
        reminders: { enabled: true, time: "07:30" },
      },
      {
        id: "p-ines",
        firstName: "Inès",
        lastName: "Roux",
        dob: d(-365 * 6 - 20),
        guardian: { name: "Sofia Roux", relation: "Mother" },
        amblyopicEye: "left",
        cause: "Mixed",
        glasses: true,
        clinicianId: "c-delmas",
        firstVisitDate: d(-20),
        baseline: { lang: 1, tno: "Not achieved" },
        prescription: { regime: "six-hours", startDate: d(-20), patchType: "Adhesive patch", note: "" },
        prescriptionHistory: [],
        consolidation: null,
        completedDate: null,
        pendingUpdate: null,
        visits: [visit(-20, "first", M), visit(-10, "d10", M)],
        sessions: buildSessions("p-ines", "six-hours", -20, -1, today, 37, function (off, r) {
          return off >= -2 ? 0.55 + r() * 0.1 : good(0.04, 0.1)(off, r);
        }),
        dayReports: [{ date: d(-2), reason: "skin", note: "Red skin around the eye after removing the patch." }],
        acuity: [
          { date: d(-20), eye: "left", value: "3/10", test: "Letters" },
          { date: d(-10), eye: "left", value: "4/10", test: "Letters" },
        ],
        notes: [{ date: d(-10), author: M, text: "Gain of one line at 10 days. Continue 6 h a day." }],
        rewards: { treat: "Extra bedtime song", stickers: STICKERS.slice(0, 14), openedToday: false, bonusToday: false },
        reminders: { enabled: true, time: "17:00" },
      },
      {
        id: "p-gabriel",
        firstName: "Gabriel",
        lastName: "Petit",
        dob: d(-365 * 3 - 200),
        guardian: { name: "Julie Petit", relation: "Mother" },
        amblyopicEye: "right",
        cause: "Strabismic",
        glasses: false,
        clinicianId: "c-vasseur",
        firstVisitDate: d(-38),
        baseline: { lang: null, tno: "Not testable at this age" },
        prescription: { regime: "all-day", startDate: d(-38), patchType: "Adhesive patch", note: "" },
        prescriptionHistory: [],
        consolidation: null,
        completedDate: null,
        pendingUpdate: null,
        visits: [visit(-38, "first", V), visit(-28, "d10", V)],
        sessions: buildSessions("p-gabriel", "all-day", -38, -6, today, 41, good(0.08, 0.15)),
        dayReports: [],
        acuity: [
          { date: d(-38), eye: "right", value: "Not measurable", test: "Preferential looking" },
          { date: d(-28), eye: "right", value: "Not measurable", test: "Preferential looking" },
        ],
        notes: [],
        rewards: { treat: "A turn on the scooter", stickers: STICKERS.slice(5, 9), openedToday: false, bonusToday: false },
        reminders: { enabled: false, time: "08:00" },
      },
      {
        id: "p-jade",
        firstName: "Jade",
        lastName: "Moreau",
        dob: d(-365 * 7 - 90),
        guardian: { name: "Nicolas Moreau", relation: "Father" },
        amblyopicEye: "left",
        cause: "Anisometropic",
        glasses: true,
        clinicianId: "c-vasseur",
        firstVisitDate: d(-120),
        baseline: { lang: 2, tno: "480 arcsec" },
        prescription: { regime: "six-hours", startDate: d(-120), patchType: "Cloth patch on glasses", note: "" },
        prescriptionHistory: [],
        consolidation: { filter: "ryser", startDate: d(-29), by: V },
        completedDate: null,
        pendingUpdate: null,
        visits: [visit(-120, "first", V), visit(-110, "d10", V), visit(-90, "m1", V), visit(-59, "m2", V), visit(-29, "m3", V)],
        sessions: buildSessions("p-jade", "six-hours", -120, -30, today, 53, good(0.03, 0.08)),
        dayReports: [],
        acuity: [
          { date: d(-120), eye: "left", value: "5/10", test: "Letters" },
          { date: d(-110), eye: "left", value: "6/10", test: "Letters" },
          { date: d(-90), eye: "left", value: "7/10", test: "Letters" },
          { date: d(-59), eye: "left", value: "8/10", test: "Letters" },
          { date: d(-29), eye: "left", value: "9/10", test: "Letters" },
        ],
        notes: [{ date: d(-29), author: V, text: "9/10 at 3 months. Patch stopped, Ryser filter on the right lens for consolidation." }],
        rewards: { treat: "Pick the film on Saturday", stickers: STICKERS.slice(0, 18), openedToday: false, bonusToday: false },
        reminders: { enabled: false, time: "18:00" },
      },
      {
        id: "p-louis",
        firstName: "Louis",
        lastName: "Fournier",
        dob: d(-365 * 5 - 300),
        guardian: { name: "Élodie Fournier", relation: "Mother" },
        amblyopicEye: "right",
        cause: "Anisometropic",
        glasses: true,
        clinicianId: "c-delmas",
        firstVisitDate: d(-75),
        baseline: { lang: 3, tno: "120 arcsec" },
        prescription: { regime: "school-hours", startDate: d(-75), patchType: "Adhesive patch", note: "" },
        prescriptionHistory: [],
        consolidation: null,
        completedDate: null,
        pendingUpdate: null,
        visits: [visit(-75, "first", M), visit(-65, "d10", M), visit(-45, "m1", M), visit(-14, "m2", M)],
        sessions: buildSessions("p-louis", "school-hours", -75, -1, today, 67, good(0.03, 0.1)),
        dayReports: [],
        acuity: [
          { date: d(-75), eye: "right", value: "5/10", test: "Symbols" },
          { date: d(-65), eye: "right", value: "6/10", test: "Symbols" },
          { date: d(-45), eye: "right", value: "7/10", test: "Symbols" },
          { date: d(-14), eye: "right", value: "8/10", test: "Symbols" },
        ],
        notes: [],
        rewards: { treat: "Bake a cake together", stickers: STICKERS.slice(0, 16), openedToday: false, bonusToday: false },
        reminders: { enabled: true, time: "08:00" },
      },
      {
        id: "p-chloe",
        firstName: "Chloé",
        lastName: "Girard",
        dob: d(-365 * 4 - 250),
        guardian: { name: "Amandine Girard", relation: "Mother" },
        amblyopicEye: "left",
        cause: "Strabismic",
        glasses: true,
        clinicianId: "c-vasseur",
        firstVisitDate: d(-4),
        baseline: { lang: 0, tno: "Not achieved" },
        prescription: { regime: "day-and-night", startDate: d(-4), patchType: "Adhesive patch", note: "Change the patch morning and evening." },
        prescriptionHistory: [],
        consolidation: null,
        completedDate: null,
        pendingUpdate: null,
        visits: [visit(-4, "first", V)],
        sessions: buildSessions("p-chloe", "day-and-night", -4, -1, today, 71, function (off, r) {
          return 0.8 + r() * 0.18;
        }),
        dayReports: [],
        acuity: [{ date: d(-4), eye: "left", value: "1/10", test: "Symbols" }],
        notes: [],
        rewards: { treat: "Sticker on the fridge chart", stickers: STICKERS.slice(0, 2), openedToday: false, bonusToday: false },
        reminders: { enabled: true, time: "09:00" },
      },
      {
        id: "p-adam",
        firstName: "Adam",
        lastName: "Lefèvre",
        dob: d(-365 * 6 - 180),
        guardian: { name: "Karim Lefèvre", relation: "Father" },
        amblyopicEye: "right",
        cause: "Mixed",
        glasses: true,
        clinicianId: "c-vasseur",
        firstVisitDate: d(-65),
        baseline: { lang: 1, tno: "Not achieved" },
        prescription: { regime: "all-day", startDate: d(-4), patchType: "Adhesive patch", note: "" },
        prescriptionHistory: [{ regime: "six-hours", startDate: d(-65), endDate: d(-4) }],
        consolidation: null,
        completedDate: null,
        pendingUpdate: { sentDate: d(-4), acknowledged: false, regime: "all-day", by: V, message: "Vision has stopped improving, so we are moving from 6 hours to all day." },
        visits: [visit(-65, "first", V), visit(-55, "d10", V), visit(-35, "m1", V), visit(-4, "m2", V)],
        sessions: buildSessions("p-adam", "six-hours", -65, -5, today, 83, good(0.1, 0.25)).concat(
          buildSessions("p-adam", "all-day", -4, -1, today, 89, function (off, r) {
            return 0.5 + r() * 0.06;
          })
        ),
        dayReports: [],
        acuity: [
          { date: d(-65), eye: "right", value: "4/10", test: "Letters" },
          { date: d(-55), eye: "right", value: "4/10", test: "Letters" },
          { date: d(-35), eye: "right", value: "5/10", test: "Letters" },
          { date: d(-4), eye: "right", value: "5/10", test: "Letters" },
        ],
        notes: [{ date: d(-4), author: V, text: "Plateau at 5/10 at 2 months. Moved to all day; check the family has seen the change." }],
        rewards: { treat: "Card game with Dad", stickers: STICKERS.slice(0, 11), openedToday: false, bonusToday: false },
        reminders: { enabled: true, time: "08:00" },
      },
    ];

    return {
      today: today,
      practice: { id: "pr-arceaux", name: "Cabinet d'ophtalmologie des Arceaux", city: "Montpellier" },
      clinicians: [
        { id: "c-vasseur", name: V, role: "Ophthalmologist" },
        { id: "c-delmas", name: M, role: "Orthoptist" },
      ],
      currentClinicianId: "c-vasseur",
      parentPatientId: "p-lea",
      patients: patients,
      activities: ACTIVITIES,
      stickers: STICKERS,
    };
  }

  return { build: build };
});
