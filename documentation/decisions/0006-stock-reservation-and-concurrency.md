# ADR-0006: Stock reservations with expiry and database-level concurrency control

- **Status:** Accepted (from specification, section 3.11)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
Two customers can try to buy the last unit at the same moment, and a customer may abandon checkout. Vendors also sell from physical shops, so stock held by ShopZA can drift.

## Decision
- Inventory is per store: `PhysicalQuantity` and `ReservedQuantity`; available = physical minus reserved.
- Each reservation is its own row in `StockReservations` with `ExpiresAt` and a status (Active, Converted, Released, Expired).
- Reserve with one conditional statement (`UPDATE ... SET reserved_quantity = reserved_quantity + @qty WHERE physical_quantity - reserved_quantity >= @qty`); zero rows affected means insufficient stock. `xmin` optimistic concurrency is the alternative where a read-modify-write is unavoidable.
- `CHECK` constraints: `reserved_quantity >= 0` and `physical_quantity >= reserved_quantity`.
- When reserving several lines, update rows in a consistent order (for example by inventory item id) to avoid deadlocks.
- Confirmed payment converts the reservation into a deduction (physical quantity reduced, reservation closed). Failed or expired payment releases it. A background job releases expired reservations.
- Every stock change writes a `StockMovements` row.
- A per-store safety buffer holds back stock from online sale, and vendors can reject an order if the item is no longer physically available (automatic refund).
- Reservation expiry length and the buffer default are business decisions ([decision log](decision-log.md)). Make them configuration, not constants.
- An integration test with real PostgreSQL buys the last unit concurrently and proves exactly one succeeds.

## Consequences
- Overselling is prevented by the database, not by application timing.
- Abandoned checkouts hold stock until expiry, so the expiry length trades conversion against availability.
