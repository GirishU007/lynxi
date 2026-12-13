# ADR 0003: Repository layout and API project structure

Date: 13 Dec 2026. Status: proposed.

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
- Tool versions are checked when installed in Phase 1 and recorded here.
