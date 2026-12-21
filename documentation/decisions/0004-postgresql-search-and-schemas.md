# ADR-0004: PostgreSQL, one schema per module, and built-in full-text search

- **Status:** Accepted (from specification, sections 3.5 and 4.3)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
The marketplace needs transactional integrity (orders, stock, payments), search across a modest catalogue, and a path to growth.

## Decision
- PostgreSQL is the only primary data store.
- One schema per module (`identity`, `customers`, `vendors`, `stores`, `catalogue`, `inventory`, `shopping`, `orders`, `payments`, `deliveries`, `platform`). Table-to-module mapping: [data dictionary](../database/data-dictionary.md).
- Search uses PostgreSQL full-text search plus the `pg_trgm` extension for typo tolerance. PostgreSQL has no Afrikaans dictionary, so use the `simple` configuration for non-English text rather than assuming stemming works.
- Discovery stores a weighted generated `tsvector` over product name, brand, SKU and description, with a GIN index; `pg_trgm` GIN indexes support fuzzy product/store-name matching.
- Indexes that must treat nulls as equal (for example the unique key on inventory with a nullable variant) use `NULLS NOT DISTINCT` (PostgreSQL 15 or later) or a partial index.
- A dedicated search engine (OpenSearch or similar) is introduced only if measured search quality or speed requires it. Discovery is its own module, so this swap stays local.
- Pin the PostgreSQL major version in Docker Compose and in production, and record it in the README. Do not use "latest".

## Consequences
- One database to back up, restore and secure.
- Search quality is good enough for launch but not for typo-heavy, multilingual or relevance-tuned search at scale.
- Because the database is self-managed on Afrihost ([ADR-0009](0009-hosting-on-afrihost-with-docker.md)), upgrades, backups and tuning are the team's job.

## Alternatives considered
- Elasticsearch or OpenSearch from day one: rejected as premature.
- A separate database per module: rejected. Schemas give the isolation without the operational cost.
