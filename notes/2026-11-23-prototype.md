# 23 Nov 2026: first prototype

## Done
- Project created from `claude-starter-project`; CLAUDE.md, project brief and verify hook filled in.
- Product document and architecture document written (`docs/01`, `docs/02`).
- Clickable prototype in `app/`: parent mobile app (Today, Rewards, Progress, Care) and clinician web dashboard (list, child's page), linked through one in-memory store so an action on one side shows on the other.
- Domain rules in one tested file (`app/src/core/domain.js`, 8 tests).

## Learned
- The starter template has no app stack, so the prototype stack was a fresh decision (ADR 0001).
- "Okulo" was considered as a name and dropped: Okulo Ltd already publishes OKKO Health, an eye app used during amblyopia treatment.
- OKKO Health is a competitor the first market research missed; it is listed as Q25 for Chrysanthi.

## Open
- All Q1 to Q25 in `docs/01-product-and-features.md`.
- Name "Lynxi" is not checked for trademarks or app stores.
- Hosting choice for French health data.
- Prototype is English only; French is required for the pilot.
