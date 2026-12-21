# ADR-0016: Delivery through the Bob Go aggregator

- **Status:** Accepted (decided by the project owner, 20 December 2026), with items to confirm with Bob Go (C7)
- **Date:** 2026-12-20
- **Deciders:** ShopZA project owner

## Context
ShopZA needs to quote, book and track deliveries for orders from many vendors, each shipping from their own address, and to offer store collection and collection points. Decision O4 listed The Courier Guy, Uber Direct, Bob Go and PUDO as candidates. Dealing with each courier separately means one contract, one integration and one set of rates per courier.

Bob Go is a South African shipping platform that connects several couriers behind one dashboard and one open API. Its published features include rates from several couriers, waybills, collection requests, tracking, multi-location shipping, returns management and rates at checkout. Its public pages list The Courier Guy, SkyNet, Internet Express, Pargo, RAM and Fastway among partners (partner lists change; confirm current ones). Sources are listed in the [specification review notes](../requirements/ShopZA-Specification-Review-Notes.md) and on bobgo.co.za.

## Decision
1. **ShopZA integrates delivery through Bob Go** for door-to-door couriers and, where Bob Go offers them, collection points and lockers.
2. **ShopZA holds the Bob Go account** and books parcels from each vendor's store address. Vendors do not need courier accounts. (Assumed; confirm in C7.)
3. **The provider stays behind an interface** (`IDeliveryProvider` or equivalent in the Deliveries module) so that Bob Go can be replaced or a second provider added without changing orders or checkout.
4. **The checkout shows the live Bob Go quote for each vendor order** (D23), held for 15 minutes. ShopZA books and pays the courier, so delivery charges are not part of a vendor's payout. The details are decided in D32: the exact quote is passed on with no margin, ShopZA absorbs any difference to the final courier charge, there is no free delivery at launch, and with no quote available the customer can choose collection. If Bob Go cannot give ShopZA quote access (C7), D23 is reopened and a zone or flat-rate table is used.
5. **Secrets** (API keys, tokens) are configuration, never committed ([ADR-0009](0009-hosting-on-afrihost-with-docker.md)). The sandbox is used until the agreement is signed.
6. **Webhooks and tracking events** go through the existing outbox and webhook de-duplication rules ([ADR-0007](0007-outbox-idempotency-and-webhooks.md)).

## Consequences
- One agreement and one integration instead of one per courier. Coverage and prices are those of Bob Go's courier partners.
- Bob Go becomes a processor of customer and vendor names, addresses and phone numbers. Add it to the [compliance register](../process/compliance-register.md) and sign a POPIA operator agreement (C5).
- Bob Go is a middleman: its fees and its availability affect ShopZA. Courier claims for lost or damaged parcels may go through Bob Go first.
- Uber Direct (same-day delivery) and direct courier contracts remain possible later behind the same interface.
- Phase 9 is no longer blocked by O4. It still needs C7 answered. Live quotes need each product's weight and parcel size, which the catalogue does not hold yet.

## Alternatives considered
- **Contract The Courier Guy directly:** one courier, direct rates, but no price comparison and a second contract needed for any other courier.
- **Each vendor brings their own courier:** little for ShopZA to sign, but no single checkout quote and uneven service.
- **Uber Direct first:** good for same-day local delivery, covers only some areas, not a general parcel service.

## Review trigger
Bob Go's marketplace terms or fees do not fit ShopZA (C7), service quality falls below the agreed level, or volume makes direct courier contracts cheaper.
