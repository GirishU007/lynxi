# Lynxi: build plan (Phase 0)

This is the detailed plan for turning the frozen prototype into the working investor demo described in `prompts/lynxi-build-prompt.md`. It lists what I found when reading the specifications against the reference code, the questions that need an answer from Girish or Chrysanthi, the work in each of the six build phases with its exit test, and the risks. Status: Girish accepted every recommendation in section 2 on 13 Dec 2026. Phase 1 is built; see `notes/2026-12-13-phase-1-foundation.md`.

## 1. What I found reading the material

The 11 prototype tests pass locally (`node --test reference/prototype/tests/domain.test.js`, run 13 Dec 2026). Tools already on this machine: .NET SDK 10.0.403, Node 24.15, Docker 28.2, Python 3.12. No git remote is configured.

These points disagree between documents, or between a document and the reference code. None is a clinical rule I am inventing; each has a proposed handling.

| # | Finding | Proposed handling |
| --- | --- | --- |
| F1 | `ParentTodayDto.Controls` uses `ControlDto`, which carries `AcuityTenths`. Built as written, the parent app would receive acuity, against rule 4. | Separate parent DTO with no acuity field, a database policy that denies the parent role on acuity rows, and a test that fails if any parent endpoint's schema can reach an acuity property. |
| F2 | `FlagDto.Label` is an English sentence built on the server. French is the default language. | The API returns the flag code and its numbers (days, percent, date, minutes); each client renders the sentence from its own FR and EN strings. Same for rule-violation messages. |
| F3 | Skin flag: the specification says "shows for 7 days"; `domain.js` keeps it while `daysBetween <= 7`, which is 8 calendar days. | Ported exactly, then changed on 13 Dec 2026 when Chrysanthi answered N17: 7 days in all. |
| F4 | A control shows as "overdue" on the pathway from 4 days late (`controls()`), but the overdue flag fires at 7 days. | Ported exactly, then changed on 13 Dec 2026 when Chrysanthi answered N18: overdue at 7 days in both places. |
| F5 | A consolidation message to the family has no table: `Acknowledgement` hangs off `Prescription`, and consolidation creates no prescription. | One `family_instruction` table (regime change or consolidation start, message, sent date, read date) replaces `Acknowledgement`. |
| F6 | `Entities.cs` gaps: no `practice_id` on nine tables that row-level security needs it on; `Child` has no last name though the DTO returns one; `Visit` has no due date; acuity is `int? Tenths` in C# and a string in the diagram. | `practice_id` on every table; add last name; due dates stay derived (never stored); acuity stored as nullable tenths plus the test used. |
| F7 | No endpoint creates a child and starts patching: `RecordVisitRequest` carries first-visit acuity, Lang and TNO, but nothing carries the regime, and `InviteFamilyRequest` creates no course. The acknowledge route is tied to a prescription, so a consolidation message cannot be confirmed (F5). Also missing: set treat, set reminder, register a push token, list alerts, redeem an invite, who-am-I. | Added to the Phase 2 endpoint list (section 3). |
| F8 | `docs/02-technical-architecture.md` predates the build prompt: different folder layout, `Lynxi.Contracts` and `Lynxi.Workers` projects, role name `guardian`, and "AI: none". | Build prompt wins. ADR 0003 records the layout; I update the architecture document in Phase 1. |
| F9 | Specification section 5 still lists the French interface and clinician phone alerts as "not built this round". | French is built. Clinician phone alerts stay a bell with live updates unless you say otherwise (question 13). |
| F10 | JavaScript `Math.round` rounds halves up; C# `Math.Round` rounds halves to even. The seed's random generator relies on exact double arithmetic. | Domain uses `MidpointRounding.AwayFromZero`; the seed generator is ported with 64-bit integer arithmetic; a test compares the C# seed with a JSON dump of `Seed.build` session by session. One test input cannot be ported as written: test Q14 adds a 0.0001-minute session outside the window, and the C# model holds whole minutes; I port it as 1 minute, which leaves every asserted number unchanged, and say so in the test. |
| F11 | The specification points to `docs/archive/` (personas, product rationale). That folder is not in this repository. | Question 16. |
| F12 | The demo data is generated relative to "today". A hosted demo left running for a week drifts: Léa is no longer one hour from her alarm, and children slide into "needs attention". | "Reset demo data" re-seeds relative to the current day; optional nightly reset on the hosted demo (question 17). The reset is a separate path that exists only when demo mode is on: it runs as the database owner, is limited to the demo practice, and also clears audit rows and invited sign-in accounts, which the normal application role cannot touch (ADR 0006). |
| F13 | A parent can type their child's name into the assistant. "Nothing that identifies the child is sent to the model" cannot be guaranteed for free text. | Known names (child, guardian, clinician) are stripped before any model call, the input carries a "do not type names" hint, and the limit is stated in `docs/ai/`. Question 15. |

## 2. Questions

Each has my recommendation, so "agree" is a complete answer.

### 2.1 The eight you expected

1. **LLM provider, model and key.** Recommendation: Claude Haiku 5.5 (`claude-haiku-5-5`, model id to confirm against the provider's documentation in Phase 5) behind `ILlmClient`, key in your own Anthropic account, set as an environment variable on the demo host only. The assistant shows approved entries word for word (ADR 0008), so the model's job is small: decide in scope or not, and pick the entry. Retrieval uses an embedding model run locally in ONNX Runtime, so there is one key, not two. Alternative: Mistral, if "processed in the EU by a French provider" matters for the pitch; the interface makes the swap a configuration change. Prices NOT VERIFIED; I check them at the start of Phase 5.
2. **Hosting and budget.** Recommendation: one new virtual machine with 8 GB of memory at a French provider (Scaleway or OVHcloud), running the same Docker Compose file plus Caddy for HTTPS. It must be a new machine, separate from anything you already run. I need from you: the provider account, a domain or subdomain, and a monthly ceiling. Alternative: Azure Container Apps with managed PostgreSQL, closer to your .NET habits but more parts and a higher bill. This is a demo host only; HDS hosting is a separate decision before any real patient.
3. **How investors install the app.** Recommendation: TestFlight for iPhone and a direct install link (EAS internal distribution) for Android. Expo Go is not suitable: it cannot receive remote push on Android in recent Expo versions (to verify against the version we install in Phase 4), and it shows Expo's shell, not Lynxi. This needs an Apple Developer Program membership and an Expo account. Apple enrolment can take days, so please start it now if you do not have one.
4. **Logo, colours, mascot.** Recommendation: carry over the prototype's look (teal, amber, purple, navy; the lynx with the eye patch; the drawn child) as design tokens shared by both apps. Tell me if a designer's files exist.
5. **Demo logins.** Recommendation: three staff (Dr Claire Vasseur, ophthalmologist; Marion Delmas, orthoptist; one practice admin) and all eight families, since each child already has a named guardian. The demo script uses Léa (one hour from the alarm), Noah (needs attention) and Adam (unseen regime change). One shared demo password, read from an environment variable, never committed.
6. **Keycloak.** Recommendation: keep it (ADR 0004). It costs one container and about a day of realm set-up. In return the roles, the second factor for clinicians and later federation with Pro Santé Connect are configuration, not code we write and must defend to a security reviewer. The lighter option is ASP.NET Core Identity inside the API; I would take it only if the demo host has to be very small.
7. **Which register questions block a phase.** None blocks Phases 1 to 3: every open item is already coded as an assumption in `domain.js`, and I port those numbers unchanged. Before Phase 4 it would help to have N1 (does the timer stop itself at the alarm), N3 (day and night) and N5 (naming Cicalfate), because they change parent screens; I build the current behaviour if they are still open. Before Phase 5 I need N19 (simulator assumptions) reviewed, or the phase report will say "unreviewed". N20 (assistant content) is a hard gate for Phase 6: the build prompt allows only approved entries outside development, so with nothing approved the hosted assistant refuses every question (question 20).
8. **Simulator assumptions for Chrysanthi.** Listed in section 5; they go to her as N19.

### 2.2 More decisions that are yours

9. **GitHub.** There is no remote. CI needs one. May I assume a private GitHub repository that you create, and that I push only when you say so?
10. **Accounts.** Do you have an Apple Developer membership, a Google account for Firebase (Android push needs it), and an Expo account?
11. **Invitations.** "A family joins only through a clinician's invitation" is the channel story. Recommendation: build it for real (clinician records the first visit, gets a code; the parent redeems it in the app and sets a password), and also seed the eight families so the demo does not depend on it.
12. **Sign-in strength for the demo.** Recommendation: passwords for everyone now; the one-time code for parents and the second factor for clinicians are switched on in Keycloak before a pilot, and the demo script says so.
13. **Clinician phone alerts (SME Q16).** Recommendation: the bell and live updates on the web dashboard only. A clinician mobile app or SMS is outside the build prompt.
14. **Naming Cicalfate.** The specification leaves the brand name open (N5), and the prototype shows "for example Cicalfate". Recommendation: the demo says "a repair cream" with no brand until Chrysanthi signs N5. Investors will screenshot it.
15. **Names typed into the assistant** (F13). Recommendation as stated: strip known names, hint in the input, limit documented.
16. **`docs/archive/`.** Should I copy the archived product document from `C:\Development\Git\lynxi-prototype` into this repository, or is the feature guide enough?
17. **Demo drift** (F12). Recommendation: a reset button for the practice admin, plus an automatic reset at 04:00 on the hosted demo.
18. **Games card.** Rule 6 keeps acuity-tiered games out. Recommendation: port `gameTier` with its test because every test must be ported, but show no tier on the clinician page and no "levels" card in the parent app. A "games: coming soon" line with no mention of levels can stay if you want the teaser.
19. **Test phones.** iPhone builds are made in Expo's cloud because this machine runs Windows. Which phones will you test on? I can only verify notifications and the locked-screen timer on real devices, and I will mark them NOT VERIFIED until you have run them.

20. **Assistant content on the hosted demo.** Every entry starts as `draft`, and only `approved` entries may be used outside development. Recommendation: Chrysanthi approves at least the entries the demo script uses before Phase 6. I will not mark anything approved myself, and I will not treat the demo host as "development" to get round the rule.
21. **Daily reminder.** The build prompt asks for push for the alarm, the reminder and new instructions. Recommendation: the alarm and the reminder are notifications scheduled on the phone itself, so they fire with no connection; only new instructions are pushed from the server. To the parent they look the same. Say if you want the reminder sent from the server.
22. **Alarm on a locked iPhone.** Criterion M3 says the phone beeps until the parent stops the timer. My understanding, NOT VERIFIED, is that iOS does not let an app sound continuously while locked. Recommendation: a notification with sound, repeated a fixed number of times, and the flashing screen as soon as the app is opened. This weakens an SME criterion, so it is also N23 for Chrysanthi.

### 2.3 For Chrysanthi

Added to the question register in `docs/01-functional-specifications.md` as N17 to N23: the length of the skin flag, the two "overdue" numbers, the simulator assumptions, the assistant's topics and draft answers, who checks French clinical wording, whether "under 50% within 14 days" is the right thing to predict, and the alarm on a locked phone.

## 3. Plan by phase

Each phase ends with all tests run, docs updated, one commit series on a branch, a short report, and a stop.

### Phase 1: foundation

- Solution in `src/api/`: `Lynxi.Domain` (pure C#), `Lynxi.Infrastructure`, `Lynxi.Api`, `tests/Lynxi.Domain.Tests`, `tests/Lynxi.Api.Tests` (ADR 0003).
- `Lynxi.Domain` ported from `domain.js` function by function: regimes, rules, adherence, streak, controls, flags, status, the four validators, game tier. Test first: the 11 tests are ported one for one with the same names and the same numbers, and fail before the port exists.
- Demo seed ported from `seed.js` (same generator, same seeds), because test 11 checks it.
- Time rules (ADR 0005): practice time zone, `DateOnly` days, `TimeProvider` everywhere.
- EF Core model and first migration: the diagram in the architecture document plus F5 and F6, an append-only audit table, the pgvector extension enabled. Row-level security policies in the migration (ADR 0006).
- Docker Compose in `infra/`: PostgreSQL with pgvector, Redis, Keycloak, API. Keycloak realm file with the four roles; a script creates demo users from an environment variable.
- GitHub Actions: build, tests, format check. `README` quick start. `CLAUDE.md` section 4 and `VERIFY_CMD` switch to `dotnet test src/api --nologo`.
- Versions of every tool checked at install time and written into ADR 0003's consequences.

Exit test: `docker compose up` gives four healthy containers; domain tests green; a database test shows practice B's user reads zero rows of practice A.

### Phase 2: API

- Endpoints from the architecture document, section 3.1, plus the F7 additions: `POST /api/children` (first visit: child, baseline acuity, Lang, TNO, regime, invite code), `POST /api/invites/redeem`, `GET /api/me`, `PUT /api/children/{id}/treat`, `PUT /api/children/{id}/reminder`, `POST /api/me/devices`, `GET /api/alerts`, `GET /api/clinicians`.
- One folder per use case: endpoint, request, FluentValidation validator, handler. Rule violations return 422 with a code (F2).
- Session sync: idempotent on the phone's ids, split at local midnight, 24-hour cap, today-only delete.
- Hangfire jobs inside the API process: flag evaluation after sync and nightly, unseen change, overdue control. SignalR hub with one group per practice. `IPushSender` with an Expo implementation and a recording fake.
- Audit row for every regime change, control, consolidation start and completion.
- OpenAPI document emitted at build; Orval generates `src/shared/api-client`; CI fails when it is stale (ADR 0007).
- Seed command: one fictional practice, eight children, plus a second small practice used only by isolation tests.
- Integration tests against a real PostgreSQL in a container, with a test token issuer in place of Keycloak: every acceptance criterion M1 to M7 and W1 to W5 that the API can prove, the F1 acuity test, tenant isolation, role checks (only orthoptist and ophthalmologist change a regime).

Exit test: the demo story runs end to end over HTTP in an integration test (parent syncs a session, clinician list updates, clinician changes regime, parent acknowledges).

### Phase 3: clinician web

- Next.js with TypeScript in `src/web/`, sign-in through Keycloak, generated client, French default with English, no literal strings (lint rule).
- Screens: children list (counters, status and clinician filters, search, sort), child page (alert strip, key figures, pathway, 28-day chart, prescription, first visit, acuity history, family reports, notes), the four actions with their refusals, add a child with first visit and invitation, alert bell, live updates over SignalR.
- Tests: component tests for the chart and the forms; Playwright for the demo path in both languages.

Exit test: Playwright signs in as Dr Vasseur, changes Léa's regime and sees "Seen by the family" appear after an API call made as the parent.

### Phase 4: parent app

- Expo with TypeScript in `src/mobile/`: Today (ring, drawn child with RE and LE, timer, sessions), Rewards (gift, stickers, streak), Progress, Care (plan, instruction banner and "I have read this", reminder, treat), Hard day with skin tips and brave bonus.
- Timer: the start time is stored on the phone; elapsed time is always "now minus start". Sessions queue offline and sync when a connection returns.
- Notifications: the end-of-time alarm and the daily reminder are local notifications scheduled on the phone, so they fire offline; new instructions arrive as remote push with no health detail in the text.
- Tests: unit tests for timer arithmetic, alarm scheduling and the offline queue; one scripted run of the parent demo path on an Android emulator.

Exit test: on a real phone, start the timer, lock the phone, and the alarm fires at the right minute; marked NOT VERIFIED until you have done it on yours.

Open point, not decided: the alarm on a locked iPhone (question 22, N23).

### Phase 5: AI

- **Drop-off prediction.** Simulator, features, training and evaluation in `ml/`, one command. Logistic regression first, exported to ONNX and run in the API. Reason codes come from the largest per-feature contributions, mapped to plain FR and EN sentences. A parity test feeds the same feature rows to Python and C# and compares probabilities. The probability maps to low, medium or high at two cut-offs fixed on the validation set and stored with the model. The evaluation report gives AUC, calibration and results per regime on held-out simulated families, beside the baseline "5-day adherence under 60%". Training reads a sessions file in one documented format, so pilot data can replace simulated data with no code change. Predictions stored with model version and inputs. Clinician-only chip and panel, visibly separate from the rule-based flags, labelled "trained on simulated data, not validated on patients". It never changes the plan or the status.
- **Parent assistant.** 25 to 30 draft entries in `content/assistant/` (FR and EN, `status: draft`), embedded into pgvector. Answers are approved entries shown word for word with their source (ADR 0008). Refusal with "Send this question to your clinic", which creates a message on the child's page. The chat is labelled as an AI assistant with a short "not medical advice" line. Evaluation set of at least 40 questions (in scope, out of scope, attempts to get medical advice, attempts to override the rules). The pass rate I report is the one against the real model, run in CI when the key is present as a CI secret. Without a key CI runs the same set against the mock, which checks the rule filter and retrieval only; that figure is labelled as such and is not presented as the assistant's pass rate.
- **Smart nudges.** `INudgeEngine` with a statistics implementation: usual start time, activities that go with longer sessions, weak weekdays. Each suggestion carries its reason. Accept, change or switch off; a clinician-side list of nudges sent. Nudge text is built from fixed templates that cannot mention vision or results, and nudges never change the plan.
- AI call log, feature flags per practice changed without a deploy, `docs/ai/` with one page per feature.

Exit test: the three evaluations run from one command each, and their numbers are in `docs/ai/`.

### Phase 6: demo readiness

End-to-end tests for the demo script, the reset action, the hosted environment, installable builds, a one-page demo script, and the README timed with a clean clone.

## 4. Proposed ADRs

| ADR | Decision proposed |
| --- | --- |
| 0003 | Repository layout from the build prompt; three projects, workers inside the API process |
| 0004 | Keep Keycloak; roles as in the build prompt; passwords for the demo |
| 0005 | Days, time zones and rounding |
| 0006 | How row-level security is implemented and tested |
| 0007 | Minimal APIs, built-in OpenAPI, Orval client; codes in the API, sentences in the clients |
| 0008 | Assistant answers are approved text word for word; local embeddings; `ILlmClient` |

Hosting and app distribution get their ADRs once questions 2 and 3 are answered.

## 5. Drop-off simulator: assumptions for Chrysanthi (N19)

Every line is an **Assumption**. None comes from data or from the literature; I will not cite figures I have not checked.

1. Families fall into six patterns: steady, slow fade, sudden stop, weekend gaps, refusal-driven, skin-driven. The share of each is a guess.
2. Longer regimes are harder: average adherence falls from 6 hours a day to day and night.
3. Younger children refuse more often than older ones.
4. School days go better than weekends and holidays for children patched at school.
5. A fade is gradual, over two to four weeks. A sudden stop follows an event (illness, a holiday, a bad skin reaction).
6. A refusal report makes a short day more likely on the following days.
7. Skin irritation lowers patching for about a week, then recovers or leads to a stop.
8. Families who take longer to confirm a new instruction are more likely to fade.
9. The timer is imperfect: some sessions are started late or left running.
10. What is predicted: a family at 50% or more today falls under 50% five-day adherence on at least one day in the next 14.

Because the model is trained and tested on data from this simulator, a good score shows that the pipeline works and that the model finds the patterns we planted. It says nothing about real families. Every report will say so.

## 6. Five hard questions

1. **Is the scope realistic for one engineer?** It is large. Each phase ends in something that runs, so a cut never leaves a broken demo. If time runs short the order of cuts is: Android store track, nightly reset, the learned parts of nudges, the second-language polish of rarely seen screens. Nothing on the "never bend" list is on the cut list.
2. **What does the drop-off model's score mean?** See section 5. Not accuracy on patients.
3. **Do prediction and the assistant make Lynxi a medical device or a regulated AI system?** I cannot answer that; it needs the outside advice already listed in the project brief. What the design does: clinician-only prediction that changes nothing, an assistant that cannot produce text Chrysanthi has not approved, and a switch for each.
4. **How do we prove families never see acuity?** Three layers: no acuity field in any parent DTO, a database policy, and a test over the OpenAPI document (F1).
5. **Will the timer and alarm be right on a locked phone?** The arithmetic will, because it never counts ticks. The alarm depends on each phone's notification settings and on the iOS limit above. NOT VERIFIED until Phase 4 on real devices.
