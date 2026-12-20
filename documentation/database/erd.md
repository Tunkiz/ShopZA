---
title: Entity relationship diagrams
status: generated
---

# Entity relationship diagrams

> Generated from the specification by `scripts/generate-docs.py`. Do not edit by hand. Primary and foreign keys only; all columns are in the [data dictionary](data-dictionary.md). Tables from other modules appear where a relationship crosses a module boundary; those relationships are logical (id only, no database foreign key). See [database design](database-design.md).

## Identity and customers

```mermaid
erDiagram
  Users {
    uuid Id PK
  }
  Roles {
    uuid Id PK
  }
  UserRoles {
    uuid UserId PK,FK
    uuid RoleId PK,FK
  }
  AdminInvitations {
    uuid Id PK
    uuid InvitedBy FK
    uuid TargetUserId FK
    uuid EnrollingUserId FK
  }
  AdminMfaRecoveryCodes {
    uuid Id PK
    uuid UserId FK
  }
  CustomerAddresses {
    uuid Id PK
    uuid CustomerId FK
  }
  Users ||--o{ UserRoles : "UserId"
  Roles ||--o{ UserRoles : "RoleId"
  Users ||--o{ AdminInvitations : "InvitedBy"
  Users ||--o{ AdminInvitations : "TargetUserId"
  Users ||--o{ AdminInvitations : "EnrollingUserId"
  Users ||--o{ AdminMfaRecoveryCodes : "UserId"
  Users ||--o{ CustomerAddresses : "CustomerId"
```

## Vendors and stores

```mermaid
erDiagram
  Users {
    uuid Id PK
  }
  Vendors {
    uuid Id PK
    uuid ReviewedBy FK
  }
  VendorUsers {
    uuid Id PK
    uuid VendorId FK
    uuid UserId FK
  }
  VendorDocuments {
    uuid Id PK
    uuid VendorId FK
    uuid ReviewedBy FK
  }
  Stores {
    uuid Id PK
    uuid VendorId FK
    uuid ReviewedBy FK
  }
  StoreServiceAreas {
    uuid Id PK
    uuid StoreId FK
  }
  Users ||--o{ Vendors : "ReviewedBy"
  Vendors ||--o{ VendorUsers : "VendorId"
  Users ||--o{ VendorUsers : "UserId"
  Vendors ||--o{ VendorDocuments : "VendorId"
  Users ||--o{ VendorDocuments : "ReviewedBy"
  Vendors ||--o{ Stores : "VendorId"
  Users ||--o{ Stores : "ReviewedBy"
  Stores ||--o{ StoreServiceAreas : "StoreId"
```

## Catalogue and inventory

```mermaid
erDiagram
  Stores {
    uuid Id PK
    uuid VendorId FK
    uuid ReviewedBy FK
  }
  Categories {
    uuid Id PK
    uuid ParentCategoryId FK
  }
  Products {
    uuid Id PK
    uuid StoreId FK
    uuid CategoryId FK
    uuid ProductGroupId FK
    uuid ReviewedBy FK
  }
  ProductGroups {
    uuid Id PK
    uuid CategoryId FK
  }
  ProductImages {
    uuid Id PK
    uuid ProductId FK
  }
  ProductVariants {
    uuid Id PK
    uuid ProductId FK
  }
  InventoryItems {
    uuid Id PK
    uuid ProductId FK
    uuid StoreId FK
    uuid VariantId FK
  }
  StockReservations {
    uuid Id PK
    uuid InventoryItemId FK
    uuid CheckoutSessionId FK
    uuid OrderId FK
  }
  StockMovements {
    uuid Id PK
    uuid InventoryItemId FK
    uuid CreatedBy FK
  }
  Categories ||--o{ Categories : "ParentCategoryId"
  Stores ||--o{ Products : "StoreId"
  Categories ||--o{ Products : "CategoryId"
  ProductGroups ||--o{ Products : "ProductGroupId"
  Categories ||--o{ ProductGroups : "CategoryId"
  Products ||--o{ ProductImages : "ProductId"
  Products ||--o{ ProductVariants : "ProductId"
  Products ||--o{ InventoryItems : "ProductId"
  Stores ||--o{ InventoryItems : "StoreId"
  ProductVariants ||--o{ InventoryItems : "VariantId"
  InventoryItems ||--o{ StockReservations : "InventoryItemId"
  InventoryItems ||--o{ StockMovements : "InventoryItemId"
```

## Shopping and checkout

```mermaid
erDiagram
  Users {
    uuid Id PK
  }
  Stores {
    uuid Id PK
    uuid VendorId FK
    uuid ReviewedBy FK
  }
  Products {
    uuid Id PK
    uuid StoreId FK
    uuid CategoryId FK
    uuid ProductGroupId FK
    uuid ReviewedBy FK
  }
  StockReservations {
    uuid Id PK
    uuid InventoryItemId FK
    uuid CheckoutSessionId FK
    uuid OrderId FK
  }
  Carts {
    uuid Id PK
    uuid CustomerId FK
  }
  CartItems {
    uuid Id PK
    uuid CartId FK
    uuid ProductId FK
    uuid StoreId FK
    uuid VariantId FK
  }
  CheckoutSessions {
    uuid Id PK
    uuid CustomerId FK
  }
  DeliveryQuotes {
    uuid Id PK
    uuid CheckoutSessionId FK
    uuid StoreId FK
    uuid DeliveryProviderId FK
  }
  Users ||--o{ Stores : "ReviewedBy"
  Stores ||--o{ Products : "StoreId"
  Users ||--o{ Products : "ReviewedBy"
  CheckoutSessions ||--o{ StockReservations : "CheckoutSessionId"
  Users ||--o{ Carts : "CustomerId"
  Carts ||--o{ CartItems : "CartId"
  Products ||--o{ CartItems : "ProductId"
  Stores ||--o{ CartItems : "StoreId"
  Users ||--o{ CheckoutSessions : "CustomerId"
  CheckoutSessions ||--o{ DeliveryQuotes : "CheckoutSessionId"
  Stores ||--o{ DeliveryQuotes : "StoreId"
```

## Orders, payments and refunds

```mermaid
erDiagram
  Users {
    uuid Id PK
  }
  Orders {
    uuid Id PK
    uuid CustomerId FK
  }
  VendorOrders {
    uuid Id PK
    uuid OrderId FK
    uuid VendorId FK
    uuid StoreId FK
  }
  OrderItems {
    uuid Id PK
    uuid VendorOrderId FK
    uuid ProductId FK
  }
  OrderStatusHistory {
    uuid Id PK
    uuid OrderId FK
    uuid VendorOrderId FK
  }
  Payments {
    uuid Id PK
    uuid OrderId FK
  }
  PaymentTransactions {
    uuid Id PK
    uuid PaymentId FK
  }
  PaymentAllocations {
    uuid Id PK
    uuid PaymentId FK
    uuid VendorOrderId FK
  }
  Refunds {
    uuid Id PK
    uuid PaymentId FK
    uuid VendorOrderId FK
    uuid OrderItemId FK
  }
  Users ||--o{ Orders : "CustomerId"
  Orders ||--o{ VendorOrders : "OrderId"
  VendorOrders ||--o{ OrderItems : "VendorOrderId"
  Orders ||--o{ OrderStatusHistory : "OrderId"
  VendorOrders ||--o{ OrderStatusHistory : "VendorOrderId"
  Orders ||--o{ Payments : "OrderId"
  Payments ||--o{ PaymentTransactions : "PaymentId"
  Payments ||--o{ PaymentAllocations : "PaymentId"
  VendorOrders ||--o{ PaymentAllocations : "VendorOrderId"
  Payments ||--o{ Refunds : "PaymentId"
  VendorOrders ||--o{ Refunds : "VendorOrderId"
  OrderItems ||--o{ Refunds : "OrderItemId"
```

## Deliveries

```mermaid
erDiagram
  VendorOrders {
    uuid Id PK
    uuid OrderId FK
    uuid VendorId FK
    uuid StoreId FK
  }
  DeliveryProviders {
    uuid Id PK
  }
  DeliveryQuotes {
    uuid Id PK
    uuid CheckoutSessionId FK
    uuid StoreId FK
    uuid DeliveryProviderId FK
  }
  Deliveries {
    uuid Id PK
    uuid VendorOrderId FK
    uuid DeliveryProviderId FK
  }
  DeliveryEvents {
    uuid Id PK
    uuid DeliveryId FK
  }
  DeliveryProviders ||--o{ DeliveryQuotes : "DeliveryProviderId"
  VendorOrders ||--o{ Deliveries : "VendorOrderId"
  DeliveryProviders ||--o{ Deliveries : "DeliveryProviderId"
  Deliveries ||--o{ DeliveryEvents : "DeliveryId"
```
