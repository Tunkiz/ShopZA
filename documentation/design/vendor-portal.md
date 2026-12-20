# Vendor portal design

**Status: UI design approved 18 December 2026 (D14).** Designed in [`prototype/vendor/index.html`](../../prototype/vendor/index.html). Under [ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md) nothing here is built until the owner approves it. All people, businesses, orders and amounts in the prototype are invented.

The vendor portal is where an approved seller runs their shops. It uses the same shell as the [admin portal](admin-portal.md) (dark header, left navigation, mobile drawer) with a `VENDOR` tag, and the same colours, type and components as the [design system](design-system.md). The components it adds are in [design system section 6.9](design-system.md#69-vendor-and-customer-screen-components-proposed-pending-approval).

## 1. Screens

| Route | Screen | What it shows |
|---|---|---|
| `#/login` | Sign-in | Email and password, then a two-step code (placeholder: whether vendors need two-step sign-in is undecided) |
| `#/onboarding` | Apply to sell | Four steps: business details, documents, first store, agreement. Progress stepper, validation on every step, nothing submitted until the last step |
| `#/status` | Application status | Three states: waiting for review, rejected with the reason and "fix and apply again", approved |
| `#/dashboard` | Dashboard | Orders waiting (with countdown), orders to prepare, sales, low stock, store list |
| `#/orders`, `#/orders/:id` | Orders | List with search, status filter and countdown. Detail with items to pack, progress stepper, history, hand-over, amounts. Accept, reject (reason required), start preparing, ready for collection, collected, cancel after acceptance (reason required) |
| `#/stores`, `#/stores/:id` | Stores | Store cards with status. Edit or add: name, place, city, phone, categories, opening hours, delivery areas as chips, store collection switch |
| `#/products`, `#/products/:id` | Products | List with status (Draft, Pending approval, Approved, Rejected with reason). Create or edit with up to six photos, barcode, price, stock per store. Save draft or submit for approval |
| `#/inventory` | Stock and prices | Inline edit of price and stock, low-stock highlight, one Save |
| `#/account` | Business and documents | Verified business details and document status (read only) |

The account menu has a **Preview application as** switch (new applicant, waiting for review, rejected, approved) so every onboarding state can be reviewed.

## 2. Rules the design shows

- Reject and cancel need a written reason of at least 10 characters. The customer sees it.
- Cancelling after acceptance warns that the customer is refunded and that it is recorded against the store.
- An order not accepted in time is cancelled and refunded. The 24-hour window is an example only.
- Delivery prices are set by ShopZA and the courier, not by the vendor. The store form says so.
- Price and stock changes on an approved product go live at once. Changing name, description, category or photos sends it back for review (initial O8 policy).
- Stock can be set only for approved stores.
- Document uploads accept PDF, JPG or PNG up to 5 MB. A wrong file is rejected with a message.
- The vendor never sees the customer's full address before the courier booking (shown as city only).

## 3. Open decisions these screens depend on

| Decision | Screen affected |
|---|---|
| O1 payment model, O2 commission and payouts | Amounts box on order detail, payouts (no payout screen yet) |
| O3 agreement wording | Onboarding step 4 shows placeholder text |
| O5 delivery pricing | Store form note, delivery line on orders |
| O6 acceptance window and when money is taken | Countdown and cancel rules |
| O8 moderation of products and store changes | Initial product and edit approval policy is recorded in the [decision log](../decisions/decision-log.md). |
| O11 returns policy | No vendor returns screen yet |
| O13 store collection at launch | Collection switch on the store form |

## 4. API endpoints the screens need

Most are in specification section 7. Not yet listed there and to be added once approved: upload a vendor document, resubmit a rejected application, accept or reject an order with a reason, change stock and price in bulk, save a product draft, set store opening hours and delivery areas.

## 5. Not designed yet

Payout statements, vendor returns handling, vendor user management (more than one login per business), reports, and a notification centre for vendors.
