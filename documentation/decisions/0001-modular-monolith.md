# ADR-0001: Modular monolith as the backend architecture

- **Status:** Accepted (from specification, section 5.1)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
ShopZA has many business areas (identity, catalogue, inventory, orders, payments, deliveries and more) that must stay transactionally consistent at checkout. The team is small, the load is unknown, and the product is pre-launch.

## Decision
Build one deployable ASP.NET Core application organised as modules: Identity, Customers, Vendors, Stores, Catalogue, Discovery, Inventory, Shopping, Orders, Payments, Deliveries, Notifications, Finance, Reviews, Administration. Layers per project: Domain, Application, Infrastructure, API, Contracts, with code grouped by module inside each layer project.

Rules:
1. A module owns its tables, each in its own PostgreSQL schema. No other module reads or writes them.
2. Modules call each other only through public interfaces (in `ShopZa.Contracts` or the module's public application API) and integration events delivered through the outbox ([ADR-0007](0007-outbox-idempotency-and-webhooks.md)).
3. References between modules are stored as plain ids. There are no database foreign keys across schemas, except where a decision record says otherwise. Referential checks happen through the owning module's interface.
4. Architecture tests in `ShopZa.ArchitectureTests` fail the build when a layer or module rule is broken.
5. Domain depends on nothing; Application depends on Domain; Infrastructure implements interfaces from Application or Domain; API composes them.

## Consequences
- One deployment, one database, ordinary transactions across the checkout. Lower cost and easier debugging.
- Discipline is enforced by tests, not by process boundaries. Without the architecture tests the boundaries erode, so they are part of Phase 1.
- Cross-module reporting joins are not allowed in application code. Reporting needs read models or explicit queries through module interfaces.
- A module can later be extracted into a service because its data and contracts are already separate.

## Alternatives considered
- Microservices from the start: rejected. Operational cost and distributed transactions are not justified before launch.
- A single layered monolith with a shared model: rejected. Cheapest to start, but the marketplace domain would become tangled.

## Review trigger
A module needs independent scaling or release cadence, or a separate team owns it.
