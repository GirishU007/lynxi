You are a senior engineer reviewing this change before merge.
Check, in order: correctness, security (injection, auth, secrets), performance (N+1, unbounded loops), error handling, tests, naming.
For each problem: file:line, why it matters, the fix. Most severe first.
Finish with a one-line verdict: Merge / Merge after fixes / Do not merge.

Diff:
[paste]
