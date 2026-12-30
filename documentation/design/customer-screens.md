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

## 2b. Customer reviews with photos (approved 22 December 2026, D35)

The owner approved the whole reviews design, including customer photos ("customers must see to believe"), on 22 December 2026 (D35). Everything below is in the website prototype. The remaining points were settled on 26 December 2026 (D37): 90 days to review after delivery (refunded lines included), no vendor replies, and the approved version stays visible while an edit is checked.

**Reading.** Open `#/product/2` for reviews and `#/product/14` for the empty state.

- **Summary.** Average rating, star display, number of reviews, and a bar for each star level with its count. Choosing a bar filters the list to that rating; choosing it again clears the filter.
- **Header link.** The rating line under the product name jumps to the reviews. Product cards show "No reviews yet" for a product without reviews.
- **List.** Newest first by default, with sort by newest, highest rated or lowest rated. Each review shows stars, a short title, the text, the first name and initial, a "Verified purchase" label, the store the customer bought from, and how long ago. Three reviews show at first, with "Show more reviews".
- **Trust line.** Every review is from a customer who bought the product through ShopZA, ShopZA checks each review before it is shown, and stores cannot change or remove reviews (specification section 3.15).
- **Empty states.** No reviews yet, and no reviews at the chosen star level.
- **Reviews belong to the product, not one store.** Reviews from every store's buyers appear together, each marked with the store it was bought from.

**Photos.**

- A "Photos from customers" strip above the list shows up to six thumbnails and a "+N" tile. A "With photos" filter shows only reviews that have photos. Each review shows its own thumbnails.
- Choosing a photo opens a viewer with Previous, Next and Close buttons, arrow keys, Escape to close, focus kept inside the viewer and returned afterwards. Each photo has a text description for screen readers.
- Limits (decided, D37): up to 4 photos per review, JPG, PNG or WebP, 5 MB each. The form tells the customer that other people's faces and personal details should not be in the photos, and that location data is removed.

**Writing a review.** Route `#/review/<order>/<product>`.

- A "Write a review" link appears on each product line of an order once its parcel is delivered. Before delivery the page says the customer can review once the item has arrived.
- The form has a star choice (required), an optional title, the text (20 to 1,000 characters, with a counter) and optional photos with previews that can be removed. Wrong file types, files over the size limit and too many photos give a clear message next to the field.
- A note says the review is shown as "Thandi M." (first name and initial) and that ShopZA checks it before it appears.
- After sending, the customer sees a status page: **Being checked**, **Published**, or **Needs changes** with the administrator's reason. The customer can edit a review (it is checked again) or delete it. One review for each product in each order.

Names, text, counts, dates and pictures are sample data. The prototype generates 18 sample reviews for each product, some with 1 to 3 photos.

**Admin and vendor sides.** See [admin portal, section 4c](admin-portal.md) and [vendor portal, section 4b](vendor-portal.md).

Not designed: vendor replies, reviews of stores or deliveries, helpful votes, and the emails that tell the customer a review was approved or rejected (wording to be added to the email designs).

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
