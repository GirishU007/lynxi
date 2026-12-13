// app/src/ui/notes.js
// "SME Review Notes": what Chrysanthi has resolved, what is still open, and new points for the next walkthrough.
// Q numbers match docs/01-functional-specifications.md, section 6. N numbers are new questions raised by her answers.
(function (root) {
  "use strict";
  root.LynxiNotes = {
    "parent-today": {
      title: "Parent app · Today",
      resolved: [
        "Q1 · Split sessions count in full towards the daily time.",
        "Q2 · The eye to cover is shown on a drawn child, labelled right eye (RE) and left eye (LE).",
        "Q4 · Skin irritation shows your three tips: patch size, cream at night, silicone patch. A refusal unlocks an extra reward.",
        "Q5 · Hand-entered time is removed. Only the timer records patching.",
        "Q15 · The timer beeps and flashes when the prescribed time is reached.",
      ],
      fresh: [
        "N1 · When the alarm goes, should the timer stop by itself, or keep counting until the parent stops it? (It keeps counting for now, and flags 1 hour or more past the alarm.)",
        "N2 · \"All day, off at night\" is counted as 12 hours. Right figure? Should it depend on age?",
        "N3 · \"Day and night\": the patch is changed, not removed. Should the parent confirm each patch change instead of running a 24-hour timer?",
        "N4 · With no hand entry, a forgotten timer means lost time. Acceptable, or should the parent be able to send you a note that you can approve?",
        "N5 · The skin tips name Cicalfate. Are you happy for the app to name a brand, and should the tips show before or after telling you?",
      ],
      open: ["Q3 · Games by starting acuity are specified but not built: what should each tier contain? (See the Rewards tab.)"],
    },
    "parent-rewards": {
      title: "Parent app · Rewards (child's screen)",
      resolved: ["Q4 · After a refusal, finishing the day's time earns two stickers instead of one."],
      fresh: [
        "N6 · Game tiers follow the starting acuity of the weak eye: 1 to 2/10, 3 to 5/10, 6/10 and more. What kind of game suits each tier, and does the tier change as vision improves?",
        "N7 · A game tuned to vision is a treatment claim and may make Lynxi a medical device. Are the games meant to treat, or to keep the child busy while patched?",
      ],
      open: [
        "Q6 · The gift opens only when the full daily time is done. With 8 to 24 hour regimes, should part of the day earn something?",
        "Q7 · Any rewards you would advise against?",
        "Q8 · The streak resets after one missed day. Too harsh?",
      ],
    },
    "parent-progress": {
      title: "Parent app · Progress",
      resolved: ["Q14 · Adherence is shown over the last 5 days."],
      fresh: [],
      open: ["Q9 · Parents see adherence only, never visual acuity. Agree?", "Q10 · Each day is capped at 100%, so one long day cannot make up for a missed one. Agree?"],
    },
    "parent-care": {
      title: "Parent app · Care plan",
      resolved: [
        "Page 1 · The plan shows the regime (one of your four), the controls at 10 days, 1, 2 and 3 months, then consolidation with a filter.",
        "Q17 · The family sees who changed the regime; orthoptists and ophthalmologists can both do it.",
      ],
      fresh: ["N8 · During consolidation the app has nothing to time. Should it remind the family to keep the filter on, or stay quiet until the final control?"],
      open: ["Q11 · The parent must tap to confirm a regime change. Agree?", "Q12 · The app never suggests stopping treatment. Agree?", "Q13 · Should atropine drops be a treatment type?"],
    },
    "clin-list": {
      title: "Clinician dashboard · Patient list",
      resolved: [
        "Q14 · Adherence is judged over 5 days.",
        "Q15 · The percentage over-patching rule is gone; the end-of-time alarm replaces it.",
        "Q16 · Children needing attention raise an alert to your phone (simulated here by the bell).",
        "Q17 · Orthoptists and ophthalmologists have the same rights to prescribe and change.",
      ],
      fresh: [
        "N9 · \"5 days adherence\": we kept under 50% = needs attention and 80% or more = on track, over 5 days. Are those the right percentages?",
        "N10 · Which events deserve a phone alert: no patching for 3 days, low adherence, skin irritation, an overdue control? All of them, or only some?",
        "N11 · \"AREA / Doctolib (patient file)\": what is AREA? Should Lynxi push a summary into the patient file, or just open the file from here?",
      ],
      open: [],
    },
    "clin-detail": {
      title: "Clinician dashboard · Child's page",
      resolved: [
        "Page 1 · First visit records acuity plus binocular vision (Lang out of 3, TNO).",
        "Page 1 · Controls at 10 days, 1, 2 and 3 months each record acuity.",
        "Page 1 · Consolidation starts with a Ryser or Press-On filter; a final control with acuity closes the course.",
        "Page 1 · A regime is one of four: 6 h a day, school hours (8 h), all day, day and night.",
      ],
      fresh: [
        "N12 · How do you write a TNO result (seconds of arc, plate number, pass or fail)? And Lang: is 3/3 the number of shapes seen?",
        "N13 · Are binocular tests repeated at controls, or only at the first visit?",
        "N14 · Can consolidation start before the 3-month control, and can a child go back from consolidation to patching?",
        "N15 · How long does consolidation last before the final control, and does the filter strength change on the way?",
        "N16 · Control dates are counted from the first visit (10, 30, 61 and 91 days). A control is flagged when a week late. Right?",
      ],
      open: ["Q18 · Acuity in tenths for every age? What do you record for children too young for a chart?", "Q19 · A regime change takes effect the same day. Should it need a visit first?", "Q20 · Which adherence figure changes your decision?"],
    },
  };
})(window);
