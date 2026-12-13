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

| Job | Trigger | Does |
| --- | --- | --- |
| Evaluate flags | After each session sync and nightly | Recomputes status; on a change to "needs attention", queues a clinician alert |
| Clinician alert (SME Q16) | Queued by the job above | Push or SMS to the lead clinician; content carries no health detail |
| Daily reminder | Per guardian, at their chosen time | Push to the parent |
| Unseen change | Nightly | Flags regime changes not confirmed after 3 days |
| Overdue control | Nightly | Flags controls 7 days past due |
| Midnight split | On sync | Splits a session that crosses midnight into per-day sessions |

### 1.4 Multi-tenancy

One database, shared schema, **row-level security by practice**. Every clinical table carries `practice_id`. The API sets `app.practice_id` and `app.user_id` on the connection from the validated token; PostgreSQL policies restrict every query to that practice, and guardians to children they hold a care link for. EF Core global query filters repeat the rule as a second line of defence. A schema per practice was rejected for now: it complicates migrations and brings no benefit at pilot scale.

### 1.5 Identity

Keycloak as the OIDC provider, issuing JWTs to both apps. Parents sign in with a one-time code; clinicians with password plus a second factor, with Pro Santé Connect federation to evaluate (to verify eligibility). Roles in the token: `Parent`, `Orthoptist`, `Ophthalmologist`, `PracticeAdmin` (ADR 0004); the data model keeps the word guardian for the person. In the demo everyone signs in with a password; the one-time code and the second factor are for the pilot. SME Q17: `orthoptist` and `ophthalmologist` carry the same prescribing permissions.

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

DTO records are in `backend-contracts/Dtos.cs`. Each row lists the prototype function (`app/src/mocks/api.js`) it replaces.

### 3.1 REST endpoints

| Method and path | Role | Request → response | Replaces |
| --- | --- | --- | --- |
| `GET /api/children` | Clinician | query: status, clinicianId, q → `ChildSummaryDto[]` | `patients()` |
| `GET /api/children/{id}` | Clinician | → `ChildDetailDto` | `patient()` |
| `GET /api/me/child` | Guardian | → `ParentTodayDto` | `parentPatient()` |
| `POST /api/children/{id}/sessions` | Guardian | `SyncSessionsRequest` → `ParentTodayDto` | `logTimerSession()` |
| `DELETE /api/children/{id}/sessions/{sessionId}` | Guardian | → 204; today's sessions only | `deleteSession()` |
| `POST /api/children/{id}/day-reports` | Guardian | `ReportHardDayRequest` → `HardDayResponse` (skin tips or bonus) | `reportDay()` |
| `POST /api/children/{id}/gift` | Guardian | → `GiftResponse` | `openGift()` |
| `POST /api/children/{id}/prescriptions` | Orthoptist, ophthalmologist | `ChangeRegimeRequest` → `ChildDetailDto` | `changeRegime()` |
| `POST /api/children/{id}/prescriptions/current/acknowledge` | Guardian | → 204 | `acknowledgeUpdate()` |
| `POST /api/children/{id}/visits` | Clinician | `RecordVisitRequest` → `ChildDetailDto` | `recordControl()` |
| `POST /api/children/{id}/consolidation` | Clinician | `StartConsolidationRequest` → `ChildDetailDto` | `startConsolidation()` |
| `POST /api/children/{id}/complete` | Clinician | → `ChildDetailDto` | `completeTreatment()` |
| `POST /api/children/{id}/notes` | Clinician | `AddNoteRequest` → 201 | `addNote()` |
| `POST /api/invites` | Clinician | `InviteFamilyRequest` → `InviteDto` | not in prototype |

Rule violations return `422` with a `ProblemDetails` body whose `code` matches a `RuleViolation` value (for example `SameRegime`, `NotInPatchingPhase`, `AcuityRequired`, `FinalControlMissing`), so both clients can show the same plain message.

### 3.2 SignalR

`/hubs/dashboard`, clinicians only, one group per practice.

| Event | Payload | When |
| --- | --- | --- |
| `ChildUpdated` | `ChildSummaryDto` | A session syncs, a report arrives, a family confirms a change |
| `AlertRaised` | `ClinicianAlertDto` | A child becomes "needs attention" |

### 3.3 Contract sharing

The API emits its OpenAPI document at build time. A script regenerates `packages/api-client` (Orval producing typed fetch functions, or NSwag; pick one at build start) and CI fails if the generated client is out of date. `backend-contracts/` is the hand-written seed for `Lynxi.Contracts`; once the API exists, the generated client is the only TypeScript source of DTO types.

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
