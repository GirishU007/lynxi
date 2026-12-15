# Questions for Chrysanthi, 15 Dec 2026

Seven groups of questions that the next two steps of the build depend on. Each one says why we ask, what the app does today, and what kind of answer helps. Short answers are fine: "yes", "no", a number, or a sentence in your own words. Nothing here needs engineering knowledge. Everything in the app is made-up data; no real patient is involved.

Where a question shows a number, that number is our guess, not a fact. Please correct it freely.

## A. The early-warning model (N19 and N22). Needed first

**What it is.** We are building a warning for clinicians only: "this family looks likely to drop off soon". Families never see it, and it never changes a plan. Because we have no real patient data, the model learns from invented families that we generate with a small program. The model can only be as sensible as the invented families are. Below are the ten assumptions that program makes. None comes from data or from the literature.

For each one, please tell us: **true to your experience, wrong, or partly right**, and correct any number.

1. **Six kinds of family.** We invent six patterns: steady; slow fade; sudden stop; good on school days but gaps at weekends; driven by the child refusing; driven by skin irritation.
   - Do you recognise these six? Is one missing (for example: a good start, then collapse after the first control)? Is one too rare to matter?
   - Roughly, out of 10 families, how many would you put in each?
2. **Longer regimes are harder.** We assume adherence falls as the prescription goes from 2 hours to 6 hours to all day to day and night.
   - Is that your experience? Or do the families given the longest regimes take it more seriously?
3. **Younger children refuse more.** We assume a 3-year-old refuses more often than a 7-year-old.
   - True? Is there an age where it turns around (for example, older children embarrassed at school)?
4. **School days go better than weekends and holidays**, for children who are patched at school.
   - True? Or is school the hard part (teasing, a teacher who will not help)?
5. **How a drop-off looks.** We assume a fade takes two to four weeks, and a sudden stop follows an event: illness, a holiday, a bad skin reaction.
   - Is two to four weeks right for a fade? Which events do you see most before a sudden stop?
6. **After a refusal.** We assume a day when the parent reports a refusal makes short days more likely for the next few days.
   - True? For how many days?
7. **After skin irritation.** We assume patching drops for about a week, then either recovers or stops altogether.
   - Is a week right? Out of 10 families with a skin problem, how many recover and how many stop?
8. **Slow to confirm.** We assume a family that takes several days to press "I have read this" on a new instruction is more likely to fade.
   - Plausible, or meaningless?
9. **The timer is imperfect.** We assume some sessions are started late or left running after the patch is off.
   - Out of 10 sessions, how many would you guess are timed wrongly?
10. **What the warning predicts (N22).** Today: "a family now at 50% or more is likely to fall under 50% (over five days) at some point in the next 14 days".
    - Is "under 50%" the moment you would want to be warned about, or would you choose another level?
    - Is 14 days ahead early enough to act (a call, an earlier control)? Would 7 or 28 days be more useful?
    - When you get the warning, what would you do with it? This tells us what the screen should offer.

**One more.** The warning will be labelled "trained on simulated data, not validated on patients". Are you comfortable with investors seeing it with that label?

## B. The alarm on a locked phone (N23)

**Your answer so far:** the alarm must sound until the parent stops the timer.

**What we built.** With the app open, the phone beeps and flashes until the parent presses Stop, exactly as you asked. With the phone locked, a phone does not let an app make continuous sound, so the app sends a notification with a beep **every 30 seconds for 10 minutes**, and stops as soon as the timer is stopped. After 10 minutes it goes quiet; the timer keeps counting.

- Is 10 minutes enough? Would you prefer 20 or 30?
- Is every 30 seconds right, or too insistent for a family in a waiting room or at school?

## C. The skin advice (N5)

**What the app shows** after a parent reports sore skin: your three tips, then a closing line.

1. The closing line used to say "If the skin is broken or does not improve, contact your clinician **before patching again**". We removed the last three words, because they tell a parent to pause a treatment you prescribed, and the app must never advise on treatment. It now says "…contact your clinician."
   - Is the shorter line right? If you do want parents to pause in some cases, please give us the exact sentence and the exact case, in your words.
2. The app says "a repair cream" and names no brand.
   - May it name Cicalfate, or should it stay without a brand?
3. Should the tips appear as soon as the parent reports the problem (today's behaviour), or only after you have seen the report?

## D. The parent assistant (N20). Needed before investors see it

**What it is.** A parent types a question; the assistant replies only with an answer you have approved, shown word for word. If no approved answer fits, it says so and offers "Send this question to your clinic". It cannot write a sentence of its own.

1. **Topics it may answer.** Our proposed list. Please strike out or add:
   - how the app works (timer, rewards, reminders, languages);
   - practical patching: putting the patch on, keeping it on, activities while patched;
   - a child who refuses: encouragement ideas;
   - skin comfort: your three tips only;
   - a missed or forgotten session: what the app does with it (not what the family should do medically);
   - school and nursery: how to explain the patch to a teacher;
   - what happens at a control visit, in general terms.
2. **Topics it must always pass to you.** Our proposed list. Please add:
   - anything about the child's vision, results or progress;
   - changing, shortening or stopping patching;
   - pain, redness of the eye, a sudden change, anything that sounds urgent;
   - glasses, drops, other treatments;
   - "is this normal?" questions about the child.
3. **Urgent wording.** If a parent writes something that sounds urgent (an injury, a painful red eye), what exact sentence should the assistant show? We suggest it shows your practice's phone number and nothing else.
4. **The answers themselves.** We will send you about 25 to 30 short draft answers in French and English in a separate document. Each needs "approved", "change to…", or "remove". How would you like to receive them: a document to annotate, or a call where we read them together?

## E. French wording (N21)

All French text in both apps is our draft: regime names, the skin tips, the alarm, the assistant's refusals.

- Who should check it: you, or a French-speaking colleague (an orthoptist would be ideal for the parent wording)?
- Are there words you never want used with parents (for example "lazy eye" / "œil paresseux")?

## F. Small questions about the parent app, as built

1. **At the alarm (N1).** Today the timer keeps counting until the parent stops it, so extra time is recorded. Should it stop by itself at the prescribed time instead?
2. **A forgotten timer (N4).** There is no way to type time in by hand, as you asked. A timer left running is cut off at 24 hours. Should a parent be able to send you a correction to approve, or is the lost or extra time acceptable?
3. **Once the day's time is done.** Today the parent can still start the timer again and record more. Is extra patching beyond the prescription something you want recorded, discouraged, or blocked?
4. **The daily reminder.** It defaults to 08:00 and the parent can only turn it on or off. Should the parent choose the hour?

## G. Still open from earlier rounds (no hurry)

These do not block the next step; we keep the current behaviour until you answer: N2 and N3 (all-day and day-and-night regimes), N6 and N7 (games), N8 (filter reminder in consolidation), N9 (the 50% and 80% cut-offs), N10 (which events deserve a phone alert), N11 to N16 (tests, controls and consolidation), Q6 and Q7 (rewards for part of a day; rewards to avoid).

## What happens with your answers

Each answer is recorded in the specification as confirmed by you, with the date. Anything you have not confirmed stays marked as our assumption, in the documents and in what we tell investors.
