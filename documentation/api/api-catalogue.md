---
title: API catalogue
status: generated
---

# ShopZA API catalogue

> Generated from [ShopZA-Specification-v1.2.md](../requirements/ShopZA-Specification-v1.2.md) section 7 by `scripts/generate-docs.py`. **Do not edit by hand.** Once the API exists, the OpenAPI document produced by the API project becomes the source of truth for request and response shapes; this catalogue stays as the planning view of who may call what.

Base path `/api/v1`. Errors use RFC 9457 `application/problem+json`. Endpoints marked **Idempotency-Key** require that header. The "Access" column is the planned authorization rule: it is enforced on the backend, never only in the frontend (specification section 10.1). Vendor endpoints are resource-scoped: a vendor user can only reach their own vendor, stores, products and orders.

Total endpoints: **142**.

Endpoints decided after specification v1.2 (customer reviews, proposed) are listed in the [Reviews module design](../architecture/08-reviews-module.md), section 5.


## 7.1 Authentication

| Method | Path | Module | Access | Notes |
|---|---|---|---|---|
| POST | `/api/v1/auth/register` | Identity | Public |  |
| POST | `/api/v1/auth/login` | Identity | Public |  |
| POST | `/api/v1/auth/logout` | Identity | Any signed-in user |  |
| POST | `/api/v1/auth/logout-everywhere` | Identity | Customer | Customer; CSRF required; invalidates all customer sessions |
| GET | `/api/v1/auth/sessions` | Identity | Customer | Customer; lists own active customer sessions |
| POST | `/api/v1/auth/sessions/{id}/revoke` | Identity | Customer | Customer; CSRF required; revokes another own customer session |
| POST | `/api/v1/auth/forgot-password` | Identity | Public |  |
| POST | `/api/v1/auth/change-password` | Identity | Customer | Customer; CSRF and current password required |
| POST | `/api/v1/auth/reset-password` | Identity | Public |  |
| POST | `/api/v1/auth/verify-email` | Identity | Public |  |
| POST | `/api/v1/auth/resend-verification` | Identity | Public | CSRF required; generic 202 response and 60-second per-address cooldown (`Retry-After`); 429 when throttled |
| POST | `/api/v1/auth/refresh` | Identity | Public |  |
| GET | `/api/v1/auth/me` | Identity | Any signed-in user |  |
| GET | `/api/v1/vendors/auth/antiforgery` | Vendors | Public | Public; CSRF token for vendor authentication |
| POST | `/api/v1/vendors/auth/login` | Vendors | Public | Public; CSRF required; password-only mode must be explicitly enabled |
| POST | `/api/v1/vendors/auth/mfa/verify` | Vendors | Public | Public; CSRF and password challenge required |
| GET | `/api/v1/vendors/auth/mfa` | Vendors | Vendor, VendorStaff | Vendor or VendorStaff; enrollment status |
| POST | `/api/v1/vendors/auth/mfa/enrollment` | Vendors | Vendor, VendorStaff | Vendor or VendorStaff; CSRF and current password required |
| POST | `/api/v1/vendors/auth/mfa/enrollment/confirm` | Vendors | Vendor, VendorStaff | Vendor or VendorStaff; CSRF and authenticator code required |
| POST | `/api/v1/vendors/auth/forgot-password` | Vendors | Public | Public; CSRF required; vendor recovery must be explicitly enabled |
| POST | `/api/v1/vendors/auth/reset-password` | Vendors | Public | Public; CSRF required; vendor recovery must be explicitly enabled |
| GET | `/api/v1/vendors/auth/session` | Vendors | Vendor, VendorStaff | Vendor or VendorStaff; dedicated vendor session |
| POST | `/api/v1/vendors/auth/logout` | Vendors | Vendor, VendorStaff | Vendor or VendorStaff; CSRF required |
| GET | `/api/v1/vendors/registration/options` | Vendors | Public | Public; configured legal text and policy versions |
| POST | `/api/v1/vendors/registration` | Vendors | Public | Public; CSRF and configured legal acceptance required |
| POST | `/api/v1/vendors/registration/resend` | Vendors | Public | Public; CSRF required; generic response |
| POST | `/api/v1/vendors/registration/verify` | Vendors | Public | Public; CSRF and confirmation token required |

## 7.2 Customer

| Method | Path | Module | Access | Notes |
|---|---|---|---|---|
| GET | `/api/v1/customers/profile` | Customers | Customer (own data only) |  |
| PUT | `/api/v1/customers/profile` | Customers | Customer (own data only) |  |
| GET | `/api/v1/customers/addresses` | Customers | Customer (own data only) |  |
| POST | `/api/v1/customers/addresses` | Customers | Customer (own data only) |  |
| PUT | `/api/v1/customers/addresses/{id}` | Customers | Customer (own data only) |  |
| DELETE | `/api/v1/customers/addresses/{id}` | Customers | Customer (own data only) |  |

## 7.3 Catalogue

| Method | Path | Module | Access | Notes |
|---|---|---|---|---|
| GET | `/api/v1/categories` | Catalogue | Public |  |
| GET | `/api/v1/products?categoryId={id}&search={query}` | Catalogue | Public |  |
| GET | `/api/v1/products/{productId}` | Catalogue | Public |  |
| GET | `/api/v1/products/{productId}/offers` | Catalogue | Public |  |
| GET | `/api/v1/products/{productId}/images/{imageId}` | Catalogue | Public |  |

## 7.4 Discovery

| Method | Path | Module | Access | Notes |
|---|---|---|---|---|
| GET | `/api/v1/discovery/home?city={city}&province={province}` | Discovery | Public |  |
| GET | `/api/v1/discovery/products?search={query}&categoryId={id}&brand={brand}&storeId={id}` | Discovery | Public |  |
| GET | `/api/v1/discovery/stores?search={query}&city={city}&province={province}&page={number}&pageSize={number}` | Discovery | Public |  |
| GET | `/api/v1/discovery/stores/{slug}` | Discovery | Public |  |
| GET | `/api/v1/discovery/filters` | Discovery | Public |  |

## 7.5 Shopping Cart

| Method | Path | Module | Access | Notes |
|---|---|---|---|---|
| GET | `/api/v1/cart` | Shopping | Customer (own data only) |  |
| POST | `/api/v1/cart/items` | Shopping | Customer (own data only) |  |
| PUT | `/api/v1/cart/items/{id}` | Shopping | Customer (own data only) |  |
| DELETE | `/api/v1/cart/items/{id}` | Shopping | Customer (own data only) |  |
| DELETE | `/api/v1/cart` | Shopping | Customer (own data only) |  |
| POST | `/api/v1/cart/merge` | Shopping | Customer (own data only) | only if guest carts are enabled |

## 7.6 Checkout

| Method | Path | Module | Access | Notes |
|---|---|---|---|---|
| POST | `/api/v1/checkout/validate` | Shopping | Customer (own data only) |  |
| POST | `/api/v1/checkout/quote` | Shopping | Customer or guest cart token | CSRF required; creates a 15-minute quote. Delivery quotes use the unavailable stub pending Bob Go access; collection is supported when every store enables it. |
| POST | `/api/v1/checkout/confirm` | Shopping | Customer (own data only) | **Idempotency-Key**. |
| GET | `/api/v1/checkout/{id}` | Shopping | Customer or owning guest cart token | Returns 410 after quote expiry; other carts receive 404. |

## 7.7 Orders

| Method | Path | Module | Access | Notes |
|---|---|---|---|---|
| GET | `/api/v1/orders` | Orders | Customer (own data only) |  |
| GET | `/api/v1/orders/{id}` | Orders | Customer (own data only) |  |
| GET | `/api/v1/orders/{id}/vendor-orders` | Orders | Customer (own data only) |  |
| GET | `/api/v1/orders/{id}/tracking` | Orders | Customer (own data only) |  |
| POST | `/api/v1/orders/{id}/cancel` | Orders | Customer (own data only) |  |

## 7.8 Payments

| Method | Path | Module | Access | Notes |
|---|---|---|---|---|
| POST | `/api/v1/payments/initiate` | Payments | Customer (own data only) | **Idempotency-Key**. |
| GET | `/api/v1/payments/{id}` | Payments | Customer (own data only) |  |
| POST | `/api/v1/payments/webhooks/{provider}` | Payments | Provider signature |  |
| POST | `/api/v1/deliveries/webhooks/{provider}` | Deliveries | Provider signature |  |
| GET | `/api/v1/notifications` | Notifications | Customer (own data only) |  |
| POST | `/api/v1/notifications/{id}/read` | Notifications | Customer (own data only) |  |

## 7.9 Vendor

| Method | Path | Module | Access | Notes |
|---|---|---|---|---|
| POST | `/api/v1/vendors/register` | Vendors | Signed-in user |  |
| GET | `/api/v1/vendors/me` | Vendors | VendorApplicant, Vendor, VendorStaff (vendor-scoped) |  |
| PUT | `/api/v1/vendors/me` | Vendors | VendorApplicant (own application) |  |
| POST | `/api/v1/vendors/me/submit` | Vendors | VendorApplicant (own application) | accepts the configured vendor-agreement version |
| GET | `/api/v1/vendors/me/agreement` | Vendors | VendorApplicant (own application) |  |
| POST | `/api/v1/vendors/me/documents` | Vendors | VendorApplicant (own application) | PDF/JPG/PNG, private storage, maximum 5 MB; `200` clean or `202` pending retry, `409` on a conflicting upload or changed state, `429` on rate or pending quota; response includes `scanStatus` |
| GET | `/api/v1/vendors/me/documents/{documentId}` | Vendors | VendorApplicant, Vendor (owner only) | owner only; clean files only |
| GET | `/api/v1/vendors/me/stores` | Vendors | VendorApplicant, Vendor, VendorStaff (vendor-scoped) |  |
| POST | `/api/v1/vendors/me/stores` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| PUT | `/api/v1/vendors/me/stores/{id}` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| GET | `/api/v1/vendors/me/products` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| POST | `/api/v1/vendors/me/products` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| PUT | `/api/v1/vendors/me/products/{id}` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| DELETE | `/api/v1/vendors/me/products/{id}` | Vendors | Vendor, VendorStaff (vendor-scoped) | archives the product; products with order history are never physically deleted |
| POST | `/api/v1/vendors/me/products/{id}/submit` | Vendors | Vendor, VendorStaff (vendor-scoped) | submits a complete draft for approval |
| POST | `/api/v1/vendors/me/products/{id}/images` | Vendors | Vendor, VendorStaff (vendor-scoped) | JPEG/PNG/WebP, up to 5 MB; maximum six images; `200` clean or `202` pending retry, `409` on a conflicting upload or changed state, `429` on rate or pending quota; image summaries contain `scanStatus` and a URL only when clean |
| GET | `/api/v1/vendors/me/products/{id}/images/{imageId}` | Vendors | Vendor, VendorStaff (vendor-scoped) | private image access for the owning vendor |
| GET | `/api/v1/vendors/me/inventory` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| PUT | `/api/v1/vendors/me/inventory/{id}` | Vendors | Vendor, VendorStaff (vendor-scoped) | stock and price; stock change reason required; stock changes are recorded |
| GET | `/api/v1/vendors/me/orders` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| GET | `/api/v1/vendors/me/orders/{id}` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| POST | `/api/v1/vendors/me/orders/{id}/accept` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| POST | `/api/v1/vendors/me/orders/{id}/reject` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| POST | `/api/v1/vendors/me/orders/{id}/start-preparing` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| POST | `/api/v1/vendors/me/orders/{id}/mark-ready` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| POST | `/api/v1/vendors/me/orders/{id}/confirm-collected` | Vendors | Vendor, VendorStaff (vendor-scoped) | store collection hand-over only |
| POST | `/api/v1/vendors/me/orders/{id}/cancel` | Vendors | Vendor, VendorStaff (vendor-scoped) | reason required |
| GET | `/api/v1/vendors/me/earnings` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |
| GET | `/api/v1/vendors/me/payouts` | Vendors | Vendor, VendorStaff (vendor-scoped) |  |

## 7.10 Administration

| Method | Path | Module | Access | Notes |
|---|---|---|---|---|
| GET | `/api/v1/admin/users` | Administration | Administrator, SuperAdministrator | Administrator or SuperAdministrator; paginated |
| POST | `/api/v1/admin/users/invitations` | Administration | SuperAdministrator | SuperAdministrator; CSRF and audit reason required |
| POST | `/api/v1/admin/users/{id}/mfa-recovery` | Administration | SuperAdministrator | SuperAdministrator; CSRF and audit reason required; rejects self-recovery and locking out the last active SuperAdministrator |
| POST | `/api/v1/admin/users/{id}/disable` | Administration | SuperAdministrator | SuperAdministrator; CSRF and audit reason required |
| POST | `/api/v1/admin/users/{id}/enable` | Administration | SuperAdministrator | SuperAdministrator; CSRF and audit reason required |
| PUT | `/api/v1/admin/users/{id}/role` | Administration | SuperAdministrator | SuperAdministrator; CSRF and audit reason required; Administrator or SuperAdministrator role; rejects self-changes and revokes existing admin sessions |
| POST | `/api/v1/admin/auth/invitation/enrollment` | Administration | Public (single-use invitation token) | Public; CSRF and valid, unexpired single-use invitation token |
| POST | `/api/v1/admin/auth/invitation/confirm` | Administration | Public (single-use invitation token) | Public; CSRF, valid invitation token and authenticator code |
| GET | `/api/v1/admin/vendors` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/vendors/{id}` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/vendors/{id}/documents/{documentId}` | Administration | Administrator, SuperAdministrator | private document review; clean files only |
| POST | `/api/v1/admin/vendors/{id}/documents/{documentId}/verify` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/vendors/{id}/documents/{documentId}/reject` | Administration | Administrator, SuperAdministrator | reason required |
| POST | `/api/v1/admin/vendors/{id}/approve` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/vendors/{id}/reject` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/vendors/{id}/suspend` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/products` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/products/{id}/images/{imageId}` | Administration | Administrator, SuperAdministrator | private image review |
| POST | `/api/v1/admin/products/{id}/review` | Administration | Administrator, SuperAdministrator | approve or reject; rejection reason required |
| GET | `/api/v1/admin/categories` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/categories` | Administration | Administrator, SuperAdministrator |  |
| PUT | `/api/v1/admin/categories/{id}` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/product-groups` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/product-groups` | Administration | Administrator, SuperAdministrator |  |
| PUT | `/api/v1/admin/product-groups/{id}` | Administration | Administrator, SuperAdministrator |  |
| PUT | `/api/v1/admin/products/{id}/group` | Administration | Administrator, SuperAdministrator | manual assignment or removal |
| GET | `/api/v1/admin/orders` | Administration | Administrator, SuperAdministrator | paged; exact order/payment status and search by order, vendor order, store or customer ID |
| GET | `/api/v1/admin/orders/{id}` | Administration | Administrator, SuperAdministrator | order, vendor orders, item snapshots, status history and payment attempts; customer ID and delivery city only |
| GET | `/api/v1/admin/orders/{id}` | Administration | Administrator, SuperAdministrator | Read-only order monitoring; customer ID and delivery city only |
| GET | `/api/v1/admin/payments` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/refunds` | Administration | Administrator, SuperAdministrator | **Idempotency-Key**. |
| GET | `/api/v1/admin/deliveries` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/stores` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/stores/{id}/approve` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/stores/{id}/reject` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/stores/{id}/suspend` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/customers` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/categories` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/categories` | Administration | Administrator, SuperAdministrator |  |
| PUT | `/api/v1/admin/categories/{id}` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/product-groups` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/product-groups` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/product-groups/{id}/products` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/commission-rules` | Administration | Administrator, SuperAdministrator |  |
| PUT | `/api/v1/admin/commission-rules/{id}` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/payments/{id}/refunds` | Administration | Administrator, SuperAdministrator | **Idempotency-Key**. |
| GET | `/api/v1/admin/payouts` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/disputes` | Administration | Administrator, SuperAdministrator |  |
| POST | `/api/v1/admin/disputes/{id}/resolve` | Administration | Administrator, SuperAdministrator |  |
| GET | `/api/v1/admin/analytics` | Administration | Administrator, SuperAdministrator |  |
