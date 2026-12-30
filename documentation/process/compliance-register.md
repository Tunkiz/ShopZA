# Compliance register

Design inputs and obligations for a South African online marketplace. **This is not legal or tax advice.** Each item needs review by a South African lawyer and a tax adviser before launch. Statute section numbers were checked against secondary sources only and should be confirmed by the adviser. Status: 18 December 2026.

| # | Area | Obligation or design input | Applies to | Owner | Status |
|---|---|---|---|---|---|
| L1 | ECTA s43 | Web traders must disclose on the site: full price including taxes and delivery, terms of the agreement, returns policy, security and privacy practices, supplier details | Legal pages, product pages, checkout summary | Owner, lawyer | Open |
| L2 | ECTA s44 and s42(2) | 7-day cooling-off for online purchases, subject to listed exclusions (for example made-to-order goods, perishables) | Returns policy, refund flow, order screens | Lawyer | First-release scope decided (D25); policy wording open (C4) |
| L3 | Consumer Protection Act | Implied warranty of quality (up to six months); defective goods remedies | Returns policy, vendor agreement | Lawyer | Open |
| L4 | Supplier identity | Customers must clearly see which store sells each product. Working assumption (D26): the vendor is the supplier and web trader and ShopZA is the marketplace operator. A lawyer must confirm and the terms must state it | Terms, vendor agreement, invoices | Lawyer | Open (C4) |
| T1 | VAT | Consumer prices are VAT-inclusive; VAT-registered vendors issue valid tax invoices; decide who invoices the customer and how VAT on ShopZA's commission is invoiced to vendors | Orders, invoices, finance | Tax adviser | Open (O2) |
| T2 | VAT rounding and rate | Confirm rounding rule (ADR-0011) and current VAT rate configuration | Pricing, ledger | Tax adviser | Open |
| F1 | Holding vendor funds | Collecting money on behalf of vendors may be a regulated activity; Model B (provider split) avoids this; do not choose Model A until advised. No customer wallet | Payments design | Lawyer | Not needed for Model B; Open for Model A (C6) |
| F2 | Card data | Never store card numbers or CVV; use the provider's hosted page; 3-D Secure; keep PCI DSS scope minimal | Payments | Team | Designed |
| P1 | POPIA lawful processing | Collect only what is needed; record consent where required; privacy policy | Whole system | Owner, lawyer | Open |
| P2 | POPIA Information Officer | Appoint one and register with the Information Regulator before they take up their duties (s55(2)) | Organisation | Owner | Open |
| P3 | PAIA manual | Prepare and publish | Organisation | Owner, lawyer | Open |
| P4 | Cross-border transfers | Transfers of personal information outside South Africa need a lawful basis (s72). Prefer South African processing; list every provider that might process data abroad (email, analytics, payment, delivery, error tracking) | Provider choices, hosting | Team, lawyer | Open |
| P5 | Data subject requests | Access, correction, deletion or de-identification processes | Customer and vendor data | Team | Designed in [database design](../database/database-design.md) |
| P6 | Retention | Define periods for orders, invoices, ledger, vendor documents, logs, backups | Database, backups | Tax adviser, lawyer | Open |
| P7 | Direct marketing | Explicit opt-in, easy opt-out | Notifications | Team | Designed |
| P8 | Security incidents | Incident response and breach notification plan | Operations | Owner | Open |
| P9 | Operator agreements | Written agreements with processors: hosting (Afrihost), payment, email, delivery | Contracts | Owner, lawyer | Open |
| S1 | Vendor agreement | Acceptance recorded (`Vendors.AgreementAcceptedAt`); covers commission, payouts, returns, stock accuracy, prohibited goods | Vendor onboarding | Lawyer | Open |
| S2 | Prohibited and restricted goods | Policy and moderation (D28) | Catalogue | Owner | Open |
| L5 | Reviews | Reviews must be genuine: no paid or fake reviews, no vendor editing, an honest summary. A lawyer confirms what the Consumer Protection Act and advertising rules require of review practices and what the terms must say | Reviews module, terms | Lawyer | Open |
| P11 | POPIA reviews and photos | A review shows the customer's first name and initial and may include photos. Tell the customer what is shown, remove location data from photos, discourage photos of other people, delete files when a review or account is deleted, set retention | Reviews module, privacy notice | Owner, lawyer | Open (P6) |
| A1 | Accessibility | Follow WCAG principles | Frontend | Team | Designed |

## Providers and where personal data goes

Fill in as providers are chosen. Hosting: Afrihost, South Africa (location to be confirmed in writing). Payment provider: Paystack South Africa (ADR-0012); processor agreement and data location to be confirmed (C2). Delivery: Bob Go aggregator (ADR-0016); processor agreement and data location to be confirmed (C7). Email provider: not chosen.
