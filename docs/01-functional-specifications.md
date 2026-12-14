# Lynxi: functional specifications

This document turns Chrysanthi's handwritten answers of 24 Nov 2026 into explicit rules, state machines and acceptance criteria. It replaces `docs/archive/2026-11-23-product-and-features.md` as the source of truth for behaviour; personas and the product rationale stay in that archived file. Every rule is marked **SME** (confirmed by Chrysanthi), **Decision** (chosen by Girish on 24 Nov 2026 where her note was ambiguous) or **Assumption** (still to confirm). The thresholds live in one place in code: `RULES` and `REGIMES` in `app/src/core/domain.js`, mirrored in `backend-contracts/`.

## 1. What Chrysanthi wrote, and what it means

### Page 1: the care pathway

| Her note | Rule |
| --- | --- |
| "1st visit: Visual Acuity (1st); binocular vision VB (Lang 3/3), TNO test; patching" | **SME.** The first visit records baseline visual acuity and two binocular vision tests (Lang, scored out of 3; TNO), then starts patching. |
| "patching → day and night / all day – take out at night / school hours (8h) / 6h/day" | **SME.** A prescription is one of four regimes. Free hours per day no longer exist. |
| "controls – 10 days after, 1 month, 2 months, 3 months (VA)" | **SME.** Four control visits are planned from the first visit, each recording visual acuity. |
| "consolidation → Ryser filter / Press on filter" | **SME.** Patching is followed by a consolidation phase in which a filter on the glasses replaces the patch. |
| "control – test V.A." | **SME.** A final control with visual acuity closes the course. |
| "* timer bips / flashes in the end" (one word scribbled out, illegible) | **SME.** The timer beeps and flashes when the prescribed time is reached. |

### Page 2: numbered answers

| Q | Her note | Rule |
| --- | --- | --- |
| 1 | "Yes" | **SME.** Split sessions count in full towards the daily time. |
| 2 | "Create an 'imaginary child' in order to show which eye is the RE/LE" | **SME.** The eye to cover is shown on a drawn child, labelled RE and LE. |
| 3 | "Yes – create games depending on the initial VA. ex. if VA 1-2/10 →, VA 3-5/10 →, VA 6/10 and more →" (arrows blank) | **SME** for the three tiers; content undefined. **Decision:** specified here, not built this round (section 5.4). |
| 4 | "skin irritation = advice: 1) change the size of the patch 2) cream during night time – cicalfate 3) change to silicone patch. * refuse: extra motivation/compensation" | **SME.** A skin report shows these three tips. A refusal report unlocks an extra reward. |
| 5 | "No" (underlined) | **SME.** Hand-entered time is not trusted. **Decision:** manual entry is removed; only the timer records patching. |
| 14 | "5 days adherence" | **SME** for the number. **Decision:** adherence is judged over the last 5 completed days. The 50% and 80% cut-offs remain assumptions. |
| 15 | "bip/flash" | **SME.** The end-of-time alarm replaces the percentage over-patching rule. |
| 16 | "alert to the phone / AREA / Doctolib (patient file)" | **SME.** Clinicians are alerted on their phone; the data should reach the patient file in practice software. "AREA" is not identified (N11). |
| 17 | "The person who prescribes can change the prescription (orthoptists & ophthalmo)" | **SME.** Orthoptists and ophthalmologists can both prescribe and change. |

Q6 to Q13 and Q18 to Q25 were not answered and stay open (section 6).

## 2. Domain rules

### 2.1 Regimes

| Code | Label | Daily time | Status |
| --- | --- | --- | --- |
| `six-hours` | 6 hours a day | 360 min | SME |
| `school-hours` | School hours (8 h) | 480 min | SME |
| `all-day` | All day, off at night | 720 min | SME regime; **Assumption:** 12 waking hours (N2) |
| `day-and-night` | Day and night | 1 440 min | SME regime; timer-tracked by **Decision** (N3) |

### 2.2 Thresholds

| Rule | Value | Status |
| --- | --- | --- |
| Adherence window | Last 5 completed days, today excluded | SME (Q14) + Decision |
| Needs attention | Window adherence under 50% | Assumption (N9) |
| On track | Window adherence 80% or more, no flags | Assumption (N9) |
| Silence | No session for 3 full days = needs attention | Assumption |
| End-of-time alarm | Fires when today's saved time plus the running session reaches the regime's daily time | SME (Q15) |
| Alarm on a locked phone | A notification with a beep every 30 seconds for 10 minutes, cancelled when the timer is stopped | Decision (N23, ADR 0010) |
| Timer once the day is done | The Start button gives way to "today's prescribed time is done" until the next day | Assumption |
| Kept on past the alarm | 60 min or more past the daily time on any day in the window = flag | Assumption (N1) |
| Unseen change | Regime change not confirmed by the family after 3 days = flag | Assumption |
| Overdue control | A planned control not recorded 7 days after its due date = flag | Assumption (N16) |
| Control due dates | First visit + 10, 30, 61 and 91 days | SME for the intervals; day counts are an Assumption (N16) |
| Day cap | Each day counts at most 100% | Assumption (Q10) |
| Longest session | 24 hours | Decision |

### 2.3 Treatment lifecycle

```mermaid
stateDiagram-v2
  [*] --> FirstVisit
  FirstVisit --> Patching: baseline VA with Lang and TNO, regime chosen
  state Patching {
    [*] --> OnRegime
    OnRegime --> OnRegime: control with VA at 10 days and 1 to 3 months
    OnRegime --> AwaitingFamily: clinician changes regime
    AwaitingFamily --> OnRegime: parent confirms the change
  }
  Patching --> Consolidation: clinician starts consolidation with Ryser or Press-On filter
  Consolidation --> Consolidation: remaining controls with VA
  Consolidation --> Completed: final control with VA then clinician completes
  Completed --> [*]
```

Rules on the transitions:

- **FirstVisit → Patching.** Requires baseline acuity for the amblyopic eye and one of the four regimes. Lang and TNO are recorded when the child can do them.
- **Regime change.** Allowed only in Patching. The new regime must differ from the current one. It takes effect the same day (Assumption, Q19). The old prescription is closed, never edited, so earlier days are scored against the regime in force then.
- **Patching → Consolidation.** Clinician chooses the filter. Patching time is no longer prescribed from that day; the timer disappears from the parent app. May happen before the 3-month control (Assumption, N14).
- **Consolidation → Completed.** Blocked until a final control with acuity is recorded.
- **No way back** from Consolidation to Patching in this version (Assumption, N14).

### 2.4 A patching day

```mermaid
flowchart TD
  A[Parent opens Today] --> B{Phase is patching?}
  B -- No --> Z["Show consolidation or completed card, no timer"]
  B -- Yes --> C["Show daily time, regime and which eye on the drawn child"]
  C --> D[Parent starts the timer when the patch goes on]
  D --> E{"Saved time today plus running session reaches the daily time?"}
  E -- No --> F{Patch comes off early?}
  F -- Yes --> G["Parent stops, session saved, counts in full"]
  G --> H{Hard day?}
  H -- Skin --> I["Report saved, clinician flagged, three skin tips shown"]
  H -- Refused --> J["Report saved, brave bonus armed for today"]
  H -- No --> D
  I --> D
  J --> D
  F -- No --> E
  E -- Yes --> K["Alarm, beep and flash, take the patch off"]
  K --> L["Parent stops, session saved"]
  L --> M["Gift opens with one sticker, two if the brave bonus is armed"]
  M --> N[Day counts 100% in the 5-day window]
```

### 2.5 Status of a child (clinician list)

Evaluated in this order; the first match wins.

1. **Completed:** treatment closed.
2. **Needs attention:** any high flag (silence, low adherence).
3. **Consolidation:** in consolidation with no flags (with a flag: Watch).
4. **Watch:** any medium flag (kept on past the alarm, skin, unseen change, overdue control).
5. **New:** fewer than 5 days since the first visit.
6. **Watch:** window adherence under 80%.
7. **On track.**

## 3. User journeys and acceptance criteria

### 3.1 Parent and child (mobile)

**M1. See today's plan**
- Given a child in the patching phase, when the parent opens Today, then the app shows the regime, the time done over the daily time, and a drawn child with the patch on the eye opposite the amblyopic eye, labelled RE or LE.
- Given a child in consolidation or completed, when the parent opens Today, then no timer is shown and the phase is explained.

**M2. Record patching with the timer**
- Given the patch goes on, when the parent presses Start, then a timer runs and keeps running if the app is closed.
- Given a running timer, when the parent presses Stop, then a session is saved in whole minutes and the daily total updates at once.
- Given two or more sessions on the same day, then their minutes add up in full (SME Q1).
- Given any state, then there is no way to add patching time by hand (SME Q5).
- Given a session saved today by mistake, when the parent removes it, then it no longer counts; sessions from earlier days cannot be removed.

**M3. End-of-time alarm**
- Given a running timer, when today's saved time plus the running session reaches the daily time, then the phone beeps and the screen flashes "Time is up" until the parent stops the timer (SME Q15).
- Given the parent leaves the timer running 60 minutes or more past the alarm, then the clinician sees a flag for that day (Assumption N1).

**M4. Hard day**
- Given a hard day, when the parent reports skin irritation, then the report reaches the clinician, a flag shows for 7 days, and the parent sees the three tips in Chrysanthi's order: change the patch size, repair cream at night, switch to a silicone patch (SME Q4).
- Given a hard day, when the parent reports a refusal, then the report reaches the clinician and a brave bonus is armed: if today's time is completed, the gift holds two stickers (SME Q4; the form of the bonus is an Assumption).

**M5. Gift of the day**
- Given today's time is not complete, then the gift is locked and shows the time remaining.
- Given today's time is complete, when the child opens the gift, then one sticker is added (two with the brave bonus) and the parent's treat is shown; it opens once a day.

**M6. Progress**
- Given a child in patching, then the parent sees adherence over the last 5 days and 28 days, a 7-day bar view, a 28-day grid, and the date of the next control. Visual acuity is never shown (Assumption Q9).

**M7. Care plan and regime changes**
- Given a clinician changes the regime, then the parent sees a banner on Today and, in Care, the new regime, the clinician's message and an "I have read this" button.
- Given the parent confirms, then the clinician sees "Seen by the family".
- Given consolidation starts, then the parent is told the patch stops and which filter takes over.

### 3.2 Clinician: orthoptist or ophthalmologist (web)

**W1. Patient list**
- Given the clinician opens the list, then children are sorted by status (needs attention first) and lowest 5-day adherence, with regime, 5-day and 28-day adherence, last session and next control.
- Given filters by status and clinician and a name search, then they combine.

**W2. Child's page**
- Given a child, then the page shows the pathway (first visit, four controls, consolidation, final control) with dates and acuity, 28 days of hours against the prescribed line, the prescription, the first-visit tests, the acuity history, family reports and notes.

**W3. Change the regime**
- Given a child in patching, when an orthoptist or ophthalmologist picks a different regime and saves, then the change applies today, the family is notified, and a note is written to the file (SME Q17).
- Given the same regime is chosen, or the child is not in patching, then the change is refused with a plain message.

**W4. Record a control**
- Given a planned control, when the clinician records it, then a visual acuity value for the amblyopic eye is required; without it the save is refused (SME).
- Given a control already recorded, then it cannot be recorded twice.

**W5. Consolidation and completion**
- Given a child in patching, when the clinician starts consolidation and picks Ryser or Press-On, then patching time stops being prescribed and the family is told.
- Given a child in consolidation with no final control, when the clinician presses Complete, then it is refused with "Record the final control with visual acuity first".
- Given the final control is recorded, when the clinician presses Complete, then the course is closed.

### 3.3 Clinician (mobile, planned)

**A1. Phone alerts (SME Q16)**
- Given a child becomes "needs attention", then the lead clinician receives one push notification naming no health detail on the lock screen. Which events alert is open (N10). The prototype simulates this with a bell on the list.

## 4. Edge cases and compliance rules

| Case | Rule | Status |
| --- | --- | --- |
| Timer running at midnight | The session is split at midnight so each day gets its own minutes | Assumption; needed for day-and-night |
| Timer forgotten for days | A session is capped at 24 hours; the alarm has long since fired; the clinician sees the over-time flag | Decision |
| Forgotten to start the timer | The time is lost; nothing can be added by hand | SME Q5 + Decision (N4 asks whether a clinician-approved correction is wanted) |
| Regime changed mid-day | The new daily time applies to the whole day of the change | Assumption |
| Child too young for a chart | Acuity is recorded as "Not measurable" with the test used; no game tier is set | Assumption (Q18) |
| Control early or late | Any unrecorded control can be recorded on any day; it is flagged overdue 7 days after its due date | Assumption (N16) |
| Two guardians | One guardian account per child in this version | Deferred |
| Skin tips name a brand | The tips are clinician-authored care advice; wording and the brand name need Chrysanthi's sign-off and a regulatory check | Open (N5) |
| Games tuned to acuity | A game matched to vision level is a treatment claim; do not build before a regulatory opinion | Open (N7) |
| Parent sees acuity | Never; the parent app shows "levels", not acuity bands | Assumption (Q9) |

**Audit.** Every regime change, control, consolidation start and completion is stored with author and time and is never edited. The prototype writes a note to the file for each; the API writes to an append-only audit table.

**Medical-device boundary.** Recording, displaying and transmitting stay within the intended light route. Three things in Chrysanthi's answers push on that boundary and need advice before they ship: care tips shown to parents (Q4), games matched to acuity (Q3), and writing into the patient file of other software (Q16).

## 5. Planned, not built this round

1. **Phone alerts for clinicians** (Q16): needs a clinician mobile app or SMS; simulated.
2. **Patient-file link** (Q16): Doctolib and "AREA"; shown as a disabled link.
3. **French interface.**
4. **Games by acuity tier** (Q3): tiers A (1 to 2/10), B (3 to 5/10) and C (6/10 and more) are computed from the baseline acuity of the amblyopic eye and shown to the clinician; the parent app shows a "coming soon" area with neutral "levels".

## 6. Question register

**Resolved by Chrysanthi:** Q1, Q2, Q3 (tiers only), Q4, Q5, Q14 (window only), Q15, Q16, Q17.

**New, raised by her answers**
- **N1.** At the alarm, should the timer stop by itself or keep counting until the parent stops it?
- **N2.** Is 12 hours right for "all day, off at night"? Does it depend on age?
- **N3.** For "day and night", should the parent confirm each patch change in place of a 24-hour timer?
- **N4.** With no hand entry, a forgotten timer loses the time. Acceptable, or should a parent be able to send a correction for you to approve?
- **N5.** Are you happy for the app to name Cicalfate, and should the tips show before or after you are told?
- **N6.** What should each game tier contain, and does a child move tier as vision improves?
- **N7.** Are the games meant to treat, or to keep the child occupied while patched?
- **N8.** In consolidation, should the app remind the family to keep the filter on?
- **N9.** With a 5-day window, are under 50% and 80% or more the right cut-offs?
- **N10.** Which events deserve a phone alert?
- **N11.** What is "AREA"? Should Lynxi write a summary into the patient file or only link to it?
- **N12.** How do you write a TNO result, and is Lang 3/3 the number of shapes seen?
- **N13.** Are binocular tests repeated at controls?
- **N14.** Can consolidation start before the 3-month control, and can a child go back to patching?
- **N15.** How long does consolidation last, and does the filter strength change?
- **N16.** Are controls counted from the first visit, and is a week late the right point to flag?

**Raised by the build plan, 13 Dec 2026** (see `docs/03-build-plan.md`)
- **N17.** After a skin report, the prototype keeps the flag on the day of the report and the 7 days after it (8 days in all). Do you want 7 or 8? **Answered 13 Dec 2026 (SME, via Girish): 7 days in all, the day of the report included.**
- **N18.** A missed control is shown as "overdue" on the pathway from 4 days late, but only raises a flag at 7 days. One number or two, and which? **Answered 13 Dec 2026 (SME, via Girish): one number, 7 days. Until then the control shows as due.**
- **N19.** The drop-off model learns from made-up families. Please review the ten assumptions behind them (build plan, section 5).
- **N20.** Which topics may the parent assistant answer, which must it always pass to you, and are the draft answers right? Each one needs your approval before it is used.
- **N21.** Who checks the French clinical wording (regime names, skin tips, the assistant's refusals)?
- **N22.** Is "likely to fall under 50% in the next 14 days" the warning you would want, and is 14 days early enough to act?
- **N23.** If the phone is locked when the time is up, is a notification sound repeated a few times enough, or must it keep sounding until the parent stops the timer? (An iPhone may not allow the second; to verify.) **Answered on 14 Dec 2026 (relayed by Girish): it must keep sounding until the parent stops the timer.** Whether an iPhone allows this while locked is NOT VERIFIED; **Decision (Girish, 14 Dec 2026):** with the app open, the alarm sounds and flashes until the parent presses Stop; on a locked phone, where an app can only post notifications, it notifies with a beep every 30 seconds for 10 minutes and stops when the timer is stopped (ADR 0010). For Chrysanthi to confirm that 10 minutes is enough.

**Decided after Phase 2, 13 Dec 2026**
- **Decision (Girish).** Time the family's phone sends in two or more days after the day it is for is listed on the child's page under "Time sent in late". It still counts towards adherence. The two-day threshold is an Assumption: a phone offline overnight is ordinary.
- **SME (via Girish).** Parents see the prescription's practical line (for example "change the patch morning and evening").

**Still open from the first round**
- **Q6.** Should part of a day earn something, especially on 8 to 24 hour regimes?
- **Q7.** Rewards to avoid?
- **Q8.** Is a streak that resets after one missed day too harsh?
- **Q9.** Agree that parents never see acuity?
- **Q10.** Agree that each day is capped at 100%?
- **Q11.** Agree that the parent must confirm a regime change?
- **Q12.** Agree that the app never suggests stopping treatment?
- **Q13.** Should atropine drops be a treatment type?
- **Q18.** Acuity in tenths for every age?
- **Q19.** Should a regime change need a visit first?
- **Q20.** Which adherence figure changes your decision?
- **Q21.** Withdrawn: "mark as reviewed" was removed from the prototype.
- **Q22.** Superseded by the four regimes.
- **Q23.** Partly answered by the control schedule; how long does consolidation last (see N15)?
- **Q24.** Who pays: family, practice, mutuelle?
- **Q25.** Have you met OKKO Health, and does it change what we build first?
