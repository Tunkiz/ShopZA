# ADR-0011: Money, VAT, time and identifier conventions

- **Status:** Accepted as technical defaults; the rounding rule is to be confirmed with a tax adviser
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Decision
- Identifiers: UUIDs, time-ordered (UUIDv7, `Guid.CreateVersion7()`) for index locality. Human-readable order references (for example `SZ-10001`, vendor order `SZ-10001-A`) are separate columns.
- Money: `numeric(12,2)` in the database and `decimal` in code. Never floating point. Every table holding money has a currency column (ZAR for now).
- Prices shown to customers are VAT-inclusive. VAT is calculated from the VAT-inclusive amount, using the product's VAT category (Standard, ZeroRated, Exempt), and stored per order line (rate and amount).
- Rounding: round each line to two decimals using round-half-away-from-zero; totals are sums of rounded lines.
- Time: `timestamptz`, stored and transmitted in UTC (ISO 8601). Conversion to South African time happens in the user interface.
- Order history is immutable: order lines hold snapshots of name, price, SKU, VAT and variant.
- Financial history is append-only (`LedgerEntries`): corrections are new entries, never updates.
- The current VAT standard rate is held in configuration, not in code. It was 15% at the time of writing; confirm it with a tax adviser.

## Consequences
- No rounding drift between displayed prices, invoices and ledger totals.
- The rounding and invoicing rules affect tax invoices, so a tax adviser must confirm them before launch ([compliance register](../process/compliance-register.md)).
