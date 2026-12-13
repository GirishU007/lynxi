---
name: tdd
description: Test-first workflow with a failing-test gate. Use when fixing a bug or adding behaviour that has a checkable expected result. Not for spikes, UI polish, config or docs.
---
# Test first

Use the test command from `CLAUDE.md` §4. Do not guess another one.

1. **State the guarantee.** One sentence: "Given X, the code does Y." Name the public interface you will test through.
2. **Write one test** for that guarantee. Touch no production code yet.
3. **RED gate.** Run it. It must execute and fail because the behaviour is missing or wrong. A failure from a syntax error, broken setup or missing dependency does not count; nor does a test that was written but not run. If it passes straight away, it tests existing behaviour: fix the test.
4. **Implement the smallest change** that makes it pass. Nothing speculative.
5. **GREEN gate.** Re-run that test, then the full test command. Both must pass.
6. **Next slice.** Repeat 1–5 for the next guarantee. One test, one implementation per cycle; never write all the tests first.
7. **Report** one row per guarantee: guarantee | test name | RED result | GREEN result. Quote real output. Never report a result for a test that was not run.

Rules:
- Expected values come from an independent source (a known-good literal, a worked example, the spec), never recomputed the way the code computes them.
- Test behaviour through public interfaces, not internals. A test that breaks on a refactor with unchanged behaviour is a bad test.
- Mock only at system boundaries, and make the mock return what the real dependency would.
- Cover one error path and one boundary case per guarantee, not only the happy path.
- Fix the code, not the test, unless the test is wrong. If you change a test, say why.
- If no test can be written (no seam, no runner), stop and say so. Do not skip the gate silently.
- Tidy up only while green; larger refactors belong to the `reviewer` stage.
