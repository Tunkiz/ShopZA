# ADR-0002: Technology stack

- **Status:** Accepted (from specification, section 4)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
The specification recommends a stack. .NET 10 was released on 11 November 2025 as a Long Term Support release and is supported until 14 November 2028. .NET 11 (November 2026) is a Standard Term Support release.

## Decision
- Backend: ASP.NET Core Web API on .NET 10 LTS, C#, Entity Framework Core, FluentValidation, built-in OpenAPI generation with an interactive UI outside production, structured logging.
- Database: PostgreSQL, schema managed by EF Core migrations ([ADR-0004](0004-postgresql-search-and-schemas.md)).
- Frontend: React, TypeScript, Vite, React Router, TanStack Query, React Hook Form, Zod, Tailwind CSS.
- Cache: Redis only when a measured need appears (specification section 4.4).
- Background work: transactional outbox plus a hosted background worker ([ADR-0007](0007-outbox-idempotency-and-webhooks.md)). A job library such as Hangfire with PostgreSQL storage is allowed.
- Tests: xUnit for unit and integration tests, Testcontainers with real PostgreSQL, Playwright for end-to-end tests.
- Stay on the LTS release. Move to the next LTS when it is released and the migration is planned.

## Consequences
- A mainstream, well-supported stack with strong tooling.
- The prototype (vanilla HTML) is a design reference only; none of its code is carried over.
- Exact package versions are pinned when the projects are created (Phase 1) and recorded in the repository, not in this document.

## Alternatives considered
- Node.js backend: rejected. The specification and team direction are .NET.
- Next.js or other server-rendered frontend: not chosen. Search-engine visibility of product pages is a real marketplace need. Revisit this when Phase 5 starts (server-side rendering or prerendering of product and store pages) and record the outcome as a new ADR.

## Review trigger
Phase 5 (public product pages and SEO), and each new .NET LTS release.
