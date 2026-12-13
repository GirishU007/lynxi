# ADR 0004: Keep Keycloak for sign-in

Date: 13 Dec 2026. Status: accepted by Girish, 13 Dec 2026. Answers question 6 of the build prompt.

## Context
The demo needs real logins for two kinds of user: clinic staff on the web and parents on the phone, with roles Parent, Orthoptist, Ophthalmologist and PracticeAdmin. After the demo, clinicians need a second factor and possibly Pro Santé Connect; parents need a one-time code. Girish asked whether Keycloak is worth its weight.

## Options
1. Keycloak in Docker Compose. Standard OIDC for both apps; second factor and federation are settings. Costs one more container and a realm to maintain.
2. ASP.NET Core Identity with OpenIddict inside the API. No extra container. We would own token issuing, password storage and every later sign-in feature.
3. A hosted identity service (Auth0, Microsoft Entra External ID). Nothing to run. Adds an outside processor for health-related accounts and a dependency the local one-command start cannot satisfy offline.
4. Tokens signed by the API with a fixed user list. Fastest. Not "real logins", and thrown away after the demo.

## Decision
Option 1. Realm roles are named as in the build prompt: `Parent`, `Orthoptist`, `Ophthalmologist`, `PracticeAdmin`; the data model keeps the word guardian for the person. Tokens carry the sign-in name and the roles, nothing else. The API finds the person's practice, and for a parent their child, from its own database by sign-in name, so Keycloak holds no clinical link. For the demo everyone signs in with a password.

## Consequences
- The realm file in `infra/keycloak/import/` holds roles and clients, never credentials. `infra/scripts/New-DemoUsers.ps1` creates the demo users with a password taken from an environment variable.
- A `lynxi-dev` client that allows password sign-in from a script exists only where that script is run with `-DevClient`, for the local smoke test. It must not be created on a hosted demo.
- Integration tests use a test token issuer, so the test suite does not start Keycloak.
- One-time codes for parents and a second factor for clinicians are NOT in the demo; the demo script must say so.
- Redeeming an invitation makes the API call Keycloak's admin interface to create the parent's account.
- Pro Santé Connect eligibility is still to verify.
