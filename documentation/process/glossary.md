# Glossary

| Term | Meaning |
|---|---|
| ADR | Architecture decision record: a short document recording one significant decision |
| Allocation | The part of one payment that belongs to one vendor order, after commission and fees |
| Cart | A customer's selection of products, possibly from several stores |
| Checkout session | The validated quote held between "quote" and "confirm" |
| Commission | ShopZA's share of a vendor order |
| Cooling-off period | The 7-day right to cancel an online purchase (ECTA section 44), with exceptions |
| ECTA | Electronic Communications and Transactions Act |
| Idempotency key | A client-supplied value that makes a repeated request return the original result instead of repeating the action |
| Integration event | A message from one module to others, delivered through the outbox |
| Ledger | Append-only record of financial movements; corrections are new entries |
| Marketplace | A platform where independent vendors sell; ShopZA is one |
| Modular monolith | One deployable application split into modules with strict boundaries |
| Outbox | A table written in the same transaction as a change, from which events and side effects are delivered reliably |
| Parent order | The customer's whole purchase from one checkout |
| PAIA | Promotion of Access to Information Act |
| POPIA | Protection of Personal Information Act |
| Verified purchase | A review label meaning the customer bought and received the product through ShopZA |
| Product group | One canonical product, so listings from different stores can be compared |
| Product (listing) | One store's offer of a product, with its own price and stock |
| Quote (delivery) | A time-limited delivery price from a provider |
| Reservation | Stock held for a checkout for a limited time |
| Safety buffer | Stock held back from online sale to absorb physical-shop sales |
| Store | A physical shop belonging to a vendor |
| Vendor | A business that sells through ShopZA; owns one or more stores |
| Vendor order | The part of a parent order belonging to one store |
| VendorStaff | A user acting for a vendor with limited permissions |
| Webhook | A call from a provider to ShopZA reporting an event (payment, delivery) |
| ZAR | South African rand |
