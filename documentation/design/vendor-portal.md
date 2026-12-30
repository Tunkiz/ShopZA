# Vendor portal design

**Status: UI design approved 18 December 2026 (D14).** Designed in [`prototype/vendor/index.html`](../../prototype/vendor/index.html). Under [ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md) nothing here is built until the owner approves it. All people, businesses, orders and amounts in the prototype are invented.

The vendor portal is where an approved seller runs their shops. It uses the same shell as the [admin portal](admin-portal.md) (dark header, left navigation, mobile drawer) with a `VENDOR` tag, and the same colours, type and components as the [design system](design-system.md). The components it adds are in [design system section 6.9](design-system.md#69-vendor-and-customer-screen-components-proposed-pending-approval).

## 1. Screens

| Route | Screen | What it shows |
|---|---|---|
| `#/register`, `#/register/check-email`, `#/register/verified`, `#/register/expired`, `#/register/throttled` | Create a seller account | **Approved 20 December 2026 (D17).** Name, email, cellphone, password (10 characters is an example), and a tick box confirming they own or are authorised to sell for the business and accept the terms and privacy notice. Then a "check your email" page that gives the same answer whether or not the address already has an account, an email-confirmed page that leads into the onboarding wizard, and expired-link and too-many-attempts states. The seller agreement itself is accepted later, in the application |
| `#/login` | Sign-in | Email and password, then a two-step code (placeholder: whether vendors need two-step sign-in is undecided) |
| `#/onboarding` | Apply to sell | Four steps: business details, documents, first store, agreement. Progress stepper, validation on every step, nothing submitted until the last step |
| `#/status` | Application status | Three states: waiting for review, rejected with the reason and "fix and apply again", approved |
| `#/dashboard` | Dashboard | Orders waiting (with countdown), orders to prepare, sales, low stock, store list |
| `#/orders`, `#/orders/:id` | Orders | List with search, status filter and countdown. Detail with items to pack, progress stepper, history, hand-over, amounts. Accept, reject (reason required), start preparing, ready for collection, collected, cancel after acceptance (reason required) |
| `#/stores`, `#/stores/:id` | Stores | Store cards with status. Edit or add: name, place, city, phone, categories, opening hours, delivery areas as chips, store collection switch |
| `#/products`, `#/products/:id` | Products | List with status (Draft, Pending approval, Approved, Rejected with reason). Create or edit with up to six photos, barcode, price, stock per store. Save draft or submit for approval |
| `#/inventory` | Stock and prices | Inline edit of price and stock, low-stock highlight, one Save |
| `#/account` | Business and documents | Verified business details and document status (read only) |
| `#/payouts`, `#/payouts/setup` | Payouts | **Approved 20 December 2026 (D19).** Where the vendor sets up and changes the bank account Paystack pays into, and sees what was paid. Five states: not set up, being verified, verified, could not verify (name does not match), and change under review. When verified: three figures (paid in 30 days, waiting to be paid, refunds taken back), the account (bank and last four digits only), a four-step "How you are paid" explanation, and a payout list. Selecting a payout shows its orders, commission and any refund taken back. The setup form asks for holder name, bank, account type, account number twice, a tick box confirming it is a business account, and shows the branch code for the chosen bank |

The account menu has a **Preview application as** switch (new applicant, waiting for review, rejected, approved) so every onboarding state can be reviewed, and a **Preview payout account as** switch for the five payout states.

## 2. Rules the design shows

- Creating an account and applying to sell are separate steps. An account can sign in without being approved, but it can only see the application pages until ShopZA approves it.
- Reject and cancel need a written reason of at least 10 characters. The customer sees it.
- Cancelling after acceptance warns that the customer is refunded and that it is recorded against the store.
- An order not accepted in time is cancelled and refunded. The 24-hour window is an example only.
- Delivery prices are set by ShopZA and the courier, not by the vendor. The store form says so.
- Price and stock changes on an approved product go live at once. Changing name, description, category or photos sends it back for review (D28).
- Stock can be set only for approved stores.
- Document uploads accept PDF, JPG or PNG up to 5 MB. A wrong file is rejected with a message.
- The vendor never sees the customer's full address before the courier booking (shown as city only).

- **Payout account rules (approved, D19).** A vendor's products stay hidden from customers until the payout account is verified, because every payment is split to the vendor's account at checkout. A dashboard banner, a badge on the Payouts menu item and a note on the Products page say so. Changing a bank account asks for the two-step code, puts payouts on hold and goes to ShopZA for a manual check, because bank account changes are a common fraud method. The holder name must match the registered business name; personal accounts are not accepted. Paystack holds the full account number; ShopZA stores only the bank, last four digits and Paystack's reference.
- Delivery is booked and paid by ShopZA (D16), so delivery charges are not part of a vendor's payout. Who pays Paystack's fee is not decided (O2), so no fee column is shown.

## 3. Open decisions these screens depend on

| Decision | Screen affected |
|---|---|
| D18 Paystack Model B, O2 commission and VAT, C2 Paystack answers | Amounts box on order detail, Payouts. Timings, the payout list and refund recovery are examples until Paystack confirms them |
| D26 and C4 agreement wording | Onboarding step 4 shows placeholder text |
| D23 and D32 delivery pricing | Store form note, delivery line on orders |
| D20 acceptance window (24 hours) and payment at checkout | Countdown and cancel rules |
| D28 moderation of products | Decided: all new products are reviewed; product statuses and which edits need review |
| D25 returns in the first release | No vendor returns screen yet (refunds are issued by an administrator) |
| D22 store collection is a full option | Collection switch on the store form |

## 4. API endpoints the screens need

Most are in specification section 7. Not yet listed there and to be added once approved: upload a vendor document, resubmit a rejected application, accept or reject an order with a reason, change stock and price in bulk, save a product draft, set store opening hours and delivery areas.

## 4a. Product parcel details (approved 21 December 2026, D27)

The product form has a "Parcel for delivery" box: weight packed (kg), packed length, width and height (cm), and a "Collection only" tick for items too large or fragile to send. ShopZA needs these to get a live delivery price (D23).

- Saving a draft does not need them. Submitting for approval does, unless "Collection only" is ticked. Errors say what to enter, with example limits (30 kg, 120 cm) until the delivery company confirms its own (C7).
- Changes to parcel details go live straight away, like price and stock.
- An approved product with no parcel details shows a "Parcel details needed" label on the list, and the product page and list explain that customers can collect it but not have it delivered. A "Collection only" product shows a plain "Collection only" label.
- Prototype data: most products have parcel details; "Power bank" and "HDMI cable" do not, to show the state.

## 4b. Reviews of your products (approved 22 December 2026, D35)

A read-only **Reviews** page in the Selling menu.

- Summary: average rating, number of reviews, how many have photos, and a bar for each star level.
- A list of reviews of purchases from the vendor's stores, with a product filter, customer first name and initial, "verified purchase", date, text and photos.
- A notice says vendors cannot change or remove reviews. **Report to ShopZA** opens a form with a reason and a required explanation. The review stays visible and shows "Reported to ShopZA" while an administrator looks at it.
- No replies to reviews in the first release.

## 5. Not designed yet

Downloadable payout statements, vendor returns handling, vendor user management (more than one login per business), reports, and a notification centre for vendors.
