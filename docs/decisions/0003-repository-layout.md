# ADR 0003: Repository layout and API project structure

Date: 13 Dec 2026. Status: accepted by Girish, 13 Dec 2026.

## Context
`docs/02-technical-architecture.md` (24 Nov 2026) shows `src/Lynxi.*` beside `apps/` and `packages/`, with five .NET projects. The build prompt, written later, sets `src/api`, `src/web`, `src/mobile`, `src/shared`, `infra`, `content/assistant` and `ml`, and names three projects plus tests. The two must not both be true.

## Options
1. Build-prompt layout, three projects: `Lynxi.Domain`, `Lynxi.Infrastructure`, `Lynxi.Api`. DTOs sit in their feature folder; Hangfire runs inside the API process. Fewest parts; one container to host.
2. Build-prompt layout, five projects, adding `Lynxi.Contracts` and `Lynxi.Workers`. Workers scale separately, which a demo does not need; a contracts project duplicates what the OpenAPI document already is.
3. Architecture-document layout. Contradicts the newer instruction.

## Decision
Option 1. `reference/` stays untouched. Test projects live in `src/api/tests/`.

## Consequences
- The architecture document's section 1.1 is rewritten in Phase 1 to match.
- Moving the jobs to their own process later means adding one host project; the job classes do not change.
- The generated TypeScript client in `src/shared/api-client` is the only shared contract; nobody edits it by hand.
- Versions checked on 13 Dec 2026 and pinned: .NET SDK 10.0.403; EF Core 10.0.16 with Npgsql 10.0.4; xunit.v3 4.0.4; Testcontainers 4.17.0; PostgreSQL 17 with pgvector; Redis 8; Keycloak 26.8.2. .NET 11 packages exist; the 10.x line is kept on purpose because .NET 10 is the long-term-support release (ADR 0002).
- .NET 10 runs tests through Microsoft.Testing.Platform, switched on in `global.json` at the repository root. `dotnet test src/api --nologo` is the one test command.
- The demo seed sits in `Lynxi.Infrastructure/Demo`, so its tests are in `Lynxi.Api.Tests`, not `Lynxi.Domain.Tests`.
