# Lynxi: technical architecture

This document sets the target architecture after the 24 Nov 2026 decision to build on a .NET 10 (LTS) / C# backend with PostgreSQL and EF Core, a Next.js web app for clinicians and an Expo (React Native) app for parents. It replaces `docs/archive/2026-11-23-system-architecture.md`, which proposed TypeScript end to end; the reasons are in `docs/decisions/0002-dotnet-backend.md`. Built so far (13 Dec 2026, Phase 1): the domain rules, the database schema with row-level security, the API host and the Docker Compose stack. The data model in section 2 has since gained `practice_id` and `child_id` on every table, a last name on the child, and one `family_instruction` table in place of `acknowledgement` (`docs/03-build-plan.md`, F5 and F6); `src/api/Lynxi.Domain/Entities.cs` is the current truth. Library names are choices to confirm at build time; no versions are pinned here.

## 1. System architecture

```mermaid
flowchart LR
  subgraph Clients
    MOB["Parent app<br/>Expo / React Native, TypeScript<br/>offline timer and sync"]
    WEB["Clinician web app<br/>Next.js / React, TypeScript"]
    CMOB["Clinician alerts<br/>push or SMS, planned"]
  end
  subgraph Contracts["Generated contract"]
    OAS["OpenAPI document<br/>emitted by the API"]
    TSC["TypeScript client and types<br/>generated with Orval or NSwag"]
  end
  subgraph Backend["ASP.NET Core on .NET 10, hosted in the EU"]
    API["Web API<br/>vertical slices, FluentValidation"]
    DOM["Domain<br/>regimes, adherence, flags, lifecycle"]
    EF["EF Core<br/>Npgsql provider"]
    HUB["SignalR hub<br/>live dashboard updates"]
    JOBS["Background workers<br/>Hangfire: flags, reminders, alerts"]
  end
  subgraph Data
    PG[("PostgreSQL<br/>row-level security per practice")]
    REDIS[("Redis<br/>cache, SignalR backplane")]
    AUD[("Audit log<br/>append-only table")]
  end
  subgraph Identity
    IDP["OIDC provider<br/>Keycloak"]
    PSC["Pro Santé Connect<br/>to verify"]
  end
  subgraph External["Third parties"]
    PUSH["APNs / FCM"]
    PMS["Practice software<br/>Doctolib, AREA: to scope"]
  end
  MOB --> TSC
  WEB --> TSC
  TSC -. generated from .-> OAS
  API -. emits .-> OAS
  TSC --> API
  WEB <--> HUB
  API --> DOM
  JOBS --> DOM
  API --> EF
  JOBS --> EF
  EF --> PG
  API --> AUD
  API --> REDIS
  HUB --> REDIS
  MOB --> IDP
  WEB --> IDP
  API -. validates JWT .-> IDP
  IDP -. federates .-> PSC
  JOBS --> PUSH
  PUSH --> MOB
  PUSH --> CMOB
  JOBS -. planned .-> PMS
```

### 1.1 Repository and backend structure

Set by ADR 0003 (13 Dec 2026), which replaced the layout first drawn here. The domain has no dependency on EF Core or ASP.NET. From Phase 2 each use case is one folder holding its endpoint, request, validator and handler. Background jobs run inside the API process.

```
src/api/                    Lynxi.slnx, package versions in Directory.Packages.props
├─ Lynxi.Domain/            Enums, entities, rules (pure C#, ported from domain.js)
├─ Lynxi.Infrastructure/    EF Core DbContext, migrations, row-level security, demo seed
├─ Lynxi.Api/               Host, sign-in validation, endpoints (Features/ from Phase 2)
└─ tests/
   ├─ Lynxi.Domain.Tests/   The prototype's rule tests, ported one for one
   └─ Lynxi.Api.Tests/      Seed parity, row-level security, API host, smoke test
src/web/                    Next.js clinician dashboard (Phase 3)
src/mobile/                 Expo parent app (Phase 4)
src/shared/                 Generated API client, shared translation keys (Phase 2)
infra/                      docker-compose.yml, Keycloak realm, database init, scripts
content/assistant/          Approved answers for the parent assistant (Phase 5)
ml/                         Drop-off model (Phase 5)
reference/                  Frozen prototype and uncompiled C# contracts; read-only
```

### 1.2 Where rules run

| Rule | Runs in | Why |
| --- | --- | --- |
| Adherence, flags, status, control schedule, lifecycle guards | `Lynxi.Domain` on the server | One implementation; clients display results from the API |
| End-of-time alarm | Mobile app, locally | Must fire offline and with the app closed (local notification scheduled at timer start) |
| Timer and session capture | Mobile app, synced later | Patching happens without a connection |
| Form checks | Both: FluentValidation on the API, the generated types on the clients | The API is the authority |

The prototype's `app/src/core/domain.js` is the executable specification for `Lynxi.Domain`; its 11 tests are the first tests to port.

### 1.3 Background work

Flags, status and adherence are computed on every read and never stored, so most of what the first draft listed as jobs needs none: an unseen change or an overdue control shows the moment the page is read.

| Work | Where | Does |
| --- | --- | --- |
| Clinician alert (SME Q16) | Hangfire, hourly, inside the API process | For each practice, records one alert for the lead clinician per run of days on which a child carries a high flag, and tells open dashboards |
| Midnight split | In the session sync request | Cuts a timer run at the practice's midnight, capped at 24 hours |
| New instruction | After the clinician's change is saved | Push to the family's phones; the text carries no health detail |
| End-of-time alarm, daily reminder | On the phone | Local notifications (Decision, 13 Dec 2026), so they fire offline |

### 1.4 Multi-tenancy

One database, shared schema, **row-level security by practice**. Every clinical table carries `practice_id`. The API sets `app.practice_id`, `app.role`, `app.guardian_id` and `app.user_id` for each transaction after matching the token's sign-in name to its own clinician or guardian row; PostgreSQL policies restrict every query to that practice, and guardians to children they hold a care link for. EF Core global query filters repeat the rule as a second line of defence. A schema per practice was rejected for now: it complicates migrations and brings no benefit at pilot scale.

### 1.5 Identity

Keycloak as the OIDC provider, issuing JWTs to both apps. Parents sign in with a one-time code; clinicians with password plus a second factor, with Pro Santé Connect federation to evaluate (to verify eligibility). Roles in the token: `Parent`, `Orthoptist`, `Ophthalmologist`, `PracticeAdmin` (ADR 0004); the data model keeps the word guardian for the person. In the demo everyone signs in with a password; the one-time code and the second factor are for the pilot. SME Q17: `orthoptist` and `ophthalmologist` carry the same prescribing permissions.

### 1.6 Clinician dashboard (Phase 3)

`src/web` is a Next.js site whose pages run in the browser (ADR 0009). The browser signs in to Keycloak with the authorisation-code flow and PKCE, keeps the token for the tab, and calls the API through the generated client; the API names the dashboard's address as the only browser origin it accepts. Screens read through React Query. After a write the API's answer replaces the cached page; when SignalR says a child changed, that child and the list are read again. Every sentence comes from `src/lib/fr.ts` or `en.ts`, built from the codes and numbers the API sends. The dashboard holds no rules: the two thresholds it repeats (the five-day window in a column title, the hour past the alarm in the chart's colours) are for wording and colour only.

### 1.7 Parent app (Phase 4)

An Expo (React Native) app in `src/mobile`, in TypeScript, talking to the API through the same generated client as the dashboard (ADR 0010). Four tabs: Today, Rewards, Progress, Care.

| Part | File | What it does |
| --- | --- | --- |
| Timer arithmetic | `src/lib/timer.ts` | Elapsed time is "now minus the stored start"; whole minutes; split at midnight; the alarm time |
| Locked-phone alarm | `src/lib/alarm.ts` | The moments to notify: the alarm, then every 30 seconds for 10 minutes (Decision, 14 Dec 2026) |
| Offline queue | `src/lib/queue.ts` | Finished runs wait on the phone until the server has answered about each one |
| Store | `src/lib/store.ts` | One state for the screens: the server's day, the running timer, the queue; books the alarm and the reminder |
| Sign-in | `src/lib/auth.ts`, `signin.ts` | Keycloak code flow with PKCE; refresh token in the phone's keychain |
| Notifications | `src/lib/notifications.ts` | Local alarm and daily reminder; push token for "new instruction" |

The phone, the server, the clock and the notifications are passed into the store as parameters, so every rule above is tested without a phone. The same code runs in a browser for development and for the Playwright run of the parent path; notifications do nothing there.

## 2. Domain data model

```mermaid
erDiagram
  PRACTICE ||--o{ CLINICIAN : employs
  PRACTICE ||--o{ CHILD : follows
  CLINICIAN ||--o{ CHILD : "is lead for"
  CHILD ||--o{ CARE_LINK : "is cared for through"
  GUARDIAN ||--o{ CARE_LINK : holds
  PRACTICE ||--o{ INVITE : issues
  CHILD ||--|| TREATMENT_COURSE : has
  TREATMENT_COURSE ||--o{ PRESCRIPTION : contains
  TREATMENT_COURSE ||--o{ VISIT : contains
  TREATMENT_COURSE ||--o| CONSOLIDATION : "moves to"
  CLINICIAN ||--o{ PRESCRIPTION : writes
  PRESCRIPTION ||--o| ACKNOWLEDGEMENT : "is confirmed by"
  VISIT ||--o{ ACUITY_MEASUREMENT : records
  VISIT ||--o| BINOCULAR_TEST : records
  CLINICIAN ||--o{ VISIT : conducts
  CHILD ||--o{ PATCH_SESSION : logs
  CHILD ||--o{ DAY_REPORT : has
  CHILD ||--o{ CLINICAL_NOTE : has
  CHILD ||--o{ STICKER_AWARD : earns
  CHILD ||--|| REWARD_SETTINGS : has
  CHILD ||--o{ CLINICIAN_ALERT : raises
  GUARDIAN ||--o{ REMINDER : sets
  GUARDIAN ||--o{ CONSENT : gives

  PRACTICE {
    uuid id PK
    string name
    string city
  }
  CLINICIAN {
    uuid id PK
    uuid practice_id FK
    string name
    string role "ClinicianRole"
  }
  CHILD {
    uuid id PK
    uuid practice_id FK
    uuid lead_clinician_id FK
    string first_name
    date date_of_birth
    string amblyopic_eye "Eye"
    string cause "AmblyopiaCause"
    boolean wears_glasses
  }
  GUARDIAN {
    uuid id PK
    string name
    string contact
  }
  CARE_LINK {
    uuid id PK
    uuid child_id FK
    uuid guardian_id FK
    string relation
  }
  INVITE {
    uuid id PK
    uuid practice_id FK
    string code_hash
    datetime expires_at
    datetime used_at
  }
  TREATMENT_COURSE {
    uuid id PK
    uuid child_id FK
    string phase "TreatmentPhase"
    date first_visit_date
    date completed_date "null until completed"
    string game_tier "GameTier, null if acuity not in tenths"
  }
  PRESCRIPTION {
    uuid id PK
    uuid course_id FK
    uuid clinician_id FK
    string regime "PatchingRegime"
    string patch_type "PatchType"
    date start_date
    date end_date "null while current"
    string message_to_family
  }
  ACKNOWLEDGEMENT {
    uuid id PK
    uuid prescription_id FK
    uuid guardian_id FK
    datetime read_at
  }
  CONSOLIDATION {
    uuid id PK
    uuid course_id FK
    uuid clinician_id FK
    string filter "ConsolidationFilter"
    date start_date
  }
  VISIT {
    uuid id PK
    uuid course_id FK
    uuid clinician_id FK
    string kind "VisitKind"
    date due_date "null for first and final"
    date visit_date
  }
  ACUITY_MEASUREMENT {
    uuid id PK
    uuid visit_id FK
    string eye "Eye"
    string value "tenths or NotMeasurable"
    string test "AcuityTest"
  }
  BINOCULAR_TEST {
    uuid id PK
    uuid visit_id FK
    int lang_score "0 to 3, null if not done"
    string tno_result "notation to confirm, N12"
  }
  PATCH_SESSION {
    uuid id PK "generated on the phone"
    uuid child_id FK
    date day
    datetime started_at
    int minutes
    string activity
    datetime synced_at
  }
  DAY_REPORT {
    uuid id PK
    uuid child_id FK
    date day
    string reason "HardDayReason"
    string note
    boolean bonus_armed
  }
  CLINICAL_NOTE {
    uuid id PK
    uuid child_id FK
    uuid clinician_id FK
    datetime written_at
    string text
  }
  STICKER_AWARD {
    uuid id PK
    uuid child_id FK
    date day
    string sticker
    boolean is_bonus
  }
  REWARD_SETTINGS {
    uuid child_id PK
    string treat
  }
  CLINICIAN_ALERT {
    uuid id PK
    uuid child_id FK
    uuid clinician_id FK
    string flag_code "FlagCode"
    datetime sent_at
    string channel "push or sms"
  }
  REMINDER {
    uuid id PK
    uuid guardian_id FK
    uuid child_id FK
    boolean enabled
    time at_time
  }
  CONSENT {
    uuid id PK
    uuid guardian_id FK
    uuid child_id FK
    string version
    datetime given_at
    datetime withdrawn_at
  }
```

**What changed from the first model, and why.**

| Change | Driven by |
| --- | --- |
| `PRESCRIPTION.hours_per_day` replaced by `regime` enum | SME: four regimes |
| `PATCH_SESSION.source` removed | SME Q5: timer only |
| New `TREATMENT_COURSE` with `phase` | SME: patching, consolidation, final control |
| New `VISIT` with `kind` (first, d10, m1, m2, m3, final) | SME: fixed control schedule |
| Acuity now belongs to a visit | SME: every control records acuity |
| New `BINOCULAR_TEST` | SME: Lang and TNO at the first visit |
| New `CONSOLIDATION` with filter | SME: Ryser or Press-On |
| `DAY_REPORT.bonus_armed`, `STICKER_AWARD.is_bonus` | SME Q4: extra motivation after a refusal |
| New `CLINICIAN_ALERT` | SME Q16: alert to the phone |
| `REVIEW` removed | "Mark as reviewed" withdrawn |
| `TREATMENT_COURSE.game_tier` | SME Q3: tiers by baseline acuity (planned feature) |

**Enums** (C# definitions in `backend-contracts/Enums.cs`): `PatchingRegime`, `TreatmentPhase`, `VisitKind`, `ConsolidationFilter`, `HardDayReason`, `ClinicianRole`, `Eye`, `AmblyopiaCause`, `PatchType`, `AcuityTest`, `GameTier`, `ChildStatus`, `FlagCode`, `FlagSeverity`.

**Derived, never stored:** adherence, streak, flags, status and control states are computed by `Lynxi.Domain` from sessions, prescriptions and visits. `game_tier` is stored because it is fixed at the first visit.

**EF Core mapping notes.** Enums are stored as strings (`HasConversion<string>()`) so the database stays readable. `Prescription` and `Visit` are insert-only: no update path is exposed. `PatchSession.Id` is client-generated, so a retried sync is idempotent.

## 3. API and integration contracts

Built in Phase 2. The contract is `src/shared/openapi.json`, written from the running API by its tests; the TypeScript client in `src/shared/api-client` is generated from that file. Request and response records live beside their endpoints in `src/api/Lynxi.Api/Features/`. `reference/backend-contracts/Dtos.cs` was the starting point and is no longer the source.

### 3.1 REST endpoints

"Prescriber" means orthoptist or ophthalmologist (SME Q17). "Staff" adds the practice admin, who reads and cannot change a plan.

| Method and path | Who | Answers | Replaces in the prototype |
| --- | --- | --- | --- |
| `GET /api/me` | Anyone signed in | Who the API takes them for; `Unknown` until an invitation is redeemed | not in prototype |
| `GET /api/children` | Staff | The list; filters `status`, `clinicianId`, `q` combine | `patients()` |
| `GET /api/children/{id}` | Staff | The child's page | `patient()` |
| `GET /api/clinicians` | Staff | The practice's clinicians | `clinicians()` |
| `GET /api/alerts`, `POST /api/alerts/{id}/read` | Staff | The bell | bell on the list |
| `POST /api/children` | Prescriber | First visit: child, baseline, regime; returns the page and a one-time invitation code | not in prototype |
| `POST /api/children/{id}/prescriptions` | Prescriber | Change the regime | `changeRegime()` |
| `POST /api/children/{id}/visits` | Prescriber | Record a control or the final control | `recordControl()` |
| `POST /api/children/{id}/consolidation` | Prescriber | Start consolidation | `startConsolidation()` |
| `POST /api/children/{id}/complete` | Prescriber | Close the course | `completeTreatment()` |
| `POST /api/children/{id}/notes` | Prescriber | Add a note | `addNote()` |
| `POST /api/children/{id}/invite` | Prescriber | A fresh code while no family is linked | not in prototype |
| `POST /api/invites/redeem` | Signed in with the Parent role | Link this sign-in to the child | not in prototype |
| `GET /api/me/child` | Parent | Everything the parent app shows, with the practice's time zone; no acuity, test, note, flag or status | `parentPatient()` |
| `POST /api/children/{id}/sessions` | Parent | Save timer runs; safe to send twice; each refused run is listed with its reason and the rest are saved | `logTimerSession()` |
| `DELETE /api/children/{id}/sessions/{sessionId}` | Parent | Remove a session of today | `deleteSession()` |
| `POST /api/children/{id}/day-reports` | Parent | Hard day; skin tips as codes, or the bonus | `reportDay()` |
| `POST /api/children/{id}/gift` | Parent | Open today's gift | `openGift()` |
| `POST /api/children/{id}/instructions/current/acknowledge` | Parent | "I have read this" | `acknowledgeUpdate()` |
| `PUT /api/children/{id}/treat`, `PUT /api/children/{id}/reminder` | Parent | Treat and reminder time | `setTreat()`, `setReminder()` |
| `POST /api/me/devices` | Parent | Register the phone for push | not in prototype |

A refused rule answers `422` with a `code` from `RuleViolation` (for example `SameRegime`, `AcuityRequired`, `FinalControlMissing`, `GiftNotAvailable`). A malformed request answers `400`. The API returns codes and numbers; each app words the sentence in French or English (ADR 0007). A child outside the caller's practice or family answers `404`, the same as a child that does not exist.

Every `/api` request runs in one database transaction, which is what carries the practice and role to the row-level security policies. The response is written only after the commit.

### 3.2 SignalR

`/hubs/dashboard`, staff only, one group per practice. Events carry ids, never clinical data; the dashboard fetches what changed through the endpoints above.

| Event | Payload | When |
| --- | --- | --- |
| `ChildUpdated` | child id | A session syncs, a report arrives, a family confirms, a clinician changes something |
| `AlertRaised` | alert id, child id, lead clinician id | The hourly job finds a child who newly needs attention |

### 3.3 Contract sharing

`dotnet test` compares the API's OpenAPI document with `src/shared/openapi.json` and fails when they differ; running the tests with `LYNXI_UPDATE_OPENAPI=1` rewrites the file. `npm run generate` in `src/shared/api-client` (Orval 8) then regenerates the typed fetch functions, and CI fails when the generated code is out of date. A test walks the contract and fails if any parent endpoint's answer can reach an acuity, test or note field.

### 3.4 Integration boundaries

| Integration | Boundary | Status |
| --- | --- | --- |
| Push (APNs, FCM) | Outbound from workers; payload has no health content | Needed for MVP |
| Doctolib, "AREA" (SME Q16) | To scope: deep link to the patient file, or a summary export. No write into third-party records before a contract and a regulatory opinion | Open (N11) |
| AI | Three features inside the API from Phase 5: drop-off prediction (ONNX model, clinicians only, trained on simulated data), parent assistant (approved text only, ADR 0008), smart nudges. One outbound call, to the LLM provider, carrying no identifying data. The squint photo module stays a separate later service | Phase 5 |
| Games by acuity (SME Q3) | Content service keyed by `GameTier`; not designed until N6 and N7 are answered | Later |

## 4. Security and compliance, in brief

Unchanged in substance from the first architecture note: explicit guardian consent per child, minimum data, EU hosting suitable for French health data (provider and HDS position to verify with counsel), a data-protection impact assessment before the pilot, an append-only audit log, and no health detail in notifications. Two additions follow from Chrysanthi's answers: care tips shown to parents and any write into a patient file are both changes to what Lynxi does with clinical information and need a regulatory opinion first.

## 5. Build order

1. Solution skeleton, `Lynxi.Domain` ported from `domain.js` with its tests.
2. EF Core model and first migration from section 2; row-level security policies.
3. Vertical slices in the order of the demo script: sessions, day reports, regime change, visits, lifecycle.
4. OpenAPI and generated client; Next.js dashboard against it.
5. Expo app: timer with local alarm and offline sync first.
6. Workers: flags and clinician alerts.
