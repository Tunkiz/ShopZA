# Customer screens design (remaining screens)

**Status: UI design approved 18 December 2026 (D14).** The wording on legal pages, delivery fees, return rules, payment behaviour and cookie choices remains placeholder until the open decisions below are made. Designed in [`prototype/customer-screens/index.html`](../../prototype/customer-screens/index.html), built on the approved website prototype's styles. Under [ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md) nothing here is built until the owner approves it. The page opens on an index of every screen. Nothing is saved or sent.

The customer sign-in, registration and email-verification screens already exist and are approved in `prototype/website/`. This file covers what was still missing.

## 1. Screens

| Group | Screens (routes under `#/`) |
|---|---|
| Password reset | `reset`, `reset/sent`, `reset/new`, `reset/done`, `reset/expired` |
| Account | `account/profile`, `account/security`, `account/addresses`, `account/notifications`, `account/delete` |
| Notifications and email | `notifications`, `emails` (verify email, password reset, order confirmed, out for delivery, order cancelled, refund issued) |
| Legal and cookies | `legal/terms`, `legal/privacy`, `legal/returns`, `legal/contact`, `cookies` (banner and settings) |
| Checkout messages | `checkout/messages`: delivery price expired, price changed, stock changed, item no longer sold, store cannot deliver, store paused |
| Payment states | `pay/redirect`, `pay/pending`, `pay/failed`, `pay/cancelled` |
| Cancel and refund | `order/cancel`, `order/cancel-late`, `order/refund` |
| System states | `state/loading`, `state/offline`, `state/error` (with reference code), `state/404`, `state/unauthorised` |

## 2. Rules the design shows

- **Prices** on product listings and in the cart include VAT; do not show a separate VAT amount there. VAT is still calculated and stored for order records.
- **Password reset** gives the same answer whether or not the email has an account. A link works once and for a short time (60 minutes is an example). Changing the password signs out other devices.
- **Account** email changes only after the customer clicks a link sent to the new address. Order, payment and security emails cannot be switched off. Offers are off until chosen. Deleting an account needs the password and a tick box, and explains that order and payment records are kept as the law requires.
- **Checkout messages** sit at the top of checkout, next to what they describe, with the action to fix them. Pay is disabled until a blocking problem is fixed. They are never shown only as a short pop-up.
- **Payment** shows a waiting state while the payment partner confirms. A failed payment says no money was taken and offers retry or another method. A cancelled payment keeps the cart.
- **Cancel** is offered only before a store accepts. After acceptance the screen says why it cannot cancel and what the customer can do instead.
- **Emails** are short, one action each, no tracking pixels. They never ask for a password.
- **Errors** give a reference code the customer can quote.
- **Cookies**: the banner only informs and offers settings. Only essential cookies are used until analytics is decided.
- Loading skeletons stop animating for people who turn off motion.

## 2a. Website checkout changes (approved 21 December 2026, D27)

Designed in the website prototype (`#/checkout`) to match D20, D21 and D23:

- **Sign in to pay (D21).** Guests can fill in checkout, but the pay button says "Sign in to pay" until they sign in or register. The page explains that the cart stays and items from this browser are added to the account. After signing in, a message says how many items were added and links to the cart. The prototype has a "Pretend I signed in" button because real sign-in is not part of this prototype.
- **Delivery price per store (D23).** Under Home delivery each store shows its own price (exact quote, no margin and no free delivery at launch: D32). States: getting price (pay disabled), price ready (held for 15 minutes, example), and no price available for a store (pay disabled, message with "Try again" and "Choose click & collect"). The cart page shows "At checkout" instead of a delivery amount. A prototype switch lets reviewers see each state.
- **Payment (D20).** "Pay on collection" is removed. The section says the customer pays once, now, on the payment partner's page, that each store has 24 hours to accept, and that a customer is refunded for items a store cannot supply. The order confirmation repeats this. Payment methods are examples until the provider confirms (C2).

## 3. Placeholders and open decisions

| Item | Decision |
|---|---|
| Terms, privacy notice, returns wording, retention periods | D26 (working assumption), C4, C5: written by a lawyer. The pages are marked as placeholder text |
| Delivery prices | D23 live quote, D32 details (the prices in the prototype are examples) |
| Returns period, who pays return delivery, refund timing | D25, C4 (examples) |
| Payment provider, methods, pending behaviour, hold time for stock | D18, C2 (examples) |
| Whether SMS notifications exist | Open (email only is shown) |
| Password minimum length and leaked-password check | To be set with the security review (example: 8) |
| Support email, phone, hours, company details in emails | To be added |
| Analytics at launch | Undecided; shown as an optional switch that is off |
