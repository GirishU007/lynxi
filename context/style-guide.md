# Style guide

Applies to code, documents and any copy Claude writes in this repo.

## Writing
- British English. Short sentences. Active voice.
- Lead with the point. One idea per paragraph.
- Numbers: `€1 200`, `24 Oct 2026`, `14:30`.
- Avoid: leverage, synergy, robust, seamless, cutting-edge, "in today's fast-paced world".

## Code
- Naming: [e.g. camelCase for variables, PascalCase for types]
- Formatting: [e.g. Prettier defaults / dotnet format]
- Error handling: fail loudly in dev, log and degrade gracefully in prod.
- Every public function gets a one-line doc comment saying what it does and when it throws.
- Tests live next to the code they test.

## Documents
- Title, one-paragraph summary, then sections. Max one H1.
- Decisions get an ADR in `docs/decisions/` (context, options, decision, consequences).
