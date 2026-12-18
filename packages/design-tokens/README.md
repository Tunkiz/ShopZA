# @shopza/design-tokens

The ShopZA visual values (colours, radii, shadows, type, layout) extracted from the approved prototype. All three web apps and the shared UI package read these; nothing in an app hardcodes a colour, radius, shadow or font. See [design system](../../documentation/design/design-system.md) and [ADR-0013](../../documentation/decisions/0013-prototype-is-the-ui-reference.md).

- `tokens.css`: CSS custom properties (the form used by components).
- `tokens.json`: the same values for tooling (Tailwind theme, tests). Keep the two files identical in meaning.

Changing a value means changing the prototype first, with the project owner's approval.
