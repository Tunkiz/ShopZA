# Database design

Status: baseline. Column lists: [data dictionary](data-dictionary.md) (generated from specification section 6). Decisions: [ADR-0001](../decisions/0001-modular-monolith.md), [ADR-0004](../decisions/0004-postgresql-search-and-schemas.md), [ADR-0006](../decisions/0006-stock-reservation-and-concurrency.md), [ADR-0011](../decisions/0011-money-vat-and-identifiers.md).

## 1. Principles

1. PostgreSQL, one schema per module; a module's tables are touched only by that module.
2. Foreign keys inside a module are enforced by the database. References **between** modules are plain ids with no database foreign key; the owning module's interface checks them. The list is below.
3. Ids are UUIDv7. Money is `numeric(12,2)` with an explicit currency. Time is `timestamptz` in UTC.
4. Order data is historical: lines snapshot name, SKU, price, VAT and variant. Status changes go to an append-only history. Financial movements go to an append-only ledger.
5. Business rules that must never be violated are also database constraints, not only code.
6. Schema changes go through EF Core migrations only, reviewed like code. Applied migrations are never edited.

## 2. Schemas

`identity`, `customers`, `vendors`, `stores`, `catalogue`, `inventory`, `shopping`, `orders`, `payments`, `deliveries`, `platform`; planned: `notifications`, `finance`, `reviews`, `administration`. Table to module mapping is in the [data dictionary](data-dictionary.md). Database roles: an application role with data access only, and a separate migration role that can change schema.

## 3. Entity relationship diagrams

See [erd.md](erd.md) (generated from the specification, grouped by area: identity, vendors and stores, catalogue and inventory, shopping, orders and payments, deliveries). Relationships between modules are logical only (id, no database foreign key).

## 4. Cross-module references (ids only, no foreign key)

There is no `Customers` table: `CustomerId` columns refer to `identity.Users` for a user with the Customer role.

| Column | Refers to |
|---|---|
| `customers.CustomerAddresses.CustomerId` | `identity.Users` |
| `vendors.VendorUsers.UserId` | `identity.Users` |
| `stores.Stores.VendorId` | `vendors.Vendors` |
| `catalogue.Products.StoreId` | `stores.Stores` |
| `inventory.InventoryItems.ProductId` | `catalogue.Products` |
| `inventory.InventoryItems.StoreId` | `stores.Stores` |
| `inventory.InventoryItems.VariantId` | `catalogue.ProductVariants` |
| `inventory.StockReservations.CheckoutSessionId` | `shopping.CheckoutSessions` |
| `inventory.StockReservations.OrderId` | `orders.Orders` |
| `shopping.Carts.CustomerId` | `identity.Users` |
| `shopping.CartItems.ProductId` | `catalogue.Products` |
| `shopping.CartItems.StoreId` | `stores.Stores` |
| `shopping.CartItems.VariantId` | `catalogue.ProductVariants` |
| `shopping.CheckoutSessions.CustomerId` | `identity.Users` |
| `orders.Orders.CustomerId` | `identity.Users` |
| `orders.VendorOrders.VendorId` | `vendors.Vendors` |
| `orders.VendorOrders.StoreId` | `stores.Stores` |
| `orders.OrderItems.ProductId` | `catalogue.Products` |
| `payments.Payments.OrderId` | `orders.Orders` |
| `payments.PaymentAllocations.VendorOrderId` | `orders.VendorOrders` |
| `payments.Refunds.VendorOrderId` | `orders.VendorOrders` |
| `payments.Refunds.OrderItemId` | `orders.OrderItems` |
| `deliveries.DeliveryQuotes.CheckoutSessionId` | `shopping.CheckoutSessions` |
| `deliveries.DeliveryQuotes.StoreId` | `stores.Stores` |
| `deliveries.Deliveries.VendorOrderId` | `orders.VendorOrders` |

## 5. Integrity rules to implement as constraints

Rows marked † are additions proposed in this document; the rest come from the specification.

| Rule | Table | Constraint |
|---|---|---|
| One stock row per product, store and variant | `InventoryItems` | Unique on (ProductId, StoreId, VariantId) declared `NULLS NOT DISTINCT` (PostgreSQL 15 or later) or a partial index |
| Stock can never go negative or over-reserved | `InventoryItems` | `CHECK (reserved_quantity >= 0)` and `CHECK (physical_quantity >= reserved_quantity)` |
| `StoreId` consistent with the product's store | `InventoryItems` | Derive from the product, or composite foreign key (ProductId, StoreId) |
| Status history belongs to exactly one order level | `OrderStatusHistory` | `CHECK` that exactly one of OrderId and VendorOrderId is set |
| Product slug unique | `Products` | Unique index on Slug |
| Webhook de-duplication | `WebhookEvents` | Unique on (Provider, ProviderEventId) where an id exists; unique on (Provider, PayloadHash) otherwise |
| Idempotent checkout and payment † | `CheckoutSessions`, `Payments` | Unique on (CustomerId, IdempotencyKey), and on IdempotencyKey for payments |
| Reservation lookup and expiry † | `StockReservations` | Index on (Status, ExpiresAt) |
| Outbox polling † | `OutboxMessages` | Partial index on unprocessed rows (ProcessedAt is null) ordered by CreatedAt |
| One default address per customer † | `CustomerAddresses` | Partial unique index on (CustomerId) where IsDefault |
| Money non-negative where required † | Order, payment, refund tables | `CHECK` on amounts |
| Delivery quote validity † | `DeliveryQuotes` | Index on ExpiresAt; expired quotes are never used to confirm |

## 6. Search

PostgreSQL full-text search with a generated `tsvector` column on products and a `pg_trgm` index for typo tolerance. Non-English text uses the `simple` configuration. Detail is designed in Phase 5; see ADR-0004.

## 7. Seed and reference data

Roles (Customer, Vendor, VendorStaff, Administrator, SuperAdministrator), categories, VAT categories, delivery providers and commission rules are seeded by migrations or a seed command. **No default users and no default passwords.** The first administrator is created from a deployment-time secret ([ADR-0008](../decisions/0008-authentication-and-sessions.md)).

## 8. Retention and personal information

Orders, invoices and ledger entries must be kept for the periods the law requires (confirm with the tax adviser). Customer deletion therefore means de-identification (remove name, contact and addresses, keep the order and financial facts). Vendor documents are kept as long as the vendor relationship and legal duties require. Define exact periods in the [compliance register](../process/compliance-register.md).

## 9. Planned tables (not yet specified in detail)

Notifications, DeviceTokens, ProductReviews, StoreReviews, Promotions, Discounts, AuditLogs, VendorPayouts, LedgerEntries (append-only), CommissionRules. Two are required earlier than the rest: `WebhookEvents` and `OutboxMessages` (Phases 6 and 7), and `LedgerEntries` is recommended for any payment work. Each is added to the specification and regenerated into the data dictionary when its phase starts.

## 10. Migration workflow

1. Change the EF Core model in the owning module.
2. Add a migration, review the generated SQL, add data fixes if needed.
3. Integration tests run all migrations against a real PostgreSQL (Testcontainers).
4. Deploy: migration role runs migrations before the new API starts; migrations must be compatible with the previous release.
5. Never drop or rename a column in the same release that stops using it; use two releases.
