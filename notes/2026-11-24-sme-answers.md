# 24 Nov 2026: Chrysanthi's answers and the second prototype

## Done
- Transcribed two handwritten pages; mapped to Q1 to Q5 and Q14 to Q17 plus a new care pathway.
- Four decisions taken by Girish where her notes were ambiguous: manual entry removed; 5-day adherence window; timer for all four regimes; games by acuity specified, not built.
- New docs: `docs/01-functional-specifications.md`, `docs/02-technical-architecture.md`, ADR 0002. First-round docs moved to `docs/archive/`.
- Prototype rebuilt on her rules: four regimes, timer only, end-of-time alarm, drawn child for RE/LE, skin tips, brave bonus, controls at 10 days and 1, 2, 3 months, consolidation with Ryser or Press-On filter, final control, phone-alert bell, SME notes split into resolved, new and open.
- `backend-contracts/`: C# enums, rules, EF Core entities and DTO records. Not compiled.

## Learned
- Real regimes are 6 to 24 hours a day, not 2 to 6. The reward design (full day needed for the gift) may be too hard on the long regimes: Q6 matters more now.
- A PEDIG trial found near activities do not improve acuity outcome with 2 hours of patching. Chrysanthi still wants games by acuity; her intent (treat or occupy) is question N7.
- Three of her answers push on the medical-device boundary: care tips to parents, games matched to acuity, writing to the patient file.

## Open
- N1 to N16 and the unanswered Q6 to Q13, Q18 to Q20, Q24, Q25 in `docs/01-functional-specifications.md`, section 6.
- What "AREA" is.
- `backend-contracts/` needs a first build once a .NET SDK is available.
