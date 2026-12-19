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
| Commissions | `/admin/commissions` | Views and changes commission rules |
| Payouts | `/admin/payouts` | Views weekly payout batches and approves one |
| Reports | `/admin/reports` | Sales, commission, sales by category and by store; CSV export |
| Settings | `/admin/settings` | Tabs: Admin users, Roles and permissions, Security, Audit log |

Added beyond the specification's route list: Product groups (the specification has the endpoints and the matching decision O12 but no route), Audit log, and Roles and permissions, all under Settings or the Marketplace group.

## 3. Rules every admin screen follows

1. **Sensitive actions need a written reason** of at least 10 characters: reject, suspend, refund, change a commission rate, approve a payout, resolve a dispute, disable an admin. The reason goes into the audit log with who did it and when.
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
| Approve payout batches | No | Yes |
| Invite, disable or change admin users | No | Yes |
| Change platform settings | No | Yes |

Money-moving and access-granting actions sit with the SuperAdministrator on the principle of least privilege. The prototype lets you switch role from the account menu to see the difference. Changing the table later needs an owner decision and a change to the prototype first.

## 5. Security notes for the build

- No default administrator and no default password. The first SuperAdministrator is created once during setup (spec Phase 2, "admin seeding with MFA"), with the password and authenticator set by that person. Invited admins choose their own password from an emailed link.
- Two-step sign-in is required for every admin. Session ends after inactivity; repeated failed sign-ins lock the account. The numbers shown in the prototype (30 minutes, 5 attempts, 15 minutes, 12 characters) are proposals for the owner to confirm.
- Every admin API call is authorised on the server by role policy. Hiding a button is not security.
- Admin endpoints get stricter rate limits and are logged.
- Content shown from vendors and customers (names, reasons, notes) is always output-encoded.

## 6. Dependencies on open decisions

| Screen | Depends on | Effect |
|---|---|---|
| Commissions | O2 settlements, O1 payment model | The rate model and how it is settled are not decided; the screen carries a visible warning. Rates are examples |
| Payouts | O1 payment model and provider | PayFast Split Payments cannot pay several vendors from one payment, so how vendors get paid is open. The screen shows how a weekly batch could look |
| Deliveries | O4 delivery providers | The prototype shows a "Sandbox courier" with tracking numbers |
| Orders and refunds | O6 vendor acceptance and payment timing, O11 returns | "Past acceptance window" assumes a 24-hour window as an example |
| Products and groups | O8 moderation, O12 product matching | Barcode matching and manual grouping as in the proposed design |
| Dashboard | none | Nine KPIs follow the specification |

## 7. Additions the API will need

The specification's admin endpoints (section 7.10) do not cover everything the prototype does. Before building, add these to the specification and [API catalogue](../api/api-catalogue.md) (or drop the screen feature):

| Prototype feature | Missing from section 7.10 |
|---|---|
| Reject a vendor document with a note | Only "verify" exists |
| Turn a category on or off, rename | Create and update exist; confirm the update covers the active flag |
| Remove a listing from a product group | Only add exists |
| Create or disable a commission rule | Only update (`PUT`) exists |
| Approve a payout batch | Only `GET payouts` exists |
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
- The known contrast issue on the approved orange ([O14](../decisions/decision-log.md)) applies to this portal too. The prototype keeps the approved colours.
- Charts have a text label for screen readers and every bar has the value in its tooltip. The reports page also lists sales by store in a table.

## 9. How to review it

1. Open the prototype and sign in with any values.
2. Dashboard: do the nine KPIs and the attention queue give the right morning overview?
3. Vendors, open "Maboneng Makers", verify the documents, approve. Then try to reject someone without a reason.
4. Orders, open `SZ-10050`, start a refund on one vendor order and see the other stay unaffected.
5. Switch to Administrator in the account menu and open Commissions and Payouts.
6. Shrink the window to phone width and open the menu.
7. Write down what is missing or wrong. Then approve, or ask for changes to the prototype first.
