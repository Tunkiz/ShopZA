# ShopZA - GitHub Copilot Instructions

ShopZA is a South African multi-vendor e-commerce marketplace.

The platform allows customers to discover and purchase products from
multiple physical stores through one shopping cart and one checkout.

## Architecture

- Use a modular monolith.
- Backend: ASP.NET Core Web API with .NET 10 LTS.
- Language: C#.
- Database: PostgreSQL.
- ORM: Entity Framework Core.
- Frontend: React and TypeScript.
- Frontend build tool: Vite.
- Use REST APIs under /api/v1.
- Hosting: self-managed Linux on Afrihost, run as Docker containers. Do not use cloud-vendor SDKs or services; use abstractions such as IFileStorage.
- Web authentication: secure cookie sessions (see documentation/decisions/0008).
- Accepted architecture decisions are in documentation/decisions/. Follow them; propose a new ADR rather than silently deviating.

## Business Rules

- A vendor can own multiple stores.
- A product belongs to one store.
- Customers can add products from multiple stores to one cart.
- One customer checkout creates one parent order.
- A parent order contains multiple vendor orders.
- Each vendor order is fulfilled independently.
- Each vendor order can have a separate delivery.
- Vendors can only manage their own stores, products and orders.
- Customers can only access their own account and orders.
- Only approved vendors can sell products.
- Product stock must be validated before checkout.
- Payment processing must be idempotent.
- Payment webhooks must be verified.
- Historical order information must use snapshots.
- Customer-facing prices are VAT-inclusive; store the VAT rate and amount on every order line.
- Stock is reserved with an expiry at checkout and deducted only when payment is confirmed.
- Vendors can only trigger validated status transitions; the backend owns the order lifecycle.
- Checkout confirmation and payment initiation require an idempotency key.
- Do not hardcode any decision listed in Section 18 of the specification before it has been agreed.

## Backend Standards

- Keep controllers thin.
- Keep business logic in application services.
- Use dependency injection.
- Use DTOs for API contracts.
- Never expose database entities directly.
- Use asynchronous operations.
- Validate requests server-side.
- Implement authorization on every protected endpoint.
- Return errors as RFC 9457 problem details.
- Use transactions for critical business operations.
- Write unit and integration tests.

## Frontend Standards

- Use React functional components.
- Use TypeScript.
- Use reusable components.
- Use TanStack Query for server state.
- Use React Hook Form and Zod.
- Handle loading, error and empty states.
- The UI must always use the approved ShopZA prototype (prototype/website/index.html): same layout, navigation, visual language, wording and flows. Do not redesign or restyle screens, and do not substitute another UI kit's look.
- ShopZA always uses its own design. Use only the components, colours, typography and spacing in documentation/design/design-system.md, with values from packages/design-tokens. Do not hardcode colours, fonts, radii or shadows, and do not add a third-party component library or icon pack whose look would show.
- Buttons: one primary (orange) per region; secondary is ghost (white, bordered); dark for weighty secondary actions; small and block variants as defined. Status labels use the green, red and orange pill variants only. Forms use the labelled field, error and option-row patterns as defined.
- Create a new component only after it is designed in the prototype and added to the design system.
- If a screen is not in the prototype, stop and ask for it to be designed in the prototype's style first. Prototype placeholder behaviour (Appendix A.2 of the specification) is not a requirement.
- Make all pages responsive.

## Security

- Never hardcode credentials.
- Never expose secrets in frontend code.
- Never store card information.
- Verify payment webhooks.
- Enforce resource ownership.
- Validate uploaded files.
- Implement audit logging for sensitive operations.

## Development Approach

Implement one feature at a time.

Before implementing a feature:
1. Understand its requirements.
2. Identify affected modules.
3. Identify database changes.
4. Define API contracts.
5. Implement backend.
6. Implement frontend.
7. Add tests.
8. Verify functionality.

Do not implement microservices.
Do not invent business rules.
Do not generate the entire platform in one operation.
