# ShopZA design system

Status: baseline, extracted from the approved prototype ([prototype/website/index.html](../../prototype/website/index.html)) on 18 December 2026. Rule: **we always use our own design** ([ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md)). Every screen is built from the tokens and components on this page. No third-party UI kit's look, no ad-hoc colours, no one-off buttons.

Values live in code at [packages/design-tokens](../../packages/design-tokens/tokens.css). The prototype class name is given for each component so the build can be checked against it. If this page and the prototype disagree, the prototype wins and this page is corrected.

## 1. Principles

1. **Product first.** Products, prices and stores are the visual heroes; chrome stays quiet (white cards on a light grey page).
2. **One accent.** Orange is the only action colour. Navy is structure. Green and red mean good and bad, nothing else.
3. **Compare at a glance.** Prices are bold and large; best price and savings are green; stock warnings are red.
4. **Calm and consistent.** The same card, radius, border and spacing everywhere. No decorative variety between customer, vendor and admin screens.
5. **Mobile-first behaviour.** Everything works from 360 px width upward.

## 2. Colour

| Token | Value | Use |
|---|---|---|
| `--navy` | `#101828` | Header, footer, dark buttons, active filter chips, page hero bands |
| `--navy-2` | `#1b2640` | End of the hero gradient |
| `--navy-strip` | `#0a101d` | Thin strip above the header |
| `--navy-line` | `#243049` | Dividers inside dark areas |
| `--orange` | `#ea7c0b` | Primary buttons, links, active nav, badges, focus accent, "ZA" in the logo |
| `--orange-dark` | `#c96907` | Primary hover; orange text on a light orange tint |
| `--orange-light` | `#fff4e5` | Soft orange backgrounds (icon tiles, orange label) |
| `--orange-wash` | `#fff8ee` | Selected option row, cart store header |
| `--amber` | `#f59e0b` | Star ratings, end of the "sell" band gradient |
| `--bg` | `#f7f7f8` | Page background |
| `--surface` | `#ffffff` | Cards, inputs, tables, panels |
| `--surface-2/3/4` | `#f3f4f6` `#fafafa` `#f9fafb` | Hover fills, table headers, suggestion hover |
| `--ink` | `#111827` | Main text, toast background |
| `--ink-2`, `--ink-3` | `#374151` `#4b5563` | Secondary text, long descriptions |
| `--muted` | `#6b7280` | Helper text, field labels, meta lines |
| `--muted-2` | `#9ca3af` | Placeholders, inactive icons and steps |
| `--on-dark`, `--on-dark-muted` | `#cbd5e1` `#94a3b8` | Text on navy |
| `--line` | `#e8eaee` | Card, table and section borders |
| `--line-input` | `#d1d5db` | Input and ghost-button borders |
| `--green` | `#15803d` | Success, open, in stock, savings, best price, delivered |
| `--green-light`, `--green-wash`, `--green-row` | `#dcfce7` `#ecfdf3` `#f4fbf6` | Success label, savings note, best-price row |
| `--red` | `#dc2626` | Errors, closed, low stock, favourite heart |
| `--red-light` | `#fee2e2` | Error and closed label background |

**Product tile tints.** Each product image sits on a soft two-tone pastel gradient chosen per product or category (for example grey, rose, mint, indigo, sky, amber tints from the prototype's data). With real photos, the same tint remains behind transparent or letterboxed images. Tints are decoration only and never carry meaning.

**Rules.** Do not introduce a new colour. Status meaning is never conveyed by colour alone (add text or an icon). See section 12 for contrast.

## 3. Typography

| Item | Spec |
|---|---|
| Font | `Inter`, falling back to system UI fonts (`--font`). Bundle Inter locally (no external font request, for speed and POPIA reasons) |
| Base | 14 px, line height 1.45 |
| Hero headline | 46 px, weight 800, letter-spacing -1.5 px, line height 1.05 (34 px on mobile). The highlighted word is orange |
| Page title (`h1`) | 22 to 30 px, weight 700 to 800, tracking -0.3 to -0.6 px; vendor and store hero 26 px |
| Section heading (`h2`) | 21 px, tracking -0.3 px; sell band 26 px |
| Card title | 14.5 to 15 px, weight 700 |
| Price | 18 px weight 800 on cards, 34 px weight 800 on the product page, 19 px weight 800 for the cart total |
| Helper and meta | 12 to 12.5 px, `--muted` |
| Field label | 12 px, weight 600, `--muted` |
| Button | Weight 700; 14 px (12.5 px small) |
| Label (pill) | 11 px, weight 700 |
| Logo | 24 px, weight 800, tracking -0.5 px; "Shop" in the surrounding text colour and "ZA" in orange |

## 4. Space, shape and elevation

- **Container:** max 1200 px, 20 px side gutter. Section vertical rhythm about 30 px.
- **Gaps:** 4, 6, 8, 10, 12, 14, 16, 18, 20, 24, 30 px as used by the prototype. Prefer 8, 12, 16, 24.
- **Radius:** cards and tables 14 px; buttons and search 11 px (small 9 px); inputs 10 px; option rows 12 px; large panels, product image and sell band 20 px; filter chips 20 px; labels and badges 10 px; avatars and heart buttons fully round.
- **Borders:** 1 px `--line` on cards. Inputs 1 px `--line-input`. Empty states use a dashed `--line-input` border.
- **Elevation:** flat by default. Hover raises cards by 2 px with `--shadow-card-hover` (tiles `--shadow-tile-hover`). Dropdowns `--shadow-dropdown`, drawer `--shadow-drawer`, hero tiles a stronger shadow. No other shadows.
- **Motion:** 0.15 s for hover and press, 0.25 s for the drawer and toast. Respect reduced-motion settings.
- **Breakpoints:** max-width 1000 px (tablet) and 700 px (mobile). See section 9.

## 5. Icons and imagery

- Icons are the prototype's inline outline SVG set: 20 px, 1.9 px stroke, round caps and joins, `currentColor`. Add new icons in the same style; do not mix in a filled or third-party icon pack.
- Emoji in the prototype are placeholders for product and category art (Appendix A.2 of the specification). Production uses real product photos and designed category icons in the same outline style, on the tinted tiles.
- Images: product tile ratio about 1 : 0.85, product page image about 1 : 0.9 with 20 px radius; always provide alt text; lazy-load below the fold.

## 6. Components

For each component: where it is used, variants, and states. "Class" is the prototype's class name. Every component handles keyboard focus, hover, disabled, loading and error where relevant.

### 6.1 Buttons

| Variant | Class | Look | Use |
|---|---|---|---|
| Primary | `.btn` | Orange fill, white bold text, 11 px radius, 11 x 18 px padding | The single main action on a screen: Add to cart, Checkout, Place order, Search, Register shop |
| Secondary (ghost) | `.btn.ghost` | White fill, `--line-input` border, ink text | Alternative actions: View cart, Continue shopping, Cancel |
| Dark | `.btn.dark` | Navy fill, white text | Actions on light panels that need weight without competing with orange, for example vendor "Mark as Packed" |
| On orange band | `.sellband .btn` | White fill, dark-orange text | Only on the orange "Sell on ShopZA" band |
| Small | `.btn.sm` | 7 x 12 px padding, 12.5 px text, 9 px radius | Table rows, cards, dense areas |
| Block | `.btn.block` | Full width | Mobile forms, drawer footer, summary panels |
| Icon button | `.hbtn`, `.heart`, `.qty button` | Transparent with hover tint; heart is a 32 px white circle | Header actions, wishlist, quantity stepper |
| Text link | `.sh a`, inline links | Orange, weight 700 | "See all", secondary navigation |

States: hover darkens (`--orange-dark`, ghost goes to `--surface-2`); disabled is 45 % opacity with no pointer events; loading shows a spinner and disables the button (to be added to the prototype). Rules: one primary button per view region; button text is a verb; never two orange buttons side by side.

### 6.2 Labels, pills, badges and chips

| Component | Class | Look | Use |
|---|---|---|---|
| Status label, positive | `.pill.open` | Green text on `--green-light` | Open, In stock, Delivered, Paid |
| Status label, negative | `.pill.closed` | Red text on `--red-light` | Closed, Out of stock, Failed, Rejected |
| Status label, neutral or in progress | `.pill.o` | Dark orange on `--orange-light` | Preparing, Packed, Pending, tags such as "Best price" |
| Count badge | `.badge` | Orange circle, white 10 px bold number | Cart and wishlist counts in the header |
| Filter chip | `.active-f a` | Navy fill, white 12 px text, 20 px radius | Applied filters, removable |
| Savings note | `.save` | `--green-wash` background, green bold text | "You save R..." |
| Stars | `.stars` | `--amber` characters with rating number in muted text | Ratings |
| Stock note | `.low`, `.ok` | Red or green semibold text | "Only 2 left", "In stock" |
| Free delivery | `.free` | Green bold | Free delivery text |

Order and delivery statuses map to labels: positive (green) for delivered or collected, neutral (orange) for in progress, negative (red) for rejected, failed, cancelled. One status vocabulary everywhere; labels use the names in [flow documentation](../architecture/03-checkout-order-and-payment-flows.md).

### 6.3 Form controls

| Component | Class | Notes |
|---|---|---|
| Text field and select | `.fld` | Label above (12 px muted, semibold), field below: white, 1 px `--line-input`, 10 px radius, 11 x 12 px padding |
| Focus | | Border becomes orange with `--focus-ring` (3 px soft orange glow). Never remove focus styling |
| Error | `.fld.err` | Red border and a red 11.5 px message under the field. Messages say what to do ("Enter a valid cellphone number") |
| Option row (radio card) | `.opt` | Bordered 12 px card with a custom radio dot; selected gets orange border and `--orange-wash` background; right-aligned price. Used for delivery method and payment method |
| Checkbox and radio | `.fg` | Native control with `accent-color` orange |
| Price range | `.pr2` | Two small inputs with a dash |
| Quantity stepper | `.qty` | Bordered 10 px group with minus, number, plus; 32 px targets |
| Search box | `.sbox` | White 44 px bar in the navy header: category select on the left, input, orange square go button; live suggestions dropdown below |
| Location select | `.loc` | Orange pin icon and bold select in the header |
| Form layout | `.fr` | Two columns, one column on mobile |

### 6.4 Cards and panels

| Component | Class | Notes |
|---|---|---|
| Panel | `.box`, `.card2`, `.sum` | White, 1 px `--line`, 14 px radius, 20 px padding; heading 16 px |
| Product card | `.pc` | Tinted image area with tag top-left and heart top-right; name, price (with "from" in small muted text), store line, green "compare" line; primary button pinned to the bottom. Lifts 2 px on hover |
| Category tile | `.ctile` | White square with large icon above a 13 px semibold label; orange border and lift on hover; 8 across on desktop, 4 on mobile |
| Store card | `.sc` | Orange-light icon tile, store name, meta line (area, rating), open or closed label |
| Cart store group | `.grp` | One card per store: orange-wash header with store name and delivery note, product lines, footer with free-delivery progress bar |
| Cart line | `.ln` | 64 px thumbnail, name and store, quantity stepper, price, "Remove" link |
| Order summary | `.sum` | Sticky panel: rows, dashed divider, bold total, primary block button |
| KPI card | `.kpi` | Small muted caption over a 26 px bold figure (vendor and admin dashboards) |
| Benefit and step cards | `.ben`, `.how` | Icon or numbered orange circle, heading, muted paragraph |
| Sell band | `.sellband` | Orange-to-amber gradient, white text, white button |
| Page hero | `.phero` | Navy band with icon tile, title and subtitle (store and vendor pages) |
| Home hero | `.hero` | Navy gradient with orange highlight word, call-to-action buttons, three figures (shops, products, cities), product collage |
| Trust strip | `.trust` | Four icon-and-text items under the hero |

### 6.5 Navigation and chrome

| Component | Class | Notes |
|---|---|---|
| Top strip | `.strip` | Darkest navy, 12 px text: delivery promise on the left, links (Sell on ShopZA, Vendor dashboard, Help) on the right; links hidden on mobile |
| Header | `header.main` | Sticky navy bar: logo, search box, location, account, wishlist, cart with count badge |
| Category nav | `nav.cats` | White bar under the header; items 13 px semibold; active or hover turns orange with a 2 px orange underline; scrolls sideways on mobile |
| Breadcrumbs | `.crumbs` | 12.5 px muted; hover orange |
| Section header | `.sh` | Heading left, orange "See all" link right |
| Footer | `footer` | Navy, four columns (logo and one-line description, Shop, Sell, Support), copyright line |
| Cart drawer | `#drawer` with `#ov` | Right-hand panel (max 420 px) over a 45 % black overlay; header, scrolling lines, footer with totals and buttons |
| Toast | `#toast` | Dark pill centred at the bottom, white 13 px text, fades in and out |
| Progress steps | `.steps` | Horizontal tracker; done steps green, upcoming grey |
| Progress bar | `.bar` | 6 px rounded track with green fill (free-delivery progress) |

### 6.6 Data display

| Component | Class | Notes |
|---|---|---|
| Compare table | `.cmpt` | White rounded table; header row `--surface-3` with 12 px muted headings; best-price row tinted `--green-row`; price cell 18 px bold; wraps in a horizontally scrolling container on mobile |
| Data table | `table.tb` | Same style for vendor and admin lists; inline editing uses small bordered inputs |
| Empty state | `.empty` | Dashed border box, large icon, dark heading, muted explanation, one primary or ghost button |
| Confirmation | `.done` | Large green check circle, headline, order reference |
| Filter panel | `.side` and `.fg` | White sticky panel on desktop, collapsible "Filters" summary on mobile |

### 6.7 States every screen must show

Loading (skeleton blocks in `--surface-2`, no spinners over whole pages), empty (6.6), error (message with a retry button), success (toast or confirmation), offline or failed request (inline message, keep entered data), no results (suggest clearing filters).

**Unavailable page (approved by the owner on 18 December 2026):** For a known page that is not available yet, use the existing `.empty` panel with a decorative compass, the heading “Page not available yet”, a short explanation, and one primary link back to home or the relevant dashboard. Preview `#/unavailable` and `#/vendor-unavailable` in the website prototype, and `#/unavailable` in the admin prototype after its sample sign-in. This is separate from a missing-page 404 or a temporary server error; do not use it to hide either. It must not be built into the applications until approved.

**Customer registration and email verification (approved by the owner on 18 December 2026, with the owner-requested User ID removal, password confirmation and numeric verification):** The website prototype shows a centred `.box` with the existing `.fld`, `.fr` and block `.btn` components. Preview `#/register`, `#/registration-pending`, `#/verify-email` and `#/email-verified`; the `-error` and `-loading` preview routes show the form states. Password confirmation must match before submission and is not sent to the API. The pending copy does not disclose whether an email belongs to an account. New emails contain a 12-digit verification code. Error and loading feedback are inline and announced; an implementation must retain entered fields after a failed request and must not put verification codes in URLs.

**Resend verification code (approved by the owner on 19 December 2026):** Preview `#/verify-email`, then follow its resend link. The flow reuses the centred panel, email field and block button, with inline error, throttling and loading states and a generic confirmation that does not reveal whether an account exists. A countdown shows when another resend can be requested; the resend button is disabled until it ends. The prototype does not send an email.

**Customer sign-in (approved by the owner on 18 December 2026):** Preview `#/login`, `#/login-error`, `#/login-throttled` and `#/login-loading`. The existing centred panel, labelled fields and block button are reused. Error feedback is generic and inline; the form links to registration. The preview does not authenticate.

**Customer sign-out (approved by the owner on 18 December 2026):** Preview `#/session-preview` and its `-error`, `-loading`, `-check-error` and `-signed-out` variants. A signed-in customer has a Sign out action in the header; loading disables it, errors are announced inline, and success leads to a signed-out confirmation with a sign-in link. A failed session check offers a retry without assuming the customer is signed out. These are sample-only states, not real session changes.

### 6.8 Administration components (approved 18 December 2026)

The admin portal prototype adds the components below. They reuse the existing tokens, radius, type and button, pill, badge, box, KPI and table styles. The owner approved the admin prototype on 18 December 2026, so these components are binding like the rest of the design ([ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md)). Any change starts in the prototype.

| Component | Class | Notes |
|---|---|---|
| Admin header | `header.main` with `.envtag` | Same navy header as the website; an orange "ADMIN" tag after the logo so staff always know which site they are in |
| Global search | `.gsearch` | Dark translucent field in the header; results drop down as a `.menu` |
| Account and alert menus | `.menu`, `.hbtn`, `.avatar` | White dropdown, 14 px radius, shadow; avatar is an orange circle with initials |
| Sidebar navigation | `.shell`, `.navs` | 248 px white column, grouped by small grey uppercase headings; active item orange on `--orange-l` with a left bar; count badges for work waiting. Below 1000 px it becomes a drawer opened from a menu button |
| Page header | `.ph` | 26 px title, muted subtitle, action buttons on the right |
| Toolbar | `.tools` | Search field, filter selects and a result count above a table |
| Pagination | `.pager` | Showing X to Y of Z, with numbered square buttons; current page filled orange |
| Tabs | `.tabs` | Underlined text tabs; active tab orange with an orange underline |
| Alert banner | `.alert` (`.red`, `.green`) | Tinted box with icon, bold title and one line of explanation. Used for blocked actions and for open decisions |
| Detail list | `.dl` | Two-column label and value list inside a `.box` |
| Two-column layout | `.cols` (`.eq`) | Main content 2 parts, side panel 1 part; stacks below 1000 px |
| Table cell with tile | `.cell-main` | 36 px tinted tile (emoji or avatar) plus bold name and muted second line |
| Status timeline | `.timeline` | Vertical line with orange dots, status in bold, who and why below, time in muted text. Append-only |
| Bar chart | `.chart` | Orange bars with day labels; for daily totals |
| Horizontal bars | `.hbars` | Label and value above a thin navy bar |
| Switch | `.switch` | 42 by 24 px toggle; grey off, orange on. Needs `role="switch"` and a label |
| Category tree | `.tree` | Indented rows with a left rule; each row has a switch and small ghost buttons |
| Modal | `.modalwrap`, `.modal` | White 18 px radius dialog with header, body and footer; sensitive actions include a required reason field. Closes with Escape, the close button or the backdrop |
| Lock note | `.lock` | Small muted "SuperAdministrator only" note next to disabled controls |
| Sign-in page | `.login` | Navy gradient page with a white card; two-step code field uses large spaced digits |
| Skeleton | `.skel` | Pulsing grey block for loading; stops for reduced motion |

Rules for admin screens:

- A destructive or sensitive action always asks for a written reason of at least 10 characters, and the reason is saved in the audit log.
- A button that cannot be used is disabled and says why (a title, or a note beside it). It is never hidden without explanation.
- Money is shown as `R1 234,56` (South African format), dates as `18 Dec 2026`.
- Each list has search, filters, a result count, pagination and an empty state that offers "Clear filters".

### 6.9 Vendor and customer screen components (approved 18 December 2026; the QR picture, key box and recovery codes box approved 20 December 2026)

New components used by [`prototype/vendor/`](../../prototype/vendor/index.html) and [`prototype/customer-screens/`](../../prototype/customer-screens/index.html). They follow sections 2 to 5 and were approved by the owner on 18 December 2026 (D14).

| Component | Use |
|---|---|
| Stepper (`.stepper`) | Progress through onboarding (four steps) and through an order (awaiting, accepted, preparing, ready, handed over). Done steps green, current orange |
| Document drop box (`.drop`) | Upload with states: empty, accepted (green), refused (red) and the reason. PDF, JPG or PNG up to 5 MB |
| Image grid (`.imgs`) | Up to six product photos, first is main, "Make main" and remove buttons, dashed add tile |
| Countdown pill (`.cd`) | Time left to accept an order. Turns red under three hours. Text always says what to do, never colour alone |
| Chips (`.chips`, `.chip`) | Delivery areas and categories, removable with a labelled button |
| Opening-hours grid (`.hrs`) | Day, open time, close time, open switch |
| Stock input (`.stk`) | Inline number field in tables. Red when stock is five or fewer |
| Status card (`.stat`) | Large icon and sentence for application states (waiting, rejected, approved) |
| Text area | Multi-line field with the same label, focus and error style as other fields |
| Agreement box (`.agree`) | Scrolling legal text with a required tick box beneath it |
| Notification item (`.nit`) | Icon, title, summary, time, unread dot |
| Password rules (`.rules`, `.strength`) | Live checklist and strength bar under a new-password field |
| Message banner (`.alert`, with blue variant) | Checkout and order messages with the action beside the message |
| Cookie banner (`#cookie`) and settings dialog | Bottom notice and a settings dialog with switches |
| Email frame (`.mail`) | Layout of every email: logo bar, one action, footer |
| Spinner (`.spin`) | Redirect and pending payment waiting. Stops for reduced motion |
| Refund timeline (`.tl`) | Done, current and future steps with dates |
| QR picture and key box (`.qr`, `.keybox`) | Authenticator set-up for administrators. The prototype draws a sample picture, never a real code |
| Recovery codes box (`.rcodes`) | Ten one-time codes shown once, with copy and download buttons and a required "I saved them" tick box |

## 7. Writing style

- South African English (colour, cellphone, programme), plain words, short sentences.
- Currency `R599` or `R1 099` (rand sign, space as thousands separator, no decimals when whole; two decimals when cents exist).
- Dates `18 December 2026`; times 24-hour.
- Sentence case for headings and buttons. Buttons start with a verb. Errors say what to do, never blame the customer.
- Delivery and returns wording matches the legal pages once approved (specification section 10.5).

## 8. Page templates

Home, listing with filters, product with compare table, store directory and store page, cart, checkout (contact, delivery, payment, summary), order confirmation and tracking, vendor registration, vendor dashboard (KPIs, stock and price table, orders to fulfil), help. These exist in the prototype and are binding. The admin portal templates are proposed in `prototype/admin/` and are binding once approved (section 6.8). Templates the prototype lacks are listed in section 11.

## 9. Responsive behaviour

| Width | Behaviour |
|---|---|
| Above 1000 px | Four-column product grid, eight category tiles across, two-column listing, cart and checkout with sticky summary, hero collage visible |
| 700 to 1000 px | Two-column product grid, four category tiles across, single-column product page, cart, checkout and listing, filters collapse into a summary, location select hidden |
| Below 700 px | Search box on its own row, category select hidden, header labels hidden (icons only), strip links hidden, hero 34 px, single-column forms, cart lines wrap, stores and cards stack |

## 10. Using the design in code

- Tokens come from `packages/design-tokens`. Tailwind's theme is generated from them; Tailwind's default palette is not used.
- Components live in a shared UI package (`packages/ui`, created in Phase 1), one component per item in section 6, named after the component (`Button`, `Pill`, `Field`, `ProductCard` and so on), with variants as props. Apps import them; apps do not restyle them.
- Each component has a visual test (screenshot) compared against the prototype, and accessibility checks.
- A story or gallery page lists every component and state; it is the working reference for designers and developers.
- New component or variant: first add it to the prototype, get approval, then add it here and to the package.

## 11. Gaps to design before they are built

Every gap below has a design in a prototype, and all of them were approved by the owner on 18 December 2026 ([readiness items A16 and A21](../process/readiness-checklist.md), decisions D12 to D15). Anything new still starts as a prototype change that the owner approves ([ADR-0013](../decisions/0013-prototype-is-the-ui-reference.md)).

| Gap | Design | Status | Needed by |
|---|---|---|---|
| Customer registration, email verification, sign-in | `prototype/website/` | Approved 18 December 2026 | Phase 2 |
| Customer sign-out, unavailable pages | `prototype/website/` | Approved 18 December 2026 | Phase 1 and 5 |
| Administration portal | [`prototype/admin/`](../../prototype/admin/index.html), [admin portal design](admin-portal.md) | Approved 18 December 2026 | Phase 3 (approvals), Phase 10 |
| Vendor onboarding, store and service-area management, product create and edit with images, inventory, order handling with acceptance countdown and reject-with-reason | [`prototype/vendor/`](../../prototype/vendor/index.html), [vendor portal design](vendor-portal.md) | Approved 18 December 2026 | Phase 3, 4 and 8 |
| Password reset, account settings | [`prototype/customer-screens/`](../../prototype/customer-screens/index.html), [customer screens design](customer-screens.md) | Approved 18 December 2026 | Phase 2 |
| Legal and policy pages, cookie notice | same | Approved 18 December 2026 (wording is placeholder, D26 and C4) | Phase 6 and before launch |
| Delivery quote expiry, price change and stock change messages in checkout | same | Approved 18 December 2026 | Phase 6 |
| Payment redirect, pending, failed and cancelled states | same | Approved 18 December 2026 | Phase 7 |
| Customer cancel and refund screens | same | Approved 18 December 2026 | Phase 8 |
| Notifications list and email templates | same | Approved 18 December 2026 | Phase 6 to 8 |
| Loading skeletons, error, offline, 404 and signed-out pages | same | Approved 18 December 2026 | Phase 1 and 5 |
| Mobile app navigation (bottom bar from the mobile prototype) | `prototype/mobile-app/` | Exists; not reviewed for the app | Future mobile app |
| Payout statements, vendor returns handling, vendor team members, vendor reports | none | Not designed | Phase 8 to 10 |

## 12. Accessibility notes and known issues

The specification requires WCAG-aligned accessibility (section 11.5). The owner decided on 21 December 2026 to fix the orange (D31): the prototypes now use a darker orange `#b45309` (hover `#9a4f05`) for button fills and orange text, and keep the bright orange `#ea7c0b` for the logo, the hero highlight and decoration. The first rows below show the ratios of the earlier colours; the changed prototypes are awaiting owner approval, and the design tokens package changes after that. The other issues are recorded for later decisions. Contrast ratios were calculated from the prototype colours.

| Combination | Ratio | WCAG AA need | Where it appears |
|---|---|---|---|
| White text on orange `#ea7c0b` | 2.84 : 1 | 4.5 : 1 (3 : 1 only for large text) | Every primary button, count badges, step numbers |
| Orange text on white | 2.84 : 1 | 4.5 : 1 | "See all" links, active category nav, hover links |
| White on primary hover `#c96907` | 3.81 : 1 | 4.5 : 1 | Primary hover state |
| Dark orange on orange-light | 3.51 : 1 | 4.5 : 1 | Neutral status label |
| Red on red-light | 3.95 : 1 | 4.5 : 1 | Negative status label |
| White on amber `#f59e0b` | 2.15 : 1 | 3 : 1 (large) | Right end of the sell band gradient |
| Placeholder and inactive grey `#9ca3af` on white | 2.54 : 1 | 4.5 : 1 (placeholders and text) | Placeholders, upcoming steps |
| Muted `#6b7280` on page grey `#f7f7f8` | 4.52 : 1 | 4.5 : 1 | Passes narrowly |
| Ink, navy, muted on white, green on white and on light green, on-dark text | 4.5 to 17.7 : 1 | 4.5 : 1 | Pass |

**Decision needed from the owner** (record in the [decision log](../decisions/decision-log.md) once taken): keep the orange exactly as approved and accept the accessibility risk, or approve a darker orange for text and button fills (a darker brand-consistent orange passes 4.5 : 1 with white), changed in the prototype first. Until decided, build with the approved colours, and meet the rest of WCAG regardless: visible focus on every control, full keyboard operation, labels on all fields, alt text, meaning never by colour alone, tap targets at least 32 px (44 px preferred on mobile), and reduced-motion support.
