# ADR-0010: Cross-store product matching with GTIN and curated Product Groups

- **Status:** Accepted on 21 December 2026 (D29)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
The marketplace promise is comparing the same product across stores. Each store lists its own `Products` row, so something must say that two listings are the same item.

## Decision
- `ProductGroups` represent one canonical product. A listing links to a group through `Products.ProductGroupId`.
- Exact GTIN (barcode) matches generate suggestions for vendors. Administrators review suggestions, manually assign listings, and curate groups, including merging or splitting them (`/admin/product-groups`).
- No fuzzy matching or automatic group assignment is used.
- Listings without a GTIN are not matched automatically.
- The product page "compare stores" view reads offers from the group.

## Consequences
- Predictable and explainable matching, no fuzzy-matching surprises.
- Coverage depends on vendors having and entering GTINs, and on administrator effort. This was confirmed as decision D29 in the [decision log](decision-log.md).
