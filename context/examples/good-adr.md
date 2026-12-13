# ADR-001: Use PostgreSQL instead of MongoDB for the core data store

**Status:** Accepted — 24 Oct 2026

## Context
Property records are relational (owner → property → documents → events) and must support ad-hoc reporting.

## Options considered
1. PostgreSQL (Supabase) — relational, strong reporting, team already knows it.
2. MongoDB — flexible schema, but joins become application code.
3. DynamoDB — cheap at scale, poor fit for reporting.

## Decision
PostgreSQL via Supabase.

## Consequences
- Schema migrations are required for every model change (we accept this).
- Row-level security handles multi-tenant access.
- Revisit only if write volume exceeds 5 000/s.
