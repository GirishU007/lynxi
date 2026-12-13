# 13 Dec 2026: Phase 1, foundation

## Done
- Girish accepted every recommendation in the build plan; ADRs 0003 to 0008 are accepted.
- `Lynxi.Domain`: the rules of `domain.js` ported function by function. Tests were written first from `domain.test.js` and failed to compile before the port.
- Demo seed ported with the same generator and seeds; a test compares it with a JSON dump of the prototype's seed, session by session.
- EF Core schema (22 tables) and a hand-written row-level security migration; tests against a real PostgreSQL.
- API host: Keycloak token validation, `/health`, `/api/me`, OpenAPI document.
- Docker Compose: PostgreSQL 17 with pgvector, Redis 8, Keycloak 26.8.2, API. Keycloak realm with the four roles and three clients; `New-DemoUsers.ps1` creates 11 demo sign-ins.
- CI workflow written. `CLAUDE.md` section 4 and `VERIFY_CMD` now use `dotnet test src/api --nologo`.

- Cold review by the `reviewer` agent found four row-level security holes, each reproduced by it in SQL: a parent could rewrite an instruction; deleting a child cascaded into audit entries and notes; a row could point at another practice's child; a parent could write a consent in another guardian's name. All four are fixed and each has a test. Also from the review: prescriber-only writes in the database, a one-shot migrate container so the API never holds the owner's password, check constraints on minutes, tenths and Lang score, OpenAPI served in development only.

## Verified, and where
- Locally, 13 Dec 2026, on a stack rebuilt from an empty volume: `dotnet test src/api --nologo`, 54 passed, 0 failed, with `LYNXI_DEMO_PASSWORD` set (4 of the 54 are the smoke test: Keycloak sign-in, then the API reads the role). Without the variable those 4 are skipped and 50 pass.
- Locally: `dotnet format --verify-no-changes` clean; `dotnet list package --vulnerable --include-transitive` clean after pinning `Microsoft.Bcl.Cryptography` to 10.0.16 (10.0.2 has advisory GHSA-jhxf-6qff-p2jg).
- NOT VERIFIED: the CI workflow has never run, because the repository has no remote. The README has not been timed on a clean machine.

## Learned
- .NET 10 `dotnet test` needs Microsoft.Testing.Platform switched on in `global.json`; the old runner is refused.
- Ports 5432, 8080 and 3000 are in use on this machine by other projects. Compose uses 15432 and 8180. Port 3000 matters in Phase 3 for the web app.
- Windows PowerShell 5 treats a native program's error-stream output as a failure when `$ErrorActionPreference` is `Stop`.
- Git converts line endings on this machine; `.gitattributes` keeps `*.sh` as LF so the database init script runs in its Linux container.

## Open
- N17 and N18 answered on 13 Dec 2026: the skin flag lasts 7 days in all; a control is overdue at 7 days late, on the pathway and as a flag. Both are in `Rules.cs` with a test each. These are the first two places where the API differs from the frozen prototype on purpose. Answers to N19 to N23 are still with Girish.
- Girish to create the private GitHub repository so CI can run.
- The owner database role is a superuser here. A managed database for the hosted demo may not allow that (ADR 0006).
- Jobs that work across practices (nightly flags) need a defined identity under row-level security: Phase 2.
- Outside a transaction the application role sees no rows, silently. Phase 2 must open a transaction for every request and job, and should fail loudly when the identity is missing.
- The Compose file falls back to a local-only password when `infra/.env` is absent. The hosted demo (Phase 6) must use a Compose override that refuses to start without real values.
- Review items not done: the CI package audit passes silently if NuGet is unreachable; a parent's session date is not range-checked in the database (the API will do it in Phase 2).
- Redis is started but nothing uses it until SignalR and Hangfire arrive in Phase 2.
