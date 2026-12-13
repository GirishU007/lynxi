# ADR 0006: How row-level security is implemented and tested

Date: 13 Dec 2026. Status: proposed.

## Context
The architecture document already chose one database with row-level security per practice. This records how, because a policy that the application's own database user can bypass protects nothing, and a pooled connection can carry one request's identity into the next.

## Options
1. PostgreSQL policies plus EF Core query filters, with the API connecting as a role that cannot bypass policies. Two independent layers.
2. EF Core query filters only. Less set-up. One forgotten filter or one raw SQL query leaks a practice.
3. A schema per practice. Rejected in the architecture document.

## Decision
Option 1.
- Every table that holds practice data carries `practice_id`. Hangfire's tables, the migrations history and the assistant's shared content do not, and are on a short written allow-list.
- Two database roles: an owner used only for migrations, and an application role without `BYPASSRLS`. Policies are forced on every clinical table.
- Each request runs in a transaction that first sets `app.practice_id`, `app.user_id` and `app.role` with transaction scope, from the validated token.
- Staff policies match on practice. The parent role is denied by default and granted table by table: its own child, prescription, sessions, day reports, rewards, reminders, instructions, and visit dates. It has no policy at all on acuity, binocular tests, clinical notes, predictions, nudge logs for clinicians, or the audit table.
- Background jobs set the same values per practice before they read.
- The audit table grants insert and select only.

## Consequences
- A missing setting returns no rows, never all rows.
- Integration tests seed a second practice and assert that its users see nothing of the first, through the API and through raw SQL as the application role.
- Hangfire's own tables hold job arguments; jobs take ids only, never names or clinical values.
- Every new table needs a policy or an allow-list entry; a test lists tables with neither and fails.
- Free text is the remaining way acuity could reach a family: a clinician can type a result into the message that goes with a regime change. No policy can stop that. The form says the family will read the message, and the limit is written in the demo script.
