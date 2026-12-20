# Decision log

One list of every decision the project needs, whether it is decided, and what it blocks. Technical decisions have an ADR. Business and legal decisions are listed here until someone makes them; when they are made, record the outcome here and write an ADR if it changes the design.

Updated: 18 December 2026. Source of the open items: specification section 18.

## Decided

| # | Decision | Outcome | Record | Decided |
|---|---|---|---|---|
| D1 | Architecture style | Modular monolith | [ADR-0001](0001-modular-monolith.md) | From specification |
| D2 | Technology stack | .NET 10 LTS, PostgreSQL, React and TypeScript | [ADR-0002](0002-technology-stack.md) | From specification |
| D3 | Frontend packaging | Three apps plus shared packages in one monorepo | [ADR-0003](0003-monorepo-and-frontend-packaging.md) | Owner, 18 Dec 2026 |
| D4 | Database and search | PostgreSQL, schema per module, built-in full-text search | [ADR-0004](0004-postgresql-search-and-schemas.md) | From specification |
| D5 | Order model | Parent order with one vendor order per store | [ADR-0005](0005-parent-and-vendor-order-model.md) | From specification |
| D6 | Stock handling | Reservations with expiry, database concurrency control | [ADR-0006](0006-stock-reservation-and-concurrency.md) | From specification |
| D7 | Reliability | Outbox, idempotency keys, webhook de-duplication | [ADR-0007](0007-outbox-idempotency-and-webhooks.md) | From specification |
| D8 | Web authentication | Secure cookie sessions now, tokens later for mobile | [ADR-0008](0008-authentication-and-sessions.md) | Owner, 18 Dec 2026 |
| D9 | Hosting and provisioning | Afrihost, self-managed, Docker Compose, Ansible and scripts (no Bicep or Terraform) | [ADR-0009](0009-hosting-on-afrihost-with-docker.md) | Owner, 18 Dec 2026, details to confirm |
| D11 | User interface | Always uses the approved prototype; deviations need owner approval | [ADR-0013](0013-prototype-is-the-ui-reference.md) | Owner, 18 Dec 2026 |
| D12 | Admin portal UI | The admin portal prototype is approved as the design to build ([admin portal design](../design/admin-portal.md)). Permissions are decided in D13 | [ADR-0013](0013-prototype-is-the-ui-reference.md) | Owner, 18 Dec 2026 |
| D13 | Admin permissions | Administrator and SuperAdministrator permissions as in the [admin portal design, section 4](../design/admin-portal.md#4-roles-and-permissions-approved): SuperAdministrator only for commission changes, payout approval, admin user management and settings | [Admin portal design](../design/admin-portal.md) | Owner, 18 Dec 2026 |
| D14 | Vendor portal and remaining customer screens UI | The vendor portal and customer screens prototypes, and the new components in design system 6.9, are approved as the design to build ([vendor portal design](../design/vendor-portal.md), [customer screens design](../design/customer-screens.md)). Placeholder wording and example figures (acceptance window, commission, fees, refund times, legal text) stay open under O1 to O3, O5, O6 and O11 | [ADR-0013](0013-prototype-is-the-ui-reference.md) | Owner, 18 Dec 2026 |
| D15 | All prototypes | Every prototype is now approved as the design to build, including customer sign-out and the unavailable pages that were still awaiting review. No prototype screen is waiting for approval. Later UI changes follow ADR-0013 | [ADR-0013](0013-prototype-is-the-ui-reference.md), [prototype README](../../prototype/README.md) | Owner, 18 Dec 2026 |
| D10 | Money, VAT, ids, time | Conventions fixed; rounding rule to confirm with tax adviser | [ADR-0011](0011-money-vat-and-identifiers.md) | From specification |

## Open: needs an owner decision

| # | Area | Decision required | Needed before | Blocks | Notes |
|---|---|---|---|---|---|
| O1 | Payment provider and model | Choose Model A, B or C and a provider | Phase 7 (informs Phase 6) | Payments, checkout completion | [ADR-0012](0012-payment-model-and-provider.md). PayFast Split Payments cannot pay several vendors from one payment |
| O2 | Vendor settlements | Commission basis (items only or with delivery), payout schedule, VAT on commission, who issues customer tax invoices | Phase 7 | Payments, finance | Needs a tax adviser |
| O3 | Legal supplier | Is ShopZA or the vendor the supplier and web trader for each sale | Terms drafted by Phase 6; before any public launch | Legal pages, invoices, vendor agreement | Needs a South African lawyer |
| O4 | Delivery providers | Confirm providers, coverage and integration | Phase 9 | Deliveries | Candidates: The Courier Guy, Uber Direct, Bob Go, PUDO |
| O5 | Delivery pricing | How fees are calculated, who books and pays the courier, who bears quote differences | Phase 6 | Checkout | A zone or flat-rate table is acceptable first |
| O6 | Vendor acceptance | Payment before or after vendor acceptance (authorise and capture); acceptance window length | Phase 6 | Order lifecycle, checkout | Affects the status table in ADR-0005 |
| O7 | Stock reservations | Reservation expiry, release rules, per-store safety buffer | Phase 6 | Checkout, inventory | Make them configuration |
| O8 | Product moderation | Initially require approval for new products in every category; product identity and image edits require re-review, while price and stock changes are immediate. Revisit category exceptions after launch. | Phase 4 | Catalogue | Initial policy |
| O9 | Customer location and coverage | Manual city/province preference; national discovery stays available; delivery coverage is only confirmed against configured matching service areas. Geo-location and saved-address coverage matching are deferred. | Phase 5 | Discovery | [ADR-0014](0014-customer-location-and-coverage.md) |
| O10 | Guest shopping | Can customers shop before registering | Phase 6 | Cart, checkout, auth | Guest carts need `GuestToken` and a merge endpoint |
| O11 | Returns | Return, cancellation and refund policy honouring the 7-day cooling-off right | Phase 6 | Orders, refunds, legal pages | Needs a lawyer |
| O12 | Product matching | Exact GTIN suggestions reviewed and manually assigned by administrators to curated Product Groups; no fuzzy or automatic grouping. | Phase 4 | Catalogue, compare view | [ADR-0010](0010-product-matching.md) accepted |
| O13 | Store collection | First-class option (as in the prototype) or only a fallback | Phase 6 | Checkout, delivery | |

| O14 | Brand colour accessibility | Keep the approved orange as is, or approve a darker orange for button fills and text. White on the approved orange is 2.84 : 1 (WCAG AA needs 4.5 : 1 for normal text); other low-contrast pairs are in [design system section 12](../design/design-system.md) | Phase 1 (before tokens are frozen) | Shared UI package, accessibility | Change the prototype first if approved |

## Open: needs confirmation from a third party

| # | Item | Who | Needed before |
|---|---|---|---|
| C1 | Afrihost product, sizing, data-centre location, backup terms, support | Afrihost | Phase 1 infrastructure work |
| C2 | Payment provider eligibility, fees, settlement schedule for marketplaces | Shortlisted providers | Phase 7 |
| C3 | VAT invoicing and rounding rules, VAT on commission | Tax adviser | Phase 7 |
| C4 | Supplier status, vendor agreement, terms, returns policy | Lawyer | Before public launch |
| C5 | Information Officer registration, PAIA manual, POPIA review | Owner and lawyer | Before public launch |
| C6 | Whether holding vendor funds is a regulated activity | Lawyer | Before choosing Model A |
