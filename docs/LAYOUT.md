# Solderline layout spec: one adaptive UI for phone, tablet and desktop

Owner: layout design. Status: build spec for M1 mobile pass. Read with `docs/BUILDING.md` and GAME_DESIGN §13 (screens), §14 (look).

The game is **mainly for mobile**, in **landscape only** (left and right), with Windows as a supported second platform.
One UI adapts to every device. It is built once in C# (UI Toolkit, no UXML). Screens **re-flow** per size class. Nothing is just scaled down.

Conventions in this file:
- **u** means one UI unit (one panel pixel after the panel scale). All sizes are in u unless they say px.
- **C / R / W** are the size classes Compact, Regular and Wide (section 1.3).
- "Today" means the M1 Windows build shown in `Logs/gamma_cs` (1920 x 1080, mouse and keyboard).
- MUST rules are enforced by the smoke runner (section 6). SHOULD rules are reviewed by eye.

---

## 1. Units, scaling, size classes, safe areas, minimum sizes

### 1.1 The unit and the panel scale

On handhelds, 1 u is about 1 pt (1/160 inch, Android's dp). On desktops, 1 u is one Windows logical pixel (1/96 inch at 100% scaling).
These are the same physical size at each device's normal viewing distance. Desktops keep today's pixel layout this way.

```
formFactor = Handheld  if Application.isMobilePlatform (Android, iOS)
                       or the command line has -form phone|tablet
                       or the command line has -dpi N with N >= 140 and no -form
           = Desktop   otherwise (including -form desktop, or -dpi N with N < 140)

baseDpi    = 160 (Handheld) | 96 (Desktop)
dpi        = -dpi N if given, else Screen.dpi, else the fallback below
scale      = (dpi / baseDpi) * userScale                 userScale: Settings "UI size", 80%..150%, default 100%
scale      = min(scale, Screen.width / 640, Screen.height / 360)   so the canvas never drops below 640 x 360 u
scale      = max(scale, 0.5)
canvas     = Screen.width / scale  x  Screen.height / scale  (u)
```

- **Fallback when dpi is 0** (some Android devices, remote desktops): Handheld uses `dpi = shortSidePx / 400 * 160` when the aspect ratio is 1.6 or more (a phone, so the short side becomes about 400 u). Below 1.6 it uses `shortSidePx / 800 * 160` (a tablet). Desktop uses 96.
- **Why the desktop base is 96, not 160.** With base 160, a 1920 x 1080 monitor at 96 dpi becomes 3200 x 1800 u, and 14 u text would be about 8 px. The decision's targets need base 96: desktop about 1600 x 900 or larger, and today's layout kept on Wide. The form-factor switch (not a dpi threshold) keeps a real Windows laptop at 200% scaling (Screen.dpi about 192) from being treated as a tablet. Only the explicit `-dpi`/`-form` dev flags simulate handhelds on Windows.
- **Panel settings.** Use `PanelScaleMode.ConstantPixelSize` and set `PanelSettings.scale = scale` at runtime. Recompute it when any of these change: Screen size, dpi, orientation, `Screen.safeArea`, or userScale. Poll once a frame in `GameApp`; it is cheap. Replace today's `ScaleWithScreenSize` at 1920 x 1080 (ProjectBuild.cs) with this.
- **The user UI-size setting** is in Settings as a stepper (80, 90, 100, 110, 125, 150%), not a slider. It is clamped by the 640 x 360 floor above, so the stepper disables the steps that would break it.

| Device (example) | Pixels | dpi | Base | Scale | Canvas (u) | Class |
|---|---|---|---|---|---|---|
| Phone, dev preset (`-dpi 280`) | 1600 x 720 | 280 | 160 | 1.75 | **914 x 411** | C |
| Typical Android phone, 20:9 | 2400 x 1080 | 400 | 160 | 2.50 | 960 x 432 | C |
| Small 16:9 phone (floor case) | 1280 x 720 | 320 | 160 | 2.00 | **640 x 360** | C |
| Tablet, dev preset (`-dpi 190`) | 1440 x 1080 | 190 | 160 | 1.19 | **1213 x 909** | R |
| 10" Android tablet | 2560 x 1600 | 300 | 160 | 1.88 | 1365 x 853 | R |
| 12.9" tablet | 2732 x 2048 | 264 | 160 | 1.65 | 1656 x 1241 | R (Handheld never uses W) |
| Desktop, dev preset (`-dpi 96`) | 1920 x 1080 | 96 | 96 | 1.00 | **1920 x 1080** | W |
| Desktop window | 1600 x 900 | 96 | 96 | 1.00 | 1600 x 900 | W |
| Laptop at 150% | 1920 x 1080 | 144 | 96 | 1.50 | 1280 x 720 | R |
| Laptop at 200% | 2560 x 1600 | 192 | 96 | 2.00 | 1280 x 800 | R |
| 4K monitor at 150% | 3840 x 2160 | 144 | 96 | 1.50 | 2560 x 1440 | W |
| Small desktop window | 960 x 480 | 96 | 96 | 1.00 | 960 x 480 | C |
| 8" Android tablet | 1920 x 1200 | 283 | 160 | 1.77 | 1085 x 678 | R (Compact frames, see section 4 intro) |

### 1.2 Dev loop flags (Windows player)

| Flag | Meaning |
|---|---|
| `-dpi N` | Overrides Screen.dpi. N of 140 or more also implies Handheld unless `-form` is given. |
| `-form phone\|tablet\|desktop` | Forces the form factor (and so the base dpi and touch profile). |
| `-safe L,T,R,B` | Simulated safe-area insets in **px**, also drawn as a translucent red border so screenshots show them. |
| `-touch` | Forces the touch profile (tips on tap and long-press, finger offset on the Bench) while still using the mouse. Implied by Handheld. |
| `-uiscale P` | Sets userScale in percent, for the overflow runs. |

Presets for `tools/shot.ps1` (the run matrix in section 6.3 uses these):

| Preset | Window (px) | Flags | Canvas (u) | Safe area (u) |
|---|---|---|---|---|
| `phone` | 1600 x 720 | `-dpi 280 -safe 56,0,56,28` | 914 x 411 | L32 T0 R32 B16 |
| `phone-min` | 1280 x 720 | `-dpi 320 -safe 0,0,0,0` | 640 x 360 | none |
| `phone-notch` | 2400 x 1080 | `-dpi 400 -safe 120,0,0,40` | 960 x 432 | L48 B16 (notch on the left only) |
| `tablet` | 1440 x 1080 | `-dpi 190 -safe 0,0,0,24` | 1213 x 909 | B20 |
| `tablet-small` | 1920 x 1200 | `-dpi 283 -safe 0,0,0,32` | 1085 x 678 | B18 (Regular class with Compact frames: instrument 997 x 572) |
| `regular-min` | 1100 x 700 | `-dpi 96 -form desktop -touch` | 1100 x 700 | touch margins only (instrument 1012 x 604: just above the smallest Regular frame) |
| `laptop` | 1920 x 1080 | `-dpi 144 -form desktop` | 1280 x 720 | none |
| `desktop` | 1920 x 1080 | `-dpi 96` | 1920 x 1080 | none |

### 1.3 Size classes

The size class is computed from the **safe canvas** (the canvas minus safe-area insets). It is re-evaluated on every change, with a 24 u hysteresis band so dragging a window edge does not flicker.

| Class | Rule (safe canvas) | Typical | Layout intent |
|---|---|---|---|
| **Compact** | height < 500 **or** width < 760 | phones in landscape, small windows | One main region plus tabs, drawers and full-screen sheets. 44 u targets. |
| **Regular** | not Compact, and (Handheld **or** width < 1440 **or** height < 800) | tablets, laptops at 150 to 200% | Today's structure, fewer columns, panels merged into tabs. 44 u targets. |
| **Wide** | Desktop **and** width >= 1440 **and** height >= 800 | desktop monitors, large windows | Today's layouts. Mouse sizes allowed, hover tips, hotkeys. |

- Handheld devices are never Wide. A 12.9" tablet uses Regular, which must stretch cleanly to about 1700 x 1250 u.
- The **input profile** is separate from the size class. **Touch** applies on Handheld or with `-touch`; **Mouse** applies otherwise. Touch means tips open on tap or long-press, the Bench finger offset is on, and Wide-only small controls are banned. A Windows laptop at Regular is Mouse and still gets 44 u targets, because Regular tokens set them.
- The root element carries USS classes `df-compact` / `df-regular` / `df-wide` and `df-touch` / `df-mouse`. Main.uss sizes interaction states from them. C# reads `Layout.Class`, `Layout.Touch` and `Layout.Safe` (a Rect in u). `Layout.Changed` fires on any change, and the shell then rebuilds the current instrument (screens build in well under one frame, so this is acceptable).

### 1.4 Safe areas

- Read `Screen.safeArea` (px, bottom-left origin) and convert it to u insets: `left = sa.x / scale`, `right = (W - sa.xMax) / scale`, `top = (H - sa.yMax) / scale`, `bottom = sa.y / scale`. `-safe` replaces it on Windows. Android already has `renderOutsideSafeArea = true`.
- Two roots: **BleedRoot** fills the whole screen and holds only backgrounds (Ink fill, rail and top-bar fills, set-piece backdrops, lab art, modal scrim). **SafeRoot** is inset by the safe area and holds everything interactive and every text element.
- **Edge margin.** On Touch, nothing interactive and no text sits within **8 u** of the left, right or bottom physical edge, even where the inset is 0 (rounded corners, back-swipe and gesture-bar areas). Each side uses the larger of its inset and 8 u, and margins are not added on top of insets. The top edge needs no margin: the game runs full screen with the status bar hidden, and the OS's top-edge gesture is a swipe, not a tap. On Touch, SafeRoot is inset by these values, so the floor phone (640 x 360, no insets) gives a safe area of 624 x 352.
- Landscape left and right swap which side the notch is on. Recompute on `Screen.orientation` change. Layouts must not assume the notch is on the left.
- The rail background bleeds into the left inset. Its icons sit inside SafeRoot.

### 1.5 Minimum sizes (MUST)

| Rule | Compact | Regular | Wide |
|---|---|---|---|
| Interactive target (hit box) | **44 x 44** | **44 x 44** | 24 x 24 (mouse); 44 x 44 if Touch |
| Spacing between two adjacent targets' hit boxes | 4 | 4 | 2 |
| Smallest text anywhere (labels, chart ticks, chips) | **12** | **12** | 12 |
| Body text (sentences, list rows, tips) | **14** (13 allowed for a secondary line under a 14 primary) | 15 | 15 |
| Figure the player must read to decide (prices, ratings, costs) | 16 | 18 | 18 |
| Text contrast | Text-dim (#8C96A3) on Panel only at 13 or more; Text-faint (#5D6672) never carries information | same | same |

- A **hit box** may be larger than its visual. Build it by padding a transparent parent, not by negative margins. The runner measures the element carrying `df-hit` (section 6).
- On Wide with Mouse, today's 13 px small caps stay legal (13 is at least 12). FsTiny stays 13 on Wide.
- **No painter-drawn text.** All text, chart labels included, is a Label (today's code complies: there is no `DrawText` in Client). This lets the runner see every glyph.

---

## 2. Design tokens per size class

`Theme` keeps the colours (§14.2, unchanged). Sizes move to a `Tokens` struct per class: `Theme.T` is the current set and is swapped on `Layout.Changed`. Code never uses a raw number for a size that appears in this table.

### 2.1 Type scale (u)

| Token | Use | Compact | Regular | Wide (today) | Font |
|---|---|---|---|---|---|
| `FsTiny` | small caps labels, chart ticks, chip text | 12 | 12 | 13 | Display |
| `FsSmall` | secondary lines, captions | 13 | 14 | 15 | Body |
| `Fs` | body, list rows, buttons, tip text | 14 | 16 | 18 | Body / Display for buttons |
| `FsFigure` | figures in dense rows and chips (gauge chip values, list figures), text fields, nominee names | 16 | 18 | 18 | Display |
| `FsBig` | stat values, card titles | 18 | 22 | 24 | Display |
| `FsTitle` | screen and sheet titles | 20 | 26 | 32 | Display bold |
| `FsHuge` | hero figures (price in Launch, review score) | 32 | 44 | 56 | Display bold |
| `FsGiant` | set-piece headlines (POWERED ON, WORKSHOP) | 48 | 72 | 96 | Display bold |

- Line height is 1.3 x for Body and 1.1 x for Display. Caps labels get +0.06 em letter spacing.
- Long numbers on Compact use the short forms already in `Game.Money` ($4.67M, 14k). They never wrap.

### 2.2 Spacing, radii, borders (u)

| Token | Compact | Regular | Wide |
|---|---|---|---|
| `Pad` (instrument edge padding) | 12 | 16 | 24 |
| `Gap` (between cards and columns) | 8 | 12 | 16 |
| `GapS` (inside a card) | 4 | 6 | 8 |
| `CardPad` | 12 | 16 | 18 |
| `Radius` (cards, sheets) | 10 | 12 | 12 |
| `RadiusCtl` (buttons, fields, tabs) | 8 | 10 | 10 |
| Hairline | 1 px (not 1 u: `1 / scale` u, so it stays crisp) | same | same |

### 2.3 Controls (u)

| Token | Compact | Regular | Wide (Mouse) |
|---|---|---|---|
| `CtlH` button, field, tab, segmented item | 44 | 44 | 36 |
| `CtlHPrimary` primary action | 44 | 48 | 44 |
| `CtlHSmall` small button (visual) | 32 visual inside a 44 hit | 32 in 44 | 28 (hit 28) |
| `RowH` list row (one line / two lines) | 48 / 56 | 48 / 60 | 40 / 52 |
| `Stepper` button (each side) | 44 x 44 | 48 x 48 | 32 x 32 |
| Slider track height / thumb visual / thumb hit | 4 / 20 / 44 | 4 / 22 / 44 | 4 / 18 / 24 |
| Toggle (switch) | 52 x 32 visual, 44 hit | same | 44 x 24 |
| Chip, display only | 24 | 26 | 26 |
| Chip, tappable (filter, part tag) | 32 visual, 44 hit | 32 / 44 | 26 / 26 |
| Swatch (colour picker) | 36 visual, 44 hit | 40 / 48 | 28 / 28 |
| Text field | 44, `FsFigure` 16 | 48, 18 | 36, 18 |

### 2.4 Icons and shell metrics (u)

| Token | Compact | Regular | Wide |
|---|---|---|---|
| Icon in a control | 20 | 22 | 22 |
| Rail icon / rail item hit | 22 / 44 x 44 | 24 / 56 x 52 | 26 / 56 x 56 (today) |
| Rail width (plus the left safe inset as bleed) | 56 | 72 | 72 |
| Top bar height | 44 | 56 | 60 |
| Ticker height | 0 (folded into the top bar) | 32 | 32 |
| Badge (count pip) | 16, FsTiny 12 | 18 | 18 |
| Sheet header height | 52 | 56 | (centred modals) |
| Toast width / max stacked | min(420, canvas - 2 x Pad) / 2 | 380 / 3 | 420 / 3 |

### 2.5 Grid

- **Wide**: today's 12-column instrument grid, 16 u gutters (§13.1).
- **Regular**: 8 columns, 12 u gutters.
- **Compact**: no column grid. Every screen is one of four **frames**, named in section 4:
  - `Split`: a master list (280 to 340 u) and a detail pane (the rest).
  - `Stage+Panel`: a visual (board, chart, lab) and a tabbed panel.
  - `Tabs`: full-width tabbed panes under a 44 u tab bar.
  - `Sheet`: a full-screen modal.

---

## 3. The shell per class

### 3.1 Regions and height budget

Height is the tight axis on Compact: there is about 389 u of safe height on the reference phone, and 360 u at the floor. The shell therefore uses no bottom bar and no standing ticker on Compact. Navigation goes in a **left rail**, because landscape width is the spare axis.

```
COMPACT  (reference phone 914 x 411 u, safe L32 R32 B16 -> safe 850 x 395)
+-----+---------------------------------------------------------------------------+
|     | [⌂] W9·Feb 01  [❚❚][2x][⏭]            6.6RP  $4.67M  [Wire•] [≡]         | 44 top bar
| R   +---------------------------------------------------------------------------+
| A   |                                                                           |
| I   |                       instrument area 794 x 351                           |
| L   |                       (floor: 568 x 308)                                  |
| 56  |                                                                           |
|     |                                                                           |
+-----+---------------------------------------------------------------------------+
 7 rail items x 44 + 6 gaps x 4 = 332 u, fits the floor (360 - 8 bottom margin = 352 u)

REGULAR  (tablet 1213 x 909 u, safe B20 -> 1213 x 889)
+------+--------------------------------------------------------------------------+
| S    | ● Pip & Co.  Wk 9 · Feb 2001  [❚❚][▶][▶▶][▶▶▶][⏭]   6.6 RP/wk  ~~ $4.67M [≡]| 56
| ⌂    +--------------------------------------------------------------------------+
| ▦    |                                                                          |
| ⚗    |                    instrument area 1141 x 801                            |
| ...  |                                                                          |
| ⚙    +--------------------------------------------------------------------------+
|  72  | WIRE  Wk 7 · Ordered 10k Pip 1 ($563k, arrives Wk 11)               [›]  | 32
+------+--------------------------------------------------------------------------+

WIDE  (1920 x 1080): today's shell. Rail 72, top bar 60, ticker 32, instrument area 1848 x 988.
```

### 3.2 Left rail

| | Compact | Regular | Wide |
|---|---|---|---|
| Items | **7**: Bench, Research, Market, Products, Deal desk, Company, Finance. **Lab moves to the top bar's ⌂ button.** | Logo/Lab, then all 8 instruments, Settings at the bottom | Today: logo, 8 instruments, Settings |
| Item size | 44 x 44, 4 u gaps, vertically centred in the safe height | 56 x 52 | 56 x 56 |
| Labels | Icon only. Long-press shows the name as a tip. The active item has an amber left bar plus a filled tile. | Icon only, with a long-press or hover tip | Icon plus hover tip with the F-key |
| Badges | Count pip at the top right, inside the hit box | same | same |
| Collapse | Never collapses. In landscape the width is cheaper than the height. | Never | Today (collapsible) |

- The Pip highlight ring (amber outline on the item Pip wants you to open, seen on Market/Deal desk in the screenshots) stays. It is drawn inside the 44 u hit box so it does not overlap neighbours.
- On Compact the **⌂ Lab** button sits at the left end of the top bar, directly right of the rail, so it reads as the rail's first item.

### 3.3 Top bar contents

| Element | Compact (44) | Regular (56) | Wide (60) |
|---|---|---|---|
| Lab (home) | ⌂ button 44 | via rail | via rail |
| Company dot + name | cut (shown in the ≡ menu header) | dot + name, ellipsis at 180 u | today |
| Date | short form `W9 · Feb 01`, FsSmall 13, tap = "time" tip | `Wk 9 · Feb 2001` | today |
| Speed | 3 buttons: **Pause/Play toggle**, **speed cycle** (1x, 2x, 3x shown as the label), **Skip ⏭**. Each 44 x 44. | 5 buttons 44 x 44 (Pause, 1x, 2x, 3x, Skip) | today (5 buttons) |
| RP a week | `⚗ 6.6` FsSmall, tap opens Research | `⚗ 6.6 RP/wk` | today |
| Cash sparkline | cut (it lives on Home and Finance) | 80 x 28 | today |
| Cash | `$4.67M` FsBig 18, rolling counter, tap opens Finance | FsBig 22 | today |
| Wire (ticker) | `Wire` button 44 with an unread dot | in the ticker bar | in the ticker bar |
| Menu | `≡` 44: Save, Load, Settings, Codex, New game, Help | `≡` 44 | Esc / settings cog on the rail (today) plus `≡` |

Compact width check (850 u safe, minus rail 56 = 794): ⌂ 44 + date 88 + 3 x 44 speed + 8 u gaps (about 300 so far), a flexible spacer, then RP 64 + cash 96 + Wire 44 + ≡ 44 (about 270). The total is about 570. At the 568 u floor, the date drops to `W9` (a tip has the full date) and the gaps go to 4, which brings it to about 530.

### 3.4 Ticker (the Wire)

- **Regular / Wide**: today's 32 u bar. Tapping the line opens its source (as today). Tapping `›` at the right opens the Wire sheet (the last 30 items, each tappable). On Touch, long-press shows the full line if it is ellipsized.
- **Compact**: no standing bar. A new wire item slides in as a **one-line strip** under the top bar (height 32, full instrument width, 3 s, 220 ms in / 180 ms out). It shares the toast lane at lower priority (a toast pre-empts it). Tapping the strip opens the source. The `Wire` button opens the Wire sheet. Rival-answers moment 4 (§13.3) uses the same strip with the rival's mark.

### 3.5 Toasts

| | Compact | Regular | Wide |
|---|---|---|---|
| Position | top centre, 8 u under the top bar, inside SafeRoot | bottom right, 16 u above the ticker | today |
| Width, stack | min(420, 794 - 2 x Pad), at most 2 | 380, at most 3 | 420, 3 |
| Size | min height 48 (one line) / 64 (two lines), Fs 14 | 52 / 68 | today |
| Gestures | tap = open source; swipe up = dismiss | tap; swipe right = dismiss | click |
| Timing | §14.5 (4 s hold); hold doubles to 8 s while a finger is down on it | same | same |

Toasts never cover the top bar's controls or a sheet's header. While a sheet is open on Compact, toasts queue (at most 3 queued, the oldest dropped) and show when it closes. The exception is errors, which show over the sheet's content area.

### 3.6 Modals and sheets

| Spec width today | Compact | Regular | Wide |
|---|---|---|---|
| Up to 760 (menu, save, load, settings, new game, dilemma, expo invite, delete, bays, change price) | **Full-screen sheet** | Centred card, width = spec, max height canvas - 48, content scrolls | today |
| 1000 and up (Launch 1400, Order 1240, MiniPick 1040, Company picker 1000, Reviews 1760) | Full-screen sheet | **Full-screen sheet** with 24 u margins (spec width > canvas - 64) | today |

**Sheet anatomy (Compact and the large Regular sheets):**

```
+----------------------------------------------------------------------------------+
| [✕]  Plan the launch of the Pip 1                      [Cancel]  [ LAUNCH $149 ] | 52 header: close, title (FsTitle 20, ellipsis), actions
+----------------------------------------------------------------------------------+
| [ Price ] [ Event ] [ Marketing ] [ Focus group ]                                | 44 tab bar (only if the sheet has panes)
+----------------------------------------------------------------------------------+
|                                                                                  |
|  pane content, scrolls vertically                                                |
|                                                                                  |
+----------------------------------------------------------------------------------+
| summary line (FsSmall, 1 line, ellipsis; tap = full text)                        | 28 footer (optional)
+----------------------------------------------------------------------------------+
```

- The **commit button lives in the header** on Compact, to save height. It is the amber primary, at most 200 u wide with a short label ("Launch", "Order 5.0k · $102k", "Hire"). A secondary action ("Cancel", "Decide later") sits to its left as a ghost button. Destructive actions (Decline, Delete) never sit next to the primary; they go to the body or the overflow `⋯`.
- **Close**: `✕` at top left (44), Back, or Esc. Sheets that today are non-dismissable (first New Game, Bankrupt) have no `✕`, and Back does nothing on them.
- The 70% Ink scrim stays on Regular and Wide cards. A Compact sheet is opaque Ink and slides up 240 ms (a fade under reduce motion).
- Nested modals (for example Launch, then a "Why?" tip, then a confirm) stack. Back closes the top one only.
- **Soft keyboard**: when a TextField focuses on Touch, the sheet scrolls so that the field sits in the top 40% of the safe height. The area that `TouchScreenKeyboard.area` reports is added as bottom padding. Every text field is placed in the upper half of its sheet's first screen. No commit button sits only under the keyboard: the header holds it.

### 3.7 Instrument transition and the lab behind it

- Wide / Regular: today (instruments slide in from the right over the dimmed lab, 320 ms).
- Compact: instruments **cross-fade** (160 ms). The lab is not rendered behind an instrument (saves GPU on phones). Home rebuilds the lab when shown.

### 3.8 Pip (the tutorial voice)

- Pip's bubble is a card with an ✕ (44 hit). On Compact it anchors to the **bottom-left of the instrument area** (max 320 x 96 u, Fs 14). It never points at a rail item from beside it, as it does today; the rail item gets the amber ring instead.
- On Regular / Wide it stays where it is today, but its ✕ becomes 44 on Regular.

### 3.9 Lifecycle and wording (mobile behaviour the layout depends on)

- Autosave to `auto_latest` on `OnApplicationPause(true)` and on focus loss. Phones kill background apps, and the menu promises nothing is lost.
- Menu copy: "Everything is saved on this **device**. No accounts, nothing online." (not "this PC").
- "Save and quit" appears on Windows only. Android shows "Save" and relies on the system to leave. iOS-safe: there is no quit anywhere on iOS.
- Haptics: a 10 ms tick on part snap and on stepper detents on Android (`Handheld.Vibrate` is too long; use a platform `#if UNITY_ANDROID` vibrator call with 10 ms, and no-op elsewhere). Optional, behind the "Haptics" setting.

---

## 4. Screens

How to read the wireframes:
- **Compact** frames show the instrument area of the reference phone: **794 x 351 u**. This is the 914 x 411 canvas minus safe L32 R32 B16, the rail (56) and the top bar (44). Every Compact layout must also fit the floor of **568 x 308 u** (the 640 x 360 floor phone with no insets; with a 16 u gesture-bar inset it is 568 x 300, and layouts must still fit): say what shrinks.
- **Regular** frames show the tablet instrument area: **1141 x 801 u**. This is 1213 x 909 minus B20, the rail (72), the top bar (56) and the ticker (32). On Touch, the 8 u left and right edge margins make it **1125** wide: the widest column in each frame gives up the 16 u.
- **Frame selection (both classes)**: a screen uses its Regular frame only when the instrument area is at least **1000 x 600 u**. Below that (small tablets, an 8" tablet is about 997 x 572; short laptop windows), it uses its **Compact frame stretched, with Regular tokens**. Regular frames must fit 1000 x 600: columns that are taller than the area scroll vertically. Each Regular wireframe says what shrinks at 1000 x 600.
- Numbers on the frame edges are u. `[Xxx]` is a 44 u button, `[[Xxx]]` the primary, `(•)` a selectable item, `▾` a dropdown or sheet opener, and `⋯` an overflow menu. `~~` marks a chart.
- **Wide** keeps today's layout (the screenshots in `Logs/gamma_cs`) unless a line says otherwise.
- "Cut on C" means not shown on Compact anywhere. "Moved" means reachable through the named tab, sheet or tip.

### 4.1 Home (the Lab)

**Content**: lab art with hotspots (bench, whiteboard, phone, shelf), the lab plate, timer chips, the Pip bubble, and cards (What now, A decision is waiting, On sale, Research bays, Deal desk, Company).

```
COMPACT  794 x 351  (Stage+Panel)
+------------------------------- 453 -------------------------------+--8--+------------ 333 ------------+
| THE LAB · Garage  (plate, 1 line)                                 |     | WHAT NOW                  ^ |
|                                                                   |     |  ⚗ Bay idle: 6.6 RP lost   › | 48 rows
|          lab art, fit to height (aspect 1.29)                     |     |  ⌂ Workshop ready ($250k)  › |
|      hotspots: (◎) 44 u hit, 20 u ring, label on press            |     | A DECISION IS WAITING         |
|                                                                   |     |  Exam-season promo  1 wk     |
| +PIP-------------------------+                                    |     |  [[Decide]]                  |
| | Someone wants a deal...  ✕ |  max 320 x 96                     |     | ON SALE · 1                   |
| +----------------------------+                                    |     |  Pip 1  5.9   0/wk   $149  › |
| [▣ Pip 1 batch · 2 wks] [✉ Metro · 1 wk]  timer chips, 32 vis/44 |     | RESEARCH BAYS ... DEALS ...   |
+-------------------------------------------------------------------+-----+ COMPANY (cash, bar)        v |
                                                                          +------------------------------+
Floor 568 x 308: lab 300 wide (crops the art's sides, the bench stays centred), panel 276.
```
- **Visible by default**: art, plate, up to 3 timer chips, Pip, and the card column (scrolls).
- **Compact changes**: card titles become `FsTiny` caps. The "Company" card drops the 52-week revenue and engineers (they stay in Company/Finance) and keeps cash plus the facility progress bar and its button. "Pip's tips" On/Off moves to Settings. The lab's 2 px parallax is cut.
- **Hotspots**: each is a 44 u invisible hit box centred on the prop, with the 20 u amber ring as the visual. The first press shows the prop's label (e.g. "Bench") for 600 ms while navigating. On Mouse, hover shows the label as today.

```
REGULAR  1141 x 801
+--------------------------- 749 ----------------------------+-12-+----------- 380 -----------+
| lab art 749 x 580 (aspect kept), plate top-left              |    | cards column, scrolls      |
| hotspots 44 hit, Pip bubble bottom-left                      |    | (same cards as Wide)       |
|                                                              |    |                            |
+--------------------------------------------------------------+    |                            |
| timer chips row, 44 tall                                     |    |                            |
+--------------------------------------------------------------+----+----------------------------+
```

### 4.2 Bench (hardest screen; build it first)

**Content (Wide today)**:
- Header: name, status chips, tooling line, Auto-arrange, Upgrade, Duplicate, primary.
- Designs column and presets.
- Parts bin.
- Board (true scale, device outline).
- Issues column.
- Shell (turntable, X-ray, colours, price, chassis sliders, input segments, screen/clock sliders).
- Gauge strip (Cost, Score, Heat, Power/Stamina, Space, each with Why?).
- Must-haves row, Pip line, estimate.

**The Board problem.** The grid is 5 x 8 cells (8 mm each) inside a 50 x 115 mm device. Drawn portrait at true scale in 300 u of height, a cell would be about 21 u, which is far too small to touch. Rules:
1. **On Compact and Regular the Board is not drawn at true scale.** It draws the cell grid at a touchable pitch.
   - The input zone (keypad or slider, 20 to 40 mm, below the cells) is drawn as a labelled band 28 u thick with a `≈` break mark ("Full keypad · 40 mm").
   - The display window stays what it is today: an outline over the cells (front face), with its label.
   - Dimension lines show mm as text. "true scale" appears in the caption only on Wide.
   - **Slice ranges** (Core `Bench.Cols/Rows`, `Defs.WMin..WMax`, `HMin..HMax`): 4 to 7 cells across the device and 5 to 13 cells along it. The Pip 1 is 5 x 8.
2. **On Compact the Board lies on its side**: the device's top is at the **left**, marked `◀ TOP` on the board edge. Rows of the device (8) become columns, and cells across the device (5) become rows. This turns a 5 x 8 portrait grid into an 8 x 5 landscape grid that fits the height. Part footprints are drawn rotated with it, but "rotate" still means rotating the part relative to the device (a 2x1 radio still reads 2 across the device). Placement rule text keeps its words ("top edge") and the `◀ TOP` marker shows where that is. Pip's first Bench line on Compact says it once: "The board is lying on its side: the top is on the left."
3. **Pitch**: `pitch = min(availH / cellsAcross, (availW - 28 band - 20 margin) / cellsAlong, 56)`. If pitch < **36**, the board enters **zoom mode**: it shows at 1.5x with pan, a minimap 64 u wide sits in the corner, and pinch or the `[+]` / `[−]` buttons (44) change the zoom.
   - The board column on Compact is 247 u tall (351 − header 44 − gauges 44 − 2 gaps of 8) and 410 u wide, growing to 520 u when the chassis is long; the panel then shrinks to its minimum of 266.
   - Pip 1 (5 x 8) on the reference phone: min(247/5, 362/8) = **45 u, no zoom**.
   - A 6 x 12 design: min(41, 472/12) = 39 u, no zoom. A 7 x 13 design: about 35 u, **zoom mode**.
   - At the 568 x 308 floor (board 204 x 300): Pip 1 is about 31 u, so zoom mode is on.
   - **Zoom mode is a normal phone case for big chassis in the slice**, not only for later eras. It must be built and tested in M1.
4. **Hit rules**: cells are **drop targets**, not buttons. A drop snaps to the cell under the part's centre. A placed part's hit box is its footprint grown by 4 u on each side (a 1x1 part at 40 u pitch is 48 u). Overlaps between neighbours' grown boxes go to the part whose footprint contains the touch point. The runner checks pitch >= 36 (after zoom) and placed-part hit >= 44 (rule R7).

```
COMPACT  794 x 351  (Stage+Panel)
+-----------------------------------------------------------------------------------------------+
| [▦ Pip 1 ▾]  DRAFT  est 5.9 ±1.5         Tooling $35k · 5 wk    [Auto] [⋯]  [[Start prototype]]| 44
|   with a part selected, the middle swaps to:  Radio 2x2  [⟲ Rotate] [✕ Remove] [ⓘ] [Done]      |
+-----------------------------------------------------------------------------------------------+
| COST $65.36 56% | SCORE 95 | HEAT 0.84/1.40 W | STAMINA 8.6 h | SPACE 25 cells | ⚠ 2 issues    | 44 gauge chips (tap = Specs)
+------------------------------------ 410 ------------------+-8-+------------- 376 -------------+
| ◀ TOP                           50 mm across ↕           |   | [Parts][Shell][Specs][Issues²][Designs] 44
| +----+----+----+----+----+----+----+----+--≈--+          |   |-------------------------------|
| |Radio    |SoC      |Aud |    |    |    |KEY  |  5 rows  |   | PARTS (scrolls ↕)            |
| +----+----+----+----+----+----+----+----+PAD  |  x 45 u  |   | ▣ SoC  Mote·t1   2x2  +$12.99 |  56 rows
| |IR  |Vib | ░battery 3.1 Wh NiMH░░░░░░░ |40mm |          |   |   +18.9 PERF  0.45 W   ON BOARD|
| ...                                                      |   | ⌁ Radio Link-1   2x2  ...     |
| +----+----+----+----+----+----+----+----+-----+          |   | ▭ Battery tool (B)   [Place]  |
|  (no caption row: "8 x 5 cells of 8 mm" is the tip on ◀ TOP)|   |                               |
+----------------------------------------------------------+---+-------------------------------+
Board column: ◀ TOP is a 20 u label in the left margin; "50 mm across" is a rotated label in the right margin. Neither costs a row.
Floor 568 x 308: gauge chips scroll horizontally. Board 300 wide in zoom mode. Panel 260, tab labels shrink to icons + badge.
```
- **Gauge chips** (6 x about 130 u, label `FsTiny` + value 16, coloured as their gauges): always visible, so every board edit shows its effect without switching tabs. Tapping a chip opens **Specs** scrolled to that gauge.
- **Tabs in the panel**:
  - **Parts**: the bin as 56 u rows. Each row shows icon, name, tier, footprint, cost, heat and the main axis gain on two lines. "ON BOARD" or a status is right-aligned, and the battery tool is the last row. Drag a row onto the board, or tap a row to "arm" it: the next tap on the board places it (an alternative to dragging).
  - **Shell**: the turntable at 160 x 160 with an `[X-ray]` toggle and a `[Front]` button (replaces double-click). Colour swatches 6 x 2 at 44 hit. Planned price stepper `[−][$149][+]` (+/−$1 a tap, hold to repeat with acceleration; tap the value to type it). Chassis W/H/T steppers (+/−1 mm, T +/−0.5 mm) with the value and the band. Input segments (Full keypad / Compact keypad / Slider) at 44. Screen (+/−0.1") and Clock (+/−5%) steppers. Scrolls vertically.
  - **Specs**: today's five gauge cards stacked full width, each with `[Why?]` (44 hit). Then the must-haves chips (tap = tip), then the estimate with Why.
  - **Issues**: one 48 u row per issue (severity icon, text). Tapping a row selects the part on the board and flashes it. The tab label carries the count badge. If there is a red issue, the tab opens itself the first time it appears.
  - **Designs**: the design list (rows 56), New from preset (3 buttons), Duplicate, Delete (ghost-danger, with a confirm alert).
- **Selection toolbar lives in the header**: while a part is selected, the header's middle (tooling line, `[Auto]`, `⋯`) is replaced by the part's name and `[⟲ Rotate] [✕ Remove] [ⓘ] [Done]`. It costs no board rows and never covers cells. The primary button stays.
- **Header**: the name opens a rename field (TextField 44, top half). `▾` opens Designs. `[Auto]` = auto-arrange. `⋯` holds Upgrade to current, Duplicate, Delete, X-ray, Compare (later). The primary is Start prototype, or Duplicate to edit when shipped.
- **Read-only (shipped) state**: the board shows a 48 u banner at its bottom with `[[Duplicate to edit]]`, as today.
- **The Pip line** ("Every cell you take, the battery loses...") is not a standing row on Compact. It shows in the Pip bubble, which on the Bench sits over the board's bottom-left and is dismissible.
- **Cut on C**: the 3D turntable while on the Parts tab (it renders only when the Shell tab is open, which saves GPU). Compare (C) opens as a sheet on Compact.

```
REGULAR  1141 x 801
+--------------------------------------------------------------------------------------------------------------+
| ▦ Pip 1 ▾  DRAFT · MAINSTREAM $149 · LEGAL     Tooling $35k·5 wk [Auto-arrange][Upgrade][Dup][[Start prototype]]| 56
+----------- 260 ----------+-12-+------------ 400 -------------+-12-+------------------ 457 -------------------+
| PARTS BIN (scroll)       |    | ISSUES: 3 cells wasted · ✓ ▾ |    | SHELL   [X-ray] [Front]                    |
| ▣ SoC   2x2   +$12.99    |    | ▲ TOP                        |    | turntable 200x200 | BODY 50x115x18 mm       |
|   +18.9 PERF ... 64 rows |    | +--+--+--+--+--+             |    |                   | COLOUR swatches 6x2     |
| ⌁ Radio ...              |    | |Rad  |Aud|SoC|  portrait   |    | PLANNED PRICE [−][$149][+] Mainstream...    |
| ...                      |    | ...      8 rows x 48 u      |    | CHASSIS  W [−] 50 mm [+]  H ... T ...       |
| ▭ Battery tool           |    | +--+--+--+--+--+             |    | INPUT (Full)(Compact)(Slider)              |
|                          |    | |≈ FULL KEYPAD · 40 mm ≈|    |    | SCREEN [−] 1.9" [+]  CLOCK [−] 90% [+]       |
|                          |    | [⟲][✕][ⓘ] on selection       |    |                     (scrolls)              |
+--------------------------+----+------------------------------+----+--------------------------------------------+  ~520
| UNIT COST $65.36 [Why?] | SCORE 95 axes [Why?] | HEAT 0.84 W [Why?] | POWER 8.6 h [Why?] | SPACE 25 [Why?]   | 132
+--------------------------------------------------------------------------------------------------------------+
| MUST-HAVES  chips...                              | Pip: one line ...                 | EST 5.9 ±1.5 at $149  | 44
+--------------------------------------------------------------------------------------------------------------+
```
- Regular keeps the portrait board (pitch 48) with the keypad band compressed. Designs and presets move to the `▾` sheet. Issues collapse into a 32 u strip over the board that expands as a popover list.
- **Wide**: today's layout. Two additions:
  - The selection toolbar `[⟲][✕][ⓘ]` (32 u) appears on Wide too, because some laptops are touch.
  - Steppers replace the price and chassis sliders on every class (precision; see section 5.5). On Wide they are 32 u and sit next to a coarse slider.

### 4.3 Research

**Content**:
- Bay card (idle or progress ring).
- RP-a-week card with its breakdown.
- Focus surcharge bars.
- A 6-track x 12-tier tile grid with mastery pips.
- Hover preview of a tier on the current design.
- The miniaturise pick modal.

```
COMPACT  794 x 351  (status strip + grid + preview drawer)
+-----------------------------------------------------------------------------------------------+
| (● Bay 1 · Idle: RP being lost) ▾   ⚗ 6.6 RP/wk ▾    1 of 55 tiers    [Surcharge ▾]           | 44 status strip (each ▾ opens a sheet)
+------- 104 -------+------------------------------------------------------------------------------+
| TRACK (sticky)    |  T1      T2      T3      T4  ...   (tier header 20, sticky)             →   |
| Silicon  1/12 ••· | [Mote✓] [Mote II][ Quill ][Quill II] ...   tiles 112 x 48, gap 4         |
| Process  1/8      | [N-350] [N-250 ] ...                                                     |
| Radio    1/9      | ...                                   2-axis scroll; opens scrolled so   |
| Display  1/12     | ...                                   the first not-yet-owned tier is    |
| Cells    2/10     | ...                                   the second visible column          |
| Assembly 1/10     | ...                                                                  ↓   |
+-------------------+------------------------------------------------------------------------------+
  On tap of a tile, the PREVIEW DRAWER slides up over the grid's bottom (height 148):
+-----------------------------------------------------------------------------------------------+
| T3 · Li-ion II  60 RP · $580k · ~9 wk        SCORE 95→101  COST $65→$63  STAMINA 8.6→9.8 h    |
| Available 2002 (date gate)                   HEAT 0.84 W   BATTERY 25 cells NiMH→Li-ion       |
| [Close]                                                                  [[Start · $580k]]   |
+-----------------------------------------------------------------------------------------------+
Floor 568 x 308: track column 88 (name only, the counts go to a tip), tiles 104 x 44.
```
- **Tile anatomy at 112 x 48**: line 1 `T2 · 40 RP` (`FsTiny` 12), line 2 the name (`Fs` 14 bold). The cash cost and "ship 20k" move to the drawer. The state is shown by fill (owned = track colour, available = amber outline, locked = dim). Today's tiles show 3 lines at 120 x 72; Compact keeps 2.
- **Drawer and selection**: when the drawer opens, the grid scrolls so that the selected tile sits fully above the drawer.
- **Touch**: a tap selects and previews; it never starts research. `[[Start]]` in the drawer commits. Locked tiles open the drawer with the gate reason and no Start.
- **Mouse** (Wide and Regular): hover previews into the bottom panel and click starts, as today. The panel also gets a `Start` button for parity.
- **Moved**: the RP breakdown (team, skill, morale, lab level, chief) goes to the `RP ▾` sheet. The surcharge bars go to the `Surcharge ▾` sheet (6 rows). The bay ring and status go to the `Bay ▾` sheet, which has the bay list and a `Change project` button.
- The miniaturise pick (1040 wide today) becomes a sheet with 3 option cards in a row (Compact: 3 x 254).

```
REGULAR  1141 x 801
+--------------- 540 ----------------+-12-+------ 290 ------+-12-+------- 287 ---------+
| BAY 1 · IDLE  ring 96  text        |    | RP A WEEK 6.6   |    | FOCUS SURCHARGE 6 rows|  140
+------------------------------------+----+-----------------+----+-----------------------+
| TRACK 150 | T1 .. T12 tiles 120 x 60, gap 6; horizontal scroll, sticky track column      |  6 x 66 + 24
| ...       | (7 to 8 tier columns visible)                                                |  = 420
+-----------------------------------------------------------------------------------------+
| PREVIEW (tap on Touch, hover on Mouse): name, costs, gate | Pip 1 today -> with this tier |  200
| [[Start · $580k]] (Touch, and Mouse as an extra)          | score, cost, heat, stamina... |
+-----------------------------------------------------------------------------------------+
```

### 4.4 Market board

**Content**:
- Band tabs.
- Potential buyers (number, 52-week sparkline).
- Price band.
- What buyers weigh (axis bars and drift).
- Shelf medians.
- The Shelf scatter with axis tabs and named dots.
- The on-sale table.
- Coming in the next 12 months.
- Rivals/Wire tabs with rival cards.

```
COMPACT  794 x 351  (Tabs)
+-----------------------------------------------------------------------------------------------+
| (Value)(Mainstream)(Flagship)  3 x 104                 Score ▾ (axis, Shelf tab only)          | 44
+-----------------------------------------------------------------------------------------------+
| [Shelf] [On sale 6] [Buyers] [Rivals] [Coming]                                                | 44
+-----------------------------------------------------------------------------------------------+
| SHELF: scatter 794 x 243. Dots 12 u, named labels 12; tap a dot -> callout card (240 x 120):   |
|   "E4 · Echoline  $134 · review 4.9 · 1,592/wk · 35.8% share  [Open rival]"                    |
| ~~ median value line, REF $162, axis ticks 12 ~~                                               |
| legend: 1 line, FsTiny, scrolls horizontally if needed                                         |
+-----------------------------------------------------------------------------------------------+
ON SALE: rows 44. Columns: product (maker dot) 180 | price 72 | review 64 | units/wk 88 | share 72 | ›
         Tapping a row expands it in place (appeal, awareness, weeks). Sort by tapping a column head (44 tall).
BUYERS:  two columns of 389: [Potential buyers + sparkline 389 x 140, then price band] | [What buyers weigh 5 rows + shelf medians]
RIVALS:  rival cards 300 x 243, horizontal snap scroll, 2.5 visible. Each card scrolls inside. "Wire" becomes a [Wire] button
         in the tab header opening the Wire sheet filtered to rivals.
COMING:  list rows 48 (icon, name, "in 44 wk").
Floor 568: band segments shrink to V / M / F with a tip. Table drops share (moved into the row expand).
```
- **Hover replaced**: dots, medians and table cells use tap (callout or tip). Dots that sit within 44 u of each other (Sola 1 / Sola 2) form one hit cluster. Tapping a cluster opens a callout listing all its products.
- **Cut on C**: the "Price pull" and "Shelf median price" rows of the price band card move to its `Why?` tip.

```
REGULAR  1141 x 801
+------ 320 ------+-12-+--------------------------------- 809 ---------------------------------+
| POTENTIAL BUYERS|    | (Value)(Mainstream)(Flagship)        [Shelf] [Rivals] [Coming]           | 44
| PRICE BAND      |    |---------------------------------------------------------------------------|
| WHAT BUYERS WGH |    | SHELF: axis tabs row 44, scatter 809 x 380                                |
| SHELF MEDIANS   |    | ON SALE table, rows 44, scrolls                                          |
| (scrolls)       |    | (Rivals: 2 cards side by side, scroll; Coming: list)                     |
+-----------------+----+---------------------------------------------------------------------------+
```

### 4.5 Products (and its Launch, Order, Reviews and Change price modals)

**Content**:
- KPIs (On sale, Units last week, Revenue, Stock value, Marketing).
- Product cards: thumb, name, status, price, review/appeal, sparkline, revenue/units/awareness, stock gauge, arrival, and actions (Restock, Change price, Marketing, Reviews, Clear out).
- Detail: header, stats, units chart, "Where did my sales go?" waterfall.

```
COMPACT  794 x 351  (Split)
+-----------------------------------------------------------------------------------------------+
| 1 on sale · 0 last wk · $10.04M to date · stock $0 · mkt $4.0k/wk     (chips, scroll →)       | 36
+-------------- 320 -------------+-8-+---------------------------- 466 --------------------------+
| ▯ Pip 1  On sale        $149   |   | ▯ Pip 1  [On sale][Mainstream][Graphite]        $149     |
|   Review 5.9 · Appeal 6.3      |   | since Wk 9 Feb 2000 · 52 wk · Garage demo                |
|   ~~ 0 last wk (peak 5.2k)     |   | REVIEW 5.9 | APPEAL 6.3 | AWARE 85%                      |
|   STOCK ████░░  SOLD OUT       |   | WEEKS 0    | REVENUE $10.06M | PROFIT $4.84M            |
|   10k arriving in 2 wks        |   | ~~ units a week since launch, 466 x 140 ~~               |
|   [[Restock]] [Price] [⋯]      |   | WHERE DID MY SALES GO?  −5.2k since peak: ...            |
+--------------------------------+   |  Segment demand ███  −1.9k  rows 32, read-only [Why?] ↑ |
| (next product card...)    ↓    |   |  ...                                                  ↓ |
+--------------------------------+---+----------------------------------------------------------+
Card 320 x about 176. ⋯ holds Marketing, Reviews, Clear out (danger, with a confirm).
Floor 568: Split becomes list only (280). Tapping a card pushes the detail full width with a [‹ Products] back button.
```
- Empty state: as today (icon, title, line, `[[Open the Bench]]`), centred in the full area. The detail pane is hidden while nothing is selected.
- Waterfall rows (32 u) are read-only. Their causes are in one `[Why?]` (44) at the section head, so the rows need not meet the 44 u target rule.

```
REGULAR  1141 x 801
KPI row 64 (5 stats) over [cards column 420 (cards 420 x 200, all 5 actions as 44 buttons in 2 rows) | detail 709]
```

**Launch (modal)**: today 1400 wide. It holds price + band + demand curve with rival pins, focus group, launch event cards, the marketing curve and slider, the summary, and LAUNCH.

```
COMPACT SHEET  (full screen 850 x 395 safe)
+------------------------------------------------------------------------------------------------+
| [✕]  Launch the Pip 1                                              [Cancel]  [[LAUNCH]]         | 52
| [Price] [Event: Garage demo] [Marketing: $4.0k/wk] [Focus group]                               | 44 (tabs show the current choice)
+---------------- 280 ----------------+---------------------------- 554 --------------------------+
| $149  (FsHuge 32)                   | ~~ demand vs price, band zones VALUE | MAINSTREAM | FLAG ~~ |
| Mainstream $100–$249                | rival pins (labels 12), your dot: 44 hit, draggable       |
| [−10] [−1] [+1] [+10]               | "−10% ≈ +53% units" (1 line)                              |
| UNITS WK1 114   WEEK 13 1.8k        |                                                           |
| MARGIN $46      GROSS WK13 $85k     |                                                           |
+-------------------------------------+-----------------------------------------------------------+
| $149 Mainstream · Garage demo $25k · $4.0k/wk · no batch yet                                    | 28
+------------------------------------------------------------------------------------------------+
EVENT tab: venue rows 56 (name, line, cost, lock reason), radio select.
MARKETING tab: curve 554 x 180 + [−$1k][−$500] $4.0k [+$500][+$1k] + readout.
FOCUS GROUP tab: glow bar full width + 3 buttons (Panel ±1.0 · $20k, Study, Full trial) + the rival note.
```
- Regular: full-screen sheet with today's two columns (left 700: price, curve, focus group; right 420: events, marketing).

**Order a batch (modal)**: today 1240.

```
COMPACT SHEET
| [✕]  Order a batch · Pip 1                                   [Cancel]  [[Order 5.0k · $102k]] | 52
+---------------- 300 ---------------+---------------------------- 534 ---------------------------+
| 5.0k units (FsHuge)                |  ~~ units sold over 26 weeks: median band, stock line,      |
| [−5k][−1k][+1k][+5k]               |     break-even, your-stock dot ~~  534 x 200               |
| slider 2k ......●........ 60k      |  Median case: sold out in 15 wk (Wk 15 · Apr 2000).         |
| Rush (+15%, half lead time)  [◯ ]  |  Pays for itself after 3.0k units.                          |
| Batch cost $341k  Per unit $68.14  |  [Why this size?] -> tip with the "too many / too few" text |
| Deposit $102k  On delivery $238k   |                                                             |
| Lead 4 wk · Arrives Wk 6 Feb 2000  |                                                             |
+------------------------------------+-------------------------------------------------------------+
```

**Reviews (modal)**: today 1760. It holds the review ring, 3 paper persona cards, the "Why 5.9" waterfall, "What would have moved it", and "Against the median".

```
COMPACT SHEET
| [✕]  Pip 1 · Reviews   [Pip & Co.][Mainstream][$149]                                          | 52
| [Reviews] [Why 5.9] [What would move it] [vs median]                                          | 44
+---- 170 ----+---------------- 200 ---------------+------ 200 ------+------ 200 ------+
| ring 5.9    | THE BENCHMARK            (6.0)      | POCKET MONEY 5.7| FIELD NOTES 5.9 |   paper cards, 4-line pull quote,
| APPEAL 5.9  | "The first handset from..."         | ...             | ...             |   tap a card = full text overlay
| INDEX 95    | (4 lines max, ellipsis)             |                 |                 |
+-------------+-------------------------------------+-----------------+-----------------+
WHY tab: waterfall bars full width, 794 x 220. Tap a bar = callout with its cause lines (replaces "Hover a bar").
WHAT WOULD MOVE IT: rows 56. VS MEDIAN: axis rows 32 (not interactive).
```
- Regular: full-screen sheet, today's layout (top row ring + 3 cards, bottom waterfall + side lists). The waterfall uses tap callouts on Touch.

**Change price / Marketing (product actions)**: 560 today. Compact: a sheet with a big value, a stepper (+/−$1 and +/−$10) and a one-line effect. Regular: a centred card.

### 4.6 Deal desk (Offers), dilemma, Expo invite

**Content**:
- KPIs.
- Open offers, Decisions waiting, Counterparties with relationship pips.
- The negotiation detail: why line, stats, ask slider, patience ring, quote bubble, table log, Send/Accept/Decline.
- The empty state "The phone is quiet" with trigger chips.

```
COMPACT  794 x 351  (Split)
+------------- 300 -------------+-8-+------------------------------ 486 -----------------------------+
| 1 open · 1 decision    [?]    |   | (MM) Metro Mobile [Bulk][Pip 1][Fair]          ⏳ 3 wk       |
| OPEN OFFERS                   |   | WHY: Your Pip 1 sold 1.9k last week, rated 6.3.               |
| (MM) Metro Mobile  $97.81/u   |   | 14k units · opening $97.81 · total $1.32M · margin $33.23    |
|      Bulk · Pip 1  ⏳3wk  88  |   +------------------------------------------+--------------------+
| DECISIONS WAITING             |   | YOUR ASK, A UNIT                         |  patience ring 96  |
| ⚠ Exam season  ⏳2wk     64  |   | $107.50 (FsHuge 32)  +10%                |      100           |
| COUNTERPARTIES                |   | [−$1][−10¢]  slider  [+10¢][+$1]         | "We'd take 14k     |
| (BE) Brightway  ▪▪▪|▪▪▪  48  |   | Projected $1.45M (+$131k) · no patience  |  at $97.81 each."  |
| ...                       ↓   |   | [[Send ask]] [Accept $97.81]  [Decline]  |  (table log ▾)     |
+-------------------------------+---+------------------------------------------+--------------------+
[?] = How haggling works (sheet). Floor 568: list only; tapping an offer pushes the detail full width with [‹ Deal desk].
```
- `[Decline]` is separated from the other two by a spacer of at least 24 u and uses the danger style.
- Empty state: the detail pane shows "The phone is quiet" with its trigger lines and chips (scrolls). The list shows counterparties.
- Regular: list 360 + detail 769 (today's inner two columns fit).

**Dilemma (modal, 720 today)**:

```
COMPACT SHEET
| [✕]  Exam season  [Pip 1]  ⏳ 2 weeks left                    [Decide later] [[Choose]]       | 52
+-------------------- 330 ---------------------+-8-+------------------- 496 ----------------------+
| vignette 330 x 140 (drawn, as today)         |   | (•) Student discount               Free     |  option cards
| Students are shopping for a first phone...   |   |     −10% price for 6 weeks, awareness +0.04 |  min 64 tall
| (14, up to 4 lines)                          |   | ( ) Skip  [If you wait]            Free     |
| The Pip 1 sells at $149; the discount ...(13)|   |     Nothing changes.                        |
+----------------------------------------------+---+---------------------------------------------+
| Choosing is final. The news will remember it.                                                 | 28
```
- **Touch**: tapping an option selects it, and `[[Choose]]` (disabled until a selection exists) commits. This replaces tap-to-commit, because the choice is final. Mouse keeps click-to-commit on Wide.
- Regular: centred card 720 (as today), with the same select-then-Choose on Touch.

**Expo invite (modal, 720 today)**:

```
COMPACT SHEET
| [✕]  Pocket Expo 2000 · invitation   ⏳ 3 wk             [Decide later] [[Book small · $150k]] | 52
| booth illustration strip, 794 x 64 (cut at the floor)                                          |
| Opens week 40, awards week 51. A stand lifts awareness of everything you sell; only ...(2 lines)|
| (•) NO STAND Free         | ( ) SMALL STAND $150k        | ( ) LARGE STAND $1.00M             | 3 x 258 x 112
|  · no boost · no awards   |  · +3% awareness · eligible  |  · +8% · eligible                  |
| AWARD ELIGIBILITY [Pip 1 5.9] · best rival so far: Kobbel K3 5.5 · cash after: $2.31M         |
```

### 4.7 Company

**Content**:
- Lead seats 3 x 2 (portrait, role, state, effect, Choose a lead).
- Candidates (3 cards with Hire).
- Engineers (stepper, pool skill, morale, payroll, RP curve chart, next-engineer line, multiplier chips).
- Lab level (bar, Upgrade).
- Facility strip (current, next, progress, unlocks, Move).

```
COMPACT  794 x 351  (Tabs)
| [Engineers] [Leads 0/2] [Candidates 3] [Facility ⌂]                                          | 44
ENGINEERS:
+------------- 300 ------------+-8-+----------------------------- 486 -------------------------+
| [−]   2   [+]   of 4 · Garage|   | ~~ RP a week vs engineers, 0..10, your point, next point ~~ |
| POOL SKILL 4.0  MORALE 1.00  |   |    486 x 200                                                |
| PAYROLL $1.9k   RP 6.6/wk    |   | Next engineer: +1.2 RP/wk for $935/wk                       |
| LAB LEVEL ▮▯▯▯ $50k [Upgrade]|   | [4×3^0.55 7.32][skill ×0.90][morale ×1.00] chips (tap=tip) |
+------------------------------+---+-------------------------------------------------------------+
LEADS: 3 x 2 cards, 258 x 125: portrait 48, ROLE caps, name/Empty/Locked, 1-line effect, [Choose a lead] 44 or "Opens with ...".
CANDIDATES: 3 cards 258 x 291: portrait 56, FOR ROLE, name, $/wk, skill bar, trait chip, trait line (2 lines), [[Hire]] pinned bottom.
FACILITY: Garage chips -> Workshop: progress bar, revenue line, unlock chips (wrap), [[Move to the Workshop]], "Ready this week".
Floor 568: leads 2 x 3 grid scrolling; candidates 2.2 visible, snap scroll.
```

```
REGULAR  1141 x 801
+-------------------- 699 (leads 3 x 2, 225 x 150) -----------------+-12-+-------- 430 ---------+
| LEADS                                                              |    | ENGINEERS stepper     |  316
+--------------------------------------------------------------------+    | stats, chart 400x180  |
| CANDIDATES 3 x 225 x 240                                           |    +-----------------------+
|                                                                    |    | LAB LEVEL             |  240
+--------------------------------------------------------------------+----+-----------------------+
| YOUR FACILITY Garage chips  →  NEXT: WORKSHOP bar, unlocks              [[Move to the Workshop]] |  120
```
- The candidate picker modal (1000 today) becomes a sheet with 3 cards on C and R.

### 4.8 Finance

**Content**:
- KPI strip (Cash, Overdraft floor, Weekly expenses, Revenue 52 wk, Net worth).
- P&L table (13 wk / 52 wk / By year) with "Replay the year-end report".
- Revenue by product.
- Cash chart (forecast, floor).
- Loans (3 cards, Borrow).
- Insolvency clock.

```
COMPACT  794 x 351  (Tabs)
| CASH $4.67M | FLOOR −$500k | WEEKLY $11k/wk | REVENUE 52W $10.06M | NET WORTH $4.67M            | 52 (5 x 154)
| [P&L] [Cash] [Loans] [By product]                                                             | 44
P&L: (13 wk)(52 wk)(By year) 44 + [Why these numbers?]; table rows 30 (read-only), columns label 260 | 2000 | 2001 so far | margin;
     "Replay the 2000 year-end report" button 44 at the end (scroll).
CASH: chart 794 x 200 with the legend line + the 12-week forecast sentence. INSOLVENCY CLOCK bar under it.
LOANS: 3 cards 258 x 190 (type, amount, rate · years, $/wk, gate bar, [Borrow] 44). "Early repayment is free" caption.
BY PRODUCT: rows 48 (name, status, bar, value, %).
Floor 568: KPI strip scrolls horizontally (Cash always first and pinned).
```
- Regular: today's two columns (left P&L 600 + by product, right cash chart + loans 3 x 168 + insolvency). Table rows 36.

### 4.9 Menu, Settings, New game, Save / Load, small confirms

| Modal | Compact | Regular | Notes |
|---|---|---|---|
| **Menu** (460) | Sheet. Left 300: company dot, name, date, cash. Right: rows 48: [[Resume]], Save, Load, New game, Settings, Codex, Help, (Windows: Save and quit) | Centred card 460, rows 48 | Opened by `≡`, or by Back on Home with nothing open |
| **Settings** (560) | Sheet with tabs [Display] [Pause] [Sound]. Display: UI size stepper (80 to 150%), Reduce motion, Haptics (Touch), Pip's tips. Pause: 6 toggle rows 48. Sound: Sound and Music sliders (coarse is fine) with 44 thumbs, plus a mute toggle | Card 560, sections, scrolls | Toggles become switches (52 x 32 visual), not chips |
| **New game** (760) | Sheet; the first run has no ✕. Header `SOLDERLINE` + `[[Open the garage]]`. Left 380: blurb (3 lines), Company name field, World seed field + [🎲], all in the top half. Right 400: Company colour 6 x 2 swatches (36 visual, 44 hit), and a preview of the mark in that colour | Card 760 | Fields stay above the soft keyboard (3.6) |
| **Save** (520) | Sheet: name field at top, `[[Save]]` in the header, existing slots listed below (tap = overwrite, with a confirm alert) | Card 520 | |
| **Load** (720) | Sheet: slot rows 64 (name 16, company · date · cash · saved when 13) with [Load] 44 | Card 720, list scrolls | Later: lab thumbnail 96 x 54 per slot (§13.2) |
| **Codex** (F1) | Split: term list 280 + entry | Split 360 + entry | Opened from `≡` and from every Why? link |
| **Confirms** (delete draft, clear out, overwrite save, borrow) | **Alert**: centred card max 400 wide, title, 1 to 2 lines, two 44 buttons, danger on the right only when it is the commit | same | Not full sheets, on any class |
| **Other small modals** (research bay pick 520, Home card 720, Finance loan/replay 720) | Sheet | Centred card | Same sheet anatomy |
| **Bankrupt / post-mortem** (620) | Sheet, non-dismissable | Card | |

### 4.10 Set pieces

Rules for every set piece, on every class:
- Backdrops (gradients, stage, lab art, light shafts) go on BleedRoot and fill the whole screen. Text, buttons and callouts stay inside SafeRoot.
- **Skip**:
  - On Touch, a visible `[Skip ›]` ghost button (44, top right inside the safe area) replaces the "CLICK TO SKIP · ESC TO CLOSE" hint. A tap anywhere also skips the current beat, with a **400 ms guard** after the set piece starts so the tap that triggered it does not skip it. Back = Esc = close.
  - On Mouse, the hint stays, worded "Click to skip · Esc to close".
- Set pieces pause the clock (unchanged). On Compact they skip the lab render behind them.
- Type uses `FsGiant`/`FsHuge` from the class tokens (48/32 on Compact), never fixed sizes.

| Set piece | Compact (safe 850 x 395) | Regular | Wide |
|---|---|---|---|
| **Power-on** | Device stage left 45% (382 x 395, radial glow bleeds). Right 420: `PROTOTYPE · WK 7` caps, `POWERED ON` 48, name 18, spec card (4 stats in a row at FsBig 18, 5 axis bars at 20 u rows, focus-group row). Total height about 320. | Same split, giant 72, card 520 | Today |
| **Launch show** | Stage centred, device 60% of the safe height. **2 callouts** (not 3): the best two parts, one left and one right, each at most 220 wide (caps 12, name 18, caption 13), with leader lines. Price counter FsHuge 32 under the device. Name at the bottom, FsTitle 20. | 3 callouts, 280 wide | Today |
| **Review reveal** | Top: 3 paper cards 3 x 250 x 190 (outlet 13 caps, score ring 40, pull quote 14 for 3 lines), fanned at ±3° max (rotation must not push text outside the safe area). Bottom row 120: ring 104 + top counterfactual card 360 + `[Back to the lab]` `[[Full breakdown]]`. **The waterfall is cut here**: it lives in the Reviews sheet's "Why" tab, which "Full breakdown" opens. | Today's layout with waterfall 900 x 260 | Today |
| **Year-end report** (4 pages) | Page dots top right, then caps line, title 20, one-line subtitle, KPI row (4 x FsBig 18). Chart area 794 x 200. P1 waterfall: 7 bars of about 100 u. P2 "Who sold what": top 6 rows at 32 u + "+N more" (tap = full list sheet). P3: rows 32. P4: two columns. `[Back]` `[[Next]]` 44 bottom right; swipe left/right turns pages. Hint on Touch: "Swipe or tap Next". | Same with chart 1100 x 420, all rows | Today |
| **Expo night** | `POCKET EXPO 2001 · AWARDS NIGHT` caps top left, `AWARD 1 OF 3` caps, award title FsGiant 48 (wraps to 2 lines if needed, never shrinks below 32), subtitle 14. 3 plinths at 3 x 240, devices at 140 tall. Captions: name 16, maker 13, rated/price 13. The "why you lost" line sits at the bottom inside the safe area. | Plinths 3 x 320 | Today |
| **Tier-up** | Lab art fit to the safe height (letterboxed on Ink). `MOVING DAY · WK 9` caps, `WELCOME TO THE` caps, then `WORKSHOP` FsGiant 48 bottom left. The unlock card (300 wide, list of 4 to 6 lines at 14) is right-aligned and fades in after 1 s. | Giant 72, card 380 | Today |
| **Rival answers** (moment 4) | Wire strip under the top bar (3.4) with the rival's mark; no scatter animation unless the Market Shelf tab is open | Today (ticker interrupt) | Today |

### 4.11 Remaining wireframes: set pieces, modals and Regular frames

**Set pieces, Compact** (full safe area 850 x 395; backdrops bleed to the screen edges):

```
POWER-ON                                            LAUNCH SHOW
+------------- 382 -------------+------ 468 -------+  +-----------------------------------------------[Skip ›]+
|                     [Skip ›]  | PROTOTYPE · WK 7 |  |            PIP & CO. PRESENTS (caps 12)              |
|        (( glow ))             | POWERED ON  (48) |  | FEATURES·101%          spotlight         STAMINA·101% |
|        device 3D              | Pip 1 (18)       |  | Link-1 radio ───────●  device  ●──────── 9 hours     |
|        ~300 tall              | +--------------+ |  | plus 3 extras (13)     ~237 tall         NiMH (13)   |
|                               | |95  9h 113g $65| |  |  220 wide              pedestal          220 wide    |
|                               | |PERF ▬▬▬▬▬ 25 | |  |                $149 (32, rolls then locks)           |
|                               | |... 5 rows x20| |  |                     PIP 1 (20)                       |
|                               | |FOCUS 3.6–6.6 | |  +------------------------------------------------------+
+-------------------------------+-+--------------+-+
REVIEW REVEAL                                        YEAR-END (page 2 shown)
+--------------------------------------------[Skip ›]+  +---------------------------------------------- ● ━ ● ●+
| THE REVIEWS ARE IN · WK 10      PIP 1 (20)          |  | PAGE 2 · UNITS BY PRODUCT (caps)                     |
| +--- 250 ---+  +--- 250 ---+  +--- 250 ---+         |  | Who sold what (20)                                   |
| |BENCHMARK 6.0| |POCKET $ 5.7| |FIELD N. 5.9|  190  |  | You sold 77k of 933k (8%) (14)                       |
| |"quote, 3   | |"..."       | |"..."       |       |  | E2  Echoline·Value·$73    ████████████████ 201k      |
| | lines (14)"| |            | |            |       |  | ... top 6 rows x 32                                  |
| +------------+ +------------+ +------------+       |  | Pip 1 (company colour)    ██████ 77k                 |
| (5.9) ring 104 | 4-Grey display → 6.8 (card 360) |  |  | + 4 more  [See all]                                  |
|                 [Back to the lab] [[Full breakdown]]|  |                        Swipe or tap   [Back] [[Next]] |
+-----------------------------------------------------+  +------------------------------------------------------+
EXPO NIGHT                                           TIER-UP
+--------------------------------------------[Skip ›]+  +--------------------------------------------[Skip ›]+
| POCKET EXPO 2001 · AWARDS NIGHT (caps)              |  | MOVING DAY · WK 9 (caps)                            |
|            AWARD 1 OF 3                             |  |  lab art fit to height, letterboxed     +-- 300 --+ |
|       DEVICE OF THE YEAR (48, may wrap)             |  |                                         | UNLOCKED| |
|   Highest review score this year (14)               |  |                                         | 4→10 eng| |
|   [plinth 240]     [plinth 240]     [plinth 240]    |  | WELCOME TO THE                          | 2 bays  | |
|    Sola 3 (16)      K3               E3             |  | WORKSHOP (48)                           +---------+ |
|    Vantine · 5.8 · $250 (13)                        |  +------------------------------------------------------+
|   why-you-lost line (14), bottom, inside safe area  |
+-----------------------------------------------------+
```

**Set pieces, Regular** (1213 x 889): the same compositions at Regular tokens (giant 72, huge 44). Power-on splits 520 / 693. The launch show has 3 callouts at 280 wide. The review reveal is today's layout: 3 cards 3 x 340 x 300 over the ring 140 and a waterfall 880 x 260. The year-end chart is 1100 x 420 with all rows. Expo plinths are 3 x 320. The tier-up unlock card is 380 wide.

**Small modals, Compact sheets** (850 x 395; header 52):

```
MENU                                                SETTINGS
+--------------------------------------------------+  +-----------------------------------------------------+
| [✕] Menu                                         |  | [✕] Settings                                [[Done]] |
+------- 300 -------+------------ 534 -------------+  | [Display] [Pause] [Sound]                            |
| ● Pip & Co.       | [[Resume]]               48  |  | UI size          [−] 100% [+]                    48  |
| Wk 9 · Feb 2001   | Save game                48  |  | Reduce motion                         (switch)   48  |
| $4.67M            | Load game                48  |  | Haptics                               (switch)   48  |
| Saved on this     | New game                 48  |  | Pip's tips                            (switch)   48  |
| device. No        | Settings · Codex · Help  48  |  |                                                      |
| accounts.         | (Windows: Save and quit)     |  +-----------------------------------------------------+
+-------------------+------------------------------+
NEW GAME (first run: no ✕)                          LOAD
+--------------------------------------------------+  +-----------------------------------------------------+
| SOLDERLINE (32, amber)        [[Open the garage]]|  | [✕] Load game                                        |
+-------- 380 --------+----------- 454 ------------+  | Pip & Co. 2001         Pip & Co. · Feb 2001 · $4.67M |
| January 2000. A     | COMPANY COLOUR             |  |                        saved 21 Dec 14:02     [Load] | 64
| garage... (3 lines) | (●)(●)(●)(●)(●)(●)  44 hit |  | auto_latest            ...                    [Load] | 64
| COMPANY NAME        | (●)(●)(●)(●)(●)(●)         |  | ...                                          (scroll) |
| [Pip & Co.______]44 | mark preview in colour     |  +-----------------------------------------------------+
| WORLD SEED          |                            |
| [48213____] [🎲]    |  ← both fields in the top half, above the soft keyboard
+---------------------+----------------------------+
SAVE: [✕] Save game ............ [[Save]] / name field 44 at the top / existing slots below (tap = overwrite, with a confirm).
ALERT (every class): centred card 400 max: title 18, 1–2 lines 14, [Cancel] [[Delete draft]] 44, danger only as the commit.
```

**Small modals, Regular**: centred cards at today's widths (menu 460, settings 560, new game 760, save 520, load 720), with rows 48 and fields 48. Max height is the canvas − 48, and the content scrolls.

**Regular frames that 4.5 to 4.8 gave in prose** (1141 x 801, or a full-screen sheet of 1165 x 841):

```
PRODUCTS                                              DEAL DESK
+---------------------------------------------------+  +---------------------------------------------------+
| ON SALE 1 | UNITS LW 0 | REV $10.04M | STOCK | MKT | 64 | 1 open · 1 decision        [How haggling works]  | 44
+------- 420 -------+-12-+---------- 709 ----------+  +------- 360 -------+-12-+---------- 769 ----------+
| card 420 x 200    |    | Pip 1 header, chips     |  | OPEN OFFERS       |    | header, why, 4 stats      |
| ...actions 2 rows |    | stats 3 x 2             |  | DECISIONS         |    +-------- 480 ------+- 277 -+
| [[Restock]][Price]|    | units chart 709 x 220   |  | COUNTERPARTIES    |    | ask + stepper     | ring  |
| [Marketing][Revws]|    | WHERE DID MY SALES GO?  |  |                   |    | Send/Accept/Decl. | quote |
| [Clear out]       |    | rows 36 (scroll)        |  |                   |    |                   | log   |
+-------------------+----+-------------------------+  +-------------------+----+-------------------+-------+
FINANCE                                               LAUNCH (full-screen sheet)
+---------------------------------------------------+  +---------------------------------------------------+
| CASH | FLOOR | WEEKLY | REVENUE 52W | NET WORTH  | 80 | [✕] Plan the launch of the Pip 1  [Cancel][[LAUNCH]]|
+---------- 600 --------+-12-+------- 529 ---------+  +---------- 700 ----------+-16-+------ 425 -------+
| PROFIT AND LOSS       |    | CASH chart 529 x 280 |  | $149 [−10][−1][+1][+10] |    | LAUNCH EVENT      |
| (13wk)(52wk)(By year) |    | forecast sentence    |  | stats row (4)           |    | venue rows 64 x 5 |
| rows 36 x 8           |    +----------------------+  | demand curve 700 x 300  |    +-------------------+
| Replay year-end       |    | LOANS 3 x 168        |  | FOCUS GROUP glow bar,   |    | MARKETING curve,  |
+-----------------------+    +----------------------+  |  3 buttons              |    | stepper, readout  |
| REVENUE BY PRODUCT    |    | INSOLVENCY CLOCK     |  +-------------------------+----+-------------------+
+-----------------------+----+----------------------+  | summary line                                       |
ORDER (sheet: [✕] title [Cancel] [[Order]])             REVIEWS (sheet, today's layout)
| left 420: size, stepper, slider, rush, costs, lead |  | ring 260 | 3 paper cards 3 x 280 x 300          |
| right 690: chart 690 x 320, median-case lines, Why  |  | waterfall 700 x 300 | what would move it / median |
DILEMMA / EXPO INVITE: centred cards 720 (today's layouts), option cards min 64 tall, select-then-commit on Touch.
```

**Regular at its smallest frame (1000 x 600 instrument): what shrinks**

| Screen | At 1000 x 600 |
|---|---|
| Home | Lab 608 x 471 + timer chips; cards column 380 scrolls |
| Bench | The shell panel shrinks to 316 and scrolls. The gauge strip goes from 132 to 96 tall: value plus bar, with the detail in `[Why?]`. Board pitch is about 40 for Pip 1. |
| Research | The top row (bay, RP, surcharge) drops from 140 to 96. The preview panel becomes a drawer over the grid (as on Compact). |
| Market | The left column drops to 300. The scatter is 300 tall, and the table scrolls under it. |
| Products | The cards column drops to 380. The detail scrolls. |
| Deal desk | The list drops to 320. The detail's inner columns are 420 / 248. |
| Company | The left column (leads, candidates, facility strip) becomes one vertical scroll. The engineers card stays fixed on the right. |
| Finance | Both columns scroll. Loan cards are 3 x 150. |
| Sheets (Launch, Order, Reviews) | When the sheet's content area is under 600 tall, they switch to their Compact sheet (tabs) with Regular tokens. |

---

## 5. Touch interaction rules

### 5.1 Input inventory: every mouse-only or key-only action and its on-screen control

| Action | Today (Windows) | Touch / on-screen control (all classes) |
|---|---|---|
| Pause / speeds | Space, 1–4 | Top bar buttons (3.3) |
| Open an instrument | F2–F9, rail click | Rail tap; on Compact, Lab = ⌂ in the top bar |
| Back / close | Esc, overlay click | Android Back, `✕`, `‹` buttons, scrim tap on Regular cards (5.6) |
| Codex | F1 | `≡` → Codex, and the "Codex ›" link in every tip |
| Duplicate design | Ctrl+D | Bench header `⋯` → Duplicate, and the Designs tab |
| Auto-arrange | A | `[Auto]` in the Bench header |
| Upgrade to current | U | Bench header `⋯` |
| X-ray | X | `[X-ray]` toggle in the Shell tab / Shell panel |
| Rotate part | R, right-click | Selection toolbar `[⟲ Rotate]`. While dragging, a tap with a second finger rotates the dragged part. |
| Remove part | Del, Backspace | Selection toolbar `[✕ Remove]`, or drag the part off the board (onto the panel) with an Undo toast |
| Battery tool | B, bin click | Parts tab battery row `[Place]` (arms the tool) |
| Compare | C | Bench `⋯` → Compare (sheet on Compact) |
| Face the shell front | double-click turntable | `[Front]` button; one-finger drag still orbits |
| Explain a figure | hover tip (Kit.Tip, Kit.BenchTip) | Tap (figures) or long-press (controls) → tip popover (5.2) |
| Research preview | hover a tile | Tap selects + preview drawer; `[[Start]]` commits |
| Shelf dot / waterfall bar / chart point details | hover | Tap → callout |
| Launch price on the curve | drag the dot | Drag the dot (44 hit), or tap the curve to move it there, or the `[−10][−1][+1][+10]` stepper |
| Rail item names, lab hotspot labels | hover | Long-press shows the name; tap navigates |
| Skip a set piece | click, Esc | Tap anywhere after 400 ms, `[Skip ›]`, Back |
| Year-end next page | click, → | `[[Next]]`, swipe left; `[Back]`, swipe right |
| Wire item source | click the ticker | Tap the wire strip or a Wire sheet row |

### 5.2 Tips: tap and long-press ("Why?")

- `Kit.Tip` / `Kit.BenchTip` add class `df-has-tip` to the target and pick their behaviour from the input profile.
- **Mouse**: hover, as today. Long-press with the mouse is not used.
- **Touch**, two cases:
  - The target has **no tap action of its own** (a stat, a figure, a chip, a gauge value, a table cell): a **tap** opens the tip.
  - The target **has** a tap action (button, tile, list row, rail item): a **long-press** (450 ms, finger moved less than 10 u) opens the tip and swallows the click. A 10 ms haptic fires at 450 ms.
- **Tip popover**:
  - Card max width `min(360, safeWidth - 2 x Pad)`, Fs 14, padding 12.
  - Anchored under the target (above it if there is no room). It is clamped inside the safe area and never covers its own target.
  - It has a "Codex ›" link (44 hit) when the text names a Codex term.
  - It stays until a tap outside, Back, or opening another tip. Only one tip is open at a time.
- Every gauge and stat card keeps an explicit `[Why?]` chip (44 hit on C/R). Long-press is a shortcut, never the only way.
- **Tip granularity on Touch**: a tip target must meet R1 (44 x 44), so tips attach to a **card, stat block or whole row**, not to a single small figure.
  - Dense read-only rows (P&L lines, waterfall rows, axis median rows, table cells) carry no per-figure tip. Their explanation is one `[Why?]` on the section head, or the whole row is the target when the row is at least 44 tall.
  - On Mouse, today's per-figure hover tips may stay. They are marked `df-tip-mouse` and are skipped by R9 on Touch runs.
- First Touch session: Pip says once, "Press and hold anything to ask why."
- Rich content that is hover-only today (Research hover preview, waterfall "hover a bar", Launch venue hover) is redesigned as tap-to-select with a visible panel (sections 4.3 and 4.5), not as a tip.

### 5.3 Bench dragging with a finger

- **Pointer type**: `PointerType.touch` and `PointerType.pen` use the finger rules. `mouse` uses today's behaviour.
- **Finger offset**: while a part is dragged by touch, the ghost is drawn with its **bottom edge 24 u above the touch point**, centred horizontally on it. The cell under the ghost's **centre** is the snap anchor. On the side-lying Compact board, "above" is still screen-up. The finger never hides the part or the target cells.
- **Snap feedback**:
  - Target cells are outlined Lime if the placement is legal and Heat Red if not.
  - A one-line rule strip at the top of the board says why it is illegal ("Radio must touch the top edge").
  - A legal drop plays the solder "tsss" and a 10 ms haptic. An illegal drop returns the part (from the board) or cancels (from the bin) with a 6 u shake.
- **Starting a drag from the Parts list** (a vertical scroll view), by **drag-vs-scroll disambiguation**:
  - After 8 u of movement, if `|dx| > |dy|` and dx points toward the board, it is a **drag**.
  - If `|dy| >= |dx|`, it is a **scroll**.
  - A **long-press of 300 ms** (haptic) starts a drag whatever the direction.
  - On Regular, where the bin is left of the board, "toward the board" is +x. On Compact, where the panel is right of the board, it is −x.
- **On the board**:
  - One finger on a part: drag it after 6 u of movement.
  - One finger on an empty cell: nothing (no zoom), or pan (zoom mode).
  - Two fingers: pinch to zoom and pan (zoom mode only).
  - Dragging within 32 u of the board edge in zoom mode auto-pans at up to 600 u/s.
- **Tap alternative (no drag needed)**: tap a Parts row to **arm** it. The row turns amber and the legal anchor cells pulse on the board. Then tap a cell to place it (it snaps to the nearest legal anchor). Tap the row again, or Back, to disarm. The battery tool works the same way.
- **Selection**:
  - A tap on a placed part selects it (amber outline). The **selection toolbar** `[⟲ Rotate] [✕ Remove] [ⓘ] [Done]` appears at a fixed spot: in the Bench header on Compact (section 4.2), and in the 44 u row under the board on Regular and Wide. It does not float, so it never covers cells.
  - `ⓘ` opens the part's tip.
  - Removing shows a toast "Removed Radio · [Undo]" for 4 s.
- **Turntable**: one-finger drag orbits. `[Front]` faces it front. No pinch.

### 5.4 Scroll versus other gestures (everywhere)

- **Axis lock**: inside a scroll view, the first 8 u of movement decide the axis. Nested scrolls must use different axes (rule R8).
- **Sliders inside vertical scroll views**: the slider captures only when horizontal movement dominates. The thumb hit is 44.
- **Horizontal snap carousels** (rival cards, candidates, loan cards on the floor size) snap to card starts with a 12 u peek of the next card.
- **Edge swipes**: the OS owns them. No game gesture starts within 16 u of the left or right physical edge or 24 u of the bottom edge on Touch, which is why the 8 u text margin and the safe insets apply.
- **No double-tap actions anywhere** (they delay single taps by 300 ms on some devices and are undiscoverable).

### 5.5 Steppers instead of fine sliders

Wherever a value is chosen precisely, use a **stepper**: `[−] value [+]`, buttons 44 (32 on Wide).
- A tap steps by one.
- Holding repeats after 400 ms at 8 a second, and at 20 a second after 1.5 s.
- Tapping the value opens a numeric field (number keypad on Touch).
- A coarse slider may sit beside it where a range overview helps.

| Value | Step | Big step (extra buttons where room) | Coarse slider kept? |
|---|---|---|---|
| Planned price (Bench), launch price, change price | $1 | $10 | Launch: the curve dot |
| Batch size (Order) | 1k | 5k | Yes, 2k to 60k |
| Negotiation ask | $0.10 | $1 | Yes |
| Marketing a week | $500 | $1k | No (the curve is the readout) |
| Chassis W / H | 1 mm | — | No |
| Chassis T | 0.5 mm | — | No |
| Screen size | 0.1" | — | No |
| Clock | 5% | — | No |
| Engineers | 1 | — | No (today's stepper) |
| UI size (Settings) | one preset step | — | No |
| Volumes | — | — | Slider only (precision does not matter) |

### 5.6 Back behaviour

Android Back (the Input System reports it as Escape), Esc on Windows, and the on-screen `✕`/`‹` do the first of these that applies:
1. A drag is in progress: cancel it (the part returns).
2. A tip popover, callout, dropdown or armed part: close or disarm it.
3. A set piece is playing: skip or close it (as Esc today).
4. A modal, sheet or alert is open: close the top one if it is dismissable. Non-dismissable ones (first New Game, Bankrupt) ignore Back.
5. A drawer is open (Research preview) or a Split detail was pushed (floor size): close it or pop back to the list.
6. A Bench part is selected: deselect it.
7. On an instrument: go to the Lab (Home). **This is a change for mobile**: today `GameApp.Back` opens the menu on mobile.
8. On the Lab with nothing open: open the menu. A Back on the menu closes it. The game never exits on Back (exit is the OS's job; Windows has "Save and quit" in the menu).

iOS has no Back: every state in this list has a visible on-screen control that does the same thing (✕, ‹, ⌂, Skip). The runner's R9 checks it.

### 5.7 Keyboard and mouse extras on Windows (kept)

All of today's keys stay (Space, 1–4, F1–F9, Ctrl+D, A, C, U, X, R, B, Del, Esc, → on the year-end report), plus hover tips and right-click rotate. Single-key shortcuts are still ignored while a TextField has focus. None of them is the only way to do anything (5.1).

---

## 6. Mechanical checklist (the smoke runner enforces it)

### 6.1 How the runner finds things

- **Interactive elements carry the USS class `df-hit`.** Every Kit builder adds it: Button, Tabs items, tappable Chip, Toggle row/switch, Slider dragger, Stepper buttons and value, swatches, clickable rows, Research tiles, rail items, hotspots, toasts, the wire strip, and sheet header buttons. Code that registers `ClickEvent` or `PointerDownEvent` on a hand-made element must call `Kit.Hit(element)`, which adds the class. Runner fallback: any visible `Button`, `Slider`, `Toggle` or `TextField` counts as `df-hit` even without the class.
- **Exemptions** use `df-hit--exempt` plus a reason (`element.userData = "exempt: ..."`). They are allowed only for the Bench board cells (covered by R7), Wide-only scroll bars, and the modal scrim. The report lists every exemption.
- **Tips**: `Kit.Tip` adds `df-has-tip`.
- **Segmented groups** (tab bars, segmented controls, stepper groups, the rail) put their items in a parent with `df-seg`. Adjacent items in one group may touch (gap 0).
- **Board**: `BenchBoard` implements `IHitReport` and returns its pitch and every placed part's hit rect in panel units, because cells and parts are painted, not elements.
- **Coordinates**: `worldBound` is in panel units (u). The panel scale is already applied. `Layout.Safe` is in u. All checks use u with a tolerance of **0.5 u**.
- **Visible** means: display is not None, visibility visible, opacity > 0.05, non-zero size, and the element is on the top layer. If a modal or sheet is open, only its subtree is checked, plus the toast layer. Otherwise the shell and the current instrument are checked.

### 6.2 Rules (each failure is reported with the shot name, rule, element path, rect, value and limit)

| Id | Rule | Limit |
|---|---|---|
| **R1 Target size** | Every visible, enabled `df-hit` (its own rect, not clipped) is at least the minimum in both dimensions | 44 x 44 on Compact, Regular, or any Touch run; 24 x 24 on Wide with Mouse |
| **R2 Target spacing** | Two `df-hit` elements, neither containing the other and not in the same `df-seg`, are at least the gap apart (warning on Wide) | 4 u (C/R), 2 u (W) |
| **R3 Font size** | Every visible TextElement with text has `resolvedStyle.fontSize` >= 12. Labels with `df-body` must be >= 14 on C and >= 15 on R/W. Figures with `df-figure` must be >= 16 on C | 12 / 14 / 16 |
| **R4 Safe area** | The rect of every visible `df-hit` and every visible text element lies inside the allowed rect: the canvas shrunk per side by `max(inset, m)`, where m = 8 on the left, right and bottom on Touch, and 0 at the top and on Mouse | inside, ±0.5 |
| **R5 No overflow** | (a) The **visible part** of every element (clipped by overflow-hidden ancestors and scroll viewports) lies inside the canvas. (b) A NoWrap label without `df-ellipsis` whose measured text width exceeds its content width by more than 1 u fails ("text cut"). A wrapped label whose text height exceeds its box inside an overflow-hidden parent fails. (c) A `df-hit` that is less than 90% visible because of a **non-scrolling** ancestor fails (half-hidden buttons). Partly scrolled-out items inside a ScrollView are fine. | — |
| **R6 No overlap** | Two visible `df-hit` elements, neither containing the other: intersection > 1 u² fails. Two visible text elements, neither containing the other: intersection > 4 u² fails, unless one has `df-overlap-ok` (for example chart dot labels inside a cluster). Today's Company lead cards fail this: "Pick from the candidates below." runs into the effect line (screenshot 33) | 1 u² / 4 u² |
| **R7 Board** | On Touch: board pitch >= 36 u, and every placed part's hit rect >= 44 x 44 | 36 / 44 |
| **R8 Scroll views** | A ScrollView's viewport is at least 88 u along its scroll axis on Compact. No ScrollView nests inside another with the same axis | 88 |
| **R9 Touch reachability** | On Touch runs: every `df-has-tip` element is a `df-hit` or inside one. Every open modal or sheet has a visible close control (`✕`, Cancel or Decide later) unless it is marked non-dismissable. Every instrument shows the rail (or the ⌂ button) | — |
| **R10 Class tokens** | No visible Label with a font size outside the current class's type scale (catches hard-coded sizes left from 1080p) | sizes in 2.1 |

### 6.3 Run matrix and output

- **Presets** (section 1.2): `phone`, `phone-min`, `phone-notch`, `phone-notch` mirrored (`-safe 0,0,120,40` for landscape-right), `tablet`, `tablet-small`, `regular-min`, `laptop` and `desktop`. Also `phone` with `-uiscale 150`, which must clamp at the floor and still pass.
- **States**: every shot `tools/shot.ps1` takes today (screens at the start, week 30 and week 60; every modal; every set piece; every year-end page). Added:
  - Every **tab** of every Compact tabbed screen and sheet. `Kit.Tabs` registers with the runner so it can select each one.
  - Bench with a part **selected**, Bench with a part **armed**, and Bench in **zoom mode** (`phone-min`).
  - The Research **preview drawer** open.
  - One **tip popover** open per screen. The runner opens the first `df-has-tip` element in each screen.
  - The Wire sheet, the menu, settings (each tab), new game, save and load.
- **Output**: `Logs/<preset>/layout_report.json` (preset, canvas, safe rect, class, profile, and violations with shot, rule, element path, rect, value and limit). Each failing shot also gets `<shot>_layout.png`, a copy with violations outlined in red and the safe area tinted. `smoke_result.json` gains `layoutViolations` (count per rule). Any R1 to R9 violation fails the run. R10 and R2 on Wide are warnings.
- **Debug overlay**: `-layoutdebug` (or F12 in development builds) draws every `df-hit` rect, the safe area and the 8 u margin live.

---

## 7. Exit test and documents this changes

- GAME_DESIGN §15.1 holds the updated slice exit test: item 3 gives the device performance targets and item 4 is "works on phone, tablet and desktop size classes". That section is the source; this file only defines the reference phone and the checklist the test points to.
- **Reference mid-range Android phone** (for the 60 fps claim): a 2022–2023 mid-range device with 6 GB RAM, a GPU of Adreno 619 or Mali-G68 class, at 1080 x 2400, running the APK release build. An emulator does not count. The lead names the exact phone in the exit-test log.
- **Now stale, owned by others** (not edited here; listed for the lead):
  - `docs/BUILDING.md` "Layout" bullet (1920 x 1080 reference, the 1800 x 960 instrument area) and "Explain every number: a hover tip". Both should point here.
  - GAME_DESIGN §14.3 type sizes (13/15/18/24/32/56/96 pt at the reference resolution): these are now the Wide row of §2.1 here.
  - §14.4 "turntable 512 on mobile" and the thumbnail budget: still right, but the turntable only renders while visible (4.2).
  - §15.2 row "M8 Mobile" ("touch, safe areas"): most of that moves into M1 by this spec. Its 30 fps low-end target stays as an M8 gate.
  - `Theme.cs` size constants and `ProjectBuild.cs` PanelSettings (ScaleWithScreenSize 1920 x 1080).
  - `GameApp.Back` (5.6 step 7).

## 8. Build order (suggested to the lead)

1. **Layout service**: scale, form factor, flags (`-dpi -form -safe -touch -uiscale -layoutdebug`), BleedRoot/SafeRoot, size classes with hysteresis, and the `Layout.Changed` rebuild.
2. **Tokens + Kit**: `Theme.T` per class, `df-hit` everywhere, Stepper, Sheet, Alert, touch tips, `df-seg`, and `Kit.Tabs` runner hooks.
3. **Runner checks** (section 6). Then run them on today's screens: the failures are the to-do list.
4. **Shell** per class (rail, top bar, Wire strip, toasts, Back).
5. **Bench** (4.2 and 5.3), then the Launch and Order sheets: the slice's core loop on a phone.
6. **Research, Products, Deal desk, Market, Company, Finance, Home.**
7. **Set pieces**, menu, settings, new game, save and load.
8. APK on the reference phone: fps, the 16 ms gauge update, and a 30-minute play session by hand.
