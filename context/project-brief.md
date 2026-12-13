# Project brief

## What this project is
Lynxi is a patching companion for children treated for amblyopia (lazy eye). Parents time the patch on a phone and the child earns a "gift of the day"; the treating orthoptist or ophthalmologist sees real patching hours between visits on a web dashboard and sets the plan. It exists because many families do not reach the prescribed patching time and clinicians cannot see what happened at home. It is the first product of a new eye-care company founded by Girish and Chrysanthi. "Lynxi" is a working name.

## Goal of the current phase
Build a fully working investor demo: real API, database, logins, clinician web app and parent mobile app, running end to end on realistic made-up data, with three AI features (drop-off prediction, parent assistant, smart nudges). No real patients in this phase. The build follows `prompts/lynxi-build-prompt.md`, one phase at a time, stopping for Girish's approval after each phase.

## Tech stack & constraints
- Language / framework: ASP.NET Core on .NET 10 with EF Core and PostgreSQL (row-level security per practice, pgvector); Next.js for the clinician web app; Expo (React Native) for the parent app; TypeScript client generated from OpenAPI (ADR 0002).
- AI: drop-off model trained in Python (scikit-learn), exported to ONNX and run in the API; LLM behind an `ILlmClient` interface with a mock implementation; provider not chosen.
- Hosting / infra: Docker Compose locally. Demo host not chosen. Before any real patient data, production must be on a host certified for French health data (HDS).
- Must-use libraries or services: Keycloak for login unless an ADR replaces it; Hangfire, SignalR, Redis as in `docs/02-technical-architecture.md`.
- Must-NOT-use: real patient data anywhere in this repository, in logs or in prompts sent to a model; any feature that measures vision, diagnoses or advises on treatment; iridology content.

## People & roles
- Owner: Girish Ukarande (technology, product)
- Others: Chrysanthi (ophthalmologist, co-founder, clinical authority on every domain rule)

## Decisions already made (do not re-open)
- ADRs 0003 to 0008, accepted 13 Dec 2026: repository layout with three API projects; Keycloak for sign-in; the practice's time zone defines the day; row-level security with parents denied by default; Orval client with codes from the API and sentences in the apps; the assistant shows approved text word for word, with Claude Haiku 5.5.
- Girish's answers to the 22 build-plan questions (`docs/03-build-plan.md`, section 2): every recommendation accepted, 13 Dec 2026.
- France first, clinicians as the channel: a family joins only through a clinician's invitation.
- Parents see adherence, never visual acuity. Only clinicians (orthoptist or ophthalmologist) set or change the regime.
- A prescription is one of four regimes: 6 h a day, school hours (8 h), all day, day and night.
- Patching time is recorded by the timer only; there is no manual entry.
- Adherence is judged over the last 5 days.
- Lifecycle: first visit, patching with controls at 10 days and 1, 2, 3 months, consolidation with a Ryser or Press-On filter, final control.
- French and English at launch, French as the default.
- AI in this build: drop-off prediction (clinicians only, trained on simulated data and labelled as such), parent assistant (approved content only), smart nudges. Acuity-matched games and acuity-trend prediction stay on the roadmap until the regulatory question is answered.
- The clickable prototype is frozen in `reference/prototype/`; its own repository is `C:\Development\Git\lynxi-prototype`.
- Venture materials carry the names Girish and Chrysanthi, in an informal tone.

## Open questions
- N1 to N16 and the unanswered Q numbers in `docs/01-functional-specifications.md`, section 6.
- LLM provider and model; demo hosting and budget; how investors install the mobile app.
- Chrysanthi's review of the assistant's answer content and of the drop-off simulator's assumptions.
- Who pays: family, practice or insurer.
- Final name and trademark check.
- Regulatory classification (EU MDR, EU AI Act), needing outside advice.
