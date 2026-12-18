# SHOPZA
## Product Requirements, Technical Architecture & Implementation Specification

**Document type:** Software Implementation Specification  
**Product:** ShopZA  
**Version:** 1.0  
**Initial platform:** Responsive Web Application  
**Initial market:** Johannesburg, South Africa  
**Future expansion:** Nationwide South Africa  
**Status:** Implementation baseline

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

The platform supports four primary user groups.

| User | Description |
|---|---|
| Customer | Discovers and purchases products from multiple stores. |
| Vendor | Registers a business, manages products and fulfils orders. |
| Administrator | Manages the marketplace, vendors, customers and operations. |
| Delivery Partner | Collects and delivers vendor orders. |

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
- Brand.
- Price.
- Compare-at price, if applicable.
- Product images.
- Product status.
- Created date.
- Updated date.

Product statuses:

- Draft.
- Pending approval.
- Active.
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
8. Special offers.
9. Products from different stores.
10. Recommended products.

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
- Current unit price.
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
6. Calculate delivery charges for each store.
7. Calculate the total amount.
8. Allow the customer to confirm their delivery address.
9. Create the order.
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
- Delivery status.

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

## 3.8 Payments

**Module:** Payments

The system must integrate with a payment provider suitable for a multi-vendor marketplace.

Potential providers to evaluate include:
- PayFast.
- Peach Payments.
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
- Business type.
- Contact person.
- Email address.
- Phone number.
- Business address.
- Province.
- City.
- Supporting verification documents.
- Bank and payout details, collected securely through an appropriate process.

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
- Delivery settings.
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
- Available quantity.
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
5. Successful purchases must reduce available inventory.
6. Inventory changes must be recorded.
7. Vendors must not update stock belonging to other stores.

Use database transactions and appropriate concurrency controls to prevent overselling.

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

- The Courier Guy.
- PUDO.
- Uber Direct.
- Other providers offering suitable South African coverage and integration capabilities.

These are candidates for evaluation, not confirmed integrations.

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

Notifications should be processed asynchronously.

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

## 4.2 Backend

**ASP.NET Core Web API with .NET 10 LTS**

Recommended technologies:

- ASP.NET Core.
- C#.
- Entity Framework Core.
- FluentValidation.
- ASP.NET Core Identity or a suitable external identity provider.
- OpenAPI/Swagger.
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

Use Azure Blob Storage for:

- Product images.
- Store logos.
- Store images.
- Vendor verification documents.

Use private containers for sensitive documents and controlled access through short-lived URLs or authorized application endpoints.

## 4.6 Background Processing

Use a background job or messaging mechanism for:

- Email delivery.
- Notifications.
- Payment reconciliation.
- Delivery status updates.
- Vendor payout processing.
- Order expiry.
- Inventory reservation expiry.

Azure Service Bus can be introduced when asynchronous messaging and operational scale justify it.

## 4.7 Hosting and Infrastructure

Recommended hosting direction:

- Azure App Service or Azure Container Apps.
- Azure Database for PostgreSQL.
- Azure Blob Storage.
- Azure Key Vault.
- Azure Application Insights.
- Azure Service Bus when required.
- Managed Redis when required.

Use infrastructure as code through Bicep or Terraform.

The architecture must remain deployable in development environments without requiring every production Azure service.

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
- Azure Blob Storage.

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
├── tests/
│   ├── ShopZa.UnitTests/
│   ├── ShopZa.IntegrationTests/
│   └── ShopZa.ArchitectureTests/
│
├── infrastructure/
│   ├── docker/
│   ├── azure/
│   └── terraform/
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

Use UUID identifiers for primary keys.

Use appropriate decimal precision for monetary amounts.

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
- BusinessType
- ContactPerson
- Email
- PhoneNumber
- BusinessAddress
- City
- Province
- Status
- VerificationStatus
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
- VerificationStatus
- SubmittedAt
- ReviewedAt

### Stores

- Id
- VendorId
- Name
- Description
- LogoUrl
- Address
- City
- Province
- PostalCode
- Latitude
- Longitude
- OperatingHours
- Status
- CreatedAt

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

- Id
- StoreId
- CategoryId
- Name
- Description
- SKU
- Brand
- Price
- CompareAtPrice
- Status
- CreatedAt
- UpdatedAt

### ProductImages

- Id
- ProductId
- StorageReference
- DisplayOrder
- IsPrimary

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
- CustomerId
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
- AddedAt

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
- VariantSnapshot

### OrderStatusHistory

- Id
- OrderId, nullable
- VendorOrderId, nullable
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
- CommissionAmount
- FeesAmount
- NetAmount
- Status

### Refunds

- Id
- PaymentId
- VendorOrderId, nullable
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
- CommissionRules.
- WebhookEvents.
- OutboxMessages.

Implement these according to feature priority. Do not create unused complexity merely to populate the database.

---

# 7. API Design

Use REST APIs under:

`/api/v1`

Use consistent response structures, validation and error handling.

## 7.1 Authentication

```text
POST   /api/v1/auth/register
POST   /api/v1/auth/login
POST   /api/v1/auth/logout
POST   /api/v1/auth/forgot-password
POST   /api/v1/auth/reset-password
POST   /api/v1/auth/verify-email
GET    /api/v1/auth/me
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
GET    /api/v1/categories/{id}
GET    /api/v1/products
GET    /api/v1/products/{id}
GET    /api/v1/stores
GET    /api/v1/stores/{id}
GET    /api/v1/stores/{id}/products
```

## 7.4 Discovery

```text
GET /api/v1/discovery/home
GET /api/v1/discovery/search?q={query}
GET /api/v1/discovery/categories/{id}/products
GET /api/v1/discovery/featured
GET /api/v1/discovery/trending
GET /api/v1/discovery/popular
```

Search should support pagination, sorting and filters.

## 7.5 Shopping Cart

```text
GET    /api/v1/cart
POST   /api/v1/cart/items
PUT    /api/v1/cart/items/{id}
DELETE /api/v1/cart/items/{id}
DELETE /api/v1/cart
```

## 7.6 Checkout

```text
POST /api/v1/checkout/validate
POST /api/v1/checkout/quote
POST /api/v1/checkout/confirm
GET  /api/v1/checkout/{id}
```

Checkout must revalidate all products, prices, inventory and delivery options before creating the order.

## 7.7 Orders

```text
GET  /api/v1/orders
GET  /api/v1/orders/{id}
GET  /api/v1/orders/{id}/vendor-orders
GET  /api/v1/orders/{id}/tracking
POST /api/v1/orders/{id}/cancel
```

## 7.8 Payments

```text
POST /api/v1/payments/initiate
GET  /api/v1/payments/{id}
POST /api/v1/payments/webhooks/{provider}
```

Webhook endpoints must verify provider signatures and protect against duplicate events.

## 7.9 Vendor

```text
POST   /api/v1/vendors/register
GET    /api/v1/vendors/me
PUT    /api/v1/vendors/me
GET    /api/v1/vendors/me/stores
POST   /api/v1/vendors/me/stores
PUT    /api/v1/vendors/me/stores/{id}
GET    /api/v1/vendors/me/products
POST   /api/v1/vendors/me/products
PUT    /api/v1/vendors/me/products/{id}
DELETE /api/v1/vendors/me/products/{id}
GET    /api/v1/vendors/me/orders
GET    /api/v1/vendors/me/orders/{id}
POST   /api/v1/vendors/me/orders/{id}/accept
POST   /api/v1/vendors/me/orders/{id}/reject
POST   /api/v1/vendors/me/orders/{id}/status
GET    /api/v1/vendors/me/earnings
GET    /api/v1/vendors/me/payouts
```

## 7.10 Administration

```text
GET  /api/v1/admin/vendors
POST /api/v1/admin/vendors/{id}/approve
POST /api/v1/admin/vendors/{id}/reject
POST /api/v1/admin/vendors/{id}/suspend

GET  /api/v1/admin/products
POST /api/v1/admin/products/{id}/approve
POST /api/v1/admin/products/{id}/reject

GET  /api/v1/admin/orders
GET  /api/v1/admin/payments
GET  /api/v1/admin/refunds
GET  /api/v1/admin/deliveries

GET  /api/v1/admin/analytics
```

All admin endpoints must enforce appropriate permissions.

---

# 8. Frontend Application Requirements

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
- Add-to-cart action.

The product card must not hide the store identity.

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

## 9.4 Stock Management

Use transactional stock reservations.

Prevent concurrent purchases from overselling stock.

Stock reservations must have an expiry time.

Failed payments and expired checkout sessions must release reserved stock.

## 9.5 Payment Reliability

Payment operations must be idempotent.

A payment webhook may be delivered more than once.

The system must not process the same successful payment twice.

Use a webhook event record with a unique provider event identifier where available.

## 9.6 Order Status Management

Status transitions must be validated by the backend.

All status changes must be audited.

Parent order status must be derived from its vendor orders and payment state.

## 9.7 Financial Records

Keep financial transactions separate from order and catalogue records.

Record:

- Customer payment.
- Vendor allocation.
- ShopZA commission.
- Payment processing fees.
- Refunds.
- Vendor payout.

Do not rely on recalculating financial history from current commission settings.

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

## 10.2 Data Security

- Use HTTPS.
- Hash passwords using a suitable password hashing algorithm.
- Never expose secrets in frontend code.
- Store secrets in secure configuration or Key Vault.
- Encrypt sensitive information where appropriate.
- Restrict access to vendor documents.
- Validate uploaded file types and sizes.
- Protect against SQL injection.
- Protect against cross-site scripting.
- Implement CSRF protections where applicable.
- Apply API rate limiting.
- Maintain audit logs.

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

Legal and compliance requirements should be reviewed before production launch.

## 10.4 Payment Compliance

Use a payment provider for sensitive card-processing operations.

Do not store card numbers or CVV values.

Confirm applicable payment security and marketplace settlement obligations with the payment provider and qualified advisers.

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

Implement health checks, monitoring, backups and recovery procedures.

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

**Completion criteria:** Frontend and backend run locally, communicate successfully and connect to the development database.

## Phase 2: Identity and Access

Tasks:

- Customer registration.
- Customer login.
- Password hashing.
- Email verification.
- Role management.
- Vendor registration.
- Admin authentication.
- Authorization policies.

**Completion criteria:** Users can register, log in and access only the functionality allowed by their roles.

## Phase 3: Vendor and Store Management

Tasks:

- Vendor registration.
- Vendor verification workflow.
- Store creation.
- Store management.
- Admin approval.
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

**Completion criteria:** A customer can create one order containing products from multiple vendors.

## Phase 7: Payments

Tasks:

- Select and configure payment provider.
- Payment initiation.
- Payment confirmation.
- Webhook processing.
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
- Follow the existing ShopZA prototype for visual direction.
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

## Backend Standards

- Keep controllers thin.
- Keep business logic in application services.
- Use dependency injection.
- Use DTOs for API contracts.
- Never expose database entities directly.
- Use asynchronous operations.
- Validate requests server-side.
- Implement authorization on every protected endpoint.
- Use transactions for critical business operations.
- Write unit and integration tests.

## Frontend Standards

- Use React functional components.
- Use TypeScript.
- Use reusable components.
- Use TanStack Query for server state.
- Use React Hook Form and Zod.
- Handle loading, error and empty states.
- Follow the approved ShopZA prototype.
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
4. An administrator can log in.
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

| Area | Decision required |
|---|---|
| Payment provider | Select a marketplace-compatible provider. |
| Vendor settlements | Determine commission, payout and settlement rules. |
| Delivery providers | Confirm providers, coverage and integration capabilities. |
| Delivery pricing | Determine how delivery fees are calculated. |
| Vendor acceptance | Determine whether payment happens before or after vendor acceptance. |
| Stock reservations | Determine reservation expiry and release rules. |
| Product moderation | Decide which product categories require approval. |
| Customer location | Finalize location selection and discovery preferences. |
| Guest shopping | Decide whether customers can shop before registering. |
| Returns | Define return, cancellation and refund policies. |

Do not hardcode these decisions into the application before they have been agreed.

---

# 19. Final Implementation Principle

ShopZA must be developed as a marketplace, not simply as an online shop.

The most important architectural decision is supporting the relationship between:

**Customer → Cart → Parent Order → Vendor Orders → Payments → Deliveries**

The system must support multiple independent vendors participating in one customer transaction while maintaining separate fulfilment, inventory, financial allocation and delivery processes.

Build the foundation correctly, deliver the customer shopping experience early, and introduce the more complex marketplace integrations incrementally.

**The first objective is to get a working ShopZA marketplace running end to end, not to build every possible feature before launch.**