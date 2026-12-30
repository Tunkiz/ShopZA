# ShopZA prototypes

Clickable prototypes that show what ShopZA looks and feels like. **The ShopZA user interface must always use the approved prototype** ([ADR-0013](../documentation/decisions/0013-prototype-is-the-ui-reference.md)): its layout, navigation, visual language, wording and flows are binding. The prototype is not the product: no server, no accounts, no real payments, and its code is not reused. Its design is rebuilt as React components and shared design tokens in `packages/` (Phase 1). A change to the UI starts as a change to the prototype, approved by the project owner. The components and styles it uses are written down in the [design system](../documentation/design/design-system.md).

| Folder | What it is |
|---|---|
| `website/` | The responsive ShopZA website prototype (main reference) |
| `admin/` | The administration portal prototype. **Approved by the owner on 18 December 2026** ([admin portal design](../documentation/design/admin-portal.md)) |
| `vendor/` | The vendor portal prototype: onboarding, stores, products, stock and order handling. **Approved by the owner on 18 December 2026** ([vendor portal design](../documentation/design/vendor-portal.md)) |
| `customer-screens/` | The remaining customer screens: password reset, account settings, notifications and emails, legal pages and cookies, checkout messages, payment states, cancel and refund, error pages. **Approved by the owner on 18 December 2026** ([customer screens design](../documentation/design/customer-screens.md)) |
| `mobile-app/` | The earlier mobile-app-style prototype, kept for the future mobile app |

Open `website/index.html` in any browser. No install, build step or internet connection is needed. Pages have their own addresses (for example `index.html#/product/2`), so the back button and bookmarks work. Cart, wishlist, orders and vendor edits are saved in the browser's local storage.

## Pages in the website prototype

| Address | What it is |
|---|---|
| `#/` | Home: hero, categories, popular products, "Compare & save", nearby shops, how it works |
| `#/search?cat=…&q=…` | Product listing with filters (category, store, price, rating), sorting and active-filter chips |
| `#/product/:id` | Product page with a store-by-store price comparison table |
| `#/stores`, `#/store/:id` | Store directory and individual store pages |
| `#/cart` and the cart drawer | One cart, grouped per store, free-delivery progress per store |
| `#/checkout` | Contact, delivery or click & collect, payment, form validation |
| `#/order/:id`, `#/orders` | Order confirmation and tracking; one parcel per store |
| `#/sell` | Vendor landing page and shop registration form |
| `#/vendor/:storeId` | Vendor dashboard: stock, prices, orders to fulfil |
| `#/wishlist`, `#/account`, `#/help` | Wishlist, account overview, help |
| `#/unavailable`, `#/vendor-unavailable` | Unavailable-page states for customer and vendor shells (approved 18 December 2026) |
| `#/register`, `#/registration-pending`, `#/verify-email`, `#/email-verified` | Customer registration and email-verification flow (approved 18 December 2026; User ID removal, password confirmation and numeric code requested by the owner; prototype creates no accounts or emails) |
| `#/register-error`, `#/register-loading`, `#/verify-email-error`, `#/verify-email-loading` | Registration and verification error and loading states (approved 18 December 2026) |
| `#/resend-verification` and its `-error`, `-throttled`, `-loading`, `-sent` variants | Resend-verification flow with a countdown (approved 19 December 2026; prototype sends no email) |
| `#/login`, `#/login-error`, `#/login-throttled`, `#/login-loading` | Customer sign-in and its states (approved 18 December 2026) |
| `#/session-preview`, `#/session-preview-error`, `#/session-preview-check-error`, `#/session-preview-loading`, `#/session-preview-signed-out` | Customer sign-out and its states (approved 18 December 2026) |

## Try this

1. Add headphones from two different stores to the cart, then check out. The order splits into two parcels.
2. Open the vendor dashboard for one of those stores (`#/vendor/B`) and click "Mark as Packed". The customer's order page shows the new status.
3. In the dashboard, change a product's price or stock. The storefront updates straight away.

## Prototype limits

Sample data only (8 stores, 16 products, emoji instead of photos). Edit the `STORES` and `PRODUCTS` arrays at the top of the `<script>` to change the content. How the prototype lines up with the specification, and which behaviours are placeholders rather than requirements, is in [Appendix A of the specification](../documentation/requirements/ShopZA-Specification-v1.2.md).

The registration and verification forms are a design preview only. Use invented values, not real credentials or verification codes. They do not call the API, store the submitted form fields, create an account, send an email or verify an email. Their success, error and loading screens illustrate states for review; they are not evidence of a real operation.

The sign-in prototype is also a design preview only. Use invented values, not real credentials. It does not call the API, store the fields or sign in; submission displays an explicitly labelled preview page. Password reset is not shown because it is not implemented.

The sign-out preview shows a header action, loading and error feedback, and a signed-out confirmation. It is not connected to an account or API. The owner approved this design on 18 December 2026.

## Admin portal prototype

Open `admin/index.html`. Any email and password continue to a two-step code screen, where any six digits work. Nothing is checked, because no accounts exist. Use "Preview permissions as" in the account menu (top right) to switch between Administrator and SuperAdministrator. Changes you make (approvals, refunds, rate changes) are kept for the browser tab only and "Reset sample data" clears them. All people, businesses, orders and amounts are invented. Screens, roles and the open questions are described in the [admin portal design](../documentation/design/admin-portal.md).

On the sign-in page, choose "Preview the invitation screens" to see the administrator enrollment (invitation link, password, authenticator app, recovery codes), approved 20 December 2026. After signing in to the prototype, open `#/unavailable` to see the admin unavailable-page state. It was approved together with the rest of the prototypes on 18 December 2026.

Settlements (replacing Payouts) and Commissions were changed for Paystack Model B and approved on 20 December 2026 (D19). Open Settlements as a SuperAdministrator and try "Hold settlements"; open Commissions to see the comparison of who pays the payment provider fee.

Approved 21 December 2026 (D27): vendor product form parcel box and "Parcel details needed" label; admin Products "Parcel" column; website checkout sign-in step, per-store delivery price states and removal of "Pay on collection".

Changed 21 December 2026, awaiting your approval (D31, D32): all four prototypes use a darker orange for buttons and orange text (the bright orange stays on the logo and the hero highlight), and the website no longer offers free delivery over R500 and shows delivery prices with cents when the quote has them.

Reviews with photos (D35, D37). The owner approved the whole reviews design, including photos, on 22 December 2026 (D35). It shows: in the website, photos on the product page with a viewer (`#/product/2`), "Write a review" on delivered order lines and the form with photo upload (`#/review/<order>/<product>`; the status page has buttons to preview Being checked, Published and Needs changes); in the admin, a **Reviews** page (approve, approve text only, reject, hide, reports); in the vendor portal, a read-only **Reviews** page with Report to ShopZA. Names, texts, photos (emoji tiles) and counts are samples; uploaded photos in the form stay in the browser and are not sent anywhere.

## Vendor portal prototype

Open `vendor/index.html`. Any email and password continue to a two-step code screen, where any six digits work. Use "Preview application as" in the account menu to see the four onboarding states: new applicant, waiting for review, rejected and approved. Choose "Create a seller account" on the sign-in page to see the registration screens (approved 20 December 2026). Try accepting or rejecting an order (a reason is required), editing stock, and adding a product. Changes stay in the browser tab only and "Reset sample data" clears them. People, businesses, orders and amounts are invented, and nothing is uploaded: chosen files are only checked for type and size. The 24-hour acceptance window, 5% commission and the vendor agreement text are placeholders for open decisions. See the [vendor portal design](../documentation/design/vendor-portal.md).

The **Payouts** pages (approved 20 December 2026, D19) are reached from the Business menu. Use "Preview payout account as" in the account menu to see not set up, being verified, verified, could not verify and change under review. On the setup form, any account number of 7 to 16 digits works; the verifying page lets you choose the result.

## Customer screens prototype

Open `customer-screens/index.html`. The first page lists every screen. Nothing is saved or sent, and legal wording is placeholder text. See the [customer screens design](../documentation/design/customer-screens.md).
