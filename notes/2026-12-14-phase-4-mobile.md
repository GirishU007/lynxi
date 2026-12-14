# Phase 4: parent app

14 Dec 2026. Branch `phase-4-mobile`. The app a parent signs in to: today's plan and timer with its alarm, rewards, progress, care plan, hard-day report, French and English.

## Done

- `src/mobile`: Expo SDK 58.1.3, React Native 0.88.2, React 19.3.0, expo-notifications 58.1, expo-audio 58.0, TypeScript 6.0 (the versions Expo's own installer picked on 14 Dec 2026). ESLint 9, because Expo's lint preset does not yet accept 10.
- Screens: Today (ring, drawn child with RE and LE, timer, sessions, hard day with skin tips and brave bonus), Rewards (gift, streak, sticker book), Progress (5 and 28 days, week bars, four-week grid, next control), Care (instruction and "I have read this", pathway, prescription with the practical line, controls, reminder, treat, language, sign-out), sign-in, invitation.
- Timer: only the start is stored; a finished run is queued on the phone and sent when it can be (ADR 0010). Alarm computed on the phone with the server's rule.
- N23 answered and decided on 14 Dec 2026: sounds until stopped with the app open; on a locked phone, a notification every 30 seconds for 10 minutes (Girish's decision; for Chrysanthi to confirm 10 minutes).
- API: `GET /api/me/child` now carries the practice's time zone. Compose lets the browser-run app call the API from `http://localhost:8081`; `New-DemoUsers.ps1 -DevClient` lets the local Keycloak accept that address.
- CI job `mobile`: lint, types, tests, a web build, audit. `VERIFY_CMD` and `CLAUDE.md` section 4 include the mobile check.

## Departures from the plan

- **No emulator run.** This machine has no Android SDK. The parent path runs in a browser instead (`e2e/parent.spec.ts`, Playwright, same app code built for the web). A Maestro script for a device is written (`.maestro/parent-demo.yaml`) and NOT RUN.
- **No phone build.** That needs an Expo account and Expo's build service: Phase 6. Until then the app is seen in a browser (`npm run preview` in `src/mobile`).
- No "games coming soon" card: build plan question 18 kept levels out, and a teaser was optional.
- Tests were written beside the code, not strictly before it, except the review fixes, where each test came first or with the fix. Six deliberate breaks of the rules were each caught by a test.
- The skin sheet no longer says "before patching again": that told a parent to pause prescribed treatment, which is not one of Chrysanthi's three tips (rule 2). It now says "contact your clinician". For her with N5.

## Cold review (reviewer agent, 14 Dec 2026)

Verdict: approve after fixes. Four high findings, all fixed with tests:

- Signing out left the timer and the queue for the next family. Now: the timer is stopped and its run kept; runs carry their child and are only counted and sent for that child; the phone forgets the child; the next sign-in must give the password.
- The alarm lived on the Today tab only, so it was silent on Rewards and could be silenced by changing tab. It now belongs to the whole app, with its own Stop button.
- One unreadable run made the server refuse the whole request and the phone dropped every run in it. Now a run that stops before it starts is never queued, and a refused request is retried run by run.
- The day was the phone's calendar day. This machine is on New York time, so from 18:00 the saved time would have fallen to zero in front of an investor. The API now sends the practice's time zone and the phone computes the day and midnight in it.

Medium, fixed: a run stopped during a refresh is sent straight after; a run the server already lists is not counted twice; an expired sign-in wipes the phone like a sign-out and late answers are discarded; the midnight split is a port of the server's rounding; a ringing alarm survives a refresh after midnight; yesterday's "gift opened" does not show today; a family without a reminder can turn one on; a server refusal no longer reads "no connection"; weak tests replaced.

Not done, by choice: the CORS line for `localhost:8081` stays in the one compose file (the hosted file is Phase 6 and must not carry it); no screen to change the reminder's hour (the prototype has none either); the cached day is in ordinary phone storage.

## Five hard questions

1. **A presenter signs in as Léa's parent, starts the timer, signs out, signs in as Adam's. What happens?** The timer stops at sign-out and its run waits on the phone for Léa's family. Adam's screen shows nothing of it. Tested in `store.test.ts` and, for the wipe and the password prompt, in the browser test.
2. **The alarm comes due while the child looks at Rewards.** A red bar with "Time is up" and Stop sits above every tab and the beep loops. Tested in `screens.test.tsx` and in the browser test.
3. **Will the alarm fire on a locked phone at the right minute?** The minute is right (tested arithmetic). Whether the phone delivers it, with sound, on time: NOT VERIFIED until it runs on real phones. Android 14 may delay it without the exact-alarm setting; silent and Focus modes mute it.
4. **Three days offline, then a connection: what does the clinician see?** Every run, each on its own day, listed as sent in late where it is two days old or more (Phase 3 rule). One malformed run costs only itself.
5. **Is the browser run proof for investors' day?** It proves the screens, the rules and the round trip to the real API and Keycloak. It proves nothing about notifications, the keychain, the return from Keycloak to the app (`lynxi://auth`) or a phone reaching the server. Those are Phase 6 with a real build.

## Learned

- This machine's clock is New York's; the practice's is Paris's. Anything that says "today" must say whose.
- Expo's own checks (`npx expo-doctor`, `npx expo install --check`) caught three version and config slips that tests did not.
- A browser test that reads the hour must read it in the practice's zone.
- The local Keycloak admin can open a session for a demo user (impersonation), so browser tests do not need, or reset, anyone's password.

## Left open

- **The browser tests have NOT been run since the review fixes.** They passed 3 of 3 before the review (14 Dec 2026, local stack). The rerun was stopped when the machine ran low on memory. Where the hard questions above say "in the browser test", that test is written and not yet run. To run: reset the demo data, `npm run export:web`, `npm run e2e` in `src/mobile`.
- The smoke test against the rebuilt API container has not been rerun either.
- Real phones: alarm delivery when locked, exact timing on Android 14, the sound loop, keychain, sign-in return. All NOT VERIFIED.
- Push for a new instruction: needs an Expo project id (Phase 6).
- For Chrysanthi: is 10 minutes of repeats enough (N23); French wording (N21); the skin sheet's closing line (N5).
- ADR 0010 is proposed, for Girish to accept. ADR 0009 is still waiting too.
- N19 and N22 are needed for Phase 5.
- 25 moderate advisories in Expo's build tooling (`npm audit`); none high. To re-check before a release.
