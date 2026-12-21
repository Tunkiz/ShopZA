# ADR-0012: Marketplace payment model and provider

- **Status:** Accepted for now (decided by the project owner, 20 December 2026): Model B with Paystack, subject to written confirmation from Paystack (C2). Reopen if Paystack cannot confirm marketplace use or refund handling
- **Date:** 2026-12-18 (decision 2026-12-20)
- **Deciders:** ShopZA project owner

## Context
A multi-vendor cart means one customer payment is owed to several vendors. Verified in December 2026: PayFast Split Payments splits a payment only once, between one primary and one secondary account, and a buyer checks out one merchant's cart at a time, so it cannot pay several vendors from one payment. Paystack documents multi-recipient splits in ZAR. Stitch and Peach Payments offer payout capabilities. Peach's marketplace and split eligibility was not confirmed from a primary source. Fees and eligibility were not verified for any provider.

| Model | How it works | Consequence |
|---|---|---|
| A. Collect, ledger, pay out | One payment into a ShopZA account; vendor shares recorded in a ledger; vendors paid out later | One payment for the customer. ShopZA holds vendor funds, which needs legal, regulatory and tax advice first |
| B. Provider-native split | Provider splits one payment across vendor sub-accounts | One payment for the customer; ShopZA does not hold vendor funds. Needs a provider that supports it in South Africa and vendor onboarding with that provider |
| C. One payment per vendor | Customer pays each store separately | Breaks "checkout once, pay once". Fallback only |

## Decision
1. **Model B (provider-native split) with Paystack South Africa.** One customer payment is split across vendor subaccounts using Paystack's multi-split in ZAR. ShopZA does not hold vendor funds, so the question of regulated fund-holding (C6) does not apply to this model.
2. Each approved vendor has a Paystack subaccount. It is created through the API only after ShopZA approves the vendor and verifies the vendor's bank details. The vendor never receives ShopZA's keys.
3. Commission is ShopZA's share of each split. Who bears Paystack's fee is chosen when the split is created. ShopZA bears it at launch (D34).
4. **Refunds** are made per vendor order with Paystack's refund API, as a partial refund of that vendor order's amount, each with its own refund reference so a retry cannot refund twice. The vendor agreement must say vendors repay refunds and chargebacks, and ShopZA keeps a cash buffer to cover refunds before it recovers money from a vendor (C4, D25).
5. Whatever Paystack answers on refunds (see the questions below) is recorded here before Phase 7 starts. If Paystack cannot support per-vendor refunds on a split payment or cannot delay vendor settlement, this decision is reopened.
6. Still true regardless of provider:
   - Record allocations independently of how settlement happens (`Payments`, `PaymentTransactions`, `PaymentAllocations`, `Refunds`, `LedgerEntries`, `VendorPayouts`), so a later change of model does not redesign orders.
   - Hide the provider behind a payment abstraction. Never store card data; use the provider's hosted page; verify every webhook ([ADR-0007](0007-outbox-idempotency-and-webhooks.md)). Keys are configuration, never committed.
   - Do not build a customer wallet.

## Still to confirm with Paystack in writing (C2)
1. A shortlist of providers confirmed in writing for marketplace use in South Africa (split or payout support, vendor onboarding, refunds, webhooks, fees, settlement schedule).
2. Legal and tax advice on who is the supplier and whether holding vendor funds is regulated.
3. A business decision on commission, payout schedule and who issues tax invoices.

## Questions for Paystack
1. Is ShopZA approved as a marketplace with many vendor subaccounts, and what is the vendor onboarding and verification process?
2. On a split payment, does a refund come from the main account, the subaccount, or both? Can the split be reversed automatically?
3. Can several partial refunds be made on one transaction?
4. What happens when the vendor's share was already settled?
5. Can vendor settlement be delayed (for example until the acceptance window closes)?
6. Settlement schedule, fees and who bears them, refund timing and whether fees are refunded.
7. Are there webhooks for refund and settlement status?

## Consequences
- Phase 7 is no longer blocked by O1. It still needs the answers above and O2 (commission and VAT). The legal seller is decided as a working assumption (D26).
- Vendors must onboard with Paystack through ShopZA (bank details and verification). The vendor portal needs a payout-account screen that has not been designed yet; per [ADR-0013](0013-prototype-is-the-ui-reference.md) it starts as a prototype change.
- The admin portal screens for commissions and payouts were approved on the assumption that ShopZA approves weekly payout batches. With Model B, Paystack settles vendors directly, so these screens should show settlements and refunds instead of approving payouts. They need a prototype change before Phase 10.
- Phase 6 can use a Paystack sandbox through the payment abstraction. Pay-by-bank methods come through Paystack (Ozow, Capitec Pay).
- ShopZA carries refund cash-flow risk until it recovers money from vendors.

## Alternatives not chosen
- **Model A (collect, ledger, pay out)**, for example with Peach Payments or Stitch payouts: more control over payout timing, but ShopZA would hold vendor funds, which needs legal and tax advice first (C6, C3).
- **Model C (one payment per vendor):** breaks "checkout once, pay once".
- **PayFast Split Payments:** splits a payment only once, between one primary and one secondary account, so it cannot pay several vendors from one cart payment.
