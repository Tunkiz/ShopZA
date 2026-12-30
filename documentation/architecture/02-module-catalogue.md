# 2. Module catalogue

Status: baseline. Each module owns its tables in its own PostgreSQL schema ([ADR-0001](../decisions/0001-modular-monolith.md), [ADR-0004](../decisions/0004-postgresql-search-and-schemas.md)). Table details: [data dictionary](../database/data-dictionary.md). Endpoints: [API catalogue](../api/api-catalogue.md).

## Modules

| Module | Responsibility | Owns (schema) | Phase |
|---|---|---|---|
| Identity | Accounts, passwords, email verification, roles, sessions, lockout | `identity`: Users, Roles, UserRoles | 2 |
| Customers | Customer profile and delivery addresses | `customers`: CustomerAddresses | 2 |
| Vendors | Vendor business onboarding, verification, documents, vendor staff | `vendors`: Vendors, VendorUsers, VendorDocuments | 3 |
| Stores | Stores, operating hours, service areas | `stores`: Stores, StoreServiceAreas | 3 |
| Catalogue | Categories, products (one store's listing), product groups, images, variants, approval | `catalogue`: Categories, Products, ProductGroups, ProductImages, ProductVariants | 4 |
| Inventory | Stock per store, reservations, movements | `inventory`: InventoryItems, StockReservations, StockMovements | 4 and 6 |
| Discovery | Home, search, browse, filters, ranking, compare offers, public store directory and pages | Read models over Catalogue, Inventory and Stores (no tables at first) | 5 |
| Shopping | Cart, checkout sessions, quotes | `shopping`: Carts, CartItems, CheckoutSessions | 6 |
| Orders | Parent orders, vendor orders, lines, status lifecycle and history | `orders`: Orders, VendorOrders, OrderItems, OrderStatusHistory | 6 and 8 |
| Payments | Payments, provider transactions, allocations, refunds, webhooks | `payments`: Payments, PaymentTransactions, PaymentAllocations, Refunds, WebhookEvents | 7 |
| Deliveries | Provider abstraction, quotes, bookings, tracking, events | `deliveries`: DeliveryProviders, DeliveryQuotes, Deliveries, DeliveryEvents | 9 |
| Notifications | Email and in-app notifications, device tokens | `notifications` (planned) | 6 to 8 |
| Finance | Commission rules, ledger, vendor payout accounts (bank and last four digits, status, Paystack reference), settlement records read from Paystack, refund recovery, earnings | `finance` (planned): LedgerEntries, VendorPayouts, CommissionRules | 7 and 10 |
| Reviews | Verified-purchase product reviews with optional customer photos, moderation, rating summaries ([design](08-reviews-module.md), D35, D37) | `reviews` (proposed): Reviews, ReviewPhotos, ReviewReports, ProductRatingSummaries | 9a (proposed; needs delivered orders and security finding S10 implemented) |
| Administration | Admin workflows across modules, audit log, disputes, analytics | `administration` (planned): AuditLogs, disputes | 3 and 10 |
| Platform (shared kernel) | Outbox, idempotency, clock, id generation, file storage abstraction | `platform`: OutboxMessages | 1 |

Reviews have approved screens (D35), a technical design and a proposed Phase 9a. Its open points are settled (D37) and it needs the [upload safeguards](09-upload-safeguards.md) first. Promotions have no phase in the specification's roadmap; the module boundaries leave room for them. Schema changes decided after specification v1.2 (parcel details, commission rules, reviews) are in [schema additions](../database/schema-additions-since-spec-v1.2.md).

## Allowed dependencies

A module may call another only through that module's public interface. This table shows which calls are expected; anything not listed needs a design discussion before it is added, and the architecture tests fail the build on anything else.

| Caller | May call |
|---|---|
| Customers | Identity |
| Vendors | Identity (Administration records audit entries from Vendors events) |
| Stores | Vendors |
| Catalogue | Stores, Vendors (is the vendor approved?) |
| Inventory | Catalogue, Stores |
| Discovery | Catalogue, Inventory, Stores, Reviews (rating summaries; read only) |
| Shopping | Catalogue, Inventory, Stores, Deliveries (quotes), Customers |
| Orders | Shopping (confirmed checkout), Inventory, Payments (status), Deliveries |
| Payments | none (reacts to `OrderCreated` and similar events) |
| Deliveries | none (reacts to vendor order events) |
| Finance | Orders, Payments |
| Reviews (proposed) | Orders (is the line delivered and the customer's own?), Catalogue, Stores |
| Notifications | Reacts to events from all modules; calls none |
| Administration | Any module's admin interface |

Where two modules would call each other (Orders and Payments), one direction uses an integration event instead of a call. The rule is: **Payments reports facts, Orders decides consequences.** Payments publishes `PaymentConfirmed` or `PaymentFailed`; Orders reacts.

Integration events that cross a would-be cycle live in `ShopZa.Contracts.Events`, which is not a module, so both sides can use them. An architecture test also fails if the allowed-dependency table contains a cycle.

Architecture tests check this table using namespaces of the form `ShopZa.<Layer>.<Module>` and their subnamespaces. Cross-module dependencies on allowed modules must use public interfaces; shared contracts live in `ShopZa.Contracts`. New modules and dependencies need corresponding catalogue and test updates.

## Integration events (first set)

Published through the outbox ([ADR-0007](../decisions/0007-outbox-idempotency-and-webhooks.md)). Handlers must be idempotent.

| Event | Published by | Consumed by | Effect |
|---|---|---|---|
| `VendorApproved` / `VendorSuspended` | Vendors | Catalogue, Discovery | Show or hide the vendor's products |
| `ProductPublished` / `ProductUpdated` / `ProductArchived` | Catalogue | Discovery | Refresh search and compare data |
| `StockChanged` | Inventory | Discovery | Refresh availability |
| `CheckoutConfirmed` | Shopping | Orders | Create parent and vendor orders |
| `OrderCreated` | Orders | Payments, Notifications | Start payment, notify |
| `PaymentConfirmed` / `PaymentFailed` | Payments | Orders, Inventory, Finance | Advance vendor orders, convert or release reservations, record allocations |
| `VendorOrderAccepted` / `Rejected` / `Cancelled` | Orders | Payments, Notifications, Inventory | Start refund, notify, release stock |
| `VendorOrderReadyForCollection` | Orders | Deliveries | Book the courier |
| `DeliveryStatusChanged` | Deliveries | Orders, Notifications | Advance vendor order, notify |
| `RefundCompleted` | Payments | Orders, Finance, Notifications | Mark refunded, ledger entry |
| `ReviewSubmitted` (proposed) | Reviews | Notifications, Administration | Tell administrators a review is waiting |
| `ReviewApproved` / `ReviewRejected` / `ReviewHidden` / `ReviewShown` (proposed) | Reviews | Notifications, Discovery | Tell the customer, refresh rating summaries |
| `ProductGroupChanged` (proposed) | Catalogue | Reviews | Rebuild rating summaries |

Event names and payloads are provisional until each phase designs them; they live in `ShopZa.Contracts`.

## Background jobs

| Job | Module | Purpose |
|---|---|---|
| Outbox dispatcher | Platform | Deliver pending outbox messages |
| Reservation expiry | Inventory | Release expired stock reservations |
| Vendor acceptance timeout | Orders | Cancel vendor orders not accepted in time and start refunds |
| Payment reconciliation | Payments | Compare pending payments with the provider |
| Checkout session expiry | Shopping | Expire stale checkout sessions and quotes |
| Delivery status sync | Deliveries | Poll providers where webhooks are missing |
| Payout run | Finance | Prepare vendor payouts according to the settlement model |
| Review photo cleanup (proposed) | Reviews | Delete photos uploaded more than 24 hours ago and never attached to a review |
| Rating summary rebuild (proposed) | Reviews | Recompute rating summaries nightly and after product group changes |

Every job is idempotent and safe to run twice.
