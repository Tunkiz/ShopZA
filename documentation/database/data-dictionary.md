---
title: Data dictionary
status: generated
---

# ShopZA data dictionary

> Generated from [ShopZA-Specification-v1.2.md](../requirements/ShopZA-Specification-v1.2.md) section 6 by `scripts/generate-docs.py`. **Do not edit by hand**: change the specification (or the generator) and regenerate. Column types and constraints are decided during implementation by the EF Core configuration; this page lists the columns and rules the specification requires.

Conventions that apply to every table (specification section 6 and [ADR-0011](../decisions/0011-money-vat-and-identifiers.md)): UUIDv7 primary keys, `numeric(12,2)` money with an explicit currency, `timestamptz` in UTC, one PostgreSQL schema per module.

| Module | Schema | Tables |
|---|---|---|
| Identity | `identity` | Users, Roles, UserRoles, AdminInvitations, AdminMfaRecoveryCodes |
| Customers | `customers` | CustomerAddresses |
| Vendors | `vendors` | Vendors, VendorUsers, VendorDocuments |
| Stores | `stores` | Stores, StoreServiceAreas |
| Catalogue | `catalogue` | Categories, Products, ProductGroups, ProductImages, ProductVariants |
| Inventory | `inventory` | InventoryItems, StockReservations, StockMovements |
| Shopping | `shopping` | Carts, CartItems, CheckoutSessions |
| Orders | `orders` | Orders, VendorOrders, OrderItems, OrderStatusHistory |
| Payments | `payments` | Payments, PaymentTransactions, PaymentAllocations, Refunds, WebhookEvents |
| Deliveries | `deliveries` | DeliveryProviders, DeliveryQuotes, Deliveries, DeliveryEvents |
| Platform | `platform` | OutboxMessages |

Planned but not yet specified in detail (section 6.8): Notifications, DeviceTokens, ProductReviews, StoreReviews, Promotions, Discounts, AuditLogs, VendorPayouts, LedgerEntries, CommissionRules. They are added to the specification when their phase starts. Changes decided after specification v1.2 are listed in [schema additions](schema-additions-since-spec-v1.2.md).

Note: the specification has no separate `Customers` table. Every `CustomerId` column refers to `Identity.Users.Id` for a user holding the Customer role.

## Users

Module: **Identity** · Schema: `identity` · Specification: section 6.1

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `FirstName` |  |  |
| `LastName` |  |  |
| `Email` |  |  |
| `PhoneNumber` |  |  |
| `PasswordHash` | or external identity reference |  |
| `Status` |  |  |
| `EmailVerified` |  |  |
| `CreatedAt` |  |  |
| `UpdatedAt` |  |  |

## Roles

Module: **Identity** · Schema: `identity` · Specification: section 6.1

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `Name` |  |  |

## UserRoles

Module: **Identity** · Schema: `identity` · Specification: section 6.1

| Column | Notes | References |
|---|---|---|
| `UserId` |  | `identity.Users` |
| `RoleId` |  | `identity.Roles` |

## AdminInvitations

Module: **Identity** · Schema: `identity` · Specification: section 6.1

Invitation and MFA recovery tokens are random, single-use, stored only as hashes, and expire within the configured maximum lifetime. The invitation email contains the protected token only in the URL fragment. New administrator roles are granted only after password selection and authenticator verification. Recovery requests are initiated by another SuperAdministrator, are audited with a reason, invalidate active sessions, and temporarily disable admin access until the target verifies a new authenticator.

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `Email` |  |  |
| `NormalizedEmail` |  |  |
| `Role` |  |  |
| `InvitedBy` |  | `identity.Users` |
| `TargetUserId` | nullable | `identity.Users` |
| `Reason` |  |  |
| `TokenHash` |  |  |
| `CreatedAt` |  |  |
| `ExpiresAt` |  |  |
| `RevokedAt` | nullable |  |
| `AcceptedAt` | nullable |  |
| `EnrollingUserId` | nullable | `identity.Users` |
| `IsMfaRecovery` |  |  |

## AdminMfaRecoveryCodes

Module: **Identity** · Schema: `identity` · Specification: section 6.1

Recovery codes are random, single-use, stored only as hashes, and shown once after enrollment or initial administrator setup.

| Column | Notes | References |
|---|---|---|
| `UserId` |  | `identity.Users` |
| `CodeHash` |  |  |

## CustomerAddresses

Module: **Customers** · Schema: `customers` · Specification: section 6.1

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `CustomerId` |  | `identity.Users` (cross-module: id only, no database foreign key) |
| `Name` |  |  |
| `RecipientName` |  |  |
| `PhoneNumber` |  |  |
| `AddressLine1` |  |  |
| `AddressLine2` |  |  |
| `Suburb` |  |  |
| `City` |  |  |
| `Province` |  |  |
| `PostalCode` |  |  |
| `Country` |  |  |
| `Latitude` |  |  |
| `Longitude` |  |  |
| `IsDefault` |  |  |
| `CreatedAt` |  |  |

## Vendors

Module: **Vendors** · Schema: `vendors` · Specification: section 6.2

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `BusinessName` |  |  |
| `TradingName` |  |  |
| `RegistrationNumber` |  |  |
| `VatNumber` | nullable |  |
| `AgreementAcceptedAt` |  |  |
| `BusinessType` |  |  |
| `ContactPerson` |  |  |
| `Email` |  |  |
| `PhoneNumber` |  |  |
| `BusinessAddress` |  |  |
| `City` |  |  |
| `Province` |  |  |
| `Status` |  |  |
| `VerificationStatus` |  |  |
| `AgreementVersion` |  |  |
| `AgreementAcceptedAt` |  |  |
| `SubmittedAt` |  |  |
| `ReviewedBy` |  | `identity.Users` (cross-module: id only, no database foreign key) |
| `ReviewedAt` |  |  |
| `ReviewReason` |  |  |
| `CreatedAt` |  |  |
| `UpdatedAt` |  |  |

## VendorUsers

Module: **Vendors** · Schema: `vendors` · Specification: section 6.2

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `VendorId` |  | `vendors.Vendors` |
| `UserId` |  | `identity.Users` (cross-module: id only, no database foreign key) |
| `Role` |  |  |
| `Status` |  |  |

## VendorDocuments

Module: **Vendors** · Schema: `vendors` · Specification: section 6.2

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `VendorId` |  | `vendors.Vendors` |
| `DocumentType` |  |  |
| `StorageReference` |  |  |
| `FileName` |  |  |
| `ContentType` |  |  |
| `SizeBytes` |  |  |
| `VerificationStatus` |  |  |
| `SubmittedAt` |  |  |
| `ReviewedBy` |  | `identity.Users` (cross-module: id only, no database foreign key) |
| `ReviewedAt` |  |  |
| `ReviewNote` |  |  |

## Stores

Module: **Stores** · Schema: `stores` · Specification: section 6.2

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `VendorId` |  | `vendors.Vendors` (cross-module: id only, no database foreign key) |
| `Name` |  |  |
| `Slug` |  |  |
| `Address` |  |  |
| `City` |  |  |
| `Province` |  |  |
| `PostalCode` |  |  |
| `PhoneNumber` |  |  |
| `MainCategory` |  |  |
| `CollectionEnabled` |  |  |
| `OperatingHours` |  |  |
| `Status` |  |  |
| `ReviewedBy` |  | `identity.Users` (cross-module: id only, no database foreign key) |
| `ReviewedAt` |  |  |
| `ReviewReason` |  |  |
| `CreatedAt` |  |  |
| `UpdatedAt` |  |  |

## StoreServiceAreas

Module: **Stores** · Schema: `stores` · Specification: section 6.2

Defines where a store can deliver. The customer-facing "can this store deliver to me?" check reads this table.

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `StoreId` |  | `stores.Stores` |
| `AreaType` | (Province, City, Suburb, PostalCode, RadiusKm) |  |
| `AreaValue` |  |  |
| `DeliveryFeeOverride` | nullable |  |
| `IsActive` |  |  |

## Categories

Module: **Catalogue** · Schema: `catalogue` · Specification: section 6.3

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `ParentCategoryId` |  | `catalogue.Categories` |
| `Name` |  |  |
| `Description` |  |  |
| `Slug` |  |  |
| `IsActive` |  |  |
| `DisplayOrder` |  |  |

## Products

Module: **Catalogue** · Schema: `catalogue` · Specification: section 6.3

A product is one store's listing. Slug is unique. Price is VAT-inclusive.

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `StoreId` |  | `stores.Stores` (cross-module: id only, no database foreign key) |
| `CategoryId` |  | `catalogue.Categories` |
| `ProductGroupId` | nullable | `catalogue.ProductGroups` |
| `Name` |  |  |
| `Slug` |  |  |
| `Description` |  |  |
| `SKU` |  |  |
| `Gtin` | nullable |  |
| `Brand` |  |  |
| `Price` |  |  |
| `CompareAtPrice` |  |  |
| `VatCategory` | (Standard, ZeroRated, Exempt) |  |
| `Status` |  |  |
| `ReviewReason` | nullable |  |
| `ReviewedBy` | nullable | `identity.Users` (cross-module: id only, no database foreign key) |
| `ReviewedAt` | nullable |  |
| `CreatedAt` |  |  |
| `UpdatedAt` |  |  |

## ProductGroups

Module: **Catalogue** · Schema: `catalogue` · Specification: section 6.3

Represents one canonical product so that listings from different stores can be compared (see 3.3.1).

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `Name` |  |  |
| `Gtin` | nullable |  |
| `CategoryId` |  | `catalogue.Categories` |
| `CreatedAt` |  |  |

## ProductImages

Module: **Catalogue** · Schema: `catalogue` · Specification: section 6.3

Image bytes are stored outside the public web root. Accept JPEG, PNG and WebP files up to 5 MB, with at most six images per product. Public access is allowed only for products that pass the publication visibility rules in Section 3.3.

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `ProductId` |  | `catalogue.Products` |
| `StorageReference` |  |  |
| `ContentType` |  |  |
| `DisplayOrder` |  |  |
| `IsPrimary` |  |  |

## ProductVariants

Module: **Catalogue** · Schema: `catalogue` · Specification: section 6.3

Introduce variants where products require different sizes, colours or other selectable attributes.

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `ProductId` |  | `catalogue.Products` |
| `SKU` |  |  |
| `Name` |  |  |
| `Attributes` |  |  |
| `PriceOverride` |  |  |
| `IsActive` |  |  |

## InventoryItems

Module: **Inventory** · Schema: `inventory` · Specification: section 6.3

Integrity rules: unique on (ProductId, StoreId, VariantId) and, because VariantId is nullable, declare the index `NULLS NOT DISTINCT` (PostgreSQL 15 and later) or use a partial index. `StoreId` duplicates `Products.StoreId`; either derive it from the product or enforce consistency with a composite foreign key. Add `CHECK (PhysicalQuantity >= 0 AND ReservedQuantity >= 0 AND PhysicalQuantity >= ReservedQuantity)`.

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `ProductId` |  | `catalogue.Products` (cross-module: id only, no database foreign key) |
| `StoreId` |  | `stores.Stores` (cross-module: id only, no database foreign key) |
| `VariantId` | nullable | `catalogue.ProductVariants` (cross-module: id only, no database foreign key) |
| `PhysicalQuantity` |  |  |
| `ReservedQuantity` |  |  |
| `UpdatedAt` |  |  |

## StockReservations

Module: **Inventory** · Schema: `inventory` · Specification: section 6.3

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `InventoryItemId` |  | `inventory.InventoryItems` |
| `CheckoutSessionId` |  | `shopping.CheckoutSessions` (cross-module: id only, no database foreign key) |
| `OrderId` | nullable | `orders.Orders` (cross-module: id only, no database foreign key) |
| `Quantity` |  |  |
| `Status` | (Active, Converted, Released, Expired) |  |
| `ExpiresAt` |  |  |
| `CreatedAt` |  |  |

## StockMovements

Module: **Inventory** · Schema: `inventory` · Specification: section 6.3

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `InventoryItemId` |  | `inventory.InventoryItems` |
| `MovementType` |  |  |
| `Quantity` |  |  |
| `Reference` |  |  |
| `CreatedAt` |  |  |
| `CreatedBy` |  | `identity.Users` (cross-module: id only, no database foreign key) |

## Carts

Module: **Shopping** · Schema: `shopping` · Specification: section 6.4

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `CustomerId` | (nullable only if guest carts are enabled) | `identity.Users` (cross-module: id only, no database foreign key) |
| `GuestToken` | nullable (guest carts only) |  |
| `Status` |  |  |
| `CreatedAt` |  |  |
| `UpdatedAt` |  |  |

## CartItems

Module: **Shopping** · Schema: `shopping` · Specification: section 6.4

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `CartId` |  | `shopping.Carts` |
| `ProductId` |  | `catalogue.Products` (cross-module: id only, no database foreign key) |
| `StoreId` |  | `stores.Stores` (cross-module: id only, no database foreign key) |
| `VariantId` |  | `catalogue.ProductVariants` (cross-module: id only, no database foreign key) |
| `Quantity` |  |  |
| `UnitPriceAtAddition` |  |  |
| `AddedAt` |  |  |

## CheckoutSessions

Module: **Shopping** · Schema: `shopping` · Specification: section 6.4

Holds the validated quote between "quote" and "confirm", and links stock reservations to a checkout.

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `CustomerId` |  | `identity.Users` (cross-module: id only, no database foreign key) |
| `CartSnapshot` | (jsonb) |  |
| `DeliveryAddressSnapshot` |  |  |
| `QuoteTotals` | (jsonb) |  |
| `IdempotencyKey` |  |  |
| `Status` | (Quoted, Confirmed, Expired, Cancelled) |  |
| `QuoteExpiresAt` |  |  |
| `CreatedAt` |  |  |

## Orders

Module: **Orders** · Schema: `orders` · Specification: section 6.5

This is the parent customer order.

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `OrderNumber` |  |  |
| `CustomerId` |  | `identity.Users` (cross-module: id only, no database foreign key) |
| `DeliveryAddressSnapshot` |  |  |
| `Subtotal` |  |  |
| `DeliveryTotal` |  |  |
| `DiscountTotal` |  |  |
| `VatTotal` | (included in GrandTotal) |  |
| `GrandTotal` |  |  |
| `Currency` |  |  |
| `PaymentStatus` |  |  |
| `OrderStatus` |  |  |
| `CreatedAt` |  |  |
| `UpdatedAt` |  |  |

## VendorOrders

Module: **Orders** · Schema: `orders` · Specification: section 6.5

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `OrderId` |  | `orders.Orders` |
| `VendorId` |  | `vendors.Vendors` (cross-module: id only, no database foreign key) |
| `StoreId` |  | `stores.Stores` (cross-module: id only, no database foreign key) |
| `VendorOrderNumber` |  |  |
| `Subtotal` |  |  |
| `DeliveryFee` |  |  |
| `CommissionAmount` |  |  |
| `VendorPayableAmount` |  |  |
| `DeliveryMethod` | (Courier, StoreCollection) |  |
| `AcceptanceDeadline` |  |  |
| `Status` |  |  |
| `CreatedAt` |  |  |
| `UpdatedAt` |  |  |

## OrderItems

Module: **Orders** · Schema: `orders` · Specification: section 6.5

> `CommissionAmount` and `VendorPayableAmount` on a vendor order are a snapshot of the terms that applied when the order was placed. The authoritative financial record is kept in the payment allocation and ledger tables (Section 9.7).

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `VendorOrderId` |  | `orders.VendorOrders` |
| `ProductId` |  | `catalogue.Products` (cross-module: id only, no database foreign key) |
| `ProductNameSnapshot` |  |  |
| `SKUSnapshot` |  |  |
| `UnitPrice` |  |  |
| `Quantity` |  |  |
| `LineTotal` |  |  |
| `VatRate` |  |  |
| `VatAmount` |  |  |
| `VariantSnapshot` |  |  |

## OrderStatusHistory

Module: **Orders** · Schema: `orders` · Specification: section 6.5

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `OrderId` | nullable | `orders.Orders` |
| `VendorOrderId` | nullable (exactly one of OrderId and VendorOrderId must be set; enforce with a CHECK constraint) | `orders.VendorOrders` |
| `PreviousStatus` |  |  |
| `NewStatus` |  |  |
| `ChangedBy` | nullable for system-originated status updates |  |
| `Reason` |  |  |
| `CreatedAt` |  |  |

## Payments

Module: **Payments** · Schema: `payments` · Specification: section 6.6

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `OrderId` |  | `orders.Orders` (cross-module: id only, no database foreign key) |
| `Provider` |  |  |
| `ProviderTransactionReference` |  |  |
| `Amount` |  |  |
| `Currency` |  |  |
| `Status` |  |  |
| `IdempotencyKey` |  |  |
| `CreatedAt` |  |  |
| `UpdatedAt` |  |  |

## PaymentTransactions

Module: **Payments** · Schema: `payments` · Specification: section 6.6

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `PaymentId` |  | `payments.Payments` |
| `TransactionReference` |  |  |
| `TransactionType` |  |  |
| `Amount` |  |  |
| `Status` |  |  |
| `ProviderResponseReference` |  |  |
| `CreatedAt` |  |  |

## PaymentAllocations

Module: **Payments** · Schema: `payments` · Specification: section 6.6

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `PaymentId` |  | `payments.Payments` |
| `VendorOrderId` |  | `orders.VendorOrders` (cross-module: id only, no database foreign key) |
| `GrossAmount` |  |  |
| `DeliveryAmount` |  |  |
| `CommissionAmount` |  |  |
| `FeesAmount` |  |  |
| `NetAmount` |  |  |
| `Status` |  |  |

## Refunds

Module: **Payments** · Schema: `payments` · Specification: section 6.6

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `PaymentId` |  | `payments.Payments` |
| `VendorOrderId` | nullable | `orders.VendorOrders` (cross-module: id only, no database foreign key) |
| `OrderItemId` | nullable (item-level refunds) | `orders.OrderItems` (cross-module: id only, no database foreign key) |
| `Amount` |  |  |
| `Reason` |  |  |
| `ProviderReference` |  |  |
| `Status` |  |  |
| `CreatedAt` |  |  |

## DeliveryProviders

Module: **Deliveries** · Schema: `deliveries` · Specification: section 6.7

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `Name` |  |  |
| `Code` |  |  |
| `IsActive` |  |  |
| `ConfigurationReference` |  |  |

## DeliveryQuotes

Module: **Deliveries** · Schema: `deliveries` · Specification: section 6.7

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `CheckoutSessionId` |  | `shopping.CheckoutSessions` (cross-module: id only, no database foreign key) |
| `StoreId` |  | `stores.Stores` (cross-module: id only, no database foreign key) |
| `DeliveryProviderId` |  | `deliveries.DeliveryProviders` |
| `Amount` |  |  |
| `ProviderQuoteReference` |  |  |
| `ExpiresAt` |  |  |

## Deliveries

Module: **Deliveries** · Schema: `deliveries` · Specification: section 6.7

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `VendorOrderId` |  | `orders.VendorOrders` (cross-module: id only, no database foreign key) |
| `DeliveryProviderId` |  | `deliveries.DeliveryProviders` |
| `TrackingReference` |  |  |
| `CollectionAddressSnapshot` |  |  |
| `DeliveryAddressSnapshot` |  |  |
| `DeliveryFee` |  |  |
| `Status` |  |  |
| `EstimatedDeliveryAt` |  |  |
| `CreatedAt` |  |  |
| `UpdatedAt` |  |  |

## DeliveryEvents

Module: **Deliveries** · Schema: `deliveries` · Specification: section 6.7

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `DeliveryId` |  | `deliveries.Deliveries` |
| `Status` |  |  |
| `Description` |  |  |
| `ProviderEventReference` |  |  |
| `OccurredAt` |  |  |

## WebhookEvents

Module: **Payments** · Schema: `payments` · Specification: section 6.8

Unique on (Provider, ProviderEventId) where the provider supplies an event id, and on (Provider, PayloadHash) where it does not.

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `Provider` |  |  |
| `ProviderEventId` | nullable |  |
| `PayloadHash` |  |  |
| `EventType` |  |  |
| `Status` | (Received, Processed, Failed) |  |
| `ReceivedAt` |  |  |
| `ProcessedAt` | nullable |  |

## OutboxMessages

Module: **Platform** · Schema: `platform` · Specification: section 6.8

| Column | Notes | References |
|---|---|---|
| `Id` |  |  |
| `Type` |  |  |
| `Payload` | (jsonb) |  |
| `CreatedAt` |  |  |
| `ProcessedAt` | nullable |  |
| `Attempts` |  |  |
