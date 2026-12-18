# 7. Coding standards

Status: baseline. Sources: specification sections 14 and 15. The same rules are given to GitHub Copilot in [copilot-instructions.md](../copilot-instructions.md) (to be copied to `.github/copilot-instructions.md` in the GitHub repository).

## Working method

One feature at a time: understand the requirement, identify affected modules, plan database changes, define API contracts, implement backend, implement frontend, add tests, verify. Do not generate the whole platform in one go, do not invent business rules, do not build microservices, and do not hardcode any open decision ([decision log](../decisions/decision-log.md)).

## Backend (C#, ASP.NET Core)

- Thin controllers or endpoints; business logic in application services; domain rules in the domain layer.
- Dependency injection throughout; asynchronous I/O; cancellation tokens passed down.
- DTOs for API contracts; never expose entities; never accept client-calculated prices or totals.
- Validate every request on the server (FluentValidation); authorise every protected endpoint with a policy and a resource check.
- Errors as RFC 9457 problem details with a stable error code and correlation id.
- Transactions around critical operations (checkout, payment confirmation, stock changes).
- Module boundaries: call other modules only through their public interfaces or events.
- No cloud-vendor SDKs in domain or application code; use abstractions (`IFileStorage`, `IDeliveryProvider`, payment provider interface, `IClock`).
- Use `decimal` for money, `DateTimeOffset` or UTC `DateTime` for time, UUIDv7 for ids.
- Logging: structured, no secrets and no unnecessary personal data.
- Nullable reference types on; warnings as errors in CI; analysers enabled.

## Database

- Migrations through EF Core; one schema per module; never edit an applied migration.
- Constraints in the database as well as in code (unique, check, foreign keys within a module).
- Name tables and columns consistently with the [data dictionary](../database/data-dictionary.md).
- Index for the queries you run; justify each index; review slow queries.
- Soft-delete or archive anything with order history; never physically delete a product that has been ordered.

## Frontend (React, TypeScript)

- Functional components, strict TypeScript, no `any` without a comment.
- Server state with TanStack Query; forms with React Hook Form and Zod; shared schemas in `packages/`.
- Every screen handles loading, error and empty states.
- **The UI must always use the approved prototype** ([ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md)): same layout, navigation, visual language, wording and flows. The [design system](../design/design-system.md) defines every component and style; tokens come from [packages/design-tokens](../../packages/design-tokens/tokens.css) and components from the shared UI package. Apps never hardcode colours, fonts, radii or shadows and never add a third-party UI kit's look.
- Responsive from the start, as in the prototype.
- Accessibility: keyboard navigation, labels, contrast, focus order (WCAG).
- No secrets in the frontend; no trust in client-side checks.
- The API client is generated from the OpenAPI document, not hand-written.

## Git and review

- Trunk-based with short-lived branches; pull requests for every change.
- Conventional commit style messages (`feat:`, `fix:`, `docs:`, `chore:`).
- Every PR: tests, updated documentation if behaviour or architecture changed, an ADR if a significant decision was made.
- Generated documents ([data dictionary](../database/data-dictionary.md), [API catalogue](../api/api-catalogue.md)) are regenerated, not hand-edited.

## Definition of done

UI matches the prototype (reviewed side by side), code reviewed, tests written and passing, authorisation covered by a test, database migration included if needed, API documented through OpenAPI, accessibility checked for UI, no new warnings, documentation and ADRs updated.
