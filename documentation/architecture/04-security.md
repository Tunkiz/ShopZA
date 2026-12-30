# 4. Security architecture

Status: baseline. Sources: specification section 10 and ADRs 0007, 0008, 0009. This is a design document, not a security review; a review is a Phase 11 task. Legal points are design inputs, not legal advice ([compliance register](../process/compliance-register.md)).

## 1. Roles and authorisation

Platform roles: Customer, Vendor, VendorStaff, Administrator, SuperAdministrator (`Roles`, `UserRoles`). Vendor-scoped permissions (`VendorUsers.Role`) are always checked together with the vendor and store being touched.

| Rule | How |
|---|---|
| Backend enforces everything | Authorisation policies on every endpoint; the frontend hides things for convenience only |
| No cross-tenant access | Resource-based checks: load the resource, check it belongs to the caller's vendor, customer or store, else return not found (do not reveal existence) |
| Vendors cannot choose a status | Action endpoints map to single validated transitions ([03](03-checkout-order-and-payment-flows.md)) |
| Only approved vendors sell | Vendor and store status checked when publishing, listing and ordering |
| Admin actions leave a trail | `AuditLogs` for approvals, suspensions, refunds, commission changes, role changes |

## 2. Authentication ([ADR-0008](../decisions/0008-authentication-and-sessions.md))

- Cookie sessions for the web apps: `HttpOnly`, `Secure`, `SameSite`, `__Host-` prefix where possible.
- Anti-forgery token on every unsafe method; strict or no CORS (same origin).
- Passwords hashed with a modern adaptive hasher (ASP.NET Core Identity default), minimum length and breached-password check recommended, email verification before sensitive actions, lockout and rate limiting on authentication endpoints.
- Administrators: multi-factor authentication required, shorter session lifetime, optional network restriction of `/admin`.
- No default credentials; the first administrator is created from a deployment-time secret and the secret is rotated.
- Token scheme for mobile is added later; policies do not depend on the scheme.

## 3. Data protection

| Area | Rule |
|---|---|
| Transport | HTTPS everywhere, HSTS, modern TLS only |
| Secrets | Never in code or the frontend. Environment secrets with restricted permissions on the server, supplied by the CI secret store at deploy time ([ADR-0009](../decisions/0009-hosting-on-afrihost-with-docker.md)). Secret scanning in CI |
| Card data | Never stored or logged. Provider-hosted payment page, 3-D Secure; keeps ShopZA in the lowest PCI DSS scope |
| Vendor documents | Stored outside any public path; reachable only through authorised endpoints or short-lived links; malware scan on upload; private by default |
| Uploads | Validate type, size and content on the server; re-encode images; random storage names |
| Customer review photos (proposed) | Same upload rules, plus: read the real file type from the bytes, strip location and camera data, cap the pixel size, malware scan before use, persistent backed-up storage outside any public path, serve only photos of approved reviews, delete uploaded photos that are never attached after 24 hours. Closes S10 for this feature ([reviews design](08-reviews-module.md), [upload safeguards](09-upload-safeguards.md)) |
| Database | Least-privilege database users (the app cannot drop tables; migrations run as a separate user); not exposed to the internet; encrypted backups |
| Logging | Structured logs with correlation ids. Never log passwords, card data, tokens or unnecessary personal information |
| Backups | Encrypted, off-site, restore tested ([05](05-infrastructure-and-environments.md)) |

## 4. Application hardening

- Parameterised queries only (EF Core); no string-built SQL.
- Output encoding in React; no `dangerouslySetInnerHTML` with user content; Content-Security-Policy, X-Content-Type-Options, frame protection and referrer policy headers.
- Rate limiting by IP and by account on auth, search and checkout endpoints.
- Webhook endpoints: verify signature, amount and currency; accept only expected providers; idempotent ([ADR-0007](../decisions/0007-outbox-idempotency-and-webhooks.md)).
- Request size limits; pagination caps; timeouts on every outbound call.
- Dependency and container image vulnerability scanning in CI.
- Prices, totals and stock are always recomputed on the server; client values are ignored.

## 5. Threats to design against (summary)

| Threat | Main controls |
|---|---|
| Account takeover | Lockout, rate limits, MFA for admins, email verification, secure reset flow |
| Cross-tenant data access | Resource-based authorisation, tests for "vendor A touches vendor B" and "customer A reads customer B's order" |
| Price or stock manipulation | Server-side recomputation, conditional stock updates, idempotency |
| Duplicate or forged payment events | Signature verification, de-duplication, amount checks, reconciliation |
| CSRF on cookie sessions | Anti-forgery tokens, SameSite, same-origin only |
| Malicious uploads | Type and content validation, scanning, no execution from upload paths |
| Fake, paid or abusive reviews (proposed) | Verified purchase only, one review per order line, moderation before display, customer and vendor reports, upload rate limits, audit of every moderation action |
| Server compromise (self-managed host) | Hardened OS, firewall allowing only 80, 443 and restricted SSH (keys only), automatic security updates, no database exposure, intrusion monitoring, least-privilege deploy user |
| Data loss | Off-site encrypted backups, tested restores |
| Insider misuse | Audit logs, least privilege, no shared admin accounts |

## 6. Privacy (POPIA) design inputs

Collect only what is needed; record consent for marketing (opt-in, easy opt-out); provide data access, correction and deletion or de-identification processes; define retention (order and tax records must be kept as required by law, so deletion means de-identification where records must remain); breach response plan; agreements with processors (payment, email, delivery, hosting). Keep data in South Africa where practical. The organisational duties (Information Officer registration, PAIA manual, privacy policy) are in the [compliance register](../process/compliance-register.md).
