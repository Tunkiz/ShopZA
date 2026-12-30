# Schema additions since specification v1.2

The [data dictionary](data-dictionary.md) and the [API catalogue](../api/api-catalogue.md) are generated from specification v1.2 and must not be edited by hand. Decisions made after v1.2 add the changes below. They are **design inputs for the phase that builds them**; when each phase starts, fold the confirmed changes into the specification and regenerate the generated documents. Status marks whether the owner has decided it.

## 1. Parcel details on products (D27, decided)

Needed in Phase 4 (catalogue) before checkout quotes (Phase 6). Added to `catalogue.Products`:

| Column | Notes |
|---|---|
| `WeightKg` | nullable, `numeric(8,3)`; required unless `CollectionOnly` |
| `LengthCm`, `WidthCm`, `HeightCm` | nullable, `numeric(6,1)`; required unless `CollectionOnly` |
| `CollectionOnly` | boolean, default false. A collection-only product is not delivered; checkout offers store collection only |

A listing without parcel details and not collection-only is not deliverable (checkout shows the store as collect only until details are added). Limits (examples: 30 kg, 120 cm on any side) are configuration and are confirmed with Bob Go (C7). The vendor and admin product endpoints accept and return these fields.

## 2. Re-review of edited listings (D28, decided)

Every new product is reviewed. Edits to name, description, category or photos send the listing back to review; price, stock and parcel details go live at once. Design input for Phase 4: keep the approved version live while the edited version waits (a `ProductRevisions` table or a pending-changes column set on `catalogue.Products`), so an edit does not hide a live listing. Decide the mechanism at the start of Phase 4.

## 3. Commission rules with dates and overrides (D33, D34; rates open O17)

Table `finance.CommissionRules` (Phase 7 and 10):

| Column | Notes |
|---|---|
| `Id` | |
| `Scope` | Default, Category or Vendor |
| `CategoryId`, `VendorId` | nullable, according to scope |
| `RatePercent` | `numeric(5,2)` |
| `MinimumPerOrder` | nullable (open: a minimum commission per vendor order, O17) |
| `EffectiveFrom`, `EffectiveUntil` | the rule applies to orders created in this period; `EffectiveUntil` is nullable |
| `IsActive`, `Reason`, `CreatedBy`, `CreatedAt` | changes are new rows or audited edits; applies to new orders only |

Resolution order: vendor rule, then category rule, then default; only rules effective on the order date. The commission applies to item prices only, not delivery (D33). Each vendor order stores the rate and the amount it used, and a refund reverses the commission in proportion (D34).

## 4. Reviews (designs approved D35, points settled D37)

Schema `reviews`. Design: [Reviews module](../architecture/08-reviews-module.md). Cross-module columns hold ids only, with no database foreign key.

### Reviews

| Column | Notes | References |
|---|---|---|
| `Id` | | |
| `ProductId` | the listing that was bought | `catalogue.Products` (id only) |
| `StoreId` | store the customer bought from | `stores.Stores` (id only) |
| `VendorOrderId`, `OrderItemId` | `OrderItemId` is unique: one review per order line | `orders.*` (id only) |
| `CustomerId` | | `identity.Users` (id only) |
| `Rating` | 1 to 5 | |
| `Title` | nullable, up to 80 characters (to confirm) | |
| `Text` | 20 to 1,000 characters (to confirm) | |
| `DisplayName` | snapshot, first name and initial | |
| `Status` | Pending, Approved, Rejected, Hidden | |
| `RejectionCategory`, `RejectionMessage` | nullable | |
| `HiddenReason` | nullable | |
| `ModeratedBy`, `ModeratedAt` | nullable | `identity.Users` (id only) |
| `SubmittedAt`, `UpdatedAt`, `PublishedAt` | the review is allowed up to 90 days after the delivery date (checked against Orders when it is sent) | |
| `DeletedAt` | nullable, soft delete | |

### ReviewEdits

One pending edit at a time for a review (D37). The approved version stays in `Reviews` until the edit is approved, then the edit's values replace it.

| Column | Notes |
|---|---|
| `Id`, `ReviewId` | `ReviewId` unique while the edit is pending |
| `Rating`, `Title`, `Text` | proposed values |
| `PhotoIds` | proposed photo set (references `ReviewPhotos`) |
| `Status` | Pending, Approved, Rejected; `RejectionCategory`, `RejectionMessage` |
| `SubmittedAt`, `ModeratedBy`, `ModeratedAt` | |

A rejected first submission is a review with status Rejected; the customer edits it in place and sends it again.

### ReviewPhotos

| Column | Notes |
|---|---|
| `Id`, `ReviewId` | `ReviewId` is null until the review is sent (temporary upload) |
| `UploadedBy` | customer id |
| `StorageKey`, `ThumbKey` | random names, outside any public path |
| `ContentType`, `Bytes`, `Width`, `Height` | of the re-encoded image |
| `ScanStatus` | Pending, Clean, Failed |
| `Status` | Pending, Approved, Removed |
| `SortOrder`, `CreatedAt` | |

### ReviewReports

| Column | Notes |
|---|---|
| `Id`, `ReviewId` | |
| `ReportedByType` | Vendor or Customer |
| `ReportedById`, `StoreId` | store set for vendor reports |
| `Reason` (category), `Details` | |
| `Status` | Open, Dealt with; `ResolvedBy`, `ResolvedAt`, `CreatedAt` |

### ProductRatingSummaries (read model)

One row for each product group, or for each product that has no group: review count, average, count for each star, count with photos, `UpdatedAt`. Rebuilt when a review is approved, hidden, shown, edited or deleted, and when a product group changes. Indexes: `(ProductId, Status, PublishedAt)` on `Reviews` for the list; unique `(OrderItemId)`.
