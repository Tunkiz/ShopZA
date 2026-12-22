# 3. Checkout, order and payment flows

Status: baseline, with open points marked **[open: Ox]**, which refer to the [decision log](../decisions/decision-log.md). Sources: specification sections 3.6 to 3.13 and 9. Decisions: [ADR-0005](../decisions/0005-parent-and-vendor-order-model.md), [ADR-0006](../decisions/0006-stock-reservation-and-concurrency.md), [ADR-0007](../decisions/0007-outbox-idempotency-and-webhooks.md).

## 1. Checkout in two steps: quote, then confirm

`POST /checkout/quote` validates and prices; `POST /checkout/confirm` (with an `Idempotency-Key`) commits. Between the two, the quote is held in `CheckoutSessions` and delivery quotes in `DeliveryQuotes`, both with expiry.

```mermaid
sequenceDiagram
  autonumber
  actor Cust as Customer
  participant API as API (Shopping)
  participant Cat as Catalogue
  participant Inv as Inventory
  participant Del as Deliveries
  participant DB as PostgreSQL
  Cust->>API: POST /checkout/quote (address)
  API->>Cat: validate products and current prices
  API->>Inv: check available stock per store
  API->>Del: get delivery quote per store
  Del-->>API: quotes with expiry
  API->>DB: save CheckoutSession and DeliveryQuotes
  API-->>Cust: totals, VAT, delivery per store, quote expiry
  Cust->>API: POST /checkout/confirm (Idempotency-Key)
  API->>DB: BEGIN
  API->>DB: same key seen? return stored result
  API->>DB: revalidate prices and quote expiry
  API->>DB: reserve stock (conditional update, ordered rows)
  API->>DB: create parent order and vendor orders (Pending Payment)
  API->>DB: write outbox OrderCreated
  API->>DB: COMMIT
  API-->>Cust: order reference, payment details
```

If any step fails (price changed, stock gone, quote expired), nothing is committed and the customer gets a specific problem response so the cart can be corrected. Step 9 onward in specification section 3.7 happens in the single transaction shown.

The quote endpoint snapshots the current available cart lines and VAT categories. Customer-facing item prices remain VAT-inclusive with no separate VAT amount shown. Quotes are scoped to the signed-in customer or guest cart token and expire after 15 minutes. `IDeliveryQuoteProvider` is currently backed by an unavailable stub until Bob Go quote access is confirmed; click-and-collect can be quoted when every store supports it.

Confirmation is customer-authenticated and idempotent. It revalidates the quote, cart and delivery quote, reserves inventory, creates one parent order with one vendor order per store, snapshots VAT per item, clears the purchased cart lines and writes `OrderCreated` to the transactional outbox. The configured standard VAT rate uses the technical defaults in ADR-0011; an adviser must confirm the rate and rounding before launch. Commission and vendor payable snapshots remain unset until the commission policy is configured. Confirmation does not initiate payment; that is Phase 7.

## 2. Payment

The payment provider is Paystack with provider-native splits ([ADR-0012](../decisions/0012-payment-model-and-provider.md)); the flow below is provider-neutral so it does not change if the provider does. The browser redirect never marks an order paid; only a verified provider notification, or reconciliation, does.

The Phase 7 persistence foundation adds payment records with idempotency keys and a webhook inbox de-duplicated by provider event ID or payload hash. It does not initiate payments or process webhook state transitions. Provider split/allocation, refund and reconciliation behavior remains gated on the written provider and commission confirmations; unverified notifications must never advance orders.

```mermaid
sequenceDiagram
  autonumber
  actor Cust as Customer
  participant API as API (Payments)
  participant Prov as Payment provider
  participant Ord as Orders
  participant Inv as Inventory
  participant Fin as Finance
  Cust->>API: POST /payments/initiate (Idempotency-Key)
  API->>Prov: create payment (hosted page, 3-D Secure)
  Prov-->>API: redirect details
  API-->>Cust: redirect to provider page
  Cust->>Prov: pays on provider's page
  Prov-->>API: webhook
  API->>API: record in WebhookEvents, de-duplicate, verify signature, amount, currency
  API->>Ord: event PaymentConfirmed (outbox)
  Ord->>Ord: vendor orders to Awaiting Vendor Acceptance
  Ord->>Inv: event: convert reservations to deductions
  Ord->>Fin: event: record allocations and ledger entries
  Prov-->>Cust: redirect back to ShopZA
  Cust->>API: GET /payments/{id} (shows confirmed or pending)
```

Failure paths:

| Situation | Handling |
|---|---|
| Customer closes the browser after paying | Webhook still arrives and confirms; reconciliation job catches a missed webhook |
| Webhook arrives twice | `WebhookEvents` uniqueness stops the second from being processed |
| Webhook fails verification | Rejected and logged, no state change |
| Payment fails or is abandoned | `PaymentFailed`: orders to Payment Failed, reservations released |
| Reservation expires before payment confirms | Payment is still recorded; Orders decides: re-check stock, otherwise refund. Stock is reserved for 15 minutes (D24) |
| Payment confirms but the paid amount differs from the order | Flag for administrator, do not advance orders |

Whether payment is captured before or after vendor acceptance, and how a card authorisation is held in the meantime, is decided (D20): the customer pays at checkout, Paystack splits the payment at once, and the vendor has 24 hours to accept. If the vendor rejects or does not accept in time, the vendor order is cancelled and refunded. There is no authorise-and-capture.

## 3. Vendor order state machine

Status ownership: the **vendor** drives acceptance and preparation and hands over store-collection orders; **delivery events** drive collection by courier through to delivery; the **system** drives payment outcomes, acceptance timeout and refund completion. Vendors never send a free-form status; each action endpoint is one transition.

```mermaid
stateDiagram-v2
  [*] --> PendingPayment
  PendingPayment --> AwaitingVendorAcceptance: payment confirmed (system)
  PendingPayment --> PaymentFailed: payment failed or expired (system)
  PendingPayment --> Cancelled: customer cancels
  AwaitingVendorAcceptance --> Accepted: vendor accepts
  AwaitingVendorAcceptance --> Rejected: vendor rejects (reason)
  AwaitingVendorAcceptance --> Cancelled: customer cancels or acceptance window passes
  Accepted --> Preparing: vendor starts preparing
  Accepted --> Cancelled: vendor cancels (reason)
  Preparing --> ReadyForCollection: vendor marks ready
  Preparing --> Cancelled: vendor cancels (reason)
  ReadyForCollection --> Collected: courier collects, or vendor confirms store collection
  Collected --> OutForDelivery: delivery event
  OutForDelivery --> Delivered: delivery event
  OutForDelivery --> DeliveryFailed: delivery event
  DeliveryFailed --> OutForDelivery: administrator re-attempt
  DeliveryFailed --> RefundPending: administrator
  Rejected --> RefundPending
  Cancelled --> RefundPending: if paid
  Cancelled --> [*]: if never paid
  RefundPending --> Refunded: provider confirms refund
  Delivered --> [*]
  Refunded --> [*]
  PaymentFailed --> [*]
```

The transition table with actors is in specification section 3.12 and stays the contract; this diagram is the same table drawn out. It follows D20 (payment first, then acceptance) and D25 (refunds by an administrator after delivery in the first release).

The vendor order API lists only orders belonging to the authenticated, approved vendor. Each action locks the vendor order, validates the documented transition, records immutable status history and writes `VendorOrderStatusChanged` to the outbox in one transaction. Vendors can confirm collection only for `StoreCollection`; courier delivery statuses remain owned by delivery events. The customer and commission amounts are not exposed in this API.

The delivery lifecycle boundary applies only normalized, verified updates to `Courier` vendor orders: courier collection, out-for-delivery, delivery completion or delivery failure. Repeated updates for the current status are no-ops, while invalid transitions are rejected. Each accepted change writes status history (with no user actor for system updates) and a `VendorOrderStatusChanged` outbox event atomically. A future provider adapter must verify and de-duplicate its webhook before calling this boundary; no Bob Go API, payload, booking, quote or tracking behavior is assumed while C7 remains open.

## 4. Parent order status (derived)

Never set directly. Computed from payment state and vendor order statuses:

| Parent status | When |
|---|---|
| Pending Payment | Payment not yet confirmed |
| Processing | Paid and at least one vendor order is still in progress |
| Partially Completed | Some vendor orders finished (delivered or collected), others still in progress |
| Completed | Every vendor order is delivered, collected by the customer, or ended by cancellation or refund |
| Cancelled | All vendor orders cancelled before payment or fulfilment |
| Partially Refunded / Refunded | Some or all paid vendor orders refunded |

If stored for query speed, it is a projection updated in the same transaction as the vendor order change.

## 5. Rejection and refund of one vendor order

```mermaid
sequenceDiagram
  autonumber
  actor V as Vendor
  participant Ord as Orders
  participant Pay as Payments
  participant Inv as Inventory
  participant N as Notifications
  V->>Ord: POST /vendors/me/orders/{id}/reject (reason)
  Ord->>Ord: validate transition, write OrderStatusHistory
  Ord->>Pay: event VendorOrderRejected (outbox)
  Ord->>Inv: event: return stock
  Ord->>N: event: tell customer
  Pay->>Pay: refund = that vendor order's items + its delivery fee
  Pay->>Pay: call provider refund (Idempotency-Key)
  Pay->>Ord: event RefundCompleted
  Ord->>Ord: vendor order to Refunded, parent status re-derived
```

Other vendor orders in the same parent order are unaffected.

## 6. Delivery per vendor order

```mermaid
sequenceDiagram
  autonumber
  participant Ord as Orders
  participant Del as Deliveries
  participant Prov as Delivery provider
  Ord->>Del: event VendorOrderReadyForCollection
  Del->>Prov: CreateBooking (IDeliveryProvider)
  Prov-->>Del: tracking reference
  Prov-->>Del: webhook: driver assigned, collected, in transit, delivered or failed
  Del->>Del: record DeliveryEvents (de-duplicated)
  Del->>Ord: event DeliveryStatusChanged
  Ord->>Ord: advance vendor order status
```

Delivery fees come from the quote the customer saw. The quote is live from Bob Go and held for 15 minutes (D23). The customer pays the exact quote with no margin and no free-delivery rule at launch. If the booking cost differs, ShopZA absorbs the difference (D32). Store collection is a full checkout option (D22) and skips the Deliveries module: the vendor confirms hand-over.

## 7. Cancellation and returns

Customers can cancel only vendor orders not yet accepted (specification section 7.7). After acceptance, the returns and refund policy applies and must honour the 7-day cooling-off right for online purchases. In the first release an administrator issues refunds after delivery (D25); see the [compliance register](../process/compliance-register.md).
