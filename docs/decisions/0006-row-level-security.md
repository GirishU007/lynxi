# ADR 0006: How row-level security is implemented and tested

Date: 13 Dec 2026. Status: accepted by Girish, 13 Dec 2026.

## Context
The architecture document already chose one database with row-level security per practice. This records how, because a policy that the application's own database user can bypass protects nothing, and a pooled connection can carry one request's identity into the next.

## Options
1. PostgreSQL policies plus EF Core query filters, with the API connecting as a role that cannot bypass policies. Two independent layers.
2. EF Core query filters only. Less set-up. One forgotten filter or one raw SQL query leaks a practice.
3. A schema per practice. Rejected in the architecture document.

## Decision
Option 1.
- Every table that holds practice data carries `practice_id`. Hangfire's tables, the migrations history and the assistant's shared content do not, and are on a short written allow-list.
- Two database roles: an owner used only for migrations, and an application role (`lynxi_app`) without `BYPASSRLS`. Policies are forced on every table. In Docker Compose and in tests the owner is a PostgreSQL superuser, which policies never apply to; on a managed database where it is not, migrations still work but seeding as the owner will need a policy of its own.
- Staff cannot insert patching sessions (SME Q5: timer only) and parents cannot write prescriptions, consolidations or courses (rule 3); both are refused by the database, not only by the API.
- An interceptor sets `app.practice_id`, `app.guardian_id`, `app.role` and `app.user_id` at the start of every transaction, with transaction scope. Phase 2 adds the request filter that fills them from the validated token and opens the transaction; until then only tests call it.
- `app.role` is `prescriber` (orthoptist, ophthalmologist), `staff` (any member of the practice, including the admin) or `parent`. Only a prescriber can write the plan and the clinical record, so a forgotten role check in an endpoint is still refused by the database.
- The application deletes nothing except a parent's own timer session, and no foreign key cascades. Updates are granted column by column: a prescription can be closed but not rewritten; a family can mark an instruction as read but not change it.
- Every reference to a child, clinician, guardian, course or visit is a composite key that includes `practice_id`, because foreign-key checks ignore policies.
- Staff policies match on practice. The parent role is denied by default and granted table by table: its own child, prescription, sessions, day reports, rewards, reminders, instructions, and visit dates. It has no policy at all on acuity, binocular tests, clinical notes, predictions, nudge logs for clinicians, or the audit table.
- Background jobs set the same values per practice before they read.
- The audit table grants insert and select only, and nothing can delete it indirectly.

## Consequences
- A missing setting returns no rows, never all rows.
- Tests seed a second practice and assert, as the application role and with EF's own filter switched off, that its users see and write nothing of the first. The same checks through API endpoints come with Phase 2.
- The owner's connection string is given only to a one-shot `migrate` container; the serving API holds the application role's alone.
- Hangfire's own tables hold job arguments; jobs take ids only, never names or clinical values.
- Every new table needs a policy or an allow-list entry; a test lists tables with neither and fails.
- Free text is the remaining way acuity could reach a family: a clinician can type a result into the message that goes with a regime change. No policy can stop that. The form says the family will read the message, and the limit is written in the demo script.

## Addendum, Phase 2 (13 Dec 2026)

- The request filter exists: every `/api` request runs in one transaction, opened after the sign-in name is matched to a row.
- Three questions must be answered before the API knows its practice, when the policies show it nothing: who a sign-in name is, whether an invitation code is good, and which practices the hourly job should visit. Each is a `SECURITY DEFINER` function with a fixed search path, executable by the application role only, returning only named columns. They rely on their owner bypassing row-level security. In Docker Compose and in tests the owner is a superuser. A hosted database whose owner is not a superuser needs `BYPASSRLS` on the owner; to check in Phase 6.
- The hourly job acts as staff of one practice at a time, not as a role that sees everything.
- Hangfire's tables live in their own schema, installed by the migrate step. They hold job names and practice ids.
