# ADR-0014: Customer location and delivery coverage

- **Status:** Accepted
- **Date:** 2026-12-20
- **Deciders:** ShopZA project owner

## Context
The customer marketplace must remain discoverable nationally, while never implying that a store delivers to a customer unless the store's configured service areas support that claim. Store service areas currently support provinces, cities, suburbs, postal codes, and radius values, but stores do not have geocoded coordinates and no courier coverage service is integrated.

## Decision
- Customers may browse the catalogue without providing a location.
- The marketplace offers manual city and province selection, persisted locally in the browser. The selection is a discovery preference, not a verified delivery address.
- A store is marked as serving a selected location only when an active configured province or city area matches it. Suburb-only, postal-code-only, and radius-only coverage cannot be verified from city and province alone; those cases must be shown as unconfirmed, not deliverable.
- Store collection is presented separately from delivery coverage.
- Browser geolocation and saved-address integration are deferred until the platform has a geocoding/coverage design and can reliably map coordinates or postal addresses to service areas.

## Consequences
- National discovery remains available and does not depend on location permission.
- A manually selected city and province can improve search and filter stores, but it does not guarantee delivery or a final fee.
- Checkout remains authoritative for serviceability and delivery pricing.
