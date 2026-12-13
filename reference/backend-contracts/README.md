# backend-contracts

Reference C# for the future .NET 10 API: enums, thresholds, EF Core entities and DTO records. It matches `docs/02-technical-architecture.md` and the rules in `app/src/core/domain.js`.

**Not compiled.** No .NET SDK was available where this was written, so these files have not been built or tested. Expect small fixes when they first go into a solution.

| File | Holds | Moves to |
| --- | --- | --- |
| `Enums.cs` | Domain enums, including the four regimes and the lifecycle phases | `Lynxi.Contracts` |
| `DomainRules.cs` | Thresholds, regime minutes, control schedule, game tiers | `Lynxi.Domain` |
| `Entities.cs` | EF Core entities for the ERD | `Lynxi.Domain` |
| `Dtos.cs` | Request and response records for REST and SignalR | `Lynxi.Contracts` |

## Keeping the prototype and the contracts in step

Until the API exists, `app/src/core/domain.js` is the executable version of these rules and `npm test` checks it. When a rule changes:

1. Change `RULES`, `REGIMES` or the function in `domain.js` and its test.
2. Make the same change in `DomainRules.cs` or `Enums.cs`.
3. Update the rule table in `docs/01-functional-specifications.md`.

Once the API is built, the TypeScript client is generated from its OpenAPI document and this folder is deleted.

## Name mapping

| Prototype (JS) | C# |
| --- | --- |
| `"six-hours"`, `"school-hours"`, `"all-day"`, `"day-and-night"` | `PatchingRegime.SixHours`, `SchoolHours`, `AllDay`, `DayAndNight` |
| `"d10"`, `"m1"`, `"m2"`, `"m3"`, `"first"`, `"final"` | `VisitKind.Day10`, `Month1`, `Month2`, `Month3`, `First`, `Final` |
| `"ryser"`, `"press-on"` | `ConsolidationFilter.Ryser`, `PressOn` |
| acuity `"4/10"`, `"Not measurable"` | `AcuityTenths = 4`, `null` |
