# ADR-0013: The approved prototype is the UI reference

- **Status:** Accepted (decided by the project owner, 18 December 2026)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
A clickable website prototype (`prototype/website/index.html`) and an earlier mobile-style prototype (`prototype/mobile-app/index.html`) were built and approved. Without a rule, an implementation team or AI assistant tends to substitute a generic UI kit or redesign screens, and the product drifts from what was approved.

## Decision
**The ShopZA user interface must always use the approved prototype, and ShopZA always uses its own design.**

1. **Binding:** layout, navigation, page structure, visual language (colours, typography, spacing, iconography, components), wording and user flows of the website prototype, for the customer, vendor and administration web applications.
2. **Not binding:** the placeholder behaviour listed in [specification Appendix A.2](../requirements/ShopZA-Specification-v1.2.md) (for example flat delivery pricing, simulated payment, emoji instead of photos, sample data, any-status vendor buttons). Real behaviour follows the specification.
3. **Code is not reused.** The prototype is single-file vanilla HTML and JavaScript. Its design is rebuilt as React and TypeScript components.
4. **Own design system.** The buttons, labels, form controls, cards, navigation, colours, typography, spacing, shadows and icons are recorded in the [design system](../design/design-system.md), and the visual values in [packages/design-tokens](../../packages/design-tokens/tokens.css). Every screen uses only those. No third-party UI kit's look is used, and no one-off colours, buttons or components are made.
5. **Single source of design:** the design tokens (colours, typography, radii, shadows, breakpoints, motion) are extracted from the prototype into `packages/design-tokens`. In Phase 1 the base components in the design system are built as a shared UI package that the three apps consume. Apps do not hardcode visual values and do not add another component library whose look would override the prototype.
6. **Gaps:** screens the prototype does not show (administration portal, account settings, legal pages, empty and error states, any new feature) are first designed with the components of the design system, in the prototype's visual language, added to the prototype and approved by the project owner, then built.
7. **Changes:** a UI change starts as a change to the prototype, approved by the project owner. The prototype and the application are then kept in step.
8. **Review:** every UI pull request is compared side by side with the prototype. Visual review is part of the definition of done.
9. The mobile prototype is the reference for the future mobile app; the website prototype is the reference for the web applications.

## Consequences
- Consistent product that matches what was approved; less design debate during development.
- Design work for missing screens must happen before their build phase (listed in the [readiness checklist](../process/readiness-checklist.md)).
- Tailwind CSS is still used (ADR-0002), but its theme is generated from the prototype's tokens rather than its defaults.
- The prototype must be kept in the repository and maintained as the design source of truth.

## Alternatives considered
- Use a third-party component library's default look: faster, but departs from the approved design. Not chosen.
- Treat the prototype as inspiration only: allows drift. Not chosen.
