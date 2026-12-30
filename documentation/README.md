# ShopZA documentation

Everything about ShopZA that is not code. Updated 18 December 2026.

## Requirements

- [Specification v1.2](requirements/ShopZA-Specification-v1.2.md): the implementation baseline.
- [Review notes](requirements/ShopZA-Specification-Review-Notes.md): what was corrected in v1.1 and why, with verified facts and the items not verified.
- [Archive](requirements/archive/): the original v1.0 text and v1.1.

## Architecture

1. [Overview](architecture/01-overview.md): context, runtime view, structure, principles.
2. [Module catalogue](architecture/02-module-catalogue.md): modules, dependencies, events, jobs.
3. [Checkout, order and payment flows](architecture/03-checkout-order-and-payment-flows.md): sequences and state machines.
4. [Security](architecture/04-security.md)
5. [Infrastructure and environments](architecture/05-infrastructure-and-environments.md)
6. [Testing strategy](architecture/06-testing-strategy.md)
7. [Coding standards](architecture/07-coding-standards.md)
8. [Reviews module](architecture/08-reviews-module.md) (designs approved D35, points settled D37)
9. [Upload safeguards](architecture/09-upload-safeguards.md) (S10, approved design; implementation open)

## Database and API

- [Database design](database/database-design.md), [ERDs](database/erd.md) (generated), [data dictionary](database/data-dictionary.md) (generated).
- [API catalogue](api/api-catalogue.md) (generated).
- [Schema additions since specification v1.2](database/schema-additions-since-spec-v1.2.md): changes decided after the specification (parcel details, commission rules, reviews). Fold into the specification when each phase starts, then regenerate.

## Design

- [Design system](design/design-system.md): colours, typography, buttons, labels, forms, cards, navigation, states, accessibility notes. Values in [packages/design-tokens](../packages/design-tokens/).
- [Admin portal design](design/admin-portal.md): screens, roles, sensitive-action rules and open questions for the administration portal. Prototype in [prototype/admin](../prototype/admin/index.html), approved by the owner on 18 December 2026.
- [Vendor portal design](design/vendor-portal.md): screens and rules for vendor onboarding, stores, products, stock and orders. Prototype in [prototype/vendor](../prototype/vendor/index.html). Approved 18 December 2026.
- [Customer screens design](design/customer-screens.md): password reset, account settings, notifications and emails, legal pages, checkout and payment messages, cancel and refund, error pages. Prototype in [prototype/customer-screens](../prototype/customer-screens/index.html). Approved 18 December 2026.

## Decisions

- [ADR index](decisions/README.md), [template](decisions/template.md), [decision log](decisions/decision-log.md).

## AI assistant

- [Copilot instructions](copilot-instructions.md): copy to `.github/copilot-instructions.md` in the GitHub repository.

## Process

- [Implementation roadmap](process/implementation-roadmap.md)
- [Readiness checklist](process/readiness-checklist.md)
- [Compliance register](process/compliance-register.md)
- [Security review, 20 December 2026](process/security-review-2026-12-20.md)
- [Glossary](process/glossary.md)

## Rules for keeping this accurate

1. The specification is the source for requirements; generated documents are regenerated, never hand-edited (`python3 scripts/generate-docs.py`).
2. A change to architecture means an ADR, and an update to the affected architecture document in the same pull request.
3. Open business decisions live in the [decision log](decisions/decision-log.md) until decided.
4. Facts about external providers and law change. Re-verify before relying on them; the compliance register is design input, not legal advice.
