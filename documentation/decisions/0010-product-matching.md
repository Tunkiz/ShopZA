# ADR-0010: Cross-store product matching with GTIN and curated Product Groups

- **Status:** Accepted
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
The marketplace promise is comparing the same product across stores. Each store lists its own `Products` row, so something must say that two listings are the same item.

## Decision (proposed)
- `ProductGroups` represent one canonical product. A listing links to a group through `Products.ProductGroupId`.
- Matching suggestions use exact GTIN (barcode) matches only. Administrators review suggestions and manually assign listings to groups (`/admin/product-groups`).
- Administrators can curate groups and remove or reassign listings; no fuzzy matching or automatic group assignment is used.
- Listings without a GTIN are not matched automatically.
- The product page "compare stores" view reads offers from the group.

## Consequences
- Predictable and explainable matching, no fuzzy-matching surprises.
- Coverage depends on vendors having and entering GTINs, and on administrator effort.
