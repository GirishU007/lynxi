# ADR 0009: The clinician dashboard runs in the browser, over the API

Date: 14 Dec 2026. Status: proposed, for Girish to accept at the end of Phase 3.

## Context
The dashboard is a Next.js site (build prompt). It needs sign-in through Keycloak, data from the API, two languages with French first, and live updates. Three choices were open: where the sign-in happens, how screens get data, and how sentences are translated.

## Options
1. Everything in the browser. The browser signs in to Keycloak (authorisation code with PKCE, public client `lynxi-web`), holds the token for the tab, and calls the API directly through the generated client. Next.js serves the pages and does no data work.
2. Sign-in on the Next.js server (a session cookie; the server calls the API). The token never reaches the browser, at the cost of a second server-side component holding sessions, a proxy for every call and a separate path for SignalR.
3. Server-rendered pages with server-side data fetching. Fast first paint, but every screen here is behind a sign-in and changes live, so little is gained.

For translation: a small dictionary of our own (two files, typed keys), or a library such as next-intl.

## Decision
Option 1, with our own dictionary. The API already enforces every rule and every tenant boundary, so the dashboard is a view of it and nothing more. `src/web/src/lib/fr.ts` holds every sentence and fixes the keys; `en.ts` must have the same keys or the build fails. A lint rule (`react/jsx-no-literals`) refuses text written straight into a screen. The API allows browser calls from the dashboard's address only (`Cors:Origins`).

## Consequences
- The access token lives in the tab's session storage. A script injected into the page could read it. The dashboard renders no raw HTML, loads no third-party scripts and refuses to be shown inside a frame; a full content security policy is Phase 6 work. Option 2 remains the move to make before a pilot with real patients.
- The API address and the Keycloak address are compiled into the site (`NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_AUTH_URL`), so each environment needs its own build.
- `http://localhost:3100/auth/callback` is registered in the Keycloak realm as the only address sign-ins return to.
- No form or dialog that changes a plan opens with a clinical value already chosen.
- The lint rule covers text between tags, not attributes such as `placeholder`; those are kept honest by review and by the component tests reading labels in both languages.
- Wording rules that differ by language (plural forms, "92 %" against "92%") live in the dictionary, not in screens.
- The French wording is a draft until Chrysanthi or a French-speaking clinician has read it (N21).
