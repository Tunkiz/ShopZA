# ADR-0008: Cookie-based sessions for the web apps now, bearer tokens later

- **Status:** Accepted (decided by the project owner, 18 December 2026)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
The specification left open whether to use cookie sessions or access and refresh tokens. The three web applications are served from one domain ([ADR-0003](0003-monorepo-and-frontend-packaging.md)). A mobile app is planned later.

## Decision
Phase 2 implements secure cookie authentication for the web applications. A bearer-token scheme is added when a mobile app is built.

Design rules for the cookie scheme:
- ASP.NET Core Identity in the Identity module (password hashing with its default hasher, email verification, lockout, roles).
- Cookie flags: `HttpOnly`, `Secure`, `SameSite=Lax` (or `Strict` where it does not break flows), `__Host-` prefix where the path and domain rules allow it.
- Unsafe methods (POST, PUT, DELETE) require an anti-forgery token (CSRF protection) in addition to the cookie. The API rejects cross-origin browser requests (strict CORS; same origin needs none).
- Admin sessions use a shorter idle and absolute lifetime than customer sessions, and administrators must use multi-factor authentication (Phase 2).
- Rate limiting and lockout on login, registration, password reset and verification endpoints.
- Authorization is by policies and resource checks, written against roles and claims, not against the authentication scheme. That is what lets the token scheme be added later without touching business code.
- `POST /auth/refresh` exists in the specification for tokens. It is not implemented in the cookie phase; the endpoint is reserved and returns a documented "not supported" response until the token scheme is added.
- No default administrator credentials. The first administrator is seeded from a one-time secret supplied at deployment.

Later (mobile): add JWT bearer authentication with short-lived access tokens and rotating refresh tokens, issued by the same Identity module, side by side with the cookie scheme.

## Consequences
- Tokens are not readable by JavaScript, which limits damage from cross-site scripting.
- CSRF becomes a real concern and must be implemented and tested.
- Mobile apps and third-party clients cannot use the cookie scheme, which is why the token scheme is planned.

## Alternatives considered
- Tokens in browser storage from the start: simpler for mobile reuse, but exposed to script injection in the browser. Not chosen for the web.
- External identity provider: not ruled out; the Identity module hides the choice. Revisit if single sign-on or social login becomes a requirement.
