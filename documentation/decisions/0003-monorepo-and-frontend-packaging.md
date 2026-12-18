# ADR-0003: Monorepo with three frontend applications and shared packages

- **Status:** Accepted (decided by the project owner, 18 December 2026)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
Customers, vendors and administrators have different users, security needs and release cadences. The specification asked whether to build one frontend with three route areas or three applications.

## Decision
- One repository (monorepo).
- Three frontend applications: `apps/web/customer`, `apps/web/vendor`, `apps/web/admin`.
- Shared code lives in `packages/` as workspace packages: UI components and design tokens (from the approved prototype), a typed API client generated from the backend OpenAPI document, and shared types and validation schemas.
- All three are served under one domain by the reverse proxy: customer at `/`, vendor at `/vendor`, admin at `/admin`, API at `/api`. One domain keeps cookies same-site and avoids cross-origin configuration ([ADR-0008](0008-authentication-and-sessions.md)).
- The admin application can later be restricted by network or identity (for example an allow-list or a separate hostname) without code changes.
- Workspace tooling (npm or pnpm workspaces) is chosen when the first app is scaffolded and recorded in the repository README.

## Consequences
- A vulnerability or bug in the vendor or admin screens cannot ship inside the customer bundle, and customers never download admin code.
- More configuration than a single app: three builds and three deployment artefacts. Shared packages must be versioned and kept small to avoid duplicated work.
- The customer app is the only one that needs search-engine visibility.

## Alternatives considered
- One app with three lazy-loaded route areas: simpler to start, but admin code ships to every visitor and the security boundary is weaker. Not chosen.
