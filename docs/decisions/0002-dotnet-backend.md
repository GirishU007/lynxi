# ADR 0002: .NET 10 backend, Next.js web, Expo mobile

Date: 24 Nov 2026. Status: accepted. Supersedes the stack proposed in `docs/archive/2026-11-23-system-architecture.md`.

## Context
The first architecture note proposed TypeScript end to end with a shared core package. Girish has since chosen a .NET 10 (LTS) / C# backend with PostgreSQL and EF Core, keeping TypeScript on the clients. Chrysanthi's answers of 24 Nov 2026 also made the domain richer (regimes, a visit schedule, a lifecycle with consolidation), which raises the value of a strongly typed domain model on the server.

## Options
1. TypeScript everywhere, rules shared as a package. One language; rules run on the phone and the server from the same code.
2. .NET backend holding the rules, TypeScript clients generated from OpenAPI. Rules have one home; clients stay thin. The end-of-time alarm is the one rule that must also run on the phone.
3. .NET backend plus a hand-maintained TypeScript copy of the rules. Rejected: two implementations drift.

## Decision
Option 2. ASP.NET Core on .NET 10 with vertical slices, EF Core on PostgreSQL with row-level security per practice, FluentValidation, Hangfire for background work, SignalR for live dashboard updates, Redis for cache and backplane, Keycloak for OIDC. Next.js for the clinician web app, Expo for the parent app, both using a client generated from the API's OpenAPI document.

## Consequences
- Domain rules are computed on the server and returned in DTOs; clients do not recompute adherence or flags.
- The phone implements only the timer, the local end-of-time alarm and offline capture.
- `app/src/core/domain.js` and its tests become the specification for `Lynxi.Domain`; `backend-contracts/` seeds `Lynxi.Contracts`.
- Two toolchains to maintain (.NET and Node). Accepted, given Girish's .NET background.
- The prototype in `app/` stays dependency-free and is thrown away when the real clients exist.
