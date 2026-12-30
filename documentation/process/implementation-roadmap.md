# Implementation roadmap

Source: specification section 13, with the decisions made on 18 December 2026 applied. Build incrementally; do not implement all modules at once. Each phase ends when its completion criterion is met and its tests pass.

## Phase 0: Preparation (now)

| Item | Status |
|---|---|
| Specification reviewed and corrected (v1.2) | Done |
| Architecture, database, API and decision documents | Done (this folder) |
| Repository skeleton and Copilot instructions | Done |
| Confirm Afrihost product, sizing, location, backups (C1) | Open |
| Decide payment model and provider (O1) | Done: Model B with Paystack (D18); confirm with Paystack (C2) |
| Start legal and tax advice (C3, C4) | Open, needed before Phase 6 terms and Phase 7 |
| Create the GitHub repository and branch protection | Open |

## Phases

| Phase | Goal | Decisions that must be made first | Completion criterion |
|---|---|---|---|
| 1 Foundation | Repo, three web apps and shared packages (design tokens are already extracted; build the base components from the design system), API, PostgreSQL, EF Core, Docker Compose, logging, error handling, OpenAPI, CI, architecture tests | C1 (hosting details) | Frontend and backend run locally, talk to each other and to the development database; CI is green |
| 2 Identity and access | Registration, login (cookie sessions), password hashing, email verification, roles, vendor account request, admin seeding with MFA, policies, rate limiting and lockout | None (ADR-0008 decided) | Users can register, log in and reach only what their role allows |
| 3 Vendors and stores | Vendor onboarding, verification, stores and service areas, minimal admin screens to approve | None | An administrator approves a vendor and the vendor manages stores |
| 4 Catalogue and inventory | Categories, products, images, approval, inventory, product groups | None: O8 and O12 are decided (D28, D29) | Approved vendors publish products and maintain stock |
| 5 Customer marketplace | Home, listings, product page, categories, search, filters, store pages, compare view, responsive | None: O9 is decided (D30). Server rendering is deferred in [ADR-0015](../decisions/0015-marketplace-rendering-and-seo.md) and must be revisited before the public SEO launch | Customers discover products across stores without choosing a store first |
| 6 Cart and checkout | Cart, checkout sessions, quotes, reservations, parent and vendor orders, VAT, outbox, idempotent confirm | None: all decisions are made (D20 to D27, D32). Needs first: the catalogue must hold product weight, parcel size and "Collection only" (D27). Delivery quotes need C7 answered; until then use a quote stub | One order contains products from several vendors |
| 7 Payments | Provider integration, initiation, webhooks, idempotency, allocations, refunds, reconciliation, ledger | **O2** (blocking), C2, C3 | A sandbox payment is recorded exactly once |
| 8 Vendor fulfilment | Vendor order dashboard, accept, reject, prepare, ready, history, customer tracking | D20 decided | Each vendor manages its part of a multi-vendor order |
| 9 Delivery | Provider abstraction, quotes, bookings, tracking, webhooks, failed delivery, store collection | C7 | Each vendor order has its own delivery lifecycle |
| 9a Customer reviews | Verified-purchase reviews with photos: image processing and storage, write a review from a delivered order, moderation, vendor read-only view and reports, rating summaries on the product page ([design](../architecture/08-reviews-module.md)) | Security finding S10 closed first ([upload safeguards](../architecture/09-upload-safeguards.md): image re-encoding, location data removal, malware scan, persistent storage); O18 is settled (D35, D37) | A customer who received an order can review it with photos; it appears after approval; vendors cannot change it |
| 10 Administration | Dashboard, vendor and product moderation, order, payment and refund monitoring, commissions, settlements, reporting | None | Administrators run the marketplace without touching the database |
| 11 Production readiness | Close the security findings S1 to S12 ([review](security-review-2026-12-20.md)), security review, performance, end-to-end tests, POPIA review, production infrastructure, monitoring, backups, deployment pipeline, runbooks, restore drill | Hosting revisit (ADR-0009), legal sign-off (C4, C5) | Ready for a controlled production launch |

## UI rule applying to every phase

The UI always uses the approved prototype ([ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md)). Each UI feature is reviewed side by side with the prototype before it is accepted. Screens the prototype lacks (administration portal, account settings, legal pages, empty and error states) are added to the prototype and approved before they are built.

## Dependencies worth noticing

- Phase 6 can be built with a payment stub, but its design depends on the payment model. The payment model is decided (Model B, D18).
- Phase 3 cannot finish without the minimal admin approval screens.
- Do not load real personal data before backups and a restore test exist (Phase 1 infrastructure item, enforced in the [readiness checklist](readiness-checklist.md)).
- A controlled launch needs the legal pages, vendor agreement and tax invoice process, not only working software.

## First milestone

Specification section 16: a running solution with the repository structure, the three web apps showing placeholder pages, the API with health and version endpoints, PostgreSQL connected, migrations running, Docker Compose, logging, error handling, OpenAPI and CI. First prompt for the AI assistant: specification section 17.
