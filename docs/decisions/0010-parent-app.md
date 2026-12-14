# ADR 0010: The parent app keeps the timer on the phone and books its own alarm

Date: 14 Dec 2026. Status: proposed, for Girish to accept at the end of Phase 4.

## Context
The parent app (Expo, React Native) has to record patching with no connection, sound an alarm when the day's time is done, and stay signed in from one day to the next. Chrysanthi's rule (SME Q15, N23) is that the alarm sounds until the parent stops the timer. A phone gives an app very little once it is locked: it can post notifications it booked earlier, and nothing else without special permission from Apple or Google.

## Options
For the timer:
1. Store only the start time; every figure is "now minus start". Survives the app being closed, the phone being locked or restarted.
2. Count ticks in the app. Simple, and wrong as soon as the app is in the background.

For the alarm on a locked phone:
1. One notification at the alarm time.
2. A run of notifications booked at timer start: one at the alarm, then one every 30 seconds for a fixed time, all cancelled when the timer is stopped.
3. Keep the app alive in the background playing silent audio so it can start a real looping sound. Works on some phones, drains the battery, and Apple rejects apps that do it.
4. Apple's "critical alerts" permission. Granted case by case, for medical and safety apps; not available for a demo.

For sign-in: the `expo-auth-session` library, or our own small PKCE code flow over the system browser.

## Decision
Timer: option 1. The start is written to the phone's storage before anything else happens. A finished run goes into a queue on the phone and is sent when a connection is there; the id made on the phone makes a second send harmless (ADR 0007). The phone shows the day as "what the server last said, plus what is still in the queue, plus the running session".

Alarm: with the app open, the screen flashes and a sound loops until Stop, exactly as the rule says. On a locked phone, option 2 with **every 30 seconds for 10 minutes** (**Decision**, Girish, 14 Dec 2026). The alarm time is computed on the phone with the same rule as the server (ADR 0005): time saved today plus the running session reaches the daily time; if midnight comes first, the day starts again from zero.

Sign-in: our own code flow (`src/mobile/src/lib/auth.ts`, about 150 lines, tested). It behaves the same on a phone and in a browser, which lets the whole parent path run in a browser test on a machine with no Android SDK. The refresh token is kept in the phone's keychain and the app asks Keycloak for the `offline_access` scope, so a parent is not asked to sign in again each morning.

The app is one screen tree with four tabs held in state; no navigation library. Sentences follow the dashboard's pattern: `fr.ts` fixes the keys, `en.ts` must match, and a lint rule refuses text written straight into a screen.

## Consequences
- The locked-phone alarm is weaker than the rule: it stops after 10 minutes, and a phone in silent or Focus mode stays silent. **NOT VERIFIED on a real phone**; my understanding that iOS caps a notification sound at 30 seconds and keeps at most 64 booked notifications is from memory, because Apple's pages would not load when checked on 14 Dec 2026. Twenty notifications plus the reminder stays well inside that.
- Android 14 and later do not give a newly installed app exact alarm timing by default. Without it the notification can arrive some minutes late. To check on a real phone; the fix is a prompt that sends the parent to the system setting.
- The phone and the server both split a run at midnight, in the practice's time zone (ADR 0005). The API sends that zone with the child's day (`timeZone`), so a phone abroad, or a presenter's laptop in another country, shows the same day as the clinic. The phone's split is a port of the server's, tested on the same edge cases; the server's figure still wins as soon as the run is sent.
- Hard-day reports, the gift, "I have read this", the treat and the reminder need a connection; only timer runs are queued. Each shows "no connection" and can be tried again.
- Signing out stops a running timer and keeps its run. Runs not yet sent stay on the phone, marked with their child; another family signing in on the same phone neither sees nor sends them, and they go to the server when the first family signs in again. Everything else about the child is wiped from the phone at sign-out, and the next sign-in must type the password again.
- One run the server cannot read is dropped with a notice; the other runs in the queue are still saved.
- Push for "new instruction" needs an Expo project id and a build made through Expo's service. Until Phase 6 the app picks a new instruction up when it is opened or brought to the front.
- The child's day is cached on the phone in ordinary storage so the app opens offline. Acceptable for made-up data; before a pilot it must be cut down and kept out of device backups.
- A browser build exists for development and tests only. The local Keycloak accepts `http://localhost:8081` for it through `New-DemoUsers.ps1 -DevClient`; a hosted realm must not.
- When today's time is done, the Start button is replaced by "today's prescribed time is done" (**Assumption**: there is no reason to time more, and time past the alarm raises a flag).
