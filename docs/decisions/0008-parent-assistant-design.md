# ADR 0008: The parent assistant shows approved text word for word

Date: 13 Dec 2026. Status: accepted by Girish, 13 Dec 2026, including Claude Haiku 5.5 as the model.

## Context
The assistant must answer only from content Chrysanthi has approved, show its source, refuse anything about diagnosis, results, the plan, medication or stopping, and run in tests without a key. Lynxi must not advise on treatment. A model that rewrites approved content in its own words can add a sentence nobody approved.

## Options
1. Retrieve entries, let the model write the answer from them. Most natural to read. Every answer is new text; no test can prove none of it is advice.
2. Retrieve entries, let the model only decide "in scope or not" and choose one entry; show that entry exactly as approved. Less conversational. What a parent can be told is a closed list Chrysanthi has read.
3. Search only, no model. Simplest and fully predictable. Weak at understanding how parents phrase things and at catching disguised medical questions.

## Decision
Option 2, behind two interfaces.
- `ILlmClient`: a real implementation (recommended: Claude Haiku 5.5, `claude-haiku-5-5`; model id to confirm in Phase 5) and a deterministic mock used by tests and by any environment without a key.
- `IEmbedder`: a multilingual embedding model run locally with ONNX Runtime, which the API already hosts for the drop-off model. Vectors are stored in pgvector.
- Refusal rules run before the model and again on its output; either can refuse, neither can un-refuse.
- Known names are removed from the question before any model call. The child's record is never sent.
- Outside development only entries with `status: approved` are loaded.

## Consequences
- The evaluation set can assert exact outcomes: which entry, or a refusal.
- The assistant cannot answer what has no entry; it offers "Send this question to your clinic". That is intended.
- A parent can still type a name we do not know; this limit is written in `docs/ai/`.
- The embedding model, its licence, its size and tokenizer support in .NET are to verify at the start of Phase 5. Fallback: an embedding service behind the same interface, which would mean a second provider and a second key.
- With nothing approved, the assistant outside development refuses every question. Chrysanthi's approval of the entries is therefore a gate for the hosted demo.
- This design does not settle whether the assistant is regulated; that needs outside advice.
