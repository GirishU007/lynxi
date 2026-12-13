// app/src/mocks/api.js
// In-memory stand-in for the future .NET API. The UI talks only to this object.
// Each function names the endpoint it will become; see docs/02-technical-architecture.md, section 4.
(function (root) {
  "use strict";
  var D = root.LynxiDomain;
  var db = null;
  var listeners = [];
  var seq = 0;

  /** Local "today" key; the demo always runs on the real current date. */
  function todayKey() {
    return D.dateKey(new Date());
  }

  function emit() {
    for (var i = 0; i < listeners.length; i++) listeners[i]();
  }

  function patient(id) {
    for (var i = 0; i < db.patients.length; i++) if (db.patients[i].id === id) return db.patients[i];
    throw new Error("Unknown patient: " + id);
  }

  function fail(msg) {
    if (msg) throw new Error(msg);
  }

  var Api = {
    /** Loads (or reloads) the fictional demo data. */
    reset: function () {
      db = root.LynxiSeed.build(todayKey());
      emit();
    },
    /** Registers a callback fired after every change. */
    subscribe: function (fn) {
      listeners.push(fn);
    },
    today: function () {
      return db.today;
    },
    practice: function () {
      return db.practice;
    },
    clinicians: function () {
      return db.clinicians;
    },
    clinician: function (id) {
      for (var i = 0; i < db.clinicians.length; i++) if (db.clinicians[i].id === id) return db.clinicians[i];
      return null;
    },
    currentClinician: function () {
      return Api.clinician(db.currentClinicianId);
    },
    /** GET /api/children */
    patients: function () {
      return db.patients;
    },
    /** GET /api/children/{id} */
    patient: patient,
    parentPatient: function () {
      return patient(db.parentPatientId);
    },
    activities: function () {
      return db.activities;
    },

    /** POST /api/children/{id}/sessions — SME (Q5): timer sessions only; there is no way to add time by hand. */
    logTimerSession: function (patientId, minutes, activity) {
      var p = patient(patientId);
      fail(D.phase(p) !== "patching" ? "Patch time can only be recorded during the patching phase." : null);
      fail(D.validateSession(minutes));
      var now = new Date();
      p.sessions.push({ id: patientId + "-n" + ++seq, date: db.today, startMin: now.getHours() * 60 + now.getMinutes(), minutes: minutes, activity: activity || "" });
      emit();
    },
    /** DELETE /api/children/{id}/sessions/{sessionId} — today's sessions only. */
    deleteSession: function (patientId, sessionId) {
      var p = patient(patientId);
      p.sessions = p.sessions.filter(function (s) {
        return s.id !== sessionId || s.date !== db.today;
      });
      emit();
    },
    /** POST /api/children/{id}/day-reports — SME (Q4): a refusal earns the child an extra reward once today's time is done. */
    reportDay: function (patientId, reason, note) {
      var p = patient(patientId);
      p.dayReports.push({ date: db.today, reason: reason, note: note || "" });
      if (reason === "refused") p.rewards.bonusToday = true;
      emit();
    },
    /** POST /api/children/{id}/gift — returns the stickers earned, or null if the gift cannot be opened. */
    openGift: function (patientId) {
      var p = patient(patientId);
      if (!D.goalMet(p, db.today) || p.rewards.openedToday) return null;
      var won = [];
      for (var i = 0; i < (p.rewards.bonusToday ? 2 : 1); i++) {
        var s = db.stickers[p.rewards.stickers.length % db.stickers.length];
        p.rewards.stickers.push(s);
        won.push(s);
      }
      p.rewards.openedToday = true;
      p.rewards.lastWon = won;
      emit();
      return won;
    },
    setTreat: function (patientId, text) {
      patient(patientId).rewards.treat = text;
      emit();
    },
    setReminder: function (patientId, enabled, time) {
      patient(patientId).reminders = { enabled: enabled, time: time };
      emit();
    },
    /** POST /api/children/{id}/prescriptions/current/acknowledge */
    acknowledgeUpdate: function (patientId) {
      var p = patient(patientId);
      if (p.pendingUpdate) p.pendingUpdate.acknowledged = true;
      emit();
    },

    /** POST /api/children/{id}/prescriptions — SME (Q17): orthoptists and ophthalmologists can both change the regime. */
    changeRegime: function (patientId, regime, message) {
      var p = patient(patientId);
      fail(D.validateRegimeChange(p, regime));
      var old = p.prescription,
        by = Api.currentClinician().name;
      p.prescriptionHistory.push({ regime: old.regime, startDate: old.startDate, endDate: db.today });
      p.prescription = { regime: regime, startDate: db.today, patchType: old.patchType, note: old.note };
      p.pendingUpdate = { sentDate: db.today, acknowledged: false, regime: regime, by: by, message: message || "" };
      p.notes.unshift({ date: db.today, author: by, text: "Regime changed from " + D.REGIMES[old.regime].label.toLowerCase() + " to " + D.REGIMES[regime].label.toLowerCase() + "." + (message ? " " + message : "") });
      emit();
    },
    /** POST /api/children/{id}/visits — SME: every control records visual acuity for the amblyopic eye. */
    recordControl: function (patientId, control, acuityValue, test) {
      var p = patient(patientId),
        by = Api.currentClinician().name;
      fail(!acuityValue ? "A control needs a visual acuity result." : null);
      for (var i = 0; i < p.visits.length; i++) fail(p.visits[i].control === control ? "This control is already recorded." : null);
      p.visits.push({ date: db.today, control: control, by: by });
      p.acuity.push({ date: db.today, eye: p.amblyopicEye, value: acuityValue, test: test });
      emit();
    },
    /** POST /api/children/{id}/consolidation — SME: consolidation replaces the patch with a Ryser or Press-On filter. */
    startConsolidation: function (patientId, filter) {
      var p = patient(patientId),
        by = Api.currentClinician().name;
      fail(D.validateConsolidation(p, filter));
      p.consolidation = { filter: filter, startDate: db.today, by: by };
      p.pendingUpdate = { sentDate: db.today, acknowledged: false, regime: null, by: by, message: "Well done! The patch stops today. The " + D.FILTERS[filter] + " on the glasses takes over." };
      p.notes.unshift({ date: db.today, author: by, text: "Patching stopped. Consolidation started with a " + D.FILTERS[filter] + "." });
      emit();
    },
    /** POST /api/children/{id}/complete — SME: a final control with visual acuity ends the course. */
    completeTreatment: function (patientId) {
      var p = patient(patientId);
      fail(D.validateCompletion(p));
      p.completedDate = db.today;
      p.notes.unshift({ date: db.today, author: Api.currentClinician().name, text: "Treatment completed after the final control." });
      emit();
    },
    addNote: function (patientId, text) {
      patient(patientId).notes.unshift({ date: db.today, author: Api.currentClinician().name, text: text });
      emit();
    },
  };

  root.LynxiApi = Api;
})(window);
