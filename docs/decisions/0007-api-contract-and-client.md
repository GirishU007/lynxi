# ADR 0007: API contract, generated client and where sentences live

Date: 13 Dec 2026. Status: accepted by Girish, 13 Dec 2026.

## Context
Both front ends must use a client generated from the API's OpenAPI document. The architecture document left the generator open (Orval or NSwag). The reference DTOs return English sentences for flags and rule violations, while the product is French first.

## Options
1. Orval. Generates typed functions and TanStack Query hooks that work in Next.js and in React Native. TypeScript tooling only.
2. NSwag. Familiar in .NET; its TypeScript output is class-based and heavier in React code.
3. openapi-typescript with a thin fetch wrapper. Smallest output; we write the data hooks by hand twice.
4. Kiota. Good across many languages, which we do not need; larger runtime on the phone.

## Decision
Option 1. The API uses minimal APIs and the OpenAPI support built into ASP.NET Core, and writes the document at build time. Orval generates `src/shared/api-client`. Enums travel as strings. The API returns codes and numbers, never sentences: a flag is a code with its parameters, a refused request is a 422 with a `code` from `RuleViolation`. Each client turns codes into French or English from its own translation files, which share keys in `src/shared`.

## Consequences
- CI regenerates the client and fails on any difference.
- The exact English messages in `domain.js` become translation strings; the ported tests assert on codes and numbers.
- Parent endpoints have their own DTOs with no acuity field, checked by a test over the OpenAPI document.
- Orval's current version and its React Native behaviour are to verify at the start of Phase 2; option 3 is the fallback.
