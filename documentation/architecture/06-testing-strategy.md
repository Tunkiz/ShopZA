# 6. Testing strategy

Status: baseline. Source: specification section 12.

## Layers

| Layer | Scope | Tools | Runs |
|---|---|---|---|
| Unit | Business rules without I/O: price and VAT calculation, commission, status transitions, stock rules, refund calculation, permission rules | xUnit | Every commit |
| Integration | Module plus real PostgreSQL: repositories, migrations, constraints, concurrency, outbox, webhooks | xUnit, Testcontainers (real PostgreSQL, never an in-memory substitute) | Every commit |
| API / contract | HTTP behaviour: status codes, problem details, authorisation, idempotency | `WebApplicationFactory`, generated OpenAPI checks | Every commit |
| Architecture | Layer and module boundaries | `ShopZa.ArchitectureTests` | Every commit |
| Frontend unit and component | Components, forms, state handling | Vitest, Testing Library | Every commit |
| End to end | Full customer, vendor and admin journeys against a running stack with provider sandboxes | Playwright | Every merge to main, nightly |
| Security | Dependency, image and secret scanning; periodic review of authorisation tests | CI scanners | Every commit |
| Performance | Search, catalogue and checkout under load | k6 or similar | Before launch, then on change |
| Restore drill | Restore the database and files from backup | Manual runbook | Before launch, then scheduled |

## Rules

1. A feature is not done without its tests; a bug fix starts with a failing test.
2. Money, stock, status and authorisation logic get the most tests.
3. Tests must not depend on real payment or courier services. Use sandboxes in end-to-end tests and fakes elsewhere.
4. Test data is generated; no real personal data anywhere outside production.
5. Flaky tests are fixed or removed, not ignored.

The upload scanner integration test runs against a local ClamAV instance when `SHOPZA_TEST_CLAMAV_PORT` is set; it checks both clean content and the standard EICAR test file. PostgreSQL integration tests require `SHOPZA_TEST_CONNECTION` pointing to an isolated test database, never a shared development or production database. Playwright covers app and API-proxy smoke checks and an opt-in browser upload journey; see [upload safeguards](09-upload-safeguards.md#browser-upload-test) for its setup and limitations.

## Must-have cases (from specification section 12.4)

- One vendor rejects an order; others are unaffected.
- One vendor runs out of stock; price changes during checkout; a product leaves the cart.
- Payment fails; payment webhook arrives twice; payment succeeds but the browser closes.
- One delivery fails; one vendor order is refunded; a refund on an order spread across several vendors.
- A customer reads another customer's order; a vendor touches another vendor's product.
- Two customers buy the last unit at the same moment (real PostgreSQL).
- A vendor does not respond within the acceptance window.
- A delivery quote expires between quote and confirmation.
- The same checkout confirmation is sent twice with one idempotency key.

## Reviews cases (proposed)

When the Reviews module is built: only the owner of a delivered order line can review it, once; pending, rejected and hidden reviews and their photos never reach public endpoints; vendors see only their own stores' reviews and cannot change them; uploaded images are re-encoded with location data removed and unsafe files are refused; rating summaries stay correct after every moderation action and after a product group change. Details in the [Reviews design](08-reviews-module.md), section 7.

## Critical journey (end to end)

Register, log in, search, add products from several stores, check out, pay in the sandbox, each vendor accepts and prepares, deliveries are booked, the customer tracks separate deliveries, orders are marked delivered.

## Continuous integration gate

A pull request merges only if: build passes, unit, integration, architecture and frontend tests pass, linting and formatting pass, no known high-severity vulnerabilities, no secrets detected. Pipeline definition: `.github/workflows/` (Phase 1).
