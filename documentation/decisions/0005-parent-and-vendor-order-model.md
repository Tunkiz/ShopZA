# ADR-0005: Parent order with one vendor order per store

- **Status:** Accepted (from specification, sections 3.7 and 19)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
One checkout can contain products from several stores. Each store fulfils, is paid and delivers separately, and one store failing must not cancel the others.

## Decision
- One checkout creates one parent order (`Orders`) and one vendor order (`VendorOrders`) per store.
- Order lines (`OrderItems`) belong to a vendor order and snapshot name, SKU, price, VAT rate and VAT amount.
- Each vendor order has its own status, delivery, commission and allocation of the payment.
- The parent status is derived from payment state and vendor order statuses. If it is stored, it is a projection updated in the same transaction and never edited directly.
- Vendors trigger fixed actions (accept, reject, start preparing, mark ready, confirm collected, cancel), each mapped to one validated transition. There is no free-form status endpoint. Every change is written to `OrderStatusHistory`.
- Rejection or cancellation of one paid vendor order refunds that vendor order's items and delivery fee only.

State machine and ownership: [Order, payment and checkout flows](../architecture/03-checkout-order-and-payment-flows.md).

## Consequences
- Matches how marketplaces operate, and supports partial refunds and independent delivery.
- Reporting and customer screens must always aggregate across vendor orders.
- The final transition table depends on the open decisions on vendor acceptance and returns ([decision log](decision-log.md)).
