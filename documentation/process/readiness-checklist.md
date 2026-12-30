# Readiness checklist

Use this before starting implementation (section A), before loading real data (B), and before launch (R). Status values: **Done**, **Open**, **Blocked** (waiting on a decision or third party). Updated 18 December 2026.

## A. Before implementation starts (Phase 1)

| # | Item | Status | Where |
|---|---|---|---|
| A1 | Specification reviewed, corrected and versioned | Done | [requirements](../requirements/) |
| A2 | Prototype approved as the design reference | Done | `prototype/` |
| A3 | Architecture documented with diagrams | Done | [architecture](../architecture/01-overview.md) |
| A4 | Database design and data dictionary | Done | [database](../database/database-design.md) |
| A5 | API catalogue | Done | [api](../api/api-catalogue.md) |
| A6 | Technical decisions recorded (ADRs 0001 to 0011) | Done | [decisions](../decisions/README.md) |
| A7 | Frontend packaging decided | Done | ADR-0003 |
| A8 | Authentication approach decided | Done | ADR-0008 |
| A9 | Hosting direction decided | Done, details open | ADR-0009 |
| A10 | Afrihost product, sizing, data-centre location, backup and support terms confirmed | Open | C1 in [decision log](../decisions/decision-log.md) |
| A11 | GitHub repository created, branch protection, required checks | Open | Owner |
| A12 | Developer environment instructions (SDK, Node, Docker versions pinned) | Open | Phase 1 task |
| A13 | AI assistant instructions written | Done; copy to `.github/` when the repository is created | [copilot-instructions.md](../copilot-instructions.md) |
| A14 | Team knows which decisions are open and must not be hardcoded | Done | [decision log](../decisions/decision-log.md) |
| A15 | UI rule recorded: the UI always uses the approved prototype | Done | ADR-0013 |
| A16 | Prototype gaps listed and scheduled before their phases. Every gap now has a design ([design system section 11](../design/design-system.md#11-gaps-to-design-before-they-are-built)); only payout statements, vendor returns, vendor team members and vendor reports are not designed | Done, 18 Dec 2026 (listing and designs approved, D14) | [ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md), [design system](../design/design-system.md#67-states-every-screen-must-show) |
| A17 | Design system documented and design tokens extracted from the prototype | Done | [design system](../design/design-system.md), [tokens](../../packages/design-tokens/tokens.css) |
| A18 | Owner decision on brand-colour contrast (O14) | Decided D31 and prototypes approved D36 (26 Dec 2026). Design tokens and apps still to change to the darker orange | [design system section 12](../design/design-system.md) |
| A19 | Owner approves the admin portal prototype | Done, 18 Dec 2026 | [Admin portal design](../design/admin-portal.md) |
| A20 | Owner confirms what an Administrator and a SuperAdministrator may do | Done, 18 Dec 2026 (D13) | [Admin portal design, section 4](../design/admin-portal.md#4-roles-and-permissions-approved) |
| A21 | Owner reviews and approves the vendor portal and customer screens prototypes (and the new components in design system 6.9) | Done, 18 Dec 2026 (D14) | [Vendor portal design](../design/vendor-portal.md), [Customer screens design](../design/customer-screens.md) |
| A22 | Owner approves the vendor registration screens and the administrator enrollment screens, and confirms how the first SuperAdministrator is created ([admin portal design, section 5](../design/admin-portal.md#5-security-notes-for-the-build)) | Done, 20 Dec 2026 (D17) | [Vendor portal design](../design/vendor-portal.md), [Admin portal design](../design/admin-portal.md) |

## B. Before any real personal data is stored

| # | Item | Status |
|---|---|---|
| B1 | Backups running, encrypted, off the primary server and at a second location | Open |
| B2 | A restore has been rehearsed successfully | Open |
| B3 | Server hardened (SSH keys only, firewall, automatic security updates, database not public) | Open |
| B4 | TLS with automatic renewal and HSTS | Open |
| B5 | Secrets handled per ADR-0009; secret scanning in CI | Open |
| B6 | Logging that excludes passwords, tokens, card data and unnecessary personal data | Open |
| B7 | Information Officer identified; privacy policy drafted | Open |
| B8 | Staging uses fake data only | Open |

## S. Security findings from the 20 December 2026 review

Details, causes and fixes are in the [security review](security-review-2026-12-20.md). All are open.

| # | Item | Fix by |
|---|---|---|
| S1 | Rate limits and client IP behind the reverse proxy (trusted forwarded headers) | Before first deployment |
| S2 | Security response headers set in the proxy and API | Before first deployment |
| S3 | API container runs as a non-root user | Before first deployment |
| S4 | Development database password removed from base configuration; start-up refuses it outside development | Before first deployment |
| S5 | CI security checks: token permissions, Dependabot, CodeQL, secret and dependency scans, pinned actions | Phase 1 |
| S6 | Rate limits on catalogue and other endpoints | Before public launch |
| S7 | Customer password rules aligned with the admin design, with a leaked-password check | Before public launch |
| S8 | `AllowedHosts` set to the real host names | Before first deployment |
| S9 | Template `WeatherForecastController` removed | Next change |
| S10 | Upload scanning, image re-encoding, persistent storage and backup. [09 Upload safeguards](../architecture/09-upload-safeguards.md) remains open: deploy and run the legacy-file migration, verify backup and restore, and finish acceptance tests | Before public launch, and before the Reviews module |
| S11 | Docker base images pinned | Phase 11 |
| S12 | Object-level access review of vendor and catalogue services, and NuGet vulnerability check | Before public launch |

## R. Before a public launch (release)

| # | Item | Status |
|---|---|---|
| R1 | Payment model and provider integrated; sandbox and live tests | Paystack, Model B chosen (D18); Paystack confirmation (C2) pending |
| R2 | Settlement, commission and VAT invoicing decided and reviewed by a tax adviser | Blocked (O2) |
| R3 | Legal supplier confirmed by a lawyer; terms, vendor agreement, privacy policy, returns policy published | Working assumption D26 and returns scope D25 decided; lawyer review open (C4) |
| R4 | ECTA disclosures on site and at checkout; cooling-off honoured by the refund flow | Open |
| R5 | Information Officer registered with the Information Regulator; PAIA manual prepared | Open |
| R6 | Delivery provider contracted and integrated | Bob Go chosen (D16); account, agreement and answers (C7) pending |
| R7 | Security review and penetration test | Code review done 20 Dec 2026 with no critical findings ([review](security-review-2026-12-20.md)); penetration test open |
| R8 | Performance targets met under load | Open |
| R9 | End-to-end tests of the critical journey and all edge cases pass | Open |
| R10 | Monitoring and alerts live; runbooks written | Open |
| R11 | Availability plan agreed (single server vs two servers, RPO and RTO) | Open |
| R12 | Vendor onboarding process and first vendors ready | Open |
| R13 | Customer support process and contact details | Open |
| R14 | Accessibility check (WCAG) | Open |

## How to read the state today

Section A is complete except three items: confirming Afrihost's details (A10), creating the repository with protections (A11), and the brand-colour contrast decision (A18), all of which need the owner. Phase 1 can start once A10 is answered at least for the development and staging server. Business and legal blockers (R1 to R3, R6) do not block Phases 1 to 5.
