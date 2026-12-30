# 1. Architecture overview

Status: baseline. Source: [specification v1.2](../requirements/ShopZA-Specification-v1.2.md) sections 4, 5 and 19. Decisions: [ADR index](../decisions/README.md).

## What ShopZA is

A South African multi-vendor marketplace. Customers discover, compare and buy products from many physical shops through one cart and one checkout. The system spine is:

**Customer → Cart → Parent order → Vendor orders → Payments → Deliveries**

Everything else supports that chain. The first objective is a working marketplace end to end, not every feature.

## Context

```mermaid
flowchart LR
  C[Customer<br/>browser] --> P
  V[Vendor staff<br/>browser] --> P
  A[Administrator<br/>browser] --> P
  subgraph ShopZA
    P[Reverse proxy<br/>TLS, routing] --> W[Web apps<br/>customer, vendor, admin]
    P --> API[ShopZA API<br/>modular monolith]
    API --> DB[(PostgreSQL)]
    API --> FS[File storage<br/>IFileStorage]
    API --> WK[Background worker<br/>outbox, jobs]
    WK --> DB
  end
  API --> PAY[Payment provider]
  PAY -. webhooks .-> API
  WK --> DEL[Delivery providers]
  DEL -. webhooks .-> API
  WK --> EM[Email provider]
```

External parties: a payment provider (Paystack, Model B, [ADR-0012](../decisions/0012-payment-model-and-provider.md)), a delivery provider (Bob Go, [ADR-0016](../decisions/0016-delivery-through-bob-go.md)), and an email provider. Each sits behind an interface so that it can be replaced.

## Runtime view (first release)

```mermaid
flowchart TB
  subgraph Server["Afrihost Linux server(s) - Docker Compose"]
    proxy[proxy: Caddy or Nginx] --> web[web: static files for 3 apps]
    proxy --> api[api: ASP.NET Core]
    api --> pg[(postgres)]
    worker[worker: same code, background mode] --> pg
    api -. optional .-> redis[(redis)]
    api --> vol[(volumes: uploads, private documents)]
  end
  pg --> backup[Off-site backups]
```

Routing under one domain: `/` customer app, `/vendor` vendor app, `/admin` admin app, `/api` backend ([ADR-0003](../decisions/0003-monorepo-and-frontend-packaging.md), [ADR-0009](../decisions/0009-hosting-on-afrihost-with-docker.md)). The worker may run inside the API process at first.

## Backend structure

```mermaid
flowchart TB
  API[ShopZa.Api<br/>HTTP, composition root] --> APP[ShopZa.Application<br/>use cases, interfaces]
  API --> INF[ShopZa.Infrastructure<br/>EF Core, providers, storage]
  INF --> APP
  APP --> DOM[ShopZa.Domain<br/>entities, rules]
  API --> CON[ShopZa.Contracts<br/>DTOs, integration events]
  APP --> CON
```

Dependency direction: Domain depends on nothing; Application depends on Domain; Infrastructure implements Application interfaces; API wires everything. No cycles. Inside each project, code is grouped by module (`Catalogue/`, `Orders/` and so on). Rules are enforced by architecture tests.

## Principles

1. Modules own their data; talk through interfaces and outbox events ([02](02-module-catalogue.md)).
2. The backend owns every rule: authorisation, prices, stock, order status. The frontend is never trusted.
3. Money-moving and stock-moving operations are transactional and idempotent ([03](03-checkout-order-and-payment-flows.md)).
4. Every external provider is behind an interface and can be stubbed in development.
5. Order history is immutable: snapshots, append-only status history and ledger.
6. Nothing is hardcoded that is still an open business decision ([decision log](../decisions/decision-log.md)).
7. Portable by design: containers, configuration through environment variables, no cloud-vendor SDKs in business code.
8. Secure from the start ([04](04-security.md)).

## Quality targets (proposed, to be agreed before launch)

From specification section 11: Largest Contentful Paint 2.5 s or less on a typical mobile connection for home, search and product pages; API p95 500 ms or less for catalogue reads and 800 ms or less for search; checkout confirmation under 3 s excluding the payment provider. Availability target of 99.9% is not achievable on a single server and is revisited in Phase 11 ([ADR-0009](../decisions/0009-hosting-on-afrihost-with-docker.md)).

## Document map

| Document | Contents |
|---|---|
| [02 Module catalogue](02-module-catalogue.md) | Modules, ownership, dependencies, events |
| [03 Checkout, order and payment flows](03-checkout-order-and-payment-flows.md) | Sequences and state machines |
| [04 Security](04-security.md) | Authentication, authorisation, data protection, threats |
| [05 Infrastructure and environments](05-infrastructure-and-environments.md) | Hosting, deployment, backups, monitoring |
| [06 Testing strategy](06-testing-strategy.md) | Test layers, tooling, critical cases |
| [07 Coding standards](07-coding-standards.md) | Conventions for backend, frontend and database |
| [08 Reviews module](08-reviews-module.md) | Verified-purchase reviews with photos, moderation, API and tests |
| [09 Upload safeguards](09-upload-safeguards.md) | Image processing, malware scan, storage and backup of uploads (S10) |
| [Database design](../database/database-design.md) | Schemas, ERDs, rules |
| [Schema additions since specification v1.2](../database/schema-additions-since-spec-v1.2.md) | Parcel details, commission rules, reviews tables |
| [API catalogue](../api/api-catalogue.md) | All endpoints with access rules |
