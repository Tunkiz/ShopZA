# ShopZA Specification: Review Notes

> Note (18 December 2026): this review covers specification v1.0 to v1.1. Version 1.2 only records the first architecture decisions (hosting, frontend packaging, authentication); no product requirement changed. See the document history in the specification.

**Reviewed document:** ShopZA Product Requirements, Technical Architecture & Implementation Specification, v1.0
**Result:** v1.1 (corrected), since superseded by `ShopZA-Specification-v1.2.md` in the parent folder. v1.1 and the unchanged original (`ShopZA-Specification-v1.0-original.md`) are kept in the `archive/` folder.
**Review date:** 18 December 2026

## 1. Verdict

The specification is a strong baseline. Its core decisions are sound: a modular monolith, the parent order and vendor order model, snapshots for historical data, idempotent payments, no wallet, PostgreSQL search first, and an incremental roadmap with decision gates.

It is not yet safe to implement as written. The review found **7 critical**, **16 major** and **14 minor** issues, summarised below. The most important:

1. The payment design assumes one payment can be split across several vendors. The first provider named (PayFast) cannot do that.
2. South African consumer, e-commerce and VAT law is missing. POPIA is covered, but the 7-day cooling-off right, VAT-inclusive pricing and tax invoicing are not.
3. The flagship feature, comparing the same product across stores, has no support in the data model.
4. Several mechanisms the requirements depend on (stock reservations, checkout sessions, delivery coverage, price-change detection) have no table behind them.

Every change is in the v1.1 document. Items that need a business decision, not an engineering fix, were not guessed: they are in Section 18 of v1.1 with the phase that each one blocks.

## 2. Critical findings

| # | Where | Problem | Correction in v1.1 |
|---|---|---|---|
| C1 | 3.8, 6.6 | One checkout can pay several vendors, but PayFast Split Payments splits a payment only once, between one primary and one secondary account, and a buyer can check out only one merchant's cart at a time. The spec warned "do not assume" but did not say what to do instead. | New "Marketplace Payment Models" (3.8): Model A (collect, ledger, pay out), Model B (provider-native multi-recipient split), Model C (pay per vendor, fallback). Data model made settlement-neutral. Provider list extended. Payment decision made a prerequisite for Phases 6 and 7. |
| C2 | 10, 3.7, 6.5, 8.1 | No VAT handling and no consumer or e-commerce law. | New 10.5 (ECTA s43 disclosures, s44 7-day cooling-off, CPA rights, supplier identity, VAT invoicing). VAT-inclusive prices, `VatTotal`, `VatRate` and `VatAmount`, vendor `VatNumber`, `VatCategory`. Legal pages added to routes. |
| C3 | 2.1A, 3.3, 6.3 | Customers must "compare products and prices", but a product belongs to exactly one store, so there is no way to know that three listings are the same product. | New 3.3.1 and `ProductGroups`, `Gtin` and `ProductGroupId`. Offers endpoint. Phase 4 and 5 tasks. Fuzzy auto-matching deliberately excluded. |
| C4 | 3.11, 6.3 | Reservations with expiry are required, but there is no reservation table. The inventory fields were named "Available quantity" in 3.11 and `PhysicalQuantity` in 6.3. | `StockReservations` table. Field names reconciled. Conversion of a reservation to a deduction on payment. Concrete concurrency method and `CHECK` constraints. |
| C5 | 7.6, 9.4, 3.7 | `GET /checkout/{id}`, "temporary checkout information" and "expired checkout sessions" are referenced, but no `CheckoutSession` exists. Checkout steps omitted stock reservation. Delivery quotes expire but were not stored. | `CheckoutSessions` and `DeliveryQuotes` tables. Checkout steps reordered so that order creation and reservation are one transaction. Idempotency key on confirm. |
| C6 | 3.5, 3.9 | Customers must see whether a store can deliver to their address, but there is no data that defines where a store delivers. | `StoreServiceAreas` table. Rule in 3.5 that product pages must not promise delivery that checkout cannot honour. |
| C7 | 3.12, 7.9 | Vendors "must not be able to arbitrarily set any status", yet the API had `POST /vendors/me/orders/{id}/status`. | Replaced by one endpoint per validated action. Added a proposed transition table with the actor for each transition. |

## 3. Major findings

| # | Where | Problem | Correction |
|---|---|---|---|
| M1 | 3.12, 3.13 | The vendor order lifecycle (Collected, Out for Delivery, Delivered) duplicates the delivery statuses, so two sources of truth. | Status ownership rules: vendor, delivery events and system each own defined statuses. `DeliveryMethod` added to vendor orders. |
| M2 | 3.7, 6.5, 9.6 | Parent order status is "derived" but stored in `Orders.OrderStatus`. | Derivation rules, and any stored value defined as a projection updated in the same transaction. |
| M3 | 9.7, 6.5, 6.6 | Commission is stored on both `VendorOrders` and `PaymentAllocations`, and the spec says financial records must be separate from orders. No ledger. | Vendor order amounts defined as a snapshot of terms. Append-only `LedgerEntries` recommended. Delivery amount and VAT added to allocations. |
| M4 | 6.8, 9.5 | `WebhookEvents` and `OutboxMessages` were listed as "plan for" although payments and notifications cannot be built safely without them. Provider event ids may not exist. | Tables defined and required from Phases 6 and 7. Deterministic de-duplication key when the provider supplies no event id. Payload verification rules. |
| M5 | 3.6, 6.4 | Cart must detect price changes but did not store the price when added. | `UnitPriceAtAddition`. |
| M6 | 8.1, 6.3 | Routes use `/products/:slug` and `/stores/:slug`, but only categories have a slug. | `Slug` on products and stores. API accepts id or slug. |
| M7 | 8.1 | The customer route block was malformed (leading spaces). Routes for forgot password, reset password, email verification and legal pages were missing although the API and law require them. | Block fixed and routes added. |
| M8 | 3.1, 7.1, 10.1 | Authentication mechanism undefined while web and future mobile apps are both planned. No admin bootstrapping or MFA. No token refresh or resend-verification endpoint. | Rules 6 to 9 in 3.1. Endpoints added. Decision logged for before Phase 2. |
| M9 | 13, 16, 17 | Phase 3 needs admin approval but admin screens are Phase 10. Vendor registration appeared in both Phase 2 and Phase 3. Section 16's milestone includes login while the Phase 1 prompt excludes it. | Minimal admin approval moved into Phase 3. Phase 2 is account registration and Phase 3 is business onboarding. Milestone defined as Phases 1 and 2, with a second prompt for Phase 2. |
| M10 | 1.4 | "Delivery Partner" is listed as a user group, but there is no role, portal or data model. | Clarified as an external provider integrated by API in v1. |
| M11 | 10.3 | POPIA list omitted Information Officer registration, PAIA manual, cross-border transfers and marketing consent. | Added. |
| M12 | 5.1, 5.3 | A five-project layered solution does not by itself make a modular monolith. Nothing prevents modules from reaching into each other's tables. | Module rules (own tables or schema, public interfaces, integration events) and architecture tests. |
| M13 | 5.3 | Repository shows both `infrastructure/azure` and `infrastructure/terraform`. | One `iac/` folder, one tool to be chosen. |
| M14 | 7 | API gaps: store approval, customers, categories, commissions, disputes, payouts, refunds, vendor inventory, uploads, notifications, delivery webhooks. | Endpoints added. |
| M15 | 3.5 vs 2.2 | Homepage required "recommended products" and "special offers" while recommendations and promotions are out of scope. | Defined as rule-based and sale-price based for v1. |
| M16 | 18 | Open decisions were listed without owners or deadlines, and important ones were missing (legal supplier, authentication, product matching, click and collect, IaC, region). | Table extended to 17 decisions, each with the phase it blocks. |

## 4. Minor findings

| # | Where | Change |
|---|---|---|
| m1 | 4.2 | Validated that .NET 10 is LTS (released 11 Nov 2025, supported to 14 Nov 2028). Noted that .NET 11 (Nov 2026) is STS. |
| m2 | 4.2 | "OpenAPI/Swagger" updated to ASP.NET Core's built-in OpenAPI with a documentation UI. |
| m3 | 3.5 | PostgreSQL has no Afrikaans or other South African language dictionaries. Added `simple` plus `english` configs, `pg_trgm`, weighted `tsvector`. |
| m4 | 6 | UUIDv7, `numeric(12,2)`, `timestamptz`, rounding rule. |
| m5 | 6.3 | Unique key on (product, store, variant) needs `NULLS NOT DISTINCT` because variant is nullable. `StoreId` is duplicated between products and inventory. |
| m6 | 6.5 | `OrderStatusHistory` requires exactly one of order id and vendor order id. |
| m7 | 7.9 | `DELETE product` is an archive, never a physical delete, because of order history. |
| m8 | 3.13 | Courier candidates checked: Uber Direct has a South African API; The Courier Guy has Ship Logic and TCG Connect APIs; PUDO is a locker and pickup-point network (a different delivery model); Bob Go aggregates several couriers. |
| m9 | 3.9 | Vendor VAT number, agreement acceptance, and bank details captured through the provider where possible. |
| m10 | 11 | Measurable performance targets (proposed) and RPO and RTO requirement. |
| m11 | 12 | Extra edge cases (last unit, acceptance timeout, expired quote, duplicate confirm) and Testcontainers and Playwright. |
| m12 | 15 | Copilot instructions extended with VAT, reservations, validated transitions, idempotency, Section 18 and problem details. |
| m13 | 3.11 | Vendors also sell in physical shops, so stock can be stale. Added safety buffer and a refund path for "not actually in stock". |
| m14 | 14.3 | Prototype referenced. New Appendix A shows what it demonstrates and which behaviour is a placeholder (flat R59 delivery, free over R500, click and collect, 7-day returns text and others). |

## 5. Checked and found correct (unchanged)

- Parent order and vendor order structure, with separate fulfilment, delivery and refunds per vendor order.
- Snapshots for prices, addresses and product details, and no recalculation of history from current prices.
- Stock reservation with expiry, and the cart is not a reservation.
- No internal wallet or customer-funds holding without a compliance model.
- PostgreSQL full-text search behind a discovery service, with no early search engine.
- The warning not to assume that an ordinary gateway supports marketplace split payments is correct (and C1 shows why it matters).
- The cart example arithmetic (R1,650 + R120 = R1,770) is correct.
- Roadmap ordering is sensible apart from the dependency issues above.

## 6. Facts verified and sources

| Claim | Source |
|---|---|
| PayFast splits a payment only once, between one primary and one secondary account; a buyer checks out one merchant's cart at a time; custom integration only | https://payfast.kayako.com/article/129-can-i-split-a-payment-with-numerous-accounts and https://www.cmarix.com/blog/build-marketplace-payment-solution-with-payfast-split-payments/ (third party) |
| Paystack documents splitting a payment across several subaccounts, with ZAR examples for South Africa | https://paystack.com/docs/v2/za/payments/split-payments/multi-split |
| Stitch offers collections and payouts to South African bank accounts | https://stitch.money/payouts |
| Peach Payments offers payouts in South Africa. Its marketplace and split capabilities are marketed, but eligibility, fees and settlement terms could not be confirmed from a primary source | https://www.peachpayments.com/products/payouts |
| Uber Direct operates in South Africa with an API (terms issued by Uber Eats South Africa) | https://www.uber.com/za/en/legal/uber-direct-merchant-service-terms/ |
| The Courier Guy API and PUDO locker API | https://thecourierguy.co.za/integrations and https://api-pudo.co.za/ |
| Bob Go aggregates several South African couriers | https://apps.shopify.com/bobgo |
| .NET 10 LTS, supported until 14 November 2028; .NET 11 is STS | https://dotnet.microsoft.com/platform/support/policy/dotnet-core |
| ECTA s44 gives a 7-day cooling-off right for online sales, with s42(2) exclusions; CPA s16 does not apply where ECTA s44 applies | https://www.michalsons.com/blog/consumer-protection-provisions-of-the-ect-act/2380 and https://mjkinc.co.za/compliance/consumer-protection-act/cooling-off-and-cancellation |
| ECTA s43 requires disclosure of the full price including taxes and shipping, and other trader information | https://www.shopstar.co.za/post/consumer-protection-laws |
| POPIA s55(2): Information Officers must be registered with the Regulator before taking up their duties | https://inforegulator.org.za/?p=7081 |

## 7. Not verified, and limits of this review

- Fees, onboarding rules and marketplace eligibility for any payment provider. These need direct confirmation.
- Availability of each Azure service in South Africa North.
- All legal and tax statements are design inputs, not legal advice. A South African lawyer and tax adviser must confirm them, especially who is the legal supplier and who issues tax invoices.
- Section numbers cited for ECTA, CPA and POPIA were checked against secondary sources, not the Acts themselves.
- Proposed performance targets and the money rounding rule are proposals, marked as such in v1.1.

## 8. Suggestions not added to the specification

These are reasonable but go beyond correcting the document. Say if you want any of them added.

- Bulk product and stock import (CSV) for vendors with large catalogues.
- Phone-number sign-in with one-time PIN, as an alternative to email and password.
- A customer wishlist and saved-for-later list (the website prototype already has a wishlist).
- A dedicated section for vendor fees and commission examples once the settlement model is chosen.
