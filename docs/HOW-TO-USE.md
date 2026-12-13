# How this starter maps to the 19 Laws

| Law | Where it lives in this template |
|-----|--------------------------------|
| 1 Give it a role | `CLAUDE.md` §1 |
| 2 Set guardrails | `CLAUDE.md` §3 |
| 3 Use examples | `context/examples/` |
| 4 Push back on the first draft | `/push-back` skill, `CLAUDE.md` §4 |
| 5 Stress test everything | `/stress-test` skill |
| 6 Switch models | Pick the model in the app/CLI; heavy thinking → strongest model |
| 7 Upload your files | `context/` folder (read automatically) |
| 8 Save your best prompts | `prompts/` |
| 9 Use Projects | This repo = one Claude Project; `CLAUDE.md` = the Project rules |
| 10 Keep Projects simple | One purpose per repo, stated in `context/project-brief.md` |
| 11 Use Claude Skills | `.claude/skills/` |
| 12 Use the right mode | Chat to think, Claude Code in this repo to build |
| 13 Use connectors | Connect GitHub/Drive/Slack in the app; note them in the brief |
| 14 Turn on memory | App setting; keep `CLAUDE.md` as the memory Claude can't lose |
| 15 Use artifacts | Ask for docs/tools as artifacts; link them from `docs/` |
| 16 Get options | `/options` skill, `CLAUDE.md` §4 |
| 17 Extended thinking | `CLAUDE.md` §4 "Think first"; enable thinking for hard tasks |
| 18 Voice mode | `prompts/meeting-to-actions.md` cleans up brain-dumps |
| 19 Demand straight answers | `/explain-simply` skill |

## Beyond the 19 laws: Claude Code practices built in

| Practice | Where |
|----------|-------|
| Verification loop (tests before "done") | `CLAUDE.md` §4, `.claude/hooks/verify.sh` (Stop hook) |
| Interview before the spec | `/interview` skill (you run it; it writes `SPEC.md`) |
| Test first (failing test before the fix) | `/tdd` skill, `CLAUDE.md` §5 |
| Plan mode / plan before code | `CLAUDE.md` §5, `.claude/agents/planner.md` |
| Independent cold review | `.claude/agents/reviewer.md` |
| Hooks (auto-format, verify on stop) | `.claude/settings.json`, `.claude/hooks/` |
| Pre-approved safe permissions, denied secrets | `.claude/settings.json` |
| Record a rule after every mistake | `CLAUDE.md` §7 |
| Notes that survive context resets | `notes/` |
| Decision records | `docs/decisions/` |
| Parallel work | `claude --worktree <name>` (nothing to configure) |

## Starting a new project
Run from PowerShell:

    C:\Development\Git\claude-starter-project\new-project.ps1 -Name my-new-app

Then edit `CLAUDE.md` §1–2 and `context/project-brief.md`, replace the examples with real ones, and start Claude in that folder.
