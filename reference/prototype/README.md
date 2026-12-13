# Lynxi

Clickable prototype and blueprints for an amblyopia patching companion: a parent app with a daily "gift" for the child, and a clinician dashboard that shows real patching hours between visits. A venture by Girish and Chrysanthi. "Lynxi" is a working name.

All people, practices and records in the prototype are fictional. Nothing here is a medical device or medical advice.

## Run it

Needs Node 20 or later. There is nothing to install.

```powershell
cd C:\Development\Git\lynxi
npm run dev      # then open http://localhost:5173
npm test         # domain rules and demo-data checks
```

You can also double-click `app\index.html`.

## Demo script (5 minutes)

1. **Side by side** (default). Left: the clinician dashboard. Right: the parent app for Léa's family, on 6 hours a day with 1 hour to go.
2. Phone: **Patch back on**, then **Demo: +1 hour**. The alarm beeps and flashes. **Stop and save**; the dashboard updates.
3. Phone, **Rewards**: open the gift.
4. Phone, **Today → Hard day?**: choose **Skin irritation** to see Chrysanthi's three tips, or **Refused** for the brave bonus.
5. Dashboard, **Léa Martin → Change regime** to school hours with a message. Phone: a banner appears; **Care → I have read this**.
6. Dashboard, **Louis Fournier**: **Record control** (acuity is required), **Start consolidation** with a filter, try **Complete treatment** (refused until the final control is recorded), record the final control, complete.
7. Dashboard: **Jade Moreau** is already in consolidation; **Gabriel Petit** has no sessions and an overdue control.
8. **SME Review Notes** (top): green = resolved by Chrysanthi, purple = new questions, amber = still open.
9. **Reset demo** (bottom right) restores the starting data.

## Where things are

```
app/                      The prototype (no dependencies)
  index.html, styles.css
  src/core/domain.js      Domain rules and thresholds (tested)
  src/mocks/seed.js       Fictional demo data
  src/mocks/api.js        In-memory API; the swap point for a real backend
  src/ui/                 Parent app, clinician dashboard, SME notes
  src/main.js             Shell, view switcher, events
tests/domain.test.js      npm test
scripts/dev-server.mjs    npm run dev
backend-contracts/        C# enums, rules, EF Core entities and DTOs for the .NET API (not compiled)
docs/01-functional-specifications.md   Rules, state machines, journeys, question register
docs/02-technical-architecture.md      .NET 10, PostgreSQL, Next.js, Expo: diagram, ERD, API
docs/archive/             First-round product and architecture notes
docs/decisions/           ADRs
context/, prompts/, notes/, .claude/, CLAUDE.md   From claude-starter-project
```
