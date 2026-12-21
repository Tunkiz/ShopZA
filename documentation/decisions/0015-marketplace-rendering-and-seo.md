# ADR-0015: Marketplace rendering and SEO

- **Status:** Deferred
- **Date:** 2026-12-20
- **Deciders:** ShopZA project owner

## Context
The customer application is a Vite-powered React single-page application. Product and store pages are public and could benefit from server-rendered or prerendered HTML, but introducing a second rendering/deployment path would affect routing, API data loading, and hosting.

## Decision
- Keep the existing single-page application rendering model for Phase 5.
- Revisit SSR or prerendering before public SEO launch, after the product and store route/data contracts are stable.
- Do not describe client-rendered metadata as a substitute for crawlable HTML.

## Consequences
- Phase 5 can use the current build and hosting model without introducing another rendering runtime.
- Search-engine indexing of product and store content remains a known launch-readiness gap and must be addressed before SEO is a release requirement.
- Until order activity is available, the "popular" sort ranks curated product groups by their number of approved store offers; it is not a measure of shopper popularity.
