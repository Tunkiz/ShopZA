# ADR-0007: Transactional outbox, idempotency keys and webhook de-duplication

- **Status:** Accepted (from specification, sections 3.8, 4.6 and 6.8)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
Checkout and payments cross the network (payment provider, couriers, email) and any call can be retried or arrive twice. Browsers close mid-payment, and providers send duplicate webhooks.

## Decision
1. **Outbox.** Integration events and side effects (emails, notifications, delivery bookings) are written to `OutboxMessages` in the same database transaction as the change that caused them. A background worker reads, delivers and marks them processed. Delivery is at least once, so every handler is idempotent.
2. **Idempotency keys.** `POST /checkout/confirm`, `POST /payments/initiate` and refund endpoints require an `Idempotency-Key` header. Repeating a request with the same key returns the original result and never creates a second order or payment. Keys are stored with the request outcome (`CheckoutSessions.IdempotencyKey`, `Payments.IdempotencyKey`).
3. **Webhooks.** Each provider notification is recorded in `WebhookEvents` before processing, de-duplicated by (provider, provider event id) or, where there is no id, (provider, payload hash). The handler performs every provider-documented check (signature, amount and currency match, server-to-server confirmation where offered). The browser redirect never marks an order paid.
4. **Reconciliation.** A scheduled job compares pending payments with the provider so that "payment succeeded but the browser closed" and "webhook never arrived" are both recovered.

## Consequences
- No lost or doubled orders and payments under retries.
- Extra tables and a worker process, and the discipline that every handler is safe to run twice.
- The worker may run inside the API process at first, but is written so it can run as a separate container.
