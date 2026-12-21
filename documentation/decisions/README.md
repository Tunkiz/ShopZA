# Architecture decision records

An ADR records one significant decision: the context, what was decided, the consequences and what else was considered. We keep them in the repository so that the reasons survive the people who made them.

## How to use

1. Copy [template.md](template.md) to `NNNN-short-title.md` with the next number.
2. Set the status to **Proposed**, discuss, then change it to **Accepted**.
3. Never rewrite history. To change a decision, write a new ADR and mark the old one **Superseded by ADR-NNNN**.
4. Add the record to the table below and to the [decision log](decision-log.md).

Statuses: Proposed, Accepted, Superseded, Rejected.

## Index

| ADR | Title | Status |
|---|---|---|
| [0001](0001-modular-monolith.md) | Modular monolith as the backend architecture | Accepted |
| [0002](0002-technology-stack.md) | Technology stack | Accepted |
| [0003](0003-monorepo-and-frontend-packaging.md) | Monorepo with three frontend applications and shared packages | Accepted |
| [0004](0004-postgresql-search-and-schemas.md) | PostgreSQL, one schema per module, and built-in full-text search | Accepted |
| [0005](0005-parent-and-vendor-order-model.md) | Parent order with one vendor order per store | Accepted |
| [0006](0006-stock-reservation-and-concurrency.md) | Stock reservations with expiry and database-level concurrency control | Accepted |
| [0007](0007-outbox-idempotency-and-webhooks.md) | Transactional outbox, idempotency keys and webhook de-duplication | Accepted |
| [0008](0008-authentication-and-sessions.md) | Cookie-based sessions for the web apps now, bearer tokens later | Accepted |
| [0009](0009-hosting-on-afrihost-with-docker.md) | Host on Afrihost, self-managed, with Docker Compose and scripted provisioning | Accepted for now, with items to confirm |
| [0010](0010-product-matching.md) | Cross-store product matching with GTIN and curated Product Groups | Accepted |
| [0011](0011-money-vat-and-identifiers.md) | Money, VAT, time and identifier conventions | Accepted as technical defaults; the rounding rule is to be confirmed with a tax adviser |
| [0012](0012-payment-model-and-provider.md) | Marketplace payment model and provider | Accepted for now: Model B with Paystack, items to confirm (C2) |
| [0013](0013-prototype-is-the-ui-reference.md) | The approved prototype is the UI reference | Accepted |
| [0014](0014-customer-location-and-coverage.md) | Customer location and delivery coverage | Accepted |
| [0015](0015-marketplace-rendering-and-seo.md) | Marketplace rendering and SEO | Deferred: revisit server rendering or prerendering before public SEO launch |
| [0016](0016-delivery-through-bob-go.md) | Delivery through the Bob Go aggregator | Accepted, with items to confirm (C7) |

Business and legal decisions that are not yet taken (payment provider, settlement, delivery, returns and others) are tracked in the [decision log](decision-log.md).
