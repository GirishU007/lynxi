# Lynxi

Amblyopia patching companion: a mobile app for parents and a web dashboard for clinics. This repository is the real application, built as a working investor demo on made-up data. By Girish and Chrysanthi.

- **Start here:** `prompts/lynxi-build-prompt.md` (paste it into Claude Code opened in this folder).
- **Specifications:** `docs/01-functional-specifications.md`, `docs/02-technical-architecture.md`, `docs/lynxi-feature-guide.pdf`.
- **Prototype (frozen reference):** `reference/prototype/`. Run it with `npm run dev` from that folder. Its own repository is `C:\Development\Git\lynxi-prototype`.
- **No real patient data** anywhere in this repository.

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
