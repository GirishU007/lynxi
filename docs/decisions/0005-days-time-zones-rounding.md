# ADR 0005: Days, time zones and rounding

Date: 13 Dec 2026. Status: accepted by Girish, 13 Dec 2026.

## Context
Every rule in `domain.js` works on calendar-day keys and whole percentages. The prototype took "today" from the browser. A server in UTC, a practice in Montpellier and a phone that may be offline have to agree on which day a minute of patching belongs to, and C# rounds differently from JavaScript by default.

## Options
1. The practice's time zone defines the day. One answer for clinician and family; simple to test. Wrong by a few hours for a family travelling abroad.
2. The phone's time zone at the moment of patching defines the day. Right for travellers. The clinician's "today" and the family's can differ, and the phone has to be trusted for the offset.
3. UTC days. Simple, and wrong every evening in France.

## Decision
Option 1 (**Assumption**, not a clinical rule from Chrysanthi). Each practice stores an IANA time zone, `Europe/Paris` for the demo. The phone sends start and stop instants; the server works out the day. A session that crosses local midnight is split per day, and each part gets an id derived from the phone's id and the day, so a retried sync stays idempotent. A session is saved in whole minutes, rounded to the nearest minute with a minimum of 1, as the prototype does. Percentages round halves up, as JavaScript does. All code reads the clock through `TimeProvider`.

## Consequences
- Tests can set "today", and the ported tests use the prototype's date of 24 Nov 2026.
- On the two clock-change days a year a local day lasts 23 or 25 hours. Day-and-night stays 1 440 minutes, so on the 23-hour day that child cannot complete the day: the streak breaks and the gift stays locked. Known gap, left as it is for the demo; to decide before a pilot.
- The phone computes the alarm from the same rule so it works offline; this is the one rule that exists on both sides (ADR 0002).
- A travelling family's day boundary follows the practice. Revisit before a pilot.
