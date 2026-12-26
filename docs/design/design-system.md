# Design system (v0.1, approved)

The floating style is also a reusable skill: `floating-ui` in the user skills folder.


## Colour tokens

| Token | Dark | Light | Use |
|---|---|---|---|
| `bg` | `#101117` | `#F5F6FA` | screen background |
| `surface` | `#1A1C25` | `#FFFFFF` | cards, bars |
| `raised` | `#242736` | `#EDEEF6` | sheets, snackbars, icon buttons |
| `text` | `#E8E9F2` | `#1B1D2A` | primary text |
| `muted` | `#A5A9BD` | `#565B6E` | secondary text |
| `line` | `#333749` | `#DDDFEA` | borders |
| `accent` / `onAccent` | `#4F46E5` / `#FFFFFF` | same | primary buttons |
| `link` | `#A5B4FC` | `#4338CA` | accent-coloured text and icons |
| `soft` | `#2B2C57` | `#E7E7FD` | selected state |
| `ok` | `#34D399` | `#047857` | online, running |
| `danger` | `#FCA5A5` | `#B91C1C` | close, shut down, remove |

Components use tokens only, never raw colours.

## Scale

- Spacing: 4, 8, 12, 16, 20, 24, 32.
- Radius: 8 (PC controls), 12 (cards, buttons), 16 (phone cards), 28 (bottom sheet).
- Type: system font (Roboto on Android, Segoe UI Variable on Windows). Phone 12 / 14 / 16 / 18 / 24. PC 12 / 14 / 18 / 28.
- Motion: 150 ms press, 200 ms state change, 250 ms sheet and page; exits faster than entries; off when the system asks.

## Floating design language

Two layers. **Content** (tiles, lists, cards) is solid and flat. **Controls** float above it and may be frosted. Frost is never used on content and never stacked.

| Component | Phone | Windows (floating style) |
|---|---|---|
| Navigation | pill, 60 high, 16 from the bottom; icons for Apps, Control, Dock with screen-reader labels; oval marks the selection; a destination not built yet is dimmed with a "Soon" mark | pill, 56 high, 20 from the bottom; icons with labels |
| Companion button | round Search, 8 from the pill (replaces the top search field) | round Add app, 8 from the pill |
| Header | menu button, title and status pill directly on the background, no solid app bar; the menu opens the PC options drawer (no edge swipe) | title and rounded search |
| Buttons and chips | fully rounded | fully rounded |
| Cards | radius 24, solid | radius 16, solid |
| Bottom sheet | floating, 12 from the edges, radius 32, dimmed backdrop | dialog |
| Snackbar | pill, above the bar | pill, above the bar |
| Lists | scroll under the bar, with bottom padding so the last row clears it | same |

- **Scrolling (phone):** the bar shrinks to the selected icon while scrolling down and returns on scrolling up or tapping.
- **Fallback:** solid, not frosted, when transparency is off or high contrast is on.
- **Contrast:** text and icons on frost use `text` or `muted`, never accent colour.
- **Windows:** optional. **Sidebar** stays the default; Settings > Navigation style switches to **Floating bar**. Prototype: `spikes/Spike.Shell`.
- **Phone build:** custom bar (`ClipRRect` + `BackdropFilter`) on a `Scaffold` with `extendBody: true`.

## Rules

- Touch targets at least 48 dp on the phone; 36 px minimum on PC.
- Status is never colour alone: a text label, dot with screen-reader label, or icon goes with it.
- Every action gives feedback: pressed state, then progress, then result or an error that says what to do.
- Destructive actions (force close, restart, shut down, remove phone) ask for confirmation.
- Icons: one outline set, 1.8 stroke. No emoji. App icons are the real ones from Windows.
- Required states per screen: loading, empty, offline, not signed in, error.
