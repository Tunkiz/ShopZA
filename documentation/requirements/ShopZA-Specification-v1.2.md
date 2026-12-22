# SHOPZA
## Product Requirements, Technical Architecture & Implementation Specification

**Document type:** Software Implementation Specification  
**Product:** ShopZA  
**Version:** 1.2 (hosting, packaging and authentication decisions recorded; see Document History)  
**Initial platform:** Responsive Web Application  
**Initial market:** Johannesburg, South Africa  
**Future expansion:** Nationwide South Africa  
**Status:** Implementation baseline (reviewed 18 December 2026)

## Document History

| Version | Date | Summary |
|---|---|---|
| 1.0 | – | Original specification. |
| 1.1 | 18 December 2026 | Reviewed for internal consistency, technical soundness and South African legal and market facts. Corrections and additions are itemised in `ShopZA-Specification-Review-Notes.md`. Marketplace payments, VAT and consumer-law requirements, missing data-model elements, API gaps and roadmap dependencies were corrected or added. Items that need a business decision are collected in Section 18. |
| 1.2 | 18 December 2026 | Recorded the first architecture decisions (see `documentation/decisions/`): three frontend applications with shared packages (ADR-0003), cookie-based sessions first (ADR-0008) and self-managed hosting on Afrihost with Docker Compose in place of Azure for now (ADR-0009). Sections 4.5 to 4.7, 5.2, 5.3, 10.2 and 18 and the Copilot instructions were made hosting-neutral accordingly. No product requirement changed. The project owner also confirmed that the UI must always use the approved prototype (Section 8, ADR-0013). |

---

# 1. Product Overview

## 1.1 What is ShopZA?

ShopZA is a multi-vendor e-commerce marketplace that connects customers with physical retail stores across South Africa.

The platform allows customers to discover products from multiple stores, compare offerings, add products from different vendors to one shopping cart and complete a single checkout.

Vendors use ShopZA to establish digital storefronts, manage products, maintain inventory and fulfil customer orders.

ShopZA operates the marketplace, coordinates payments, manages vendor relationships and integrates with third-party delivery providers.

ShopZA is not a traditional single-store e-commerce website. It is a marketplace where multiple independent retailers sell through one platform.

## 1.2 Product Vision

To become a leading digital marketplace for South African retail, making products from physical stores accessible through one convenient online shopping experience.

## 1.3 Core Value Proposition

**Discover anything. Shop different stores. Checkout once. Get it delivered.**

## 1.4 Target Users

The platform has three types of users who log in, plus external delivery partners.

| User | Description |
|---|---|
| Customer | Discovers and purchases products from multiple stores. |
| Vendor | Registers a business, manages products and fulfils orders. |
| Administrator | Manages the marketplace, vendors, customers and operations. |
| Delivery Partner | Collects and delivers vendor orders. In the initial release this is an external courier or delivery provider integrated through APIs and webhooks. Delivery partners do not log in to ShopZA and have no portal; a partner portal is a future consideration. |

## 1.5 Launch Strategy

- Launch customer-facing operations in Johannesburg.
- Allow vendors from all nine South African provinces to register.
- Expand customer delivery coverage as delivery partnerships and operations mature.
- Build the initial application as a responsive web application.
- Keep the architecture ready for future Android and iOS applications using the same backend APIs.

---

# 2. Product Scope

## 2.1 Initial Application Components

The first release consists of three main web experiences.

### A. Customer Marketplace

The customer-facing shopping experience.

Customers must be able to:
- Browse products from different stores.
- Search for products.
- Browse product categories.
- View product details.
- Compare products and prices.
- Add products from multiple vendors to one cart.
- Complete one checkout.
- Make payments.
- Track orders.
- Manage their profiles and delivery addresses.

### B. Vendor Portal

The vendor-facing management experience.

Vendors must be able to:
- Register their business.
- Submit verification documents.
- Create and manage stores.
- Upload products.
- Manage product prices.
- Manage inventory.
- Receive new orders.
- Accept or reject orders.
- Update fulfilment statuses.
- View sales and earnings.
- View payout history.

### C. Administration Portal

The internal ShopZA management experience.

Administrators must be able to:
- Review and approve vendor registrations.
- Manage vendors and stores.
- Manage customers.
- Manage product categories.
- Review marketplace products.
- Manage orders.
- Monitor payments and refunds.
- Configure marketplace commissions.
- Monitor delivery operations.
- Manage disputes.
- View operational reports and analytics.

## 2.2 Out of Scope for the Initial Release

The following should not delay the initial implementation:

- Native Android application.
- Native iOS application.
- Loyalty and rewards programmes.
- Advanced recommendation algorithms.
- AI-powered product recommendations.
- Automated dynamic pricing.
- Subscription-based vendor plans.
- Marketplace advertising platform.
- International expansion.
- Cryptocurrency payments.
- ShopZA-operated delivery fleet.

These can be introduced after the core marketplace is operational.

---

# 3. Functional Requirements

## 3.1 Customer Registration and Authentication

**Module:** Identity and Access Management

The system must support:
- Customer registration.
- Customer login.
- Logout.
- Password reset.
- Email verification.
- Profile management.
- Secure session management.

Customer profile information:

- First name.
- Last name.
- Email address.
- Phone number.
- Password credentials.
- Account status.
- Registration date.

Business rules:

1. Email addresses must be unique.
2. Passwords must be securely hashed.
3. Unverified accounts may have restricted functionality.
4. Customers must only access their own account information.
5. Account status must be checked during authentication.
6. Administrator accounts are never created through public registration. They are seeded or invited, and no default credentials may exist in any environment.
7. Multi-factor authentication is required for Administrator and SuperAdministrator accounts and recommended for vendor owners.
8. Authentication endpoints must be rate limited, and repeated failed logins must trigger throttling or temporary lockout.
9. The authentication mechanism must work for the web applications now and for native mobile applications later. Choose between secure cookie-based sessions and short-lived access tokens with refresh-token rotation in a recorded architecture decision (see Section 18) before Phase 2 begins.

## 3.2 Customer Addresses

Customers must be able to save multiple delivery addresses.

Address fields:

- Address name, such as Home or Work.
- Recipient name.
- Contact number.
- Street address.
- Suburb.
- City.
- Province.
- Postal code.
- Country.
- Latitude and longitude, where available.
- Default address indicator.

Business rules:

- A customer may have multiple addresses.
- Only one address should be the default address.
- Customers can select an address during checkout.
- Delivery availability must be validated against the selected address.
- Address changes after checkout must not alter an existing order's delivery details.

## 3.3 Product Catalogue

**Module:** Catalogue

The catalogue contains products supplied by approved vendors.

A product must belong to a specific store.

Product information:

- Product ID.
- Store ID.
- Category ID.
- Product name.
- Description.
- SKU.
- Slug (URL-friendly identifier, unique).
- Brand.
- GTIN or barcode, where available.
- Price (VAT-inclusive).
- Compare-at price, if applicable.
- Product images.
- Product status.
- Created date.
- Updated date.

Product statuses:

- Draft.
- Pending approval.
- Approved.
- Rejected.
- Archived.
- Suspended.

Business rules:

1. Only approved vendors can publish products.
2. Only active products belonging to approved stores should appear in customer search.
3. A product must have a valid price.
4. Product images must be stored using object storage, not directly in the database.
5. Product ownership must always be associated with a store.
6. Changes to catalogue information must not change historical order details.
7. Comparing the same product across stores requires a product-matching mechanism (see 3.3.1).
8. Every new listing requires administrator approval initially. Changes to product identity, category, description, brand, SKU, GTIN, VAT category or images return an approved listing to Pending approval; price, compare-at price and stock changes take effect immediately.

The initial catalogue lifecycle is Draft → Pending approval → Approved or Rejected. Only approved listings in active categories, approved stores and approved vendors are public. A vendor may correct a rejected listing and submit it again. Administrators record the reviewer, review time and rejection reason. Product images are private until the listing is approved.

### 3.3.1 Product Matching and Comparison

The product is owned by one store, so the same physical product sold by three stores exists as three store listings. Section 2.1 requires customers to compare products and prices, so the model must be able to say that these listings are the same product.

Requirements:

- A store listing may optionally belong to a **Product Group**, which represents one canonical product.
- Listings are matched by GTIN or barcode where available. Administrators can also curate groups manually.
- The initial release must not rely on fuzzy automatic matching, because wrongly grouping different products is worse than not grouping them.
- Product detail pages and search results must show the other store offers within the same Product Group, with price, availability, delivery availability and store.
- A listing without a Product Group is still fully purchasable and searchable.

## 3.4 Product Categories

ShopZA must support a hierarchical product category structure.

Example:

- Fashion
  - Men's Clothing
  - Women's Clothing
  - Shoes
  - Accessories
- Electronics
  - Phones
  - Computers
  - Audio
  - Accessories
- Home and Living
  - Furniture
  - Kitchen
  - Decor
- Beauty
  - Skincare
  - Haircare
  - Makeup
- Toys and Games
- Sports and Outdoors
- Automotive
- Other

Administrators must be able to create, update, activate and deactivate categories.

Categories should support parent-child relationships.

## 3.5 Product Discovery and Search

**Module:** Discovery

Product discovery is one of the most important parts of ShopZA.

The customer experience must be product-first, not store-first.

Customers should never be required to select a store before discovering products.

### Homepage

The homepage should include:

1. ShopZA branding.
2. Search bar.
3. Delivery location selector.
4. Product categories.
5. Featured products.
6. Popular products.
7. Recently added products.
8. Special offers (products with a sale price, based on compare-at price, until a promotions module exists).
9. Products from different stores.
10. Recommended products (simple rule-based selections only, such as same category or top rated; advanced recommendation algorithms are out of scope).

The homepage must display products from multiple vendors.

### Search

Customers must be able to search across all approved participating stores.

Search should support:

- Product name.
- Brand.
- Category.
- SKU.
- Product description.
- Store name.

Search results must display:

- Product image.
- Product name.
- Price.
- Store name.
- Store location.
- Availability.
- Promotion information, where applicable.

### Filters

Customers should be able to filter by:

- Category.
- Minimum price.
- Maximum price.
- Brand.
- Store.
- Province or city.
- Delivery availability.
- Product availability.

### Sorting

Support:

- Relevance.
- Lowest price.
- Highest price.
- Most popular.
- Recently added.

### Initial Search Implementation

Use PostgreSQL full-text search and appropriate indexes for the first release.

Keep the search implementation behind a dedicated discovery service so that a dedicated search engine can be introduced later without changing the customer-facing application contracts.

Do not introduce an expensive search infrastructure before the catalogue and search requirements justify it.

Implementation notes:

- PostgreSQL ships no Afrikaans or other South African language dictionaries. Use the `english` configuration for stemming where it helps, and the `simple` configuration for brand names, SKUs and model numbers.
- Enable the `pg_trgm` extension for typo-tolerant matching and fast partial matches on product names, brands and store names.
- Weight columns so that name and brand outrank description (`setweight`), and keep a generated `tsvector` column with a GIN index.
- Search results show each store's offer. Where listings belong to a Product Group (3.3.1), results may group them and show the lowest price with the number of stores.

### Location and Product Visibility

The initial implementation should support:

- Saved delivery address.
- Browser-based location selection where the customer grants permission.
- Manual location selection.

The platform should distinguish between:

- Products available for delivery to the selected address.
- Products available elsewhere in South Africa.
- Products with delivery availability that has not yet been confirmed.

The customer should be able to discover products nationally while clearly seeing whether a particular store can deliver to their selected address.

Delivery availability is determined from each store's configured service areas (see `StoreServiceAreas` in Section 6.2) and, at checkout, from a courier quote. A product page must never promise delivery that checkout cannot honour.

## 3.6 Shopping Cart

**Module:** Shopping

A customer must have one shopping cart that can contain products from multiple stores.

Example:

A customer adds:
- Shoes from Store A.
- A handbag from Store B.
- Headphones from Store C.

All products must be displayed in one cart.

The cart should group items by store for clarity.

Cart information:

- Cart ID.
- Customer ID.
- Cart items.
- Product ID.
- Store ID.
- Quantity.
- Unit price at the time the item was added (used to detect price changes).
- Date added.

Business rules:

1. A customer can add products from multiple stores.
2. A cart item must reference a valid product and store.
3. Product availability must be revalidated before checkout.
4. The system must detect price changes.
5. The customer must be informed when stock or prices have changed.
6. The cart must not be treated as a stock reservation.
7. Customers must be able to update quantities and remove items.
8. Guests may optionally have temporary carts, with cart merging after login.

## 3.7 Multi-Vendor Checkout

**Critical business requirement.**

ShopZA must support a single customer checkout containing products from multiple stores.

The customer should not need to pay separately for each store.

### Checkout Experience

The checkout process should:

1. Retrieve cart items.
2. Validate products.
3. Validate prices.
4. Validate stock.
5. Validate each store's delivery availability.
6. Calculate delivery charges for each store (quotes are valid for a limited time).
7. Calculate VAT and the total amount.
8. Allow the customer to confirm their delivery address.
9. Create the order in a pending-payment state and reserve stock, in a single database transaction.
10. Initiate payment.
11. Confirm payment through the payment provider.

### Parent Order and Vendor Orders

The backend must implement a parent-child order structure.

**Parent Order**

Represents the complete customer purchase.

Contains:
- Customer ID.
- Order reference.
- Total product amount.
- Total delivery amount.
- Discount amount.
- VAT included in the total.
- Total payable.
- Payment status.
- Overall order status.
- Order creation date.

**Vendor Order**

Represents the portion of the purchase belonging to one store.

Contains:
- Parent order ID.
- Vendor ID.
- Store ID.
- Vendor order reference.
- Subtotal.
- Delivery fee.
- Commission amount.
- Vendor payable amount.
- Fulfilment status.
- Delivery method (courier or store collection).
- Delivery status, read from the vendor order's delivery record rather than stored separately.

Example:

One customer checkout creates:

Order #SZ-10001

- Vendor Order #SZ-10001-A: Store A.
- Vendor Order #SZ-10001-B: Store B.
- Vendor Order #SZ-10001-C: Store C.

The customer sees one overall order, while vendors see only their own vendor orders.

### Important Rules

1. One checkout creates one parent order.
2. Each store receives a separate vendor order.
3. Each vendor order has independent fulfilment.
4. Each vendor order can have a separate delivery.
5. The parent order status is derived from its vendor orders and payment state.
6. One vendor rejecting an order must not automatically cancel other vendor orders.
7. Partial refunds must be supported.
8. Historical order information must remain unchanged if catalogue prices change.
9. Delivery fees must be calculated per vendor order.
10. The customer must be informed that deliveries may arrive separately.
11. The checkout confirmation request must carry an idempotency key, so that a retry after a timeout or double click cannot create a second order.
12. When a paid vendor order is rejected or cancelled, the customer is refunded that vendor order's items and its delivery fee. Other vendor orders are unaffected.
13. A vendor must accept or reject a vendor order within an acceptance window. If the window passes, the system cancels that vendor order and starts a refund. The length of the window is a business decision (Section 18).

## 3.8 Payments

**Module:** Payments

The system must integrate with a payment provider suitable for a multi-vendor marketplace.

Potential providers to evaluate include:
- PayFast.
- Peach Payments.
- Paystack (operates in South Africa and documents multi-recipient splits in ZAR).
- Stitch (collections and payouts API).
- Other South African payment providers with marketplace or payout capabilities.

Do not assume that a normal payment gateway supports marketplace split payments.

Before implementation, confirm:
- Marketplace merchant onboarding.
- Vendor verification requirements.
- Split settlement or controlled payout capabilities.
- Refund support.
- Webhook support.
- Transaction reconciliation.
- Fees and settlement schedules.

### Marketplace Payment Models

A multi-vendor cart means that one customer payment is owed to several vendors. This is the hardest payment requirement in ShopZA, and it constrains the choice of provider.

Verified during the review (December 2026): PayFast Split Payments splits a payment once, between exactly one primary and one secondary PayFast account. In a marketplace set-up the vendor is the primary account and the platform is the secondary account, and a buyer can only check out one merchant's cart at a time. A PayFast split therefore cannot settle a single payment to three vendors. Provider capabilities change, so confirm the current position directly with every shortlisted provider.

The implementation must support, and the business must choose between, these models:

| Model | How it works | Consequence |
|---|---|---|
| A. Collect, ledger, pay out | One payment is collected into a ShopZA merchant account. ShopZA records each vendor's share in a ledger and pays vendors out through a payout API. | Customer pays once. ShopZA holds funds between collection and payout, which needs a compliant legal and settlement structure (see below). |
| B. Provider-native multi-recipient split | The payment provider splits one payment across several vendor sub-accounts. | Customer pays once and ShopZA does not touch vendor funds. Depends on a provider that supports it for South Africa and on vendor onboarding with that provider. |
| C. One payment per vendor | The customer pays each store separately. | Breaks the "checkout once, pay once" proposition. Acceptable only as a fallback. |

The data model (`Payments`, `PaymentAllocations`, `VendorPayouts`, ledger entries) must record allocations independently of how settlement happens, so the choice of model can change without redesigning orders.

Do not select Model A until the legal, regulatory and tax position of holding vendor funds has been confirmed with qualified advisers and the payment provider.

### Payment Flow

1. Customer confirms checkout.
2. ShopZA creates a pending parent order.
3. The system creates vendor orders.
4. The payment provider processes the payment.
5. The provider sends a payment confirmation.
6. ShopZA verifies the notification.
7. The payment is marked as successful.
8. Vendor orders become eligible for fulfilment.
9. Financial allocations are recorded.
10. Vendor payouts are processed according to the agreed settlement model.

### Payment Security

- Never store raw card details.
- Use the provider's hosted payment page or tokenised fields so that ShopZA stays in the lowest PCI DSS scope.
- Support 3-D Secure authentication.
- Perform every provider-documented verification step on each notification (signature, amount and currency match, server-to-server confirmation where offered). Never rely on the browser redirect to mark an order as paid.
- Verify payment webhooks.
- Implement idempotency.
- Prevent duplicate payment processing.
- Store provider transaction references.
- Record payment attempts.
- Maintain a transaction audit trail.
- Support failed and pending payments.
- Support partial and full refunds.

Do not implement an internal customer wallet or hold customer funds without an approved legal and payment compliance model.

## 3.9 Vendor Management

**Module:** Vendors

A vendor must register before selling on ShopZA.

Vendor registration fields:

- Business name.
- Trading name.
- Business registration number, where applicable.
- VAT registration number, where applicable.
- Business type.
- Contact person.
- Email address.
- Phone number.
- Business address.
- Province.
- City.
- Supporting verification documents.
- Bank and payout details, collected securely through an appropriate process (preferably captured by the payment provider's own onboarding rather than stored by ShopZA).
- Acceptance of the vendor agreement and marketplace terms.

Vendor statuses:

- Pending.
- Under review.
- Approved.
- Rejected.
- Suspended.
- Deactivated.

Only approved vendors can publish products and receive customer orders.

### Store Management

A vendor may own multiple stores.

Store fields:

- Store name.
- Description.
- Logo.
- Store images.
- Address.
- Province.
- City.
- Contact information.
- Operating hours.
- Delivery settings (service areas, preparation time, store collection availability).
- Store status.

Store statuses:

- Draft.
- Pending approval.
- Active.
- Suspended.
- Closed.

### Vendor Staff

Support multiple users associated with a vendor account in the data model.

Possible roles:

- Owner.
- Store Manager.
- Product Manager.
- Order Manager.

The initial interface may provide basic owner access first, but the architecture should allow staff permissions to be added without redesigning vendor ownership.

## 3.10 Vendor Product Management

Vendors must be able to:

- Create products.
- Edit products.
- Upload images.
- Set prices.
- Set sale prices.
- Assign categories.
- Maintain SKUs.
- Update stock.
- Activate and deactivate products.

Product creation must include validation.

Products requiring approval must not appear publicly until approved.

## 3.11 Inventory Management

**Module:** Inventory

Inventory must be managed at store level.

Inventory fields:

- Product ID.
- Store ID.
- Physical quantity.
- Reserved quantity.
- Updated date.

Stock calculation:

Available stock = Physical stock - Reserved stock.

The implementation should support stock reservations during checkout and payment processing.

### Inventory Rules

1. Customers must not purchase unavailable stock.
2. Stock must be revalidated during checkout.
3. Stock reservation must be concurrency-safe.
4. Failed or expired payments must release reservations.
5. When payment is confirmed, the reservation is converted into a permanent deduction: physical quantity is reduced and the reservation is closed.
6. Inventory changes must be recorded.
7. Vendors must not update stock belonging to other stores.
8. Each reservation is stored as its own record with an expiry time, so that expiry and release can be processed per reservation.
9. Vendors also sell from their physical shops, so the stock figure held by ShopZA can be out of date. Support a per-store safety buffer (stock held back from online sale) and a clear path for a vendor to reject an order because the item is no longer physically available, with an automatic refund.

Use database transactions and appropriate concurrency controls to prevent overselling.

Recommended approach:

- Reserve stock with a single conditional statement, for example `UPDATE inventory_items SET reserved_quantity = reserved_quantity + @qty WHERE id = @id AND physical_quantity - reserved_quantity >= @qty`, and treat zero affected rows as "insufficient stock". Alternatively use optimistic concurrency with PostgreSQL's `xmin` as the Entity Framework Core concurrency token.
- Add database `CHECK` constraints so that `reserved_quantity >= 0` and `physical_quantity >= reserved_quantity`.
- When reserving stock for several items in one checkout, lock or update rows in a consistent order to avoid deadlocks.
- Cover concurrent purchase of the last unit with an automated integration test.

## 3.12 Order Management

### Vendor Order Lifecycle

Recommended lifecycle:

- Pending Payment.
- Awaiting Vendor Acceptance.
- Accepted.
- Preparing.
- Ready for Collection.
- Collected.
- Out for Delivery.
- Delivered.

Exception statuses:

- Payment Failed.
- Rejected.
- Cancelled.
- Refund Pending.
- Refunded.
- Delivery Failed.

Status ownership:

- The **vendor** controls fulfilment statuses up to Ready for Collection, and the hand-over to the customer when the order is collected from the store.
- The **delivery provider's events** (through the delivery record) drive Collected by courier, Out for Delivery, Delivered and Delivery Failed.
- The **system** drives Pending Payment, Payment Failed, acceptance-window cancellation and refund completion.
- "Collected" therefore means collected by the courier for delivery orders and by the customer for store collection orders. The vendor order records which delivery method applies.

Proposed transitions (to be confirmed once the Section 18 decisions are made):

| From | To | Actor |
|---|---|---|
| Pending Payment | Awaiting Vendor Acceptance | System, when payment is confirmed |
| Pending Payment | Payment Failed or Cancelled | System (failure or expiry), customer |
| Awaiting Vendor Acceptance | Accepted | Vendor |
| Awaiting Vendor Acceptance | Rejected | Vendor, reason required; then Refund Pending |
| Awaiting Vendor Acceptance | Cancelled | Customer, or system when the acceptance window passes; then Refund Pending |
| Accepted | Preparing | Vendor |
| Accepted or Preparing | Cancelled | Vendor, reason required (for example stock no longer available); then Refund Pending |
| Preparing | Ready for Collection | Vendor |
| Ready for Collection | Collected | Delivery event, or vendor for store collection |
| Collected | Out for Delivery | Delivery event |
| Out for Delivery | Delivered or Delivery Failed | Delivery event |
| Delivery Failed | Out for Delivery (re-attempt) or Refund Pending | Administrator |
| Refund Pending | Refunded | System, when the provider confirms the refund |

Parent order status (derived from payment state and vendor order statuses): Pending Payment, Processing, Partially Completed, Completed, Cancelled, and Partially Refunded or Refunded. A parent order is Completed when every vendor order is Delivered, Collected by the customer, or ended by cancellation or refund.

If a parent status column is stored for query performance, it is a projection that is updated in the same transaction as the vendor order change and is never edited directly.

The backend must control valid status transitions.

Vendors must not be able to arbitrarily set any status.

Every status change must be recorded in an order status history table.

### Customer Order Tracking

Customers should see:

- Overall order reference.
- Payment status.
- Store breakdown.
- Individual vendor order statuses.
- Delivery tracking information.
- Order history.
- Refund information, where applicable.

## 3.13 Delivery Management

**Module:** Deliveries

ShopZA will initially use third-party delivery partners.

Potential providers to investigate:

- The Courier Guy (documented API; integration through its Ship Logic / TCG Connect APIs).
- PUDO (The Courier Guy's locker and pickup-point network; suited to pickup points rather than door-to-door delivery, so evaluate it separately).
- Uber Direct (operates in South Africa and offers an API; local, on-demand delivery in covered areas).
- Bob Go (formerly uAfrica), a shipping aggregator that connects several South African couriers behind one integration.
- Other providers offering suitable South African coverage and integration capabilities.

These are candidates for evaluation, not confirmed integrations.

Delivery fees are shown to the customer at checkout from a quote that expires. The implementation must therefore store the quote (see `DeliveryQuotes`), define what happens when the booking cost differs from the fee the customer paid, and define who bears that difference. A flat-rate or zone-based fee table is an acceptable first implementation behind the same abstraction.

Create an abstraction:

`IDeliveryProvider`

Suggested operations:

- GetQuote.
- CreateBooking.
- GetTracking.
- CancelBooking.

Each vendor order must have its own delivery record.

Delivery information:

- Vendor order ID.
- Provider ID.
- Collection address.
- Delivery address.
- Delivery fee.
- Tracking reference.
- Delivery status.
- Estimated delivery information.
- Booking date.

Delivery statuses:

- Pending.
- Quoted.
- Booked.
- Driver Assigned.
- Collected.
- In Transit.
- Delivered.
- Failed.
- Cancelled.

Store collection should be considered as a fallback option where delivery is unavailable.

## 3.14 Notifications

**Module:** Notifications

The system should support:

- Email notifications.
- In-app notifications.
- Browser push notifications, where supported.

Customer notifications:

- Registration confirmation.
- Order confirmation.
- Payment confirmation.
- Vendor acceptance.
- Order preparation.
- Dispatch.
- Delivery updates.
- Refund updates.

Vendor notifications:

- Registration status.
- New order.
- Order cancellation.
- Payment or payout updates.
- Product approval or rejection.

Admin notifications:

- New vendor registration.
- Vendor verification requests.
- Disputes.
- Failed payments.
- Delivery exceptions.

Notifications should be processed asynchronously, using a transactional outbox so that no event is lost between a database commit and message dispatch. Email must be sent from an authenticated domain (SPF, DKIM and DMARC configured).

## 3.15 Reviews and Ratings

Plan for product and store reviews.

Initial implementation may defer public reviews until the core purchase experience is stable.

Rules:

- Only verified customers should be allowed to review purchased products.
- A review should be linked to a product and customer.
- Reviews must be moderated.
- Vendors must not modify customer reviews.

---

# 4. Technology Stack

The following is the recommended initial stack.

## 4.1 Frontend

**React + TypeScript**

Recommended technologies:

- React.
- TypeScript.
- Vite.
- React Router.
- TanStack Query.
- React Hook Form.
- Zod.
- Tailwind CSS.
- A consistent component library or custom design system.

Responsibilities:

- Customer marketplace.
- Vendor portal.
- Admin portal.
- API communication.
- Form validation.
- State management.
- Responsive layouts.

Use reusable components and separate the customer, vendor and administration feature areas.

Packaging decision: the repository structure in Section 5.3 shows three separate frontend applications (customer, vendor, admin). Keep them separate, because they have different users, security profiles and release cadences, and the admin application can later be restricted by network or identity. Put shared UI components, API client and types in shared workspace packages, and serve all three under one domain through path prefixes (`/vendor`, `/admin`) behind the hosting layer. If the team prefers a single frontend project with three lazy-loaded route areas to start with, record that as an architecture decision; the route structure in Section 8 supports both.

Decision (ADR-0003, December 2026): three applications with shared packages.

## 4.2 Backend

**ASP.NET Core Web API with .NET 10 LTS**

.NET 10 was released on 11 November 2025 as a Long Term Support release and is supported until 14 November 2028 (Microsoft .NET support policy, checked December 2026). .NET 11, released in November 2026, is a Standard Term Support release. Stay on the LTS release.

Recommended technologies:

- ASP.NET Core.
- C#.
- Entity Framework Core.
- FluentValidation.
- ASP.NET Core Identity or a suitable external identity provider.
- OpenAPI, using ASP.NET Core's built-in OpenAPI document generation, with an interactive documentation UI (Swagger UI or Scalar) enabled outside production.
- Structured logging.

The backend should follow a modular monolith architecture.

## 4.3 Database

**PostgreSQL**

Use PostgreSQL as the primary relational database.

Responsibilities:

- Users.
- Vendors.
- Stores.
- Products.
- Categories.
- Inventory.
- Carts.
- Orders.
- Payments.
- Deliveries.
- Notifications.
- Audit records.

Use Entity Framework Core migrations to manage schema changes.

## 4.4 Caching

Use Redis when needed for:

- Frequently accessed catalogue information.
- Session or distributed cache scenarios.
- Rate limiting.
- Temporary checkout information.
- Search result caching.

Avoid caching data that must always reflect current stock or payment state without a suitable invalidation strategy.

## 4.5 File Storage

Store files behind a storage abstraction (`IFileStorage`) so that the hosting platform can change without touching business code. The first implementation writes to a dedicated volume on the application server; an S3-compatible object store (for example MinIO, or a managed object store from a provider) is the planned second implementation. Do not depend on a cloud-vendor SDK in domain or application code.

Use storage for:

- Product images.
- Store logos.
- Store images.
- Vendor verification documents.

Sensitive documents (vendor verification documents) are stored outside any publicly served path and are only reachable through authorised API endpoints or short-lived signed links. Public images are served by the web server or a CDN from a separate path.

Uploads go through the API, which authenticates the user, enforces size limits, and validates file type and content on the server before an image becomes public. Scan vendor documents for malware. Direct-to-storage upload through short-lived upload URLs is used once an S3-compatible store is in place.

Region: keep data and compute in South Africa (see ADR-0009). See the POPIA notes on cross-border transfers in Section 10.3.

## 4.6 Background Processing

Use a background job or messaging mechanism for:

- Email delivery.
- Notifications.
- Payment reconciliation.
- Delivery status updates.
- Vendor payout processing.
- Order expiry.
- Inventory reservation expiry.

A message broker (for example RabbitMQ) can be introduced when asynchronous messaging and operational scale justify it.

For the first release, a transactional outbox table combined with a background worker (hosted services, or a job library such as Hangfire with PostgreSQL storage) is sufficient and avoids an extra managed service. Every job must be idempotent.

## 4.7 Hosting and Infrastructure

Decision (ADR-0009): host on Afrihost, on self-managed Linux servers, running the system as Docker containers described by Docker Compose. This replaces the earlier Azure assumption for now.

Consequences the architecture must respect:

- Everything runs in containers, so the platform stays portable and can move to another provider later by changing configuration, not code.
- Afrihost's product pages describe self-managed servers (cloud, dedicated and rack hosting). No managed PostgreSQL, object storage, message queue, secrets service or monitoring service was found on them, so ShopZA runs and secures these itself: PostgreSQL, a reverse proxy with TLS, backups, log shipping, monitoring and secrets handling.
- Server provisioning and deployment are scripted and kept in `infrastructure/` (Docker Compose files, Ansible playbooks, deployment scripts run from the CI pipeline). Bicep and Terraform are not used for Afrihost.
- A single server is a single point of failure. The 99.9% availability target (Section 11.3) cannot be promised on one server; this is accepted for the prototype and early launch and must be revisited before the production launch decision (Phase 11).
- Backups must be copied off the primary server and, preferably, to a second provider, and a restore must be tested.

The architecture must remain deployable in development environments (`docker compose up`) without any provider-specific services.

---

# 5. Solution Architecture

## 5.1 Architecture Style

Use a **Modular Monolith**.

Do not start with microservices.

The initial application should be deployed as one backend application, with clear internal module boundaries.

Benefits:

- Simpler deployment.
- Easier debugging.
- Lower infrastructure cost.
- Easier transactional consistency.
- Clear separation of business responsibilities.
- Ability to extract modules into services later.

Rules that keep a modular monolith modular:

- Each module owns its tables, preferably in its own PostgreSQL schema, and no other module reads or writes them directly.
- Modules talk to each other through public interfaces and integration events (through the outbox), not through shared entities or cross-module joins.
- Module boundaries are enforced by architecture tests in `ShopZa.ArchitectureTests`.
- A module contains its own domain, application and infrastructure code. Within each layered project, group code by module (for example `Catalogue/`, `Orders/`) so that a module can be found and later extracted as a unit.

## 5.2 High-Level Architecture

Customer Web Application  
Vendor Portal  
Admin Portal  

All communicate with:

ShopZA API

The API contains the following modules:

1. Identity.
2. Customers.
3. Vendors.
4. Stores.
5. Catalogue.
6. Discovery.
7. Inventory.
8. Shopping.
9. Orders.
10. Payments.
11. Deliveries.
12. Notifications.
13. Finance.
14. Reviews.
15. Administration.

External integrations:

- Payment Provider.
- Delivery Providers.
- Email Provider.
- File storage (behind `IFileStorage`).

## 5.3 Suggested Repository Structure

Use a monorepo.

```text
shopza/
│
├── apps/
│   ├── web/
│   │   ├── customer/
│   │   ├── vendor/
│   │   └── admin/
│   │
│   └── backend/
│       ├── ShopZa.Api/
│       ├── ShopZa.Application/
│       ├── ShopZa.Domain/
│       ├── ShopZa.Infrastructure/
│       └── ShopZa.Contracts/
│
├── packages/           (shared UI components, typed API client, shared types)
│
├── prototype/          (the approved clickable ShopZA prototype: website and mobile-style)
│
├── tests/
│   ├── ShopZa.UnitTests/
│   ├── ShopZa.IntegrationTests/
│   └── ShopZa.ArchitectureTests/
│
├── infrastructure/
│   ├── docker/
│   └── iac/            (Ansible playbooks and server provisioning scripts)
│
├── documentation/
│   ├── requirements/
│   ├── architecture/
│   ├── database/
│   ├── api/
│   └── decisions/
│
├── scripts/
│
├── .github/
│   └── workflows/
│
├── docker-compose.yml
├── README.md
└── .gitignore
```

Frontend applications should have their own package configuration and shared UI/types can be extracted into shared packages as the application grows.

Backend projects should have clear dependency direction:

- Domain must not depend on other application layers.
- Application depends on Domain.
- Infrastructure implements interfaces defined by Application or Domain.
- API is the composition and HTTP presentation layer.

Avoid circular dependencies.

---

# 6. Database Design

Use UUID identifiers for primary keys. Prefer time-ordered UUIDs (UUIDv7, `Guid.CreateVersion7()` in .NET 9 and later) for better index locality.

Use `numeric(12,2)` for monetary amounts, with a currency column on every table that holds money, and `timestamptz` (UTC) for all timestamps.

Money rules (proposed): customer-facing prices are VAT-inclusive; round each line amount to two decimal places using round-half-away-from-zero; totals are the sum of rounded line amounts; VAT is calculated from the VAT-inclusive amount and stored per line.

Store money in ZAR for the initial release, but keep currency explicit in the model to support future expansion.

## 6.1 Identity Tables

### Users

- Id
- FirstName
- LastName
- Email
- PhoneNumber
- PasswordHash or external identity reference
- Status
- EmailVerified
- CreatedAt
- UpdatedAt

### Roles

- Id
- Name

### UserRoles

- UserId
- RoleId

### AdminInvitations

- Id
- Email
- NormalizedEmail
- Role
- InvitedBy
- TargetUserId, nullable
- Reason
- TokenHash
- CreatedAt
- ExpiresAt
- RevokedAt, nullable
- AcceptedAt, nullable
- EnrollingUserId, nullable
- IsMfaRecovery

Invitation and MFA recovery tokens are random, single-use, stored only as hashes, and expire within the configured maximum lifetime. The invitation email contains the protected token only in the URL fragment. New administrator roles are granted only after password selection and authenticator verification. Recovery requests are initiated by another SuperAdministrator, are audited with a reason, invalidate active sessions, and temporarily disable admin access until the target verifies a new authenticator.

### AdminMfaRecoveryCodes

- UserId
- CodeHash

Recovery codes are random, single-use, stored only as hashes, and shown once after enrollment or initial administrator setup.

### CustomerAddresses

- Id
- CustomerId
- Name
- RecipientName
- PhoneNumber
- AddressLine1
- AddressLine2
- Suburb
- City
- Province
- PostalCode
- Country
- Latitude
- Longitude
- IsDefault
- CreatedAt

## 6.2 Vendor Tables

### Vendors

- Id
- BusinessName
- TradingName
- RegistrationNumber
- VatNumber, nullable
- AgreementAcceptedAt
- BusinessType
- ContactPerson
- Email
- PhoneNumber
- BusinessAddress
- City
- Province
- Status
- VerificationStatus
- AgreementVersion
- AgreementAcceptedAt
- SubmittedAt
- ReviewedBy
- ReviewedAt
- ReviewReason
- CreatedAt
- UpdatedAt

### VendorUsers

- Id
- VendorId
- UserId
- Role
- Status

### VendorDocuments

- Id
- VendorId
- DocumentType
- StorageReference
- FileName
- ContentType
- SizeBytes
- VerificationStatus
- SubmittedAt
- ReviewedBy
- ReviewedAt
- ReviewNote

### Stores

- Id
- VendorId
- Name
- Slug
- Address
- City
- Province
- PostalCode
- PhoneNumber
- MainCategory
- CollectionEnabled
- OperatingHours
- Status
- ReviewedBy
- ReviewedAt
- ReviewReason
- CreatedAt
- UpdatedAt

### StoreServiceAreas

Defines where a store can deliver. The customer-facing "can this store deliver to me?" check reads this table.

- Id
- StoreId
- AreaType (Province, City, Suburb, PostalCode, RadiusKm)
- AreaValue
- DeliveryFeeOverride, nullable
- IsActive

## 6.3 Catalogue Tables

### Categories

- Id
- ParentCategoryId
- Name
- Description
- Slug
- IsActive
- DisplayOrder

### Products

A product is one store's listing. Slug is unique. Price is VAT-inclusive.

- Id
- StoreId
- CategoryId
- ProductGroupId, nullable
- Name
- Slug
- Description
- SKU
- Gtin, nullable
- Brand
- Price
- CompareAtPrice
- VatCategory (Standard, ZeroRated, Exempt)
- Status
- ReviewReason, nullable
- ReviewedBy, nullable
- ReviewedAt, nullable
- CreatedAt
- UpdatedAt

### ProductGroups

Represents one canonical product so that listings from different stores can be compared (see 3.3.1).

- Id
- Name
- Gtin, nullable
- CategoryId
- CreatedAt

### ProductImages

- Id
- ProductId
- StorageReference
- ContentType
- DisplayOrder
- IsPrimary

Image bytes are stored outside the public web root. Accept JPEG, PNG and WebP files up to 5 MB, with at most six images per product. Public access is allowed only for products that pass the publication visibility rules in Section 3.3.

### ProductVariants

Introduce variants where products require different sizes, colours or other selectable attributes.

- Id
- ProductId
- SKU
- Name
- Attributes
- PriceOverride
- IsActive

### InventoryItems

- Id
- ProductId
- StoreId
- VariantId, nullable
- PhysicalQuantity
- ReservedQuantity
- UpdatedAt

Integrity rules: unique on (ProductId, StoreId, VariantId) and, because VariantId is nullable, declare the index `NULLS NOT DISTINCT` (PostgreSQL 15 and later) or use a partial index. `StoreId` duplicates `Products.StoreId`; either derive it from the product or enforce consistency with a composite foreign key. Add `CHECK (PhysicalQuantity >= 0 AND ReservedQuantity >= 0 AND PhysicalQuantity >= ReservedQuantity)`.

### StockReservations

- Id
- InventoryItemId
- CheckoutSessionId
- OrderId, nullable
- Quantity
- Status (Active, Converted, Released, Expired)
- ExpiresAt
- CreatedAt

### StockMovements

- Id
- InventoryItemId
- MovementType
- Quantity
- Reference
- CreatedAt
- CreatedBy

## 6.4 Shopping Tables

### Carts

- Id
- CustomerId (nullable only if guest carts are enabled)
- GuestToken, nullable (guest carts only)
- Status
- CreatedAt
- UpdatedAt

### CartItems

- Id
- CartId
- ProductId
- StoreId
- VariantId
- Quantity
- UnitPriceAtAddition
- AddedAt

### CheckoutSessions

Holds the validated quote between "quote" and "confirm", and links stock reservations to a checkout.

- Id
- CustomerId
- CartSnapshot (jsonb)
- DeliveryAddressSnapshot
- QuoteTotals (jsonb)
- IdempotencyKey
- Status (Quoted, Confirmed, Expired, Cancelled)
- QuoteExpiresAt
- CreatedAt

## 6.5 Order Tables

### Orders

This is the parent customer order.

- Id
- OrderNumber
- CustomerId
- DeliveryAddressSnapshot
- Subtotal
- DeliveryTotal
- DiscountTotal
- VatTotal (included in GrandTotal)
- GrandTotal
- Currency
- PaymentStatus
- OrderStatus
- CreatedAt
- UpdatedAt

### VendorOrders

- Id
- OrderId
- VendorId
- StoreId
- VendorOrderNumber
- Subtotal
- DeliveryFee
- CommissionAmount
- VendorPayableAmount
- DeliveryMethod (Courier, StoreCollection)
- AcceptanceDeadline
- Status
- CreatedAt
- UpdatedAt

### OrderItems

- Id
- VendorOrderId
- ProductId
- ProductNameSnapshot
- SKUSnapshot
- UnitPrice
- Quantity
- LineTotal
- VatRate
- VatAmount
- VariantSnapshot

> `CommissionAmount` and `VendorPayableAmount` on a vendor order are a snapshot of the terms that applied when the order was placed. The authoritative financial record is kept in the payment allocation and ledger tables (Section 9.7).

### OrderStatusHistory

- Id
- OrderId, nullable
- VendorOrderId, nullable (exactly one of OrderId and VendorOrderId must be set; enforce with a CHECK constraint)
- PreviousStatus
- NewStatus
- ChangedBy
- Reason
- CreatedAt

## 6.6 Payment Tables

### Payments

- Id
- OrderId
- Provider
- ProviderTransactionReference
- Amount
- Currency
- Status
- IdempotencyKey
- CreatedAt
- UpdatedAt

### PaymentTransactions

- Id
- PaymentId
- TransactionReference
- TransactionType
- Amount
- Status
- ProviderResponseReference
- CreatedAt

### PaymentAllocations

- Id
- PaymentId
- VendorOrderId
- GrossAmount
- DeliveryAmount
- CommissionAmount
- FeesAmount
- NetAmount
- Status

### Refunds

- Id
- PaymentId
- VendorOrderId, nullable
- OrderItemId, nullable (item-level refunds)
- Amount
- Reason
- ProviderReference
- Status
- CreatedAt

## 6.7 Delivery Tables

### DeliveryProviders

- Id
- Name
- Code
- IsActive
- ConfigurationReference

### DeliveryQuotes

- Id
- CheckoutSessionId
- StoreId
- DeliveryProviderId
- Amount
- ProviderQuoteReference
- ExpiresAt

### Deliveries

- Id
- VendorOrderId
- DeliveryProviderId
- TrackingReference
- CollectionAddressSnapshot
- DeliveryAddressSnapshot
- DeliveryFee
- Status
- EstimatedDeliveryAt
- CreatedAt
- UpdatedAt

### DeliveryEvents

- Id
- DeliveryId
- Status
- Description
- ProviderEventReference
- OccurredAt

## 6.8 Additional Tables

Plan for:

- Notifications.
- DeviceTokens.
- ProductReviews.
- StoreReviews.
- Promotions.
- Discounts.
- AuditLogs.
- VendorPayouts.
- LedgerEntries (append-only financial ledger).
- CommissionRules.
- WebhookEvents.
- OutboxMessages.

Implement these according to feature priority. Do not create unused complexity merely to populate the database.

Two exceptions are not optional deferrals: `WebhookEvents` and `OutboxMessages` are required as soon as payments and notifications are built (Phases 6 and 7), and an append-only `LedgerEntries` table is recommended for financial history (Section 9.7).

### WebhookEvents

- Id
- Provider
- ProviderEventId, nullable
- PayloadHash
- EventType
- Status (Received, Processed, Failed)
- ReceivedAt
- ProcessedAt, nullable

Unique on (Provider, ProviderEventId) where the provider supplies an event id, and on (Provider, PayloadHash) where it does not.

### OutboxMessages

- Id
- Type
- Payload (jsonb)
- CreatedAt
- ProcessedAt, nullable
- Attempts

---

# 7. API Design

Use REST APIs under:

`/api/v1`

Use consistent response structures, validation and error handling.

Conventions:

- Errors use the RFC 9457 `application/problem+json` format (ASP.NET Core `ProblemDetails`), with a stable machine-readable error code and a correlation id.
- List endpoints are paginated and accept sorting and filter parameters. Define one pagination envelope and use it everywhere.
- Unsafe operations that must not be repeated (`checkout/confirm`, `payments/initiate`, refunds) require an `Idempotency-Key` header.
- Money is returned as a decimal amount together with a currency code. Timestamps are ISO 8601 in UTC.
- Endpoints never return database entities, internal identifiers of other tenants, or sensitive fields.

## 7.1 Authentication

```text
POST   /api/v1/auth/register
POST   /api/v1/auth/login
POST   /api/v1/auth/logout
POST   /api/v1/auth/logout-everywhere          (Customer; CSRF required; invalidates all customer sessions)
GET    /api/v1/auth/sessions                   (Customer; lists own active customer sessions)
POST   /api/v1/auth/sessions/{id}/revoke       (Customer; CSRF required; revokes another own customer session)
POST   /api/v1/auth/forgot-password
POST   /api/v1/auth/change-password             (Customer; CSRF and current password required)
POST   /api/v1/auth/reset-password
POST   /api/v1/auth/verify-email
POST   /api/v1/auth/resend-verification  (CSRF required; generic 202 response and 60-second per-address cooldown (`Retry-After`); 429 when throttled)
POST   /api/v1/auth/refresh
GET    /api/v1/auth/me
GET    /api/v1/vendors/auth/antiforgery        (Public; CSRF token for vendor authentication)
POST   /api/v1/vendors/auth/login              (Public; CSRF required; password-only mode must be explicitly enabled)
POST   /api/v1/vendors/auth/mfa/verify         (Public; CSRF and password challenge required)
GET    /api/v1/vendors/auth/mfa                (Vendor or VendorStaff; enrollment status)
POST   /api/v1/vendors/auth/mfa/enrollment     (Vendor or VendorStaff; CSRF and current password required)
POST   /api/v1/vendors/auth/mfa/enrollment/confirm (Vendor or VendorStaff; CSRF and authenticator code required)
POST   /api/v1/vendors/auth/forgot-password    (Public; CSRF required; vendor recovery must be explicitly enabled)
POST   /api/v1/vendors/auth/reset-password     (Public; CSRF required; vendor recovery must be explicitly enabled)
GET    /api/v1/vendors/auth/session            (Vendor or VendorStaff; dedicated vendor session)
POST   /api/v1/vendors/auth/logout             (Vendor or VendorStaff; CSRF required)
GET    /api/v1/vendors/registration/options   (Public; configured legal text and policy versions)
POST   /api/v1/vendors/registration           (Public; CSRF and configured legal acceptance required)
POST   /api/v1/vendors/registration/resend    (Public; CSRF required; generic response)
POST   /api/v1/vendors/registration/verify    (Public; CSRF and confirmation token required)
```

## 7.2 Customer

```text
GET    /api/v1/customers/profile
PUT    /api/v1/customers/profile
GET    /api/v1/customers/addresses
POST   /api/v1/customers/addresses
PUT    /api/v1/customers/addresses/{id}
DELETE /api/v1/customers/addresses/{id}
```

## 7.3 Catalogue

```text
GET    /api/v1/categories
GET    /api/v1/products?categoryId={id}&search={query}
GET    /api/v1/products/{productId}
GET    /api/v1/products/{productId}/offers
GET    /api/v1/products/{productId}/images/{imageId}
```

Public product listings and images include only approved products from approved stores and vendors in active categories. Category lists expose active categories only. This initial catalogue browse/search endpoint supports category and text filtering; ranking, pagination and location-aware discovery remain in the Discovery phase.

## 7.4 Discovery

```text
GET /api/v1/discovery/home?city={city}&province={province}
GET /api/v1/discovery/products?search={query}&categoryId={id}&brand={brand}&storeId={id}
    &storeCity={city}&storeProvince={province}&minPrice={amount}&maxPrice={amount}
    &inStockOnly={boolean}&deliverableOnly={boolean}&deliveryCity={city}&deliveryProvince={province}
    &productGroupId={id}&dealsOnly={boolean}&sort={sort}&page={number}&pageSize={number}
GET /api/v1/discovery/stores?search={query}&city={city}&province={province}&page={number}&pageSize={number}
GET /api/v1/discovery/stores/{slug}
GET /api/v1/discovery/filters
```

Search covers product name, brand, category, SKU, description and store name. It supports pagination, sorting by relevance, price, recent addition and cross-store comparisons, plus category, brand, store, city, province, price, stock and delivery-coverage filters. Store search and public store pages are also available through Discovery.

Delivery filters require a manually selected city and province and match configured active province or city service areas only. Suburb-only, postal-code-only, and radius-only coverage cannot be resolved from that selection and is reported as unconfirmed, never deliverable. Discovery remains available without location. The current "popular" rank is a cross-store offer-count proxy until the platform has order activity to measure shopper popularity.

The initial `/products` endpoint remains a bounded catalogue browse/filter view. Ranked search, location-aware browsing and recommendation endpoints belong to `/discovery`.

## 7.5 Shopping Cart

```text
GET    /api/v1/cart
POST   /api/v1/cart/items
PUT    /api/v1/cart/items/{id}
DELETE /api/v1/cart/items/{id}
DELETE /api/v1/cart
POST   /api/v1/cart/merge        (only if guest carts are enabled)
```

## 7.6 Checkout

```text
POST /api/v1/checkout/validate
POST /api/v1/checkout/quote
POST /api/v1/checkout/confirm
GET  /api/v1/checkout/{id}
```

Checkout must revalidate all products, prices, inventory and delivery options before creating the order.

`POST /checkout/confirm` requires an `Idempotency-Key`. It creates the parent order and vendor orders, reserves stock, and returns what the client needs to start payment. Repeating the same request returns the same result.

## 7.7 Orders

```text
GET  /api/v1/orders
GET  /api/v1/orders/{id}
GET  /api/v1/orders/{id}/vendor-orders
GET  /api/v1/orders/{id}/tracking
POST /api/v1/orders/{id}/cancel
```

Cancellation applies only to vendor orders that have not yet been accepted by the vendor. After acceptance, changes go through the returns and refund policy (Section 18).

## 7.8 Payments

```text
POST /api/v1/payments/initiate
GET  /api/v1/payments/{id}
POST /api/v1/payments/webhooks/{provider}
POST /api/v1/deliveries/webhooks/{provider}
GET  /api/v1/notifications
POST /api/v1/notifications/{id}/read
```

Webhook endpoints must verify provider signatures and protect against duplicate events.

## 7.9 Vendor

```text
POST   /api/v1/vendors/register
GET    /api/v1/vendors/me
PUT    /api/v1/vendors/me
POST   /api/v1/vendors/me/submit                  (accepts the configured vendor-agreement version)
GET    /api/v1/vendors/me/agreement
POST   /api/v1/vendors/me/documents               (PDF/JPG/PNG, private storage, maximum 5 MB)
GET    /api/v1/vendors/me/documents/{documentId}   (owner only)
GET    /api/v1/vendors/me/stores
POST   /api/v1/vendors/me/stores
PUT    /api/v1/vendors/me/stores/{id}
GET    /api/v1/vendors/me/products
POST   /api/v1/vendors/me/products
PUT    /api/v1/vendors/me/products/{id}
DELETE /api/v1/vendors/me/products/{id}          (archives the product; products with order history are never physically deleted)
POST   /api/v1/vendors/me/products/{id}/submit   (submits a complete draft for approval)
POST   /api/v1/vendors/me/products/{id}/images   (JPEG/PNG/WebP, up to 5 MB; maximum six images)
GET    /api/v1/vendors/me/products/{id}/images/{imageId} (private image access for the owning vendor)
GET    /api/v1/vendors/me/inventory
PUT    /api/v1/vendors/me/inventory/{id}         (stock and price; stock change reason required; stock changes are recorded)
GET    /api/v1/vendors/me/orders
GET    /api/v1/vendors/me/orders/{id}
POST   /api/v1/vendors/me/orders/{id}/accept
POST   /api/v1/vendors/me/orders/{id}/reject
POST   /api/v1/vendors/me/orders/{id}/start-preparing
POST   /api/v1/vendors/me/orders/{id}/mark-ready
POST   /api/v1/vendors/me/orders/{id}/confirm-collected   (store collection hand-over only)
POST   /api/v1/vendors/me/orders/{id}/cancel              (reason required)
GET    /api/v1/vendors/me/earnings
GET    /api/v1/vendors/me/payouts
```

Applicants may sign in with the `VendorApplicant` role to manage only their own application. Approval replaces that role with `Vendor`; only approved vendors may manage active stores. Document content is stored outside the public web root, served only to the owner or an administrator, and is never exposed through a public URL. The application cannot be submitted until the required documents, first store and delivery area are present and the configured agreement version is accepted.

Vendors never send a free-form status. Each action endpoint maps to exactly one transition, which the backend validates against the lifecycle in Section 3.12 and records in the status history.

## 7.10 Administration

```text
GET  /api/v1/admin/users                         (Administrator or SuperAdministrator; paginated)
POST /api/v1/admin/users/invitations             (SuperAdministrator; CSRF and audit reason required)
POST /api/v1/admin/users/{id}/mfa-recovery       (SuperAdministrator; CSRF and audit reason required; rejects self-recovery and locking out the last active SuperAdministrator)
POST /api/v1/admin/users/{id}/disable            (SuperAdministrator; CSRF and audit reason required)
POST /api/v1/admin/users/{id}/enable             (SuperAdministrator; CSRF and audit reason required)
PUT  /api/v1/admin/users/{id}/role               (SuperAdministrator; CSRF and audit reason required; Administrator or SuperAdministrator role; rejects self-changes and revokes existing admin sessions)
POST /api/v1/admin/auth/invitation/enrollment    (Public; CSRF and valid, unexpired single-use invitation token)
POST /api/v1/admin/auth/invitation/confirm       (Public; CSRF, valid invitation token and authenticator code)

GET  /api/v1/admin/vendors
GET  /api/v1/admin/vendors/{id}
GET  /api/v1/admin/vendors/{id}/documents/{documentId} (private document review)
POST /api/v1/admin/vendors/{id}/documents/{documentId}/verify
POST /api/v1/admin/vendors/{id}/documents/{documentId}/reject (reason required)
POST /api/v1/admin/vendors/{id}/approve
POST /api/v1/admin/vendors/{id}/reject
POST /api/v1/admin/vendors/{id}/suspend

GET  /api/v1/admin/products
GET  /api/v1/admin/products/{id}/images/{imageId} (private image review)
POST /api/v1/admin/products/{id}/review          (approve or reject; rejection reason required)
GET  /api/v1/admin/categories
POST /api/v1/admin/categories
PUT  /api/v1/admin/categories/{id}
GET  /api/v1/admin/product-groups
POST /api/v1/admin/product-groups
PUT  /api/v1/admin/product-groups/{id}
PUT  /api/v1/admin/products/{id}/group           (manual assignment or removal)

GET  /api/v1/admin/orders (paged; exact order/payment status and search by order, vendor order, store or customer ID)
GET  /api/v1/admin/orders/{id} (order, vendor orders, item snapshots, status history and payment attempts; customer ID and delivery city only)
GET  /api/v1/admin/payments
GET  /api/v1/admin/refunds
GET  /api/v1/admin/deliveries

GET  /api/v1/admin/stores
POST /api/v1/admin/stores/{id}/approve
POST /api/v1/admin/stores/{id}/reject
POST /api/v1/admin/stores/{id}/suspend

GET  /api/v1/admin/customers
GET  /api/v1/admin/categories
POST /api/v1/admin/categories
PUT  /api/v1/admin/categories/{id}

GET  /api/v1/admin/product-groups
POST /api/v1/admin/product-groups
POST /api/v1/admin/product-groups/{id}/products

GET  /api/v1/admin/commission-rules
PUT  /api/v1/admin/commission-rules/{id}

POST /api/v1/admin/payments/{id}/refunds
GET  /api/v1/admin/payouts
GET  /api/v1/admin/disputes
POST /api/v1/admin/disputes/{id}/resolve

GET  /api/v1/admin/analytics
```

All admin endpoints must enforce appropriate permissions.

---

# 8. Frontend Application Requirements

**UI rule (project owner, 18 December 2026): the user interface must always use the approved ShopZA prototype.** The layout, navigation, page structure, visual language (colours, typography, spacing, components), wording and user flows of the prototype are binding for every customer, vendor and administration screen. Do not redesign or restyle screens. A deviation needs the project owner's approval and a prototype update first. What is *not* binding is listed in Appendix A.2 (placeholder behaviour such as delivery pricing, simulated payment and emoji images), and the prototype's code is not reused; its design is rebuilt in React components. Screens the prototype does not yet show (for example the administration portal, account settings, legal pages) must be designed in the prototype's visual language and added to the prototype for approval before they are built. See ADR-0013. All components, colours and styles are defined in `documentation/design/design-system.md`; ShopZA always uses its own design and never a third-party UI kit's look.

## 8.1 Customer Marketplace

The customer interface should be designed around product discovery.

Suggested routes:

```text
/
/search
/categories
/categories/:slug
/products/:slug
/stores
/stores/:slug
/cart
/checkout
/checkout/payment
/orders
/orders/:id
/account
/account/profile
/account/addresses
/login
/register
/forgot-password
/reset-password
/verify-email
/help
/legal/terms
/legal/privacy
/legal/delivery-and-returns
```

### Homepage Layout

Recommended structure:

1. Header with ShopZA logo.
2. Search bar.
3. Delivery location selector.
4. Navigation categories.
5. Promotional banner.
6. Popular products.
7. Recently added products.
8. Trending products.
9. Products from different stores.
10. Special offers.
11. Footer.

### Product Card

Each product card should show:

- Product image.
- Product name.
- Price.
- Original price, where applicable.
- Store name.
- Store location.
- Availability.
- Delivery availability for the selected location.
- A "compare N stores" indicator where the product is offered by several stores.
- Add-to-cart action.

The product card must not hide the store identity.

All customer-facing prices are VAT-inclusive. Before the customer pays, the full price including VAT and delivery must be visible (see Section 10.5).

### Product Details Page

Display:

- Product images.
- Product name.
- Price.
- Description.
- Brand.
- Store information.
- Available variants.
- Stock availability.
- Delivery information.
- Other stores offering the same product (price, availability and delivery comparison).
- Quantity selector.
- Add-to-cart action.
- Related products.

## 8.2 Cart Page

The cart must group products by store.

Example:

```text
Shopping Cart

Store A
  Shoes                R450
  Shirt                R250

Store B
  Handbag              R350

Store C
  Headphones           R600

Subtotal             R1,650
Delivery              R120

Total                R1,770

[Proceed to Checkout]
```

Delivery amounts are illustrative.

The cart must provide a clear indication that different stores may fulfil orders separately.

## 8.3 Vendor Portal

Suggested routes:

```text
/vendor/login
/vendor/register
/vendor/dashboard
/vendor/stores
/vendor/products
/vendor/products/create
/vendor/products/:id/edit
/vendor/inventory
/vendor/orders
/vendor/orders/:id
/vendor/earnings
/vendor/payouts
/vendor/settings
```

Dashboard metrics:

- Total sales.
- Pending orders.
- Completed orders.
- Active products.
- Low-stock products.
- Pending payouts.

## 8.4 Administration Portal

Suggested routes:

```text
/admin/login
/admin/dashboard
/admin/vendors
/admin/vendors/:id
/admin/customers
/admin/stores
/admin/products
/admin/categories
/admin/orders
/admin/payments
/admin/refunds
/admin/deliveries
/admin/commissions
/admin/payouts
/admin/disputes
/admin/reports
/admin/settings
```

Dashboard metrics:

- Total customers.
- Total vendors.
- Active stores.
- Total orders.
- Gross merchandise value.
- Commission revenue.
- Pending vendor approvals.
- Failed payments.
- Outstanding refunds.

---

# 9. Business Rules and Important Technical Decisions

## 9.1 Order Ownership

A vendor may only view and manage vendor orders belonging to that vendor.

A customer may only view their own orders.

Administrators may access orders according to their permissions.

## 9.2 Product Ownership

Every product must belong to one store.

A store must belong to one vendor.

Vendors must not be able to access or modify products belonging to another vendor.

## 9.3 Price Management

Prices must be stored as decimal values with appropriate precision.

Use a consistent monetary calculation strategy.

All order line items must store price snapshots.

Do not calculate historical order totals from current product prices.

Prices shown to customers are VAT-inclusive. Store the VAT rate and VAT amount on each order line at the time of purchase. Whether the commission is calculated on item value only or on items plus delivery, and whether VAT is charged on the commission, are decisions to confirm with a tax adviser (Section 18).

## 9.4 Stock Management

Use transactional stock reservations.

Prevent concurrent purchases from overselling stock.

Stock reservations must have an expiry time.

Failed payments and expired checkout sessions must release reserved stock.

## 9.5 Payment Reliability

Payment operations must be idempotent.

A payment webhook may be delivered more than once.

The system must not process the same successful payment twice.

Use a webhook event record with a unique provider event identifier where available. Where the provider does not supply one, derive a deterministic key (for example provider, transaction reference and status) and enforce its uniqueness in the database.

Never trust a webhook payload on its own. Confirm the amount, currency and order reference against the stored order, and use the provider's server-to-server verification where it exists.

## 9.6 Order Status Management

Status transitions must be validated by the backend.

All status changes must be audited.

Parent order status must be derived from its vendor orders and payment state. A stored parent status, if kept for performance, is a projection updated in the same transaction and is never edited directly.

## 9.7 Financial Records

Keep financial transactions separate from order and catalogue records.

Record:

- Customer payment.
- Vendor allocation.
- ShopZA commission.
- Payment processing fees.
- Refunds.
- Vendor payout.
- VAT collected and VAT charged on commission.
- Delivery fee revenue and courier costs, and which party bears each.

Do not rely on recalculating financial history from current commission settings.

Keep an append-only ledger (`LedgerEntries`) in which every financial event is a new entry and corrections are reversing entries, never edits. Order tables hold snapshots of commercial terms. The ledger is the authoritative financial record.

## 9.8 Delivery Calculation

Delivery must be calculated per vendor order.

A single parent order may contain several delivery bookings.

Do not assume that products from different stores can be collected or delivered together.

---

# 10. Security and Compliance

Security must be implemented from the beginning.

## 10.1 Authentication and Authorization

Use role-based access control.

Roles:

- Customer.
- Vendor.
- VendorStaff.
- Administrator.
- SuperAdministrator.

Enforce permissions on the backend.

Frontend route protection is not a replacement for backend authorization.

Platform roles (`Roles`, `UserRoles`) control platform-wide access. Vendor-scoped permissions (`VendorUsers.Role`) are always evaluated together with the vendor and store being accessed (resource-based authorization), so that a vendor user can never act on another vendor's data.

## 10.2 Data Security

- Use HTTPS.
- Hash passwords using a suitable password hashing algorithm.
- Never expose secrets in frontend code.
- Store secrets in secure configuration (environment secrets with restricted file permissions; a secrets manager when the hosting platform provides one). Never commit secrets.
- Encrypt sensitive information where appropriate.
- Restrict access to vendor documents.
- Validate uploaded file types and sizes.
- Protect against SQL injection.
- Protect against cross-site scripting.
- Implement CSRF protections where applicable.
- Apply API rate limiting.
- Maintain audit logs.
- Send security headers, including a Content-Security-Policy and HSTS.
- Scan dependencies and container images for known vulnerabilities, and scan the repository for committed secrets, in the CI pipeline.

## 10.3 POPIA

ShopZA will process personal information belonging to South African customers and vendors.

The implementation must account for the Protection of Personal Information Act (POPIA).

Requirements include:

- Clear privacy policy.
- Appropriate consent and lawful processing.
- Secure handling of personal information.
- Controlled access to personal data.
- Data retention rules.
- Customer data access and correction processes.
- Data deletion or de-identification processes where legally appropriate.
- Appropriate handling of security incidents.
- Agreements with relevant third-party service providers.
- Appoint an Information Officer and register them with the Information Regulator. POPIA section 55(2) requires registration before the Information Officer takes up their duties.
- Prepare a PAIA manual.
- Treat transfers of personal information outside South Africa (for example to cloud regions, email or analytics providers abroad) as cross-border transfers that need a lawful basis under POPIA section 72. Prefer South African regions where practical.
- Obtain explicit opt-in consent before sending direct marketing, and provide an easy opt-out.

Legal and compliance requirements should be reviewed before production launch.

## 10.4 Payment Compliance

Use a payment provider for sensitive card-processing operations.

Do not store card numbers or CVV values.

Confirm applicable payment security and marketplace settlement obligations with the payment provider and qualified advisers.

## 10.5 Consumer Protection, E-commerce and Tax Law

In addition to POPIA (Section 10.3), South African consumer-protection, e-commerce and tax law governs online selling. These requirements must be reviewed by a South African lawyer and a tax adviser before launch. They are not legal advice.

| Area | Requirement to design for |
|---|---|
| Electronic Communications and Transactions Act (ECTA), section 43 | A web trader must disclose specified information on the site, including the full price of goods (with taxes and delivery costs), the terms of the agreement, the returns policy, security and privacy practices, and the supplier's details. Build the legal pages (`/legal/*`) and the checkout summary to meet this. |
| ECTA section 44 | Consumers buying online have a 7-day cooling-off period to cancel, subject to the exclusions in section 42(2) (for example made-to-order goods and perishables). The returns and refund policy and the refund flow must honour it. |
| Consumer Protection Act | Rights relating to defective goods and implied warranty of quality (up to six months) apply. The section 16 direct-marketing cooling-off does not apply where the ECTA cooling-off applies. |
| Supplier identity | Customers must be told clearly which store (vendor) is selling each product. Whether ShopZA or the vendor is the legal supplier and "web trader" for each sale must be decided with legal advice and stated in the terms and the vendor agreement. |
| VAT | Prices displayed to consumers are VAT-inclusive. Vendors that are VAT registered must issue valid tax invoices. Decide who issues the invoice to the customer (the vendor, or ShopZA on the vendor's behalf) and how VAT on ShopZA's commission is invoiced to vendors. |
| Marketplace settlement | Holding customer money on behalf of vendors may be a regulated activity. See Section 3.8. |

---

# 11. Non-Functional Requirements

## 11.1 Performance

Initial targets:

- Main pages should render quickly on typical mobile connections.
- Search should return results within an acceptable response time.
- API responses should be optimized for pagination.
- Images should be optimized and appropriately sized.
- Avoid unnecessary API requests.
- Use caching where it improves performance without compromising correctness.

Proposed measurable targets (to be validated against real usage and agreed before launch): Largest Contentful Paint of 2.5 seconds or less on a typical mobile connection for the home, search and product pages; 95th-percentile API response time of 500 ms or less for catalogue reads and 800 ms or less for search; checkout confirmation completes in under 3 seconds excluding the payment provider.

## 11.2 Scalability

The architecture should support:

- Increasing numbers of vendors.
- Increasing product catalogue size.
- Increasing customer traffic.
- More delivery providers.
- Additional payment providers.
- Future mobile applications.

## 11.3 Availability

Target 99.9% availability as the platform matures.

Implement health checks, monitoring, backups and recovery procedures. Define recovery point and recovery time objectives before launch, and enable point-in-time restore for the production database. Test a restore.

## 11.4 Observability

Use structured logging and centralized monitoring.

Track:

- API errors.
- Slow database queries.
- Failed payments.
- Failed webhook processing.
- Order processing failures.
- Delivery integration errors.
- Background job failures.

Never log passwords, card details, access tokens or unnecessary personal information.

## 11.5 Accessibility

Follow WCAG accessibility principles.

Support:

- Keyboard navigation.
- Appropriate contrast.
- Accessible forms.
- Screen-reader labels.
- Responsive layouts.

---

# 12. Testing Strategy

## 12.1 Unit Tests

Test business rules independently.

Examples:

- Product price validation.
- Cart calculations.
- Multi-vendor order creation.
- Commission calculations.
- Order status transitions.
- Stock reservation.
- Refund calculations.
- Vendor permissions.

## 12.2 Integration Tests

Test interactions between:

- API and database.
- Catalogue and discovery.
- Cart and checkout.
- Checkout and inventory.
- Orders and payments.
- Orders and deliveries.
- Vendor management and authorization.

## 12.3 End-to-End Tests

Critical customer journey:

1. Customer registers.
2. Customer logs in.
3. Customer searches for a product.
4. Customer adds products from multiple stores.
5. Customer opens the cart.
6. Customer proceeds to checkout.
7. System validates all vendor orders.
8. Customer completes payment using a payment sandbox.
9. Payment is confirmed.
10. Vendor orders become available to their respective vendors.
11. Vendors accept their orders.
12. Vendors prepare their orders.
13. Delivery bookings are created.
14. Customer tracks the separate deliveries.
15. Orders are marked delivered.

## 12.4 Important Edge Cases

Tests must cover:

- One vendor rejects an order.
- One vendor runs out of stock.
- A product price changes during checkout.
- Payment fails.
- Payment webhook arrives twice.
- Payment succeeds but the browser closes.
- One delivery fails.
- One vendor order is refunded.
- A customer attempts to access another customer's order.
- A vendor attempts to access another vendor's product.
- A product becomes unavailable while in the cart.
- Two customers buy the last unit at the same moment.
- A vendor does not respond within the acceptance window.
- A delivery quote expires between quote and confirmation.
- A refund is issued on an order that was settled across several vendors.
- A checkout confirmation request is sent twice with the same idempotency key.

Recommended tooling: Testcontainers (real PostgreSQL) for integration tests, so that concurrency and constraint behaviour is tested against the actual database, and Playwright for end-to-end tests.

---

# 13. Implementation Roadmap

Build the platform incrementally. Do not attempt to implement all modules simultaneously.

## Phase 1: Project Foundation

Tasks:

- Create repository structure.
- Configure frontend application.
- Configure ASP.NET Core API.
- Configure PostgreSQL.
- Configure Entity Framework Core.
- Configure environment settings.
- Add Docker development environment.
- Add logging.
- Add exception handling.
- Add API documentation.
- Add initial CI pipeline.
- Add architecture tests that enforce layer and module boundaries.
- Record the authentication approach as an architecture decision (do not implement it until it is agreed).

**Completion criteria:** Frontend and backend run locally, communicate successfully and connect to the development database.

## Phase 2: Identity and Access

Tasks:

- Customer registration.
- Customer login.
- Password hashing.
- Email verification.
- Role management.
- Vendor account registration (user account with a vendor role request; business onboarding follows in Phase 3).
- Seed the initial administrator account (no default credentials) and require multi-factor authentication for administrators.
- Admin authentication.
- Authorization policies.
- Rate limiting and lockout on authentication endpoints.

**Completion criteria:** Users can register, log in and access only the functionality allowed by their roles.

## Phase 3: Vendor and Store Management

Tasks:

- Vendor business onboarding (business details, VAT details, documents, vendor agreement).
- Vendor verification workflow.
- Store creation and service areas.
- Store management.
- Minimal administrator screens to review and approve vendors and stores (extended in Phase 10). Phase 3 cannot be completed without them.
- Vendor dashboard foundation.

**Completion criteria:** An administrator can approve a vendor and the approved vendor can manage stores.

## Phase 4: Catalogue and Inventory

Tasks:

- Category management.
- Product creation.
- Product image uploads.
- Product editing.
- Product approval.
- Inventory management.
- Product listing.
- Product groups and GTIN-based matching foundation.

**Completion criteria:** Approved vendors can publish products and maintain inventory.

## Phase 5: Customer Marketplace

Tasks:

- Homepage.
- Product listings.
- Product details.
- Category browsing.
- Product search.
- Filters and sorting.
- Store details.
- Compare-stores view on the product page.
- Responsive layouts.

**Completion criteria:** Customers can discover products from different stores without selecting a store first.

## Phase 6: Cart and Multi-Vendor Checkout

Tasks:

- Shopping cart.
- Multi-store cart grouping.
- Quantity management.
- Price validation.
- Stock validation.
- Delivery quote abstraction.
- Parent order creation.
- Vendor order creation.
- Order snapshots.
- Stock reservations with expiry, checkout sessions and idempotent checkout confirmation.
- VAT calculation.
- Transactional outbox.
- Decisions on delivery pricing, reservation expiry and vendor acceptance (Section 18) are prerequisites.

**Completion criteria:** A customer can create one order containing products from multiple vendors.

## Phase 7: Payments

Tasks:

- Select and configure payment provider. The payment model decision (Section 3.8) must be made first.
- Payment initiation.
- Payment confirmation.
- Webhook processing (with the `WebhookEvents` table).
- Idempotency.
- Payment allocations.
- Refund foundation.
- Payment reconciliation.

**Completion criteria:** A customer can complete a sandbox payment and the backend records the payment exactly once.

## Phase 8: Vendor Order Fulfilment

Tasks:

- Vendor order dashboard.
- Accept and reject orders.
- Preparation status.
- Ready for collection.
- Order status history.
- Customer order tracking.

**Completion criteria:** Each vendor can manage its own part of a multi-vendor customer order.

## Phase 9: Delivery Integration

Tasks:

- Delivery provider abstraction.
- Delivery quotes.
- Booking.
- Tracking.
- Delivery webhooks.
- Failed delivery handling.
- Store collection fallback.

**Completion criteria:** Each vendor order can have its own delivery lifecycle.

## Phase 10: Administration and Operations

Tasks:

- Admin dashboard.
- Vendor management.
- Product moderation.
- Order monitoring.
- Payment monitoring.
- Refund management.
- Commission configuration.
- Reporting.

**Completion criteria:** Administrators can manage the marketplace without direct database intervention.

## Phase 11: Production Readiness

Tasks:

- Security review.
- Performance testing.
- Integration testing.
- End-to-end testing.
- POPIA review.
- Production infrastructure.
- Monitoring.
- Backups.
- Deployment pipeline.
- Operational documentation.

**Completion criteria:** ShopZA is ready for controlled production launch.

---

# 14. GitHub Copilot Implementation Instructions

The following instructions should be used as the project's implementation guidelines.

## 14.1 General Instructions

GitHub Copilot must:

1. Treat this document as the primary product and technical specification.
2. Follow the existing repository structure.
3. Follow established architectural boundaries.
4. Use clean, maintainable and testable code.
5. Avoid unnecessary abstractions.
6. Avoid implementing microservices.
7. Avoid duplicating business logic.
8. Use dependency injection.
9. Use asynchronous operations where appropriate.
10. Implement proper validation.
11. Use database transactions for operations that require atomicity.
12. Add unit and integration tests.
13. Use meaningful naming conventions.
14. Never hardcode credentials or secrets.
15. Never expose sensitive information in API responses.
16. Document important architectural decisions.

## 14.2 Backend Development Rules

- Use ASP.NET Core Web API.
- Use Entity Framework Core for database access.
- Keep controllers thin.
- Keep business rules out of controllers.
- Use application services or command/query handlers consistently.
- Use DTOs for API contracts.
- Do not expose EF Core entities directly.
- Use asynchronous database operations.
- Apply server-side validation.
- Use structured logging.
- Implement consistent exception handling.
- Use migrations for database changes.
- Implement authorization at the API level.
- Use transactions where required.
- Implement idempotency for sensitive operations.

## 14.3 Frontend Development Rules

- Use React and TypeScript.
- Use functional components and hooks.
- Keep components small and reusable.
- Separate API communication from UI components.
- Use typed API contracts.
- Use TanStack Query for server state.
- Use React Hook Form and Zod for form handling and validation.
- Handle loading, error and empty states.
- Use responsive layouts.
- Follow the existing ShopZA prototype for visual direction (kept in `prototype/`). Appendix A lists what the prototype represents and which parts are placeholders.
- Do not invent a completely different visual design without a reason.
- Do not duplicate API business rules in the frontend.

## 14.4 Database Rules

- Use UUID primary keys.
- Use foreign keys.
- Add indexes for frequently queried fields.
- Use appropriate decimal precision for financial values.
- Use UTC timestamps.
- Use database constraints where appropriate.
- Do not delete historical financial or order records casually.
- Keep migrations small and understandable.
- Use snapshots for historical order data.

## 14.5 Implementation Discipline

Copilot must not generate the entire platform in one operation.

For each feature:

1. Understand the relevant requirements.
2. Identify affected modules.
3. Identify database changes.
4. Define API contracts.
5. Implement backend functionality.
6. Implement frontend functionality.
7. Add tests.
8. Verify the feature.
9. Update documentation.

When a requirement is unclear, Copilot should identify the ambiguity instead of inventing important business rules.

---

# 15. Suggested GitHub Copilot Project Instructions

Create a file named:

`.github/copilot-instructions.md`

Use the following project instructions:

```markdown
# ShopZA - GitHub Copilot Instructions

ShopZA is a South African multi-vendor e-commerce marketplace.

The platform allows customers to discover and purchase products from
multiple physical stores through one shopping cart and one checkout.

## Architecture

- Use a modular monolith.
- Backend: ASP.NET Core Web API with .NET 10 LTS.
- Language: C#.
- Database: PostgreSQL.
- ORM: Entity Framework Core.
- Frontend: React and TypeScript.
- Frontend build tool: Vite.
- Use REST APIs under /api/v1.
- Hosting: self-managed Linux on Afrihost, run as Docker containers. Do not use cloud-vendor SDKs or services; use abstractions such as IFileStorage.
- Web authentication: secure cookie sessions (see documentation/decisions/0008).
- Accepted architecture decisions are in documentation/decisions/. Follow them; propose a new ADR rather than silently deviating.

## Business Rules

- A vendor can own multiple stores.
- A product belongs to one store.
- Customers can add products from multiple stores to one cart.
- One customer checkout creates one parent order.
- A parent order contains multiple vendor orders.
- Each vendor order is fulfilled independently.
- Each vendor order can have a separate delivery.
- Vendors can only manage their own stores, products and orders.
- Customers can only access their own account and orders.
- Only approved vendors can sell products.
- Product stock must be validated before checkout.
- Payment processing must be idempotent.
- Payment webhooks must be verified.
- Historical order information must use snapshots.
- Customer-facing prices are VAT-inclusive; store the VAT rate and amount on every order line.
- Stock is reserved with an expiry at checkout and deducted only when payment is confirmed.
- Vendors can only trigger validated status transitions; the backend owns the order lifecycle.
- Checkout confirmation and payment initiation require an idempotency key.
- Do not hardcode any decision listed in Section 18 of the specification before it has been agreed.

## Backend Standards

- Keep controllers thin.
- Keep business logic in application services.
- Use dependency injection.
- Use DTOs for API contracts.
- Never expose database entities directly.
- Use asynchronous operations.
- Validate requests server-side.
- Implement authorization on every protected endpoint.
- Return errors as RFC 9457 problem details.
- Use transactions for critical business operations.
- Write unit and integration tests.

## Frontend Standards

- Use React functional components.
- Use TypeScript.
- Use reusable components.
- Use TanStack Query for server state.
- Use React Hook Form and Zod.
- Handle loading, error and empty states.
- The UI must always use the approved ShopZA prototype (prototype/website/index.html): same layout, navigation, visual language, wording and flows. Do not redesign or restyle screens, and do not substitute another UI kit's look.
- ShopZA always uses its own design. Use only the components, colours, typography and spacing in documentation/design/design-system.md, with values from packages/design-tokens. Do not hardcode colours, fonts, radii or shadows, and do not add a third-party component library or icon pack whose look would show.
- Buttons: one primary (orange) per region; secondary is ghost (white, bordered); dark for weighty secondary actions; small and block variants as defined. Status labels use the green, red and orange pill variants only. Forms use the labelled field, error and option-row patterns as defined.
- Create a new component only after it is designed in the prototype and added to the design system.
- If a screen is not in the prototype, stop and ask for it to be designed in the prototype's style first. Prototype placeholder behaviour (Appendix A.2 of the specification) is not a requirement.
- Make all pages responsive.

## Security

- Never hardcode credentials.
- Never expose secrets in frontend code.
- Never store card information.
- Verify payment webhooks.
- Enforce resource ownership.
- Validate uploaded files.
- Implement audit logging for sensitive operations.

## Development Approach

Implement one feature at a time.

Before implementing a feature:
1. Understand its requirements.
2. Identify affected modules.
3. Identify database changes.
4. Define API contracts.
5. Implement backend.
6. Implement frontend.
7. Add tests.
8. Verify functionality.

Do not implement microservices.
Do not invent business rules.
Do not generate the entire platform in one operation.
```

---

# 16. First Implementation Milestone

The first milestone should establish a working ShopZA foundation.

Do not begin with payment integrations, delivery providers or advanced marketplace functionality.

This milestone covers Phase 1 (Project Foundation) and Phase 2 (Identity and Access). The first Copilot prompt in Section 17 covers Phase 1 only; use a second prompt for Phase 2.

Start with the following:

### Backend

- Solution structure.
- PostgreSQL connection.
- Entity Framework Core.
- Initial migrations.
- User entity.
- Role entity.
- Authentication.
- Global exception handling.
- API versioning.
- Swagger/OpenAPI.
- Health checks.

### Frontend

- React application.
- TypeScript configuration.
- Tailwind CSS.
- Routing.
- Shared layout.
- Header and navigation.
- Authentication pages.
- API client.
- Error handling.
- Responsive foundation.

### Initial Deliverable

A working web application where:

1. A customer can register.
2. A customer can log in.
3. A vendor can register.
4. An administrator can log in (the account is seeded or invited; no default credentials).
5. The backend persists users in PostgreSQL.
6. Role-based access is enforced.
7. The customer marketplace shell is available.
8. The vendor portal shell is available.
9. The admin portal shell is available.

---

# 17. First GitHub Copilot Prompt

Use this prompt to start the actual implementation.

```text
We are starting implementation of ShopZA.

Read the project's documentation and .github/copilot-instructions.md
before making changes.

ShopZA is a multi-vendor marketplace for South African retailers.

The application will initially be a responsive web application.

Technology stack:
- ASP.NET Core Web API (.NET 10 LTS)
- C#
- React
- TypeScript
- Vite
- PostgreSQL
- Entity Framework Core
- Tailwind CSS

Architecture:
- Modular monolith.
- Clean separation between Domain, Application,
  Infrastructure and API.
- Separate customer, vendor and admin frontend experiences.
- One shared backend API.

IMPORTANT BUSINESS REQUIREMENTS:

1. Customers must discover products across multiple stores.
2. Customers must be able to add products from multiple
   stores to one shopping cart.
3. One checkout must create one parent order.
4. A parent order must contain separate vendor orders.
5. Each vendor must only manage its own products and orders.
6. Delivery will be handled by third-party providers.
7. The first customer launch will be Johannesburg.
8. Vendors can register from anywhere in South Africa.

TASK:

Implement Phase 1: Project Foundation.

Before writing code:

1. Inspect the current repository.
2. Identify existing files and project structure.
3. Preserve existing working code.
4. Propose the implementation structure.
5. Identify dependencies and configuration requirements.

Then implement:

- Backend solution structure.
- ASP.NET Core API.
- Domain project.
- Application project.
- Infrastructure project.
- Contracts project.
- PostgreSQL integration.
- Entity Framework Core.
- Dependency injection.
- Global exception handling.
- Structured logging.
- Swagger/OpenAPI.
- Health checks.
- Docker development configuration.
- React TypeScript frontend.
- Tailwind CSS.
- Frontend routing.
- Initial customer, vendor and admin application shells.
- Architecture tests that enforce layer and module boundaries.

Add a README containing setup and execution instructions.

Create appropriate tests.

Do not implement all marketplace functionality yet.

Do not introduce microservices.

Do not hardcode secrets.

Work incrementally and explain the purpose of each major architectural decision.

At the end, provide:
- Files created.
- Files modified.
- Dependencies installed.
- Database setup instructions.
- Commands to run the application.
- Tests executed and their results.
- Outstanding configuration requirements.
```

---

# 18. Important Decisions Still Requiring Confirmation

The following must be finalized before implementing their respective modules.

| Area | Decision required | Needed before |
|---|---|---|
| Payment provider and model | Select a marketplace-compatible provider and choose Model A, B or C (Section 3.8). A single multi-vendor payment cannot be split across several vendors with PayFast Split Payments. | Phase 7 (and the design of Phase 6) |
| Vendor settlements | Determine commission rules (on items only, or including delivery), payout schedule, settlement rules, VAT on commission and who issues customer tax invoices. | Phase 7 |
| Legal supplier | Decide whether ShopZA or the vendor is the supplier and web trader for each sale, and reflect it in the terms, the vendor agreement and the invoices. | Before any public launch; terms drafted by Phase 6 |
| Delivery providers | Confirm providers, coverage and integration capabilities. | Phase 9 |
| Delivery pricing | Determine how delivery fees are calculated, who books and pays the courier (ShopZA or the vendor), and who bears quote differences. | Phase 6 |
| Vendor acceptance | Determine whether payment happens before or after vendor acceptance (including card authorisation and capture), and the length of the acceptance window. | Phase 6 |
| Stock reservations | Determine reservation expiry, release rules and the per-store safety buffer. | Phase 6 |
| Product moderation | Decide which product categories require approval. | Phase 4 |
| Customer location and coverage | Finalize location selection and discovery preferences, and how vendor onboarding outside the delivery area is handled. | Phase 5 |
| Guest shopping | Decide whether customers can shop before registering. | Phase 6 |
| Returns | Define return, cancellation and refund policies. They must honour the ECTA 7-day cooling-off right (Section 10.5). | Phase 6 |
| Authentication mechanism | **Decided (ADR-0008):** secure cookie-based sessions for the web apps now; add a bearer-token scheme when a mobile app is built. | Phase 2 |
| Product matching | Confirm GTIN matching and administrator-curated Product Groups as the initial approach (Section 3.3.1). | Phase 4 |
| Store collection | Decide whether click and collect is a first-class option (as in the prototype) or only a fallback (as in Section 3.13). | Phase 6 |
| Frontend packaging | **Decided (ADR-0003):** three applications with shared packages (Section 4.1). | Phase 1 |
| Infrastructure as code | **Decided (ADR-0009):** Bicep and Terraform are not used. Docker Compose, Ansible and scripted deployment on Afrihost. Confirm Afrihost product, sizing and backup arrangements. | Phase 1 |
| Hosting | **Decided for now (ADR-0009):** Afrihost, self-managed. Still to confirm with Afrihost: data-centre location, product and sizing, backup and network terms. Revisit before the production launch decision. | Phase 1 (confirm), Phase 11 (revisit) |

Do not hardcode these decisions into the application before they have been agreed.

---

# 19. Final Implementation Principle

ShopZA must be developed as a marketplace, not simply as an online shop.

The most important architectural decision is supporting the relationship between:

**Customer → Cart → Parent Order → Vendor Orders → Payments → Deliveries**

The system must support multiple independent vendors participating in one customer transaction while maintaining separate fulfilment, inventory, financial allocation and delivery processes.

Build the foundation correctly, deliver the customer shopping experience early, and introduce the more complex marketplace integrations incrementally.

**The first objective is to get a working ShopZA marketplace running end to end, not to build every possible feature before launch.**

---

# Appendix A. ShopZA Prototype Alignment

Two clickable prototypes exist: a responsive website (`prototype/website/index.html`) and an earlier mobile-style prototype (`prototype/mobile-app/index.html`). They use sample data and no backend. The website prototype is the binding UI reference for the web applications (Section 8 and ADR-0013); the mobile prototype is the reference for the later mobile app.

## A.1 What the prototype demonstrates

| Prototype feature | Specification reference |
|---|---|
| Product-first home page, categories, popular and best-deal sections | 3.5, 8.1 |
| Search with live suggestions, category, store, price and rating filters, sorting | 3.5 |
| Product page comparing the same product across stores | 3.3.1, 8.1 (requires Product Groups) |
| Cart grouped by store with per-store delivery | 3.6, 3.7, 8.2 |
| One checkout that produces one order split into per-store parcels | 3.7 |
| Per-store order tracking and vendor-driven status changes | 3.12 |
| Vendor dashboard with price, stock and order handling | 3.9 to 3.12, 8.3 |
| Store directory and store pages | 3.9, 8.1 |
| "Sell on ShopZA" registration | 3.9 |

## A.2 Prototype behaviour that is a placeholder, not a requirement

| Prototype behaviour | Why it is not a requirement |
|---|---|
| Flat R59 delivery per store and free delivery over R500 per store | Delivery pricing is an open decision (Section 18). |
| Click and collect as a first-class checkout option, and "pay on collection" | The specification treats store collection as a fallback. Decide in Section 18. |
| Stock reduced immediately when an order is placed | The real flow reserves stock, then deducts it when payment is confirmed (3.11). |
| Vendor can mark any parcel "next status" | Real vendors can only trigger validated transitions (3.12). |
| Customer details, card choice and payment are simulated | Payments require a provider and webhook confirmation (3.8). |
| Emoji tiles in place of product photos | Real images come from object storage (4.5). |
| Fixed set of eight stores and sixteen products | Real catalogue is vendor-managed and approval-controlled (3.3, 3.10). |
| No accounts, roles or login | Identity and access are Phase 2. |
| Seven-day returns text | Placeholder; policy to be defined and legally reviewed (10.5). |
