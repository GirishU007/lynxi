# Lynxi

Amblyopia patching companion: a mobile app for parents and a web dashboard for clinics. This repository is the real application, built as a working investor demo on made-up data. By Girish and Chrysanthi.

- **Start here:** `prompts/lynxi-build-prompt.md` (paste it into Claude Code opened in this folder).
- **Specifications:** `docs/01-functional-specifications.md`, `docs/02-technical-architecture.md`, `docs/lynxi-feature-guide.pdf`.
- **Prototype (frozen reference):** `reference/prototype/`. Run it with `npm run dev` from that folder. Its own repository is `C:\Development\Git\lynxi-prototype`.
- **No real patient data** anywhere in this repository.

## Run it locally

You need Docker Desktop (running), the .NET 10 SDK and PowerShell. From the repository root:

```powershell
# 1. Start PostgreSQL, Redis, Keycloak and the API. The first start takes a few minutes: Keycloak builds itself.
#    A one-shot step creates the tables and, in an empty database, the fictional demo practice with its eight children.
docker compose -f infra/docker-compose.yml up -d --build

# 2. Create the demo sign-ins (three staff, eight fictional families). Choose your own password.
$env:LYNXI_DEMO_PASSWORD = "<8 characters or more>"
.\infra\scripts\New-DemoUsers.ps1 -DevClient

# 3. Run every test. With LYNXI_DEMO_PASSWORD set, this includes a smoke test of the running stack.
dotnet test src/api --nologo
```

| What | Where |
| --- | --- |
| Clinician dashboard | http://localhost:3100 |
| Parent app, run in a browser (development) | http://localhost:8081, started by hand, see below |
| API | http://localhost:5080 (`/health`, `/openapi/v1.json`) |
| Keycloak | http://localhost:8180 (admin console: user `admin`) |
| PostgreSQL | localhost:15432, database `lynxi` |
| Redis | localhost:6379 |

Ports 8180 and 15432 are used because 8080 and 5432 are often taken; change them with `LYNXI_KC_PORT` and `LYNXI_PG_PORT`. With no `infra/.env` file the stack uses local-only passwords and listens on this machine only. Before running it anywhere else, copy `infra/env.example` to `infra/.env` and set real values. Stop with `docker compose -f infra/docker-compose.yml down` (add `-v` to wipe the data).

Open the dashboard at http://localhost:3100 and sign in as `claire.vasseur@lynxi.example` (ophthalmologist), `marion.delmas@lynxi.example` (orthoptist) or `admin@lynxi.example` (read only), with the password you gave the script. Each family has a sign-in too, for example `camille.martin@lynxi.example`; the dashboard turns a parent away; the parent app is below. The language switch is at the bottom left; French is the default.

```powershell
# Dashboard checks: lint, types and component tests, then the browser tests against the running stack.
cd src/web; npm ci; npm run check
npx playwright install chromium   # once
npm run e2e                        # needs LYNXI_DEMO_PASSWORD, as above
cd ../..

# Work on the dashboard with live reload: stop the container, then run the dev server on the same port.
docker compose -f infra/docker-compose.yml stop web
cd src/web; npm run dev
```

### The parent app

The parent app is an Expo (React Native) project in `src/mobile`. Until there is a phone build (Phase 6), the quickest way to see it is in a browser on this machine. Run `New-DemoUsers.ps1 -DevClient` once first: it lets the local sign-in server accept the browser address.

```powershell
cd src/mobile; npm ci
npm run preview                    # builds the app for the browser and serves it on http://localhost:8081
```

Open http://localhost:8081, narrow the window to phone width, and sign in as a parent, for example `camille.martin@lynxi.example` (Léa, one hour from the alarm) or `karim.lefevre@lynxi.example` (Adam, a regime change to confirm). A browser cannot show the notifications or the alarm on a locked phone; those need a real phone.

```powershell
# Parent app checks: lint, types, unit and screen tests; then the browser tests against the running stack.
cd src/mobile; npm run check
docker compose -f ../../infra/docker-compose.yml run --rm migrate --seed=always   # the tests need the starting data
npm run export:web; npm run e2e
cd ../..
```

```powershell
# Put the demo data back to its starting point, dated today (wipes every table, made-up data only).
docker compose -f infra/docker-compose.yml run --rm migrate --seed=always

# After changing an endpoint or a response: rewrite the contract, then regenerate the TypeScript client.
$env:LYNXI_UPDATE_OPENAPI = "1"; dotnet test src/api --nologo; Remove-Item Env:LYNXI_UPDATE_OPENAPI
cd src/shared/api-client; npm ci; npm run generate; cd ../../..
```

---

The rest of this file describes the project template this repository was created from.

# lynxi

A base template for any new project, with the "19 Laws of Claude" built in as files Claude reads automatically.

```
lynxi/
├─ CLAUDE.md                 Rules Claude follows in this repo (role, guardrails, workflow)
├─ .claude/
│  ├─ settings.json          Pre-approved commands, denied secrets, hooks
│  ├─ skills/                /stress-test  /options  /push-back  /explain-simply  /tdd  /interview
│  ├─ agents/                planner (plan before code), reviewer (cold review)
│  └─ hooks/                 format.sh (after every edit), verify.sh (tests on stop)
├─ context/                  Background Claude should read: brief, style guide, examples
│  ├─ project-brief.md
│  ├─ style-guide.md
│  └─ examples/
├─ prompts/                  Saved prompts that work; improve them over time
├─ docs/HOW-TO-USE.md        Which law / practice lives where
├─ docs/decisions/           ADRs
├─ notes/                    Working notes that survive new sessions
├─ new-project.ps1           Copies this template into a new project folder
└─ .gitignore
```

## Quick start
1. `C:\Development\Git\lynxi\new-project.ps1 -Name my-new-app`
2. Fill in `CLAUDE.md` sections 1–2 and 4 (the test command), and `context/project-brief.md`.
   Set the same test command as `VERIFY_CMD` in `.claude/hooks/verify.sh`.
3. Replace `context/examples/*` with one or two real examples of work you were happy with.
4. Open the folder in Claude Code (or add it as a Project in the Claude app) and start.

## Keeping it sharp
- Every time Claude does something you had to correct, add one line to `CLAUDE.md` §3.
- Every time a prompt works well, save it in `prompts/`.
- Every time you make a decision you don't want re-opened, add it to the brief.
