# Implementation roadmap

Source: specification section 13, with the decisions made on 18 December 2026 applied. Build incrementally; do not implement all modules at once. Each phase ends when its completion criterion is met and its tests pass.

## Phase 0: Preparation (now)

| Item | Status |
|---|---|
| Specification reviewed and corrected (v1.2) | Done |
| Architecture, database, API and decision documents | Done (this folder) |
| Repository skeleton and Copilot instructions | Done |
| Confirm Afrihost product, sizing, location, backups (C1) | Open |
| Decide payment model and shortlist providers (O1) | Open, needed before Phase 7 |
| Start legal and tax advice (O3, C3, C4, C6) | Open, needed before Phase 6 terms and Phase 7 |
| Create the GitHub repository and branch protection | Open |

## Phases

| Phase | Goal | Decisions that must be made first | Completion criterion |
|---|---|---|---|
| 1 Foundation | Repo, three web apps and shared packages (design tokens are already extracted; build the base components from the design system), API, PostgreSQL, EF Core, Docker Compose, logging, error handling, OpenAPI, CI, architecture tests | C1 (hosting details) | Frontend and backend run locally, talk to each other and to the development database; CI is green |
| 2 Identity and access | Registration, login (cookie sessions), password hashing, email verification, roles, vendor account request, admin seeding with MFA, policies, rate limiting and lockout | None (ADR-0008 decided) | Users can register, log in and reach only what their role allows |
| 3 Vendors and stores | Vendor onboarding, verification, stores and service areas, minimal admin screens to approve | None | An administrator approves a vendor and the vendor manages stores |
| 4 Catalogue and inventory | Categories, products, images, approval, inventory, product groups | Initial O8 and O12 policies recorded in the decision log | Approved vendors publish products and maintain stock |
| 5 Customer marketplace | Home, listings, product page, categories, search, filters, store pages, compare view, responsive | O9 location and coverage; revisit server-side rendering for product pages (ADR-0002) | Customers discover products across stores without choosing a store first |
| 6 Cart and checkout | Cart, checkout sessions, quotes, reservations, parent and vendor orders, VAT, outbox, idempotent confirm | O5, O6, O7, O10, O11, O13; terms drafted (O3) | One order contains products from several vendors |
| 7 Payments | Provider integration, initiation, webhooks, idempotency, allocations, refunds, reconciliation, ledger | **O1, O2** (blocking), C2, C3 | A sandbox payment is recorded exactly once |
| 8 Vendor fulfilment | Vendor order dashboard, accept, reject, prepare, ready, history, customer tracking | O6 final | Each vendor manages its part of a multi-vendor order |
| 9 Delivery | Provider abstraction, quotes, bookings, tracking, webhooks, failed delivery, store collection | O4 | Each vendor order has its own delivery lifecycle |
| 10 Administration | Dashboard, vendor and product moderation, order, payment and refund monitoring, commissions, reporting | None | Administrators run the marketplace without touching the database |
| 11 Production readiness | Security review, performance, end-to-end tests, POPIA review, production infrastructure, monitoring, backups, deployment pipeline, runbooks, restore drill | Hosting revisit (ADR-0009), legal sign-off (C4, C5) | Ready for a controlled production launch |

## UI rule applying to every phase

The UI always uses the approved prototype ([ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md)). Each UI feature is reviewed side by side with the prototype before it is accepted. Screens the prototype lacks (administration portal, account settings, legal pages, empty and error states) are added to the prototype and approved before they are built.

## Dependencies worth noticing

- Phase 6 can be built with a payment stub, but its design depends on the payment model. Decide O1 before Phase 6 is far along.
- Phase 3 cannot finish without the minimal admin approval screens.
- Do not load real personal data before backups and a restore test exist (Phase 1 infrastructure item, enforced in the [readiness checklist](readiness-checklist.md)).
- A controlled launch needs the legal pages, vendor agreement and tax invoice process, not only working software.

## First milestone

Specification section 16: a running solution with the repository structure, the three web apps showing placeholder pages, the API with health and version endpoints, PostgreSQL connected, migrations running, Docker Compose, logging, error handling, OpenAPI and CI. First prompt for the AI assistant: specification section 17.
