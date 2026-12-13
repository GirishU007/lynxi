# ADR 0001: Prototype stack and use of the starter template

Date: 23 Nov 2026. Status: accepted for the prototype; to revisit before MVP build.

## Context
The project was created from `claude-starter-project`. That template provides Claude Code conventions (CLAUDE.md, hooks, agents, skills, context, prompts, notes, ADRs) and no application code: no `package.json`, UI library, router or state management. The prototype had to boot with one command, need no credentials, and be easy to show to a non-engineer co-founder. The machine the prototype was built on could not reach the npm registry, so no dependency could be installed or verified.

## Options
1. React + Vite + TypeScript. Closest to the proposed production stack; needs `npm install` and could not be built or tested here.
2. Plain HTML, CSS and JavaScript with no dependencies. Opens by double-click or with a small Node static server; everything could be run and tested here.
3. A design-tool mock-up. Fast to draw, but buttons and state would not really work.

## Decision
Option 2. The starter template is used as the project scaffold (rules, hooks, docs, notes), and the prototype lives in `app/` as dependency-free files. Domain rules are isolated in `app/src/core/domain.js` and mock data behind `app/src/mocks/api.js`, so both carry over to the production stack first described in `docs/archive/2026-11-23-system-architecture.md` and now set by ADR 0002.

## Consequences
- `npm run dev` and `npm test` work with Node alone; there is nothing to install.
- UI code (`app/src/ui/*`) is throwaway. It will be rewritten in React and React Native; only the domain core, its tests and the API surface are meant to survive.
- No linting or type checking yet. Add TypeScript and ESLint when the monorepo is created.
