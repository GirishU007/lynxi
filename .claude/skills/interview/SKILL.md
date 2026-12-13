---
name: interview
description: Interview the user about a feature, project or decision until it could be written as a spec, then write the spec. Run before planning anything whose requirements are not pinned down.
disable-model-invocation: true
---
# Interview

Topic: $ARGUMENTS. If that is empty, use the last thing discussed.

1. Read `context/project-brief.md` and the relevant code first. Never ask for a fact you can look up yourself.
2. Ask in rounds. A round holds only the questions that can be answered now, because the decisions they depend on are settled. Number them, offer 2–4 concrete choices where you can, and give your recommended answer to each.
3. Wait for the answers, then ask the next round. Stop when no decision is left open and nothing is silently assumed.
4. Cover at least: who it is for and the problem, what is out of scope, behaviour at the edges (errors, limits, empty states), constraints (stack, data, security, deadline) and acceptance checks that can be run.
5. Write the result to `SPEC.md` (for a new project, fill in `context/project-brief.md` instead): goal, out of scope, decisions made, acceptance checks, open questions. Show it and stop. Do not start building.
6. Suggest a fresh session to build from the spec, with the `reviewer` checking the work against it afterwards.
