# ADR-0010: Cross-store product matching with GTIN and curated Product Groups

- **Status:** Proposed (specification recommendation, to be confirmed before Phase 4)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
The marketplace promise is comparing the same product across stores. Each store lists its own `Products` row, so something must say that two listings are the same item.

## Decision (proposed)
- `ProductGroups` represent one canonical product. A listing links to a group through `Products.ProductGroupId`.
- Matching is by GTIN (barcode) where a vendor supplies one, with a suggested match shown to the vendor.
- Administrators can curate groups and merge or split them (`/admin/product-groups`).
- Listings without a GTIN are not matched automatically.
- The product page "compare stores" view reads offers from the group.

## Consequences
- Predictable and explainable matching, no fuzzy-matching surprises.
- Coverage depends on vendors having and entering GTINs, and on administrator effort. This is the open item in the [decision log](decision-log.md).
