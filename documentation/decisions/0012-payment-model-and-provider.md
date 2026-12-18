# ADR-0012: Marketplace payment model and provider

- **Status:** Proposed: BLOCKED until the project owner decides (needed before Phase 7; design of Phase 6 depends on it)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
A multi-vendor cart means one customer payment is owed to several vendors. Verified in December 2026: PayFast Split Payments splits a payment only once, between one primary and one secondary account, and a buyer checks out one merchant's cart at a time, so it cannot pay several vendors from one payment. Paystack documents multi-recipient splits in ZAR. Stitch and Peach Payments offer payout capabilities. Peach's marketplace and split eligibility was not confirmed from a primary source. Fees and eligibility were not verified for any provider.

| Model | How it works | Consequence |
|---|---|---|
| A. Collect, ledger, pay out | One payment into a ShopZA account; vendor shares recorded in a ledger; vendors paid out later | One payment for the customer. ShopZA holds vendor funds, which needs legal, regulatory and tax advice first |
| B. Provider-native split | Provider splits one payment across vendor sub-accounts | One payment for the customer; ShopZA does not hold vendor funds. Needs a provider that supports it in South Africa and vendor onboarding with that provider |
| C. One payment per vendor | Customer pays each store separately | Breaks "checkout once, pay once". Fallback only |

## Decision
**None yet.** What is decided is what the design must do regardless:
- Record allocations independently of how settlement happens (`Payments`, `PaymentTransactions`, `PaymentAllocations`, `Refunds`, `LedgerEntries`, `VendorPayouts`), so choosing or changing the model does not redesign orders.
- Hide the provider behind a payment abstraction. Never store card data; use the provider's hosted page; verify every webhook ([ADR-0007](0007-outbox-idempotency-and-webhooks.md)).
- Do not build a customer wallet.
- Do not choose Model A before legal, regulatory and tax advice on holding vendor funds.

## What is needed to decide
1. A shortlist of providers confirmed in writing for marketplace use in South Africa (split or payout support, vendor onboarding, refunds, webhooks, fees, settlement schedule).
2. Legal and tax advice on who is the supplier and whether holding vendor funds is regulated.
3. A business decision on commission, payout schedule and who issues tax invoices.

## Consequences of waiting
Phases 1 to 5 are unaffected. Phase 6 (checkout) can be built with the abstraction and a sandbox stub. Phase 7 cannot start.
