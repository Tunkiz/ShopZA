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

- **Password reset** gives the same answer whether or not the email has an account. A link works once and for a short time (60 minutes is an example). Changing the password signs out other devices.
- **Account** email changes only after the customer clicks a link sent to the new address. Order, payment and security emails cannot be switched off. Offers are off until chosen. Deleting an account needs the password and a tick box, and explains that order and payment records are kept as the law requires.
- **Checkout messages** sit at the top of checkout, next to what they describe, with the action to fix them. Pay is disabled until a blocking problem is fixed. They are never shown only as a short pop-up.
- **Payment** shows a waiting state while the payment partner confirms. A failed payment says no money was taken and offers retry or another method. A cancelled payment keeps the cart.
- **Cancel** is offered only before a store accepts. After acceptance the screen says why it cannot cancel and what the customer can do instead.
- **Emails** are short, one action each, no tracking pixels. They never ask for a password.
- **Errors** give a reference code the customer can quote.
- **Cookies**: the banner only informs and offers settings. Only essential cookies are used until analytics is decided.
- Loading skeletons stop animating for people who turn off motion.

## 3. Placeholders and open decisions

| Item | Decision |
|---|---|
| Terms, privacy notice, returns wording, retention periods | O3, C4, C5: written by a lawyer. The pages are marked as placeholder text |
| Delivery fees and free-delivery threshold | O5 (example figures) |
| Returns period, who pays return delivery, refund timing | O11 (examples) |
| Payment provider, methods, pending behaviour, hold time for stock | O1, C2 (examples) |
| Whether SMS notifications exist | Open (email only is shown) |
| Password minimum length and leaked-password check | To be set with the security review (example: 8) |
| Support email, phone, hours, company details in emails | To be added |
| Analytics at launch | Undecided; shown as an optional switch that is off |
