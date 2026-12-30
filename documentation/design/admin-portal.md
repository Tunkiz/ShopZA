# Admin portal design

**Status: the UI design is approved by the project owner (18 December 2026).** The permissions in section 4 are approved too (decision D13). The clickable prototype is [`prototype/admin/index.html`](../../prototype/admin/index.html). By [ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md), the admin portal is now built to match this prototype; any change starts as a change to the prototype, approved by the owner. Updated 18 December 2026.

Source: specification [section 8.4](../requirements/ShopZA-Specification-v1.2.md) (routes) and [section 7.10](../requirements/ShopZA-Specification-v1.2.md) (endpoints). It uses the same colours, type and components as the approved website prototype ([design system](design-system.md)); the new components are listed in [design system 6.8](design-system.md) and are approved with it.

## 1. What the prototype is and is not

- It is sample data only: invented people, businesses, orders and amounts. No real accounts, payments, documents or card details.
- Sign-in accepts any email, password and six-digit code. The real portal must check all three on the server.
- Actions work on the sample data and are kept for the browser tab only (use "Reset sample data" in the account menu to start again).
- Amounts, rates and statuses are examples. Commissions and payouts depend on open decisions (see section 6).

## 2. Screens

| Screen | Route | What the administrator does |
|---|---|---|
| Sign-in | `/admin/login` | Email and password, then a two-step code |
| Enrollment (invitation link) | `#/enroll`, `#/enroll/app`, `#/enroll/codes`, `#/enroll/done`, `#/enroll/expired` | **Approved 20 December 2026 (D17).** A new administrator opens the emailed link, enters their name and chooses a password (12 characters, not leaked, not containing their email name), scans a QR code or types a key into an authenticator app and proves it with a 6-digit code, then saves 10 one-time recovery codes and confirms they saved them. The link works once and expires (48 hours is an example). The sign-in page links to a preview of these screens |
| Dashboard | `/admin/dashboard` | Sees the nine KPIs from the specification, a "Needs attention" queue, daily sales for 14 days, orders by status, top stores, recent orders |
| Vendors | `/admin/vendors` | Searches and filters applications and accounts |
| Vendor detail | `/admin/vendors/:id` | Tabs: Overview, Documents, Stores, Orders, Activity. Verifies or rejects each document; approves, rejects or suspends the vendor |
| Stores | `/admin/stores` | Approves, rejects, suspends or reinstates stores. A store cannot go live while its vendor is not approved |
| Products | `/admin/products` | Moderates new listings; rejection needs a reason shown to the vendor |
| Categories | `/admin/categories` | Adds, renames, turns on or off. Categories are never deleted |
| Product groups | `/admin/product-groups` | Groups listings that are the same product so customers can compare. Suggests a group when the barcode matches |
| Customers | `/admin/customers` | Read-only list |
| Orders | `/admin/orders` | Searches and filters; each row opens the order |
| Order detail | `/admin/orders/:id` | Vendor orders, payment summary, customer, append-only status history; starts a refund for one vendor order; re-attempts a failed delivery |
| Payments | `/admin/payments` | Payment list and the provider notifications received (processed, duplicate ignored, failed verification) |
| Refunds | `/admin/refunds` | Lists refunds and starts a new one |
| Deliveries | `/admin/deliveries` | Tracks courier deliveries; decides on failed ones (re-attempt or refund) |
| Disputes | `/admin/disputes` | Reviews and resolves customer complaints with an outcome and a reason |
| Commissions | `/admin/commissions` | Views and changes commission rules. Also compares who pays the payment provider fee (ShopZA or the vendor) in an example, to help decision O2. **Changed and approved 20 December 2026 (D19)** |
| Settlements | `/admin/settlements` | **Approved 20 December 2026 (D19).** Replaces Payouts, because with Paystack Model B (D18) Paystack pays vendors directly and ShopZA no longer approves payout batches. Shows each approved vendor's payout account (bank and last four digits, status), the settlements Paystack made, and refunds with how each is taken back from the vendor. A SuperAdministrator can hold or release a vendor's settlements with a written reason. "Check with Paystack now" runs a reconciliation. The old `/admin/payouts` address redirects here |
| Reports | `/admin/reports` | Sales, commission, sales by category and by store; CSV export |
| Settings | `/admin/settings` | Tabs: Admin users, Roles and permissions, Security, Audit log |

Added beyond the specification's route list: Product groups (the specification has the endpoints and the matching decision D29 but no route), Audit log, and Roles and permissions, all under Settings or the Marketplace group.

The Phase 10 implementation is a bounded read-only subset of the order screens: it searches order number, vendor order number, store or exact customer ID, and filters exact persisted order/payment statuses. Detail includes item snapshots, persisted payment attempts and status history; customer data is limited to ID and delivery city. Each returned order is recorded in the administrator security-event log. Refunds and delivery retries are not implemented.

## 3. Rules every admin screen follows

1. **Sensitive actions need a written reason** of at least 10 characters: reject, suspend, refund, change a commission rate, hold or release a vendor's settlements, resolve a dispute, disable an admin. The reason goes into the audit log with who did it and when.
2. **Nothing is silent.** A disabled button says why (a note or a tooltip). A blocked action explains what to do first, for example "Every document must be verified before the vendor can be approved".
3. **History cannot be edited.** Order status history and the audit log are append-only. Categories are switched off, never deleted.
4. **Status is never typed in.** Statuses change only through named actions (approve, refund, re-attempt), matching the vendor-action rule in the specification.
5. **One vendor order at a time.** A refund or cancellation applies to one vendor order and never touches the other stores in the same customer order.
6. **Payment truth comes from the provider.** An administrator cannot mark an order as paid by hand. Pending payments are reconciled by a job. The prototype's "Simulate provider confirmation" button exists only to show the flow.
7. **Personal data on a need-to-know basis.** Customer records are read-only and every view is logged (design intent; the specification asks for audit logging of admin actions).
8. **Private documents** open through short-lived secure links, never public URLs.

## 4. Roles and permissions (approved)

The specification names two roles, Administrator and SuperAdministrator, and gives no permission list. The owner approved this table on 18 December 2026 (D13):

| What the person can do | Administrator | SuperAdministrator |
|---|---|---|
| View dashboard, orders, payments, customers, reports | Yes | Yes |
| Approve or reject vendors, stores and products; verify documents | Yes | Yes |
| Suspend vendors and stores | Yes | Yes |
| Manage categories and product groups | Yes | Yes |
| Resolve disputes, issue refunds, re-attempt deliveries | Yes | Yes |
| Read the audit log | Yes | Yes |
| Edit commission rules | No | Yes |
| Hold or release a vendor's settlements (approved, D19) | No | Yes |
| Invite, disable or change admin users | No | Yes |
| Change platform settings | No | Yes |

Money-moving and access-granting actions sit with the SuperAdministrator on the principle of least privilege. The prototype lets you switch role from the account menu to see the difference. Changing the table later needs an owner decision and a change to the prototype first.

## 4a. Parcel column on Products (approved 21 December 2026, D27)

The Products list shows each listing's weight and packed size, "Collection only", or "Missing". A banner counts approved listings with no parcel details; those can be collected in store but not delivered until the vendor adds them. Moderators do not edit parcel details; the vendor does.

## 4b. Commission screen changes still to design

The fee comparison table and the "still to be decided" warning on Commissions are out of date now that ShopZA pays the payment fee (D34). A time-limited offer (for example the early-vendor programme) needs a rule "until" date, and possibly a vendor-level rule and a minimum commission per order (O17). These come back to you as a prototype change before they are built.

## 4c. Reviews moderation (approved 22 December 2026, D35)

A **Reviews** page in the Marketplace menu, with a count of reviews waiting. Both roles can use it (no SuperAdministrator restriction proposed).

- **List.** Stars, title and the start of the text, number of photos, product and store, customer first name and initial with the order link and "verified purchase", date sent, status. Filters for Pending, Approved, Rejected, Hidden and Reported. Notices at the top count reviews waiting and published reviews that were reported.
- **Check screen.** Shows the full text, every photo, the order, and automatic checks (phone number, email or link; insulting or accusing language; copy of another review). The checks only help; the administrator decides.
- **Actions on a pending review.** Approve; **Approve text only** (leaves the photos out, reason required, for example when a photo shows another person's face); Reject (choose a category, and write a message that the customer sees; the customer can change and resend). Rejection and text-only approval need a reason of at least 10 characters.
- **Actions on a published review.** Hide from customers (reason required, the customer is not told, it can be shown again). Reports from vendors or customers are listed with the review. Hidden reviews leave the rating average.
- Every action is written to the audit log.

## 5. Security notes for the build

- No default administrator and no default password. The first SuperAdministrator is created once during setup (spec Phase 2, "admin seeding with MFA"), with the password and authenticator set by that person. Invited admins choose their own password from an emailed link.
- Two-step sign-in is required for every admin. Session ends after inactivity; repeated failed sign-ins lock the account. The numbers shown in the prototype (30 minutes, 5 attempts, 15 minutes, 12 characters) are proposals for the owner to confirm.
- Every admin API call is authorised on the server by role policy. Hiding a button is not security.
- Admin endpoints get stricter rate limits and are logged.
- Content shown from vendors and customers (names, reasons, notes) is always output-encoded.

### First SuperAdministrator (approved 20 December 2026)

There is no web page that creates the first administrator, because such a page would be open to anyone who finds it. Instead, a one-time command run on the server at setup (spec Phase 2, "admin seeding with MFA") creates the SuperAdministrator record with no password and prints a single enrollment link. The person then goes through the same enrollment screens above. The command refuses to run once a SuperAdministrator exists. Confirmed by the owner (D17); the `bootstrap-admin` command in the API already does this.

## 6. Dependencies on open decisions

| Screen | Depends on | Effect |
|---|---|---|
| Commissions | D33 and D34 decided (items only; ShopZA pays the payment fee); O17 rates, O2 VAT | The rates are not final; the screen carries a visible warning and an example that compares who pays the provider fee. Rates and the fee (2.9% plus R1) are examples, not Paystack's price list |
| Settlements | D18 Paystack Model B, C2 Paystack answers | Redesigned for Model B and approved 20 December 2026 (D19). Settlement dates, hold and refund-recovery behaviour depend on what Paystack confirms in C2 |
| Deliveries | D16 Bob Go (C7 terms), D23 live quote, D32 details | The prototype shows a "Sandbox courier" with tracking numbers |
| Orders and refunds | D20 payment timing and acceptance, D25 returns | The 24-hour acceptance window is now decided (D20) and is configuration |
| Products and groups | D28 moderation, D29 product matching | Decided: every new product is reviewed; barcode matching and manual grouping as designed |
| Dashboard | none | Nine KPIs follow the specification |

## 7. Additions the API will need

The specification's admin endpoints (section 7.10) do not cover everything the prototype does. Before building, add these to the specification and [API catalogue](../api/api-catalogue.md) (or drop the screen feature):

| Prototype feature | Missing from section 7.10 |
|---|---|
| Reject a vendor document with a note | Only "verify" exists |
| Turn a category on or off, rename | Create and update exist; confirm the update covers the active flag |
| Remove a listing from a product group | Only add exists |
| Create or disable a commission rule | Only update (`PUT`) exists |
| Hold or release a vendor's settlements, list settlements, run a reconciliation | None of these exist yet. Settlements come from Paystack and are read from our own records |
| Re-attempt a failed delivery | No admin delivery action |
| Admin invitations | No endpoint; the invitation acceptance and authenticator setup screens also need a design |
| Audit log list | No endpoint |
| Settings | No endpoints |
| Reports CSV export | Only `GET analytics` |
| Global search | No endpoint |

## 8. Accessibility and responsive behaviour

- Layout switches at 1000 px (sidebar becomes a drawer, two columns stack) and 700 px (single-column forms and details), as in the rest of the design.
- Keyboard: table rows that open a page can be reached with Tab and opened with Enter or Space; Escape closes menus and dialogs. Focus moves into a dialog when it opens.
- Colour is never the only signal: statuses carry text, the permission table uses ✓ and a dash with accessible labels.
- The known contrast issue on the approved orange ([O14, now D31](../decisions/decision-log.md)) is fixed in this portal too (D31): darker orange for buttons and orange text. Awaiting owner approval of the changed prototype.
- Charts have a text label for screen readers and every bar has the value in its tooltip. The reports page also lists sales by store in a table.

## 9. How to review it

1. Open the prototype and sign in with any values.
2. Dashboard: do the nine KPIs and the attention queue give the right morning overview?
3. Vendors, open "Maboneng Makers", verify the documents, approve. Then try to reject someone without a reason.
4. Orders, open `SZ-10050`, start a refund on one vendor order and see the other stay unaffected.
5. Switch to Administrator in the account menu and open Commissions and Settlements. Try "Hold settlements" as each role.
6. Shrink the window to phone width and open the menu.
7. Write down what is missing or wrong. Then approve, or ask for changes to the prototype first.
