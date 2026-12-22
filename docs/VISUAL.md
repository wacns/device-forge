# Solderline visual and tutorial spec: picture first

Build spec for the picture-first rework. It covers the look (§1), every art file (§2), every screen (§3) and the tutorial (§4).
`docs/LAYOUT.md` still rules sizes, safe areas and touch. Where the two differ on **look, rail, top bar, words or Pip**, this file wins.
Sizes are in units (u, about 1 pt). Wireframes show Compact at about 900 x 410.

**What is wrong today** (seen on the phone screenshots as a new player)
- Every screen is the same near-black page with grey cards. Nothing but the lab has a picture larger than 24 u.
- The rail is seven thin grey line icons without names.
- The first screen gives five sentences to read and four rings to guess at. The first *action* is two screens away.
- Numbers come before meaning: "0.84/1.40 W", "est 5.9 ±1.5", "6.6 RP", "Surcharge +75%", "4 x 3^0.55".
- Empty screens explain rules in paragraphs. Offers shows about 90 words when nothing is happening.
- The phone the player is making is a small thumbnail almost everywhere.

**Five promises of the rework**
1. A picture says what a thing is. The number says how much. Words come third.
2. One big thing to look at and one amber button to press on every screen.
3. Each screen has its own colour. You know where you are without reading.
4. The player's phone is always large and always in their colour.
5. Every detail that exists today still exists, one tap deeper.

---

## 1. Style rules

### 1.1 The renders

All art is made by `tools/art/sdf.py`. The approved look: soft, rounded, toy-like objects, saturated colours, warm key light, cool rim, soft contact shadow, transparent background.

| Rule | Value |
|---|---|
| Objects and parts | `yaw=32, pitch=30`. Flat board parts (chips, sockets): `yaw=30, pitch=42` so they also read on the board |
| Icons | `yaw=25, pitch=18`, one object, filling 88% of the frame |
| People | `yaw=16, pitch=6, zoom=.86, center=(0,.08,0)`, head and shoulders, cropped by the bottom edge |
| Pip | `yaw=18, pitch=8`, whole body, feet inside the frame |
| Wide scenes | `yaw=0..20, pitch=10..16, zoom=1.6..2`, real floor and back wall (parts), so the PNG is opaque |
| Light | The defaults in `sdf.py` (`key #FFF1DC`, `rim #7FB4FF`). Never change them per picture. Night scenes darken the materials, not the light |
| Ground shadow | Objects standing on something: `ground=` their lowest point. Icons and people: none |
| Rounding | No sharp edge. Edge radius at least 6% of the object's size |
| Thickness | Nothing thinner than 0.05 (parts) or 0.08 (icons); thin rods vanish at 24 u |
| Pieces | 3 to 9 readable shapes for an icon, up to 24 `Part`s for an object, up to 40 for a scene |
| Materials | Plastic `rough .35-.5`. Rubber `.7`. Metal `rough .25, metal .7`. Glass and lenses `rough .08, spec 1`. Lamps, screens, LEDs `glow .3-.8` |
| "Glass" | The renderer has no transparency. Show contents by cutting the wall away or leaving a gap |
| Colour shift | Lit planes come out one to two steps lighter than the hex. Pick the base colour darker, and check the PNG, not the hex |
| Padding | The object keeps 6% clear on all sides. People may touch the bottom edge only |
| Text in art | **None.** No letters, digits, currency signs, flags or logos. Emblems are shapes. Coins carry a raised dot and ring, paper carries bars |
| Faces | Two oval eyes, soft brows, a simple mouth, a round nose. Same head kit as `person()` in the approved sample. Never a likeness of a real person |
| Originality | Nothing traced, copied or "in the style of" a named product, brand, game or character |

**Shadow at the frame edge.** The renderer's ground shadow runs out to the right edge and gets cut there. Every transparent picture with `ground=` goes through this (tested on the sample objects):

```python
def edge(im, m=.06):                      # fade only the shadow (pure black pixels) towards the frame
    a = np.asarray(im).astype(np.float32); h, w = a.shape[:2]; y, x = np.mgrid[0:h, 0:w]
    d = np.minimum(np.minimum(x, w-1-x)/(w*m), np.minimum(y, h-1-y)/(h*m)).clip(0, 1); d = d*d*(3-2*d)
    a[..., 3] = np.where(a[..., :3].max(-1) < 8, a[..., 3]*d, a[..., 3])
    return Image.fromarray(a.astype(np.uint8), 'RGBA')
```

**Working method.** One script per package: `tools/art/make_<group>.py`, a dict `name -> function` returning `(parts, kwargs)`; `python make_<group>.py [name ...]` renders all or some; at most 4 worker processes, because five artists share one machine. Draft at `size=96, ss=1`. Final with `ss=2`, saved with `optimize=True`. Put parts of one material into one `union`.

Shared shapes live in one file each, so nobody waits or overwrites: `common_edge.py` (the function above) and `common_phone.py` (`phone()`) by the parts artist, `common_people.py` (head kit, Pip's body, glove) by the people artist. These are written first; other packages import them and draw their figure-free pictures until they exist. Do not edit `sdf.py`; ask the lead.

**Measured** (seven processes at once): 192 px 1.4 to 7 s, 256 px 2.5 to 14 s, 320 px 4 to 30 s; a simple 640 x 360 scene alone 29 s. Files: 192 px about 18 KB, 256 px about 27 KB, 320 px about 36 KB.

**Acceptance test for every picture.** Paste it on its screen's card colour (§1.2) at 100%, 64 px and 28 px on one contact sheet. (1) Someone can name it at 64 px without the file name. (2) Icons are still told apart at 28 px. (3) No cut shadow, no speckle, no missing pixels. (4) Tiers of one part differ in **silhouette or main colour**, not only in detail.

### 1.2 Colour

**One coloured world per screen.** Each screen has a backdrop picture, a gradient under it, and cards in the same hue. Never plain grey, never pure black.

| Screen | Gradient top | Gradient bottom | Card | Accent |
|---|---|---|---|---|
| Lab (home) | `#5A2E4A` | `#2A1B3D` | `#4A2B52` | `#FF9F5A` |
| Bench | `#0F4A4A` | `#10283A` | `#17505A` | `#2FD3C0` |
| Research | `#43278A` | `#20164A` | `#46308C` | `#B08CFF` |
| Market | `#1B3F86` | `#12214E` | `#24478C` | `#5AA9FF` |
| Products | `#7A3A1E` | `#3A1B26` | `#7A3F2A` | `#FF8A4C` |
| Deals | `#7A2450` | `#351536` | `#74305C` | `#FF6FA8` |
| Company | `#2B5E2F` | `#142F2C` | `#2F5F3C` | `#8EDB5A` |
| Money | `#66500F` | `#2E2418` | `#5E4A1C` | `#FFCB3D` |
| Sheets, menu, settings | `#2C2A5E` | `#17173A` | `#343368` | `#8FA2FF` |
| Set pieces, title, ending | `#2A1F5C` | `#0E0C26` | `#332A66` | `#FFB02E` |

- A launch, order or price sheet takes the colour of Products; a card (dilemma) takes Deals; a research sheet takes Research.
- **Text** `#FFF8EC` on cards: 7.0 to 12:1 on every card above (computed). **Quiet text** `#D9D2E6`: 5.1 to 8.6:1. `Theme.TextFaint` is no longer used for text.
- **Wells.** Coloured figures, bars and charts sit in a dark inset `#14122B`, radius 8. The five axis colours, red and yellow are 5.9 to 12.7:1 there, but some fall to 2.4:1 on some cards. Rule: *coloured data only on a well; plain text anywhere.* The accent is for tiles, outlines and large shapes, not for small text on cards.
- **Amber `#FFB02E` with ink `#2A1600`** (9.5:1) is the one "do this" colour. One amber button per screen. Other buttons: the card colour one step lighter with light text.
- Good is lime `#9BD94C`, bad is red `#FF5A4E`; both always with an icon (`state_ok`, `state_bad`), never colour alone.
- The five axis colours, rival colours and company colours keep their meaning. Rail and top bar are `#17122E`.

**Colour of the art by category**

| Category | Main colours |
|---|---|
| Chip, speed | amber `#FFB02E`, graphite `#2B303B`, green board `#2F8F63` |
| Radio | coral `#FF6A4D` with teal waves `#2FD3C0` |
| Screen | teal `#2EC4B6` |
| Battery | blue `#4C9BFF` (nickel: green `#7BD23F`) |
| Body, build | violet `#A47CFF` |
| Extras, features | lime `#9BD94C` |
| Money | gold `#FFC23E`; costs coral |
| Research | violet `#9B6BFF` |
| Boxes, stock | cardboard `#D99A5B` with a pink tape `#FF6B9A` |
| Pip | yellow `#FFC02E`, rubber `#A9661F`, LCD mint `#BFF3C8` |

### 1.3 The UI around the pictures

- **Gradient tile** behind every picture: rounded square, radius 22% of its size, the category colour from 100% (top) to 70% value (bottom), and a 2 u lighter top edge. UI Toolkit has no gradients: `Kit.Gradient(top, bottom)` makes one 4 x 64 texture per pair and caches it.
- **Cards**: radius 16 (Compact), 18 (Regular), 20 (Wide); no hairline; a 3 u darker bottom edge so they look like solid blocks. Selected: a 3 u amber outline and scale 1.02.
- **Buttons** 48 u tall on Compact where there is room, never below 44; radius 14; 3 u darker bottom edge; pressed: moves down 2 u.
- **Picture sizes (u)**

| Use | Compact | Regular | Wide |
|---|---|---|---|
| Hero (one per screen) | 150-200 | 220-280 | 260-360 |
| Card picture | 72-96 | 96-120 | 112-144 |
| Tile picture | 56-64 | 72 | 80 |
| Rail picture | 28 (32 when the safe height is 390 or more) | 36 | 40 |
| Stat icon beside a number | 24 | 28 | 28 |
| Chip icon | 20 | 22 | 22 |

- **Pictures or glyphs?** Things are pictures. Pure controls stay thick vector glyphs from `Icons.cs` in light colour: close, back, chevron, menu, more, plus, minus, play, pause, speed, skip, tick in a list. All other `Icon` uses are replaced.
- **Backdrops** are drawn at 35% to 55% strength over the gradient, anchored bottom right, and never put an object behind text.
- **Motion**: pictures pop in (scale .8 to 1, 180 ms), a gained thing flies to its counter (350 ms), the hero bobs 3 u every 3 s. Reduce motion: everything appears in place, with a 120 ms fade.
- **Disabled**: the picture at 45% with `state_lock` in the corner, and its condition as a picture plus a number. Never grey text only.

### 1.4 Words: hard limits

Counted at Compact, 100% UI size. A number with its unit is not a word. The smoke run should count them.

| Place | At most |
|---|---|
| Whole screen before any tap | 40 words; Home 25 |
| Card | title 3 words + one line of 6 |
| Tile | 2 words |
| Button | 2 words (plus a price) |
| Tab | 1 word, with a picture |
| Screen or sheet title | 3 words |
| Toast, news strip | picture + 7 words |
| Pip | 12 words |
| Empty state | picture + 6 words + 1 button |
| Card story (dilemma) | 20 words; each option 3 words + effect chips |
| "Why?" sheet (one tap deeper) | 60 words, and it starts with a picture row |

- No paragraph on a first level. No sentence that repeats what a number shows. No formula outside a "Why?" sheet.
- Text from Core that is longer than its limit is not cut with dots. The client shows its own short line, built from the event kind and its numbers, and puts the full text behind the "Why?" glyph.
- **"Why?"** is a round 28 u glyph (44 u hit) on the card, not a text button.
- `Kit.Caps` labels become icons. The label comes back as the first line of the tip.

**Plain words**

| Today | New | Picture |
|---|---|---|
| SoC | Chip | `parts/soc_t1` to `soc_t6` |
| NiMH / Li-ion / Li-poly | Nickel / Lithium / Slim lithium | `parts/cells_t1` to `cells_t4` |
| Stamina 8.6 h | 8.6 h | `icons/axis_stamina` |
| Score index 95 | 95 | `icons/stat_score` |
| est 5.9 ±1.5 | star, 4-7 | `icons/star` |
| Heat 0.84/1.40 W | a bar, half full | `icons/stat_heat` |
| Space 25 cells | 25 | `icons/stat_space` |
| Tooling $35k, 5 wk | $35k, 5 wk | `icons/cash`, `icons/stat_time` |
| Issues: All clear | tick | `icons/state_ok` |
| RP a week | 6.6 | `icons/rp` |
| Bay 1 idle: RP lost | Free desk | `research/bay_idle` |
| Surcharge | Too much of one | `research/surcharge` |
| Shelf appeal | Appeal | `icons/stat_appeal` |
| Awareness | Known by 69% | `icons/stat_reach` |
| Offers, Deal desk | Deals | `icons/nav_deals` |
| Finance, P&L | Money, In and out | `icons/nav_money` |
| Overdraft floor | Lowest allowed | `research/overdraft` |
| Counterparty | their face and name | `people/deal_metro` and the others |
| Clear out | Sell off | `icons/stat_price` |

### 1.5 Loading and importing

- `Client/UI/Pic.cs`: `Pic.Tex("parts/soc_t1")` loads `DFArt/<key>` once and caches it. `Kit.Pic(key, size)` is an element with `ScaleToFit`, picking off. `Kit.PicTile(key, size, colour)` adds the gradient tile. `Pic.Has(key)`.
- Core's picture keys have no group: the client maps `choice_*` to `parts/`, `card_*` to `scenes/`, and `opt_*` as in §2.2.
- A missing key draws a coloured tile with a "?" and is listed in `smoke_result.json` as `missingArt`. One missing picture fails the smoke run.
- Import (an `AssetPostprocessor` for this path): texture type Default, sRGB, alpha is transparency, clamp, no read/write. **Mipmaps and trilinear on** for `icons`, `parts`, `research`, `people`, or they shimmer at 24 u. No mipmaps for `scenes`. Non-power-of-two: none. iOS and Android ASTC 6x6; `scenes/bg_*` and `scenes/room_*` ASTC 8x8. Windows: DXT5 or BC7.
- `scenes/room_*` and `scenes/set_*` are loaded when needed and released when their screen closes.
- Accessibility: every picture-only button has a tip with its name.

---

## 2. The asset list

Path: `Client.Unity/Assets/DeviceForge/Art/Resources/DFArt/<group>/<name>.png`. Names are lowercase, exact, and used as keys without `.png`.

| Package | Group | Files | Pixels | Estimated size |
|---|---|---|---|---|
| (a) | `parts` | 56 | 256 x 256 unless noted | 1.7 MB |
| (b) | `icons` | 60 | 192 x 192 | 1.1 MB |
| (c) | `research` | 60 | 256 x 256 | 1.8 MB |
| (d) | `people` | 60 | 320 x 320 unless noted | 2.2 MB |
| (e) | `scenes` | 57 | see list | 11 MB |
| | **Total** | **293** | | **about 18 MB, limit 25 MB** |

Limits per file: icon 40 KB, object 70 KB, person 90 KB, card or event scene 220 KB, backdrop or stage 260 KB, room, title or ending 700 KB. If a scene is larger, simplify its surfaces; do not lower its size in pixels.

**Shared, never drawn twice**: research tiles for Silicon, Radio, Display and Cells tiers use the part pictures (`soc_t*`, `radio_t*`, `display_t*`, `cells_t*`). Tiers above the last drawn one use `research/future_<track>`; on the board they use the last drawn part. The live 3D phone (`DevicePreview`) stays the picture of every real product.

### 2.1 Package (a): `parts` (56)

Every tier must look better than the one before: more pins, more colour, more glow, slimmer.

| File | Picture |
|---|---|
| `soc_t1` | Small graphite chip on a green board, 3 fat gold pins a side, dull gold lid |
| `soc_t2` | Same chip, bright gold lid, 4 pins a side |
| `soc_t3` | Teal board, silver lid with a cut feather-shaped groove |
| `soc_t4` | Teal board, silver lid, two small memory blocks beside it |
| `soc_t5` | Violet board, copper lid with an arc of light on it |
| `soc_t6` | Violet board, glowing amber core in a dark frame, pins all round |
| `radio_t1` | Coral box with one stubby black antenna and one teal wave |
| `radio_t2` | Coral box, longer antenna, two waves |
| `radio_t3` | Silver shielded box, spring antenna, two waves, one small parcel cube |
| `radio_t4` | Silver box, folded antenna, three waves, three parcel cubes in a row |
| `radio_t5` | Slim white box, flat ribbon antenna, wide bright waves |
| `display_t1` | Small chunky screen, green-grey glass, dark blocky smiley made of squares |
| `display_t2` | Same size, four grey steps shown as a staircase of squares |
| `display_t3` | Slimmer frame, soft pastel colour stripes |
| `display_t4` | Slim frame, bright picture of a sun over a hill |
| `display_t5` | Thinnest frame, vivid fish picture with fine detail, bright edge light |
| `cells_t1` | Pack of three green round cells in a band |
| `cells_t2` | Flat blue block with a white lightning bolt |
| `cells_t3` | Deeper blue block, two bolts, brass contacts |
| `cells_t4` | Very thin silver-blue pouch with a cyan bolt, slightly bent |
| `cell_tile` | One battery cell seen from above for the board, white-grey, **tinted by the UI** |
| `audio` | Round violet speaker with a metal mesh |
| `vibration` | Small motor with an off-centre weight and two wiggle marks |
| `ir` | Dark red window block with three small light dots leaving it |
| `input_full` | Phone keypad of 12 cream keys and a round control |
| `input_compact` | Shorter keypad, 9 wide keys |
| `input_slider` | Phone body half slid open with keys below |
| `shell_tint` | Empty phone body front, white-grey, **tinted by the UI** with the shell colour |
| `shell_shine` | Same outline, only highlights and edges, laid over the tint untinted |
| `preset_brick` | Thick strong phone, orange bumpers |
| `preset_everyday` | Friendly rounded blue phone |
| `preset_slim` | Thin silver phone, side turned to the viewer |
| `size_width` | White phone body with two teal arrows sideways |
| `size_height` | White phone body with two teal arrows up and down |
| `size_thick` | White phone from the side with two teal arrows across |
| `size_screen` | Screen with two teal arrows on its diagonal |
| `choice_screen` | A phone with a big bright screen, small battery beside it (first choice, left) |
| `choice_battery` | Same phone, thicker, a huge blue battery hugging it (first choice, right) |
| `board_base` | Green circuit board seen from above with soft copper tracks, no parts, 512 x 256 |
| `board_socket` | Empty 2 x 2 socket with gold contacts and a bright rim (the missing part) |
| `board_waste` | Small orange-striped dead cell |
| `board_hotspot` | Glowing red-orange heat blob with two flames |
| `board_antenna` | Short antenna stub that marks the top of the phone |
| `board_keys` | Strip of keypad keys for the lower end of the board, 256 x 512 |
| `phone_unfinished` | Phone lying open, one empty glowing socket, a screwdriver beside it |
| `phone_back` | Phone from behind, cover off, battery showing |
| `phone_exploded` | Shell, screen, board and battery floating apart in layers |
| `phone_kobbel` | Kobbel's style: chunky orange-red brick, big keys |
| `phone_vantine` | Vantine's style: slim cream and brass, jewel button |
| `phone_echoline` | Echoline's style: plain blue-grey, very ordinary |
| `band_value` | Simple phone on a small pile of coins |
| `band_main` | Rounded phone on a shopping bag |
| `band_flagship` | Shining phone on a velvet cushion |
| `clock_slow` | Chip with a blue snail shell |
| `clock_fast` | Chip with orange flames behind it |
| `part_unknown` | Closed crate with a glowing seam, for parts not known yet |

### 2.2 Package (b): `icons` (60)

One object, chunky, readable at 24 to 44 u on a dark or coloured ground. Give dark objects a light rim. All 192 x 192.

| File | Picture |
|---|---|
| `nav_home` | Small garage house, warm lit door |
| `nav_bench` | Soldering iron crossing a green board |
| `nav_research` | Violet flask with bubbles |
| `nav_market` | Blue market stall with a striped awning |
| `nav_products` | Orange phone standing in an open box |
| `nav_deals` | Pink telephone handset with a speech bubble |
| `nav_company` | Three small round people, green shirts |
| `nav_money` | Fat gold piggy bank |
| `cash` | Stack of three gold coins |
| `rp` | Glowing violet drop (research points) |
| `news` | Rolled newspaper with a coral band |
| `calendar` | Tear-off calendar with a red top and dots |
| `wait` | Hourglass with gold sand |
| `axis_perf` | Amber lightning bolt on a small chip |
| `axis_screen` | Teal screen with a shine stripe |
| `axis_stamina` | Blue battery with a bolt |
| `axis_build` | Violet phone body with a diamond facet |
| `axis_features` | Lime puzzle piece |
| `stat_score` | Gauge dial, needle to the right |
| `stat_cost` | Coin with a small spanner |
| `stat_price` | Amber price tag with a string |
| `stat_heat` | Thermometer with a red bulb |
| `stat_space` | Four squares, one lifted out |
| `stat_weight` | Round kitchen weight |
| `stat_stock` | Cardboard box with pink tape |
| `stat_delivery` | Small round delivery van |
| `stat_sales` | Shopping bag with an up arrow |
| `stat_share` | Pie with one slice pulled out |
| `stat_buyers` | Two round heads, one waving |
| `stat_reach` | Megaphone with two waves |
| `stat_appeal` | Coral heart with a shine |
| `stat_profit` | Coin on top of a rising staircase |
| `stat_time` | Round clock |
| `fx_loyalty` | Two hands shaking inside a heart |
| `fx_morale` | Smiling sun face |
| `fx_skill` | Graduation cap on a gear |
| `fx_reputation` | Ribbon rosette |
| `fx_nothing` | Calm grey-violet cloud |
| `state_ok` | Lime disc with a raised tick |
| `state_warn` | Yellow rounded triangle with a raised bar and dot |
| `state_bad` | Red octagon with a raised cross |
| `state_lock` | Brass padlock, closed |
| `state_new` | Amber burst star |
| `state_soldout` | Empty box turned upside down |
| `act_auto` | Magic wand with a star |
| `act_undo` | Fat curved arrow to the left |
| `act_compare` | Two phones, one bright, one pale |
| `act_rotate` | Chip with a round arrow |
| `act_remove` | Small bin, lid open |
| `act_copy` | Two overlapping blueprint sheets |
| `act_restock` | Box with a raised plus on it |
| `act_ask` | Speech bubble with a coin in it |
| `act_settings` | Lavender gear |
| `act_save` | Chunky storage disk |
| `act_sound` | Speaker cone with a wave |
| `star` | Gold star (reviews) |
| `trophy_device` | Gold cup with a phone on top (Device of the Year, also "a trophy") |
| `trophy_value` | Silver cup with a coin on top (Best Value) |
| `trophy_innovator` | Violet cup with a bulb on top (Innovator) |
| `goal` | Checkered flag on a small hill |

`EffectKind` to picture: Cash `cash`, Awareness `stat_reach`, Loyalty `fx_loyalty`, Morale `fx_morale`, Skill `fx_skill`, Research `rp`, UnitCost `stat_cost`, Price `stat_price`, Time `stat_time`, Reputation `fx_reputation`, Nothing `fx_nothing`. An option's `opt_<key>` picture has no file of its own: show the picture of its **first effect** large, on a tile.

### 2.3 Package (c): `research` (60)

| File | Picture |
|---|---|
| `process_t1` | Big coarse silicon wafer, 4 large squares |
| `process_t2` | Wafer with 9 squares, amber sheen |
| `process_t3` | Wafer with 16 squares, teal sheen, tweezers |
| `process_t4` | Wafer with a fine grid, rainbow sheen, light beam |
| `assembly_t1` | Two gloved hands and a screwdriver over a phone body |
| `assembly_t2` | Small robot arm placing a tiny chip |
| `assembly_t3` | Press stamping a short keypad |
| `assembly_t4` | Two halves of a thin body closing, no gap |
| `assembly_t5` | Slider rail with a phone top gliding on it |
| `track_silicon` | Amber badge shape with a chip |
| `track_process` | Copper badge with a wafer |
| `track_radio` | Coral badge with an antenna |
| `track_display` | Teal badge with a screen |
| `track_cells` | Blue badge with a battery |
| `track_assembly` | Violet badge with a screwdriver |
| `future_silicon` | Blueprint roll with a glowing chip outline |
| `future_process` | Blueprint roll with a wafer outline |
| `future_radio` | Blueprint roll with a wave outline |
| `future_display` | Blueprint roll with a screen outline |
| `future_cells` | Blueprint roll with a battery outline |
| `future_assembly` | Blueprint roll with a body outline |
| `bay_idle` | Empty lab desk, lamp off, a cobweb |
| `bay_busy` | Same desk, lamp on, flask bubbling |
| `bay_done` | Same desk, glowing gift box |
| `surcharge` | Balance scale tipped by a tall stack on one side |
| `facility_1` | Garage: small house, roller door half open |
| `facility_2` | Workshop: brick building, big window, chimney |
| `facility_3` | Studio lab: white building with tall glass and trees |
| `facility_4` | Tech building: six-storey glass block |
| `facility_5` | Campus: ring building round a garden |
| `lab_level_1` | Magnifier on a stand |
| `lab_level_2` | Oscilloscope with a green wave |
| `lab_level_3` | Microscope |
| `lab_level_4` | Small oven for boards, warm glow |
| `lab_level_5` | Test chamber with a round window and frost |
| `lab_level_6` | Precision robot arm under a dome frame |
| `venue_none` | Phone on a plain shop shelf |
| `venue_garage` | Garage door, one spotlight, five stools |
| `venue_booth` | Fair booth with a counter and pennants |
| `venue_hall` | Stage with a big screen and rows of seats |
| `venue_arena` | Round arena with light beams |
| `market_none` | Quiet mouse beside a phone |
| `market_flyers` | Fan of colourful flyers |
| `market_posters` | Poster column with a phone poster |
| `market_billboards` | Huge billboard above small roofs |
| `focus_free` | Two friends on a sofa with a phone |
| `focus_panel` | Five people round a table |
| `focus_study` | Clipboard with bars and a row of heads |
| `focus_trial` | Crowd of small people, each with a phone |
| `loan_small` | One coin bag with a small seedling |
| `loan_medium` | Three coin bags on a trolley |
| `loan_large` | Open vault with stacked bags |
| `loan_investor` | Handshake over a slice of cake |
| `overdraft` | Piggy bank in water up to its nose |
| `expo_none` | Closed curtain |
| `expo_small` | Small stand with one table and a lamp |
| `expo_large` | Two-storey stand with a giant phone |
| `batch_small` | One box |
| `batch_medium` | Pallet with six boxes |
| `batch_large` | Truck full of boxes |

Lab levels above 6 repeat 1 to 6 with a gold tile. Ads: $0 `market_none`, up to $5k a week `market_flyers`, up to $20k `market_posters`, above that `market_billboards`.

### 2.4 Package (d): `people` (60)

People are 320 x 320, head and shoulders. Skin tones run over at least six steps from very light to very deep; ages 20s to 70s; hair, headwear, glasses and clothing vary. No national costume, no caricature.

**Pip** (`pip_*`, 320 x 320): a stocky yellow multimeter with rubber corners, a mint LCD face with two block eyes and a mouth made of LCD bars, a round dial as a belly, two cable arms (one red, one black) ending in round mitts with probe tips, two rubber feet. He has a chipped corner.

| File | Picture |
|---|---|
| `pip_wave` | Waves, bright eyes (hello) |
| `pip_point` | Points left with the red arm (mirror in the UI to point right) |
| `pip_think` | Hand on the dial, eyes looking up |
| `pip_happy` | Small smile, both arms open |
| `pip_cheer` | Jumps, both arms up, stars |
| `pip_worried` | Wavy mouth, one drop of sweat |
| `pip_sad` | Head down, dim LCD |
| `pip_wow` | Round eyes, arms at his cheeks |
| `pip_work` | Welding mask up, holding a soldering iron with a spark |
| `pip_sleep` | Eyes closed, leaning, two bubbles |
| `hand_tap` | Cream glove, index finger pressing down (tutorial hand), 256 x 256, fingertip at 30% from the left and 12% from the top |
| `hand_drag` | Same glove, thumb and finger pinching, pinch point at the same place |

| File | Picture |
|---|---|
| `founder` | The player from behind three-quarters: hooded jacket, cap, face hidden, so anyone fits |
| `engineer_1` | Woman, 20s, brown skin, headband, teal overalls |
| `engineer_2` | Man, 50s, light skin, moustache, orange overalls |
| `seat_empty` | Empty swivel chair under a small lamp |
| `lead_01` | Woman, 60s, deep brown skin, short grey curls, red glasses |
| `lead_02` | Man, 40s, tan skin, black beard, green jumper |
| `lead_03` | Woman, 20s, light skin, black bob, yellow raincoat |
| `lead_04` | Man, 60s, pale skin, bald, white beard, blue shirt |
| `lead_05` | Woman, 30s, light skin, blond bun, violet jacket |
| `lead_06` | Man, 30s, very deep skin, short fade, coral shirt |
| `lead_07` | Woman, 40s, olive skin, brown waves, grey blazer |
| `lead_08` | Woman, 30s, tan skin, teal headscarf |
| `lead_09` | Man, 20s, light brown skin, big curls, round glasses, striped top |
| `lead_10` | Woman, 50s, brown skin, long black plait with grey, amber cardigan |
| `lead_11` | Man, 50s, olive skin, grey side parting, dark waistcoat |
| `lead_12` | Woman, 70s, light skin, white short hair, bright pink scarf |
| `rev_benchmark` | The Benchmark, calm: woman, 40s, brown skin, square glasses, white lab coat, tablet |
| `rev_benchmark_happy` | Same, brows up, small smile |
| `rev_benchmark_cross` | Same, one brow down, flat mouth |
| `rev_pocket` | Pocket Money, calm: man, 60s, light skin, flat cap, knitted vest, coin purse |
| `rev_pocket_happy` | Same, wide grin |
| `rev_pocket_cross` | Same, lips pursed |
| `rev_field` | Field Notes, calm: person, 20s, deep skin, bucket hat, rucksack straps, freckles |
| `rev_field_happy` | Same, laughing |
| `rev_field_cross` | Same, puffed cheeks |
| `deal_brightway` | Brightway Electronics: woman, 50s, tan skin, sun-yellow suit, big earrings |
| `deal_metro` | Metro Mobile: man, 30s, deep skin, slim blue suit, headset |
| `deal_pocketmart` | Pocketmart: man, 40s, light brown skin, lime shop apron, round belly |
| `deal_cellar` | Cellar & Co.: woman, 60s, pale skin, wine velvet jacket, silver hair |
| `deal_clearline` | Clearline Surplus: man, 50s, olive skin, loud checked jacket, big grin |
| `deal_lastcall` | Lastcall Trading: woman, 30s, deep skin, leather jacket, short red hair |
| `deal_northgate` | Northgate Ventures: person, 60s, brown skin, dark suit, round gold glasses |
| `boss_kobbel` | Broad man, 50s, ruddy skin, orange cap, rolled sleeves, confident |
| `boss_kobbel_angry` | Same, red ears, shouting |
| `boss_vantine` | Tall woman, 60s, dark brown skin, cream high collar, brass brooch, cool look |
| `boss_vantine_angry` | Same, eyes narrowed, chin up |
| `boss_echoline` | Young man, 30s, light skin, blue-grey polo, two watches, sly smile |
| `boss_echoline_angry` | Same, caught, biting his lip |
| `emblem_kobbel` | Orange-red shield made of three stacked bricks |
| `emblem_vantine` | Cream oval with a brass folded-ribbon knot |
| `emblem_echoline` | Two overlapping blue-grey rings, one fainter |
| `emblem_brightway` | Yellow half sun over a step |
| `emblem_metro` | Blue rounded square with three rising pillars |
| `emblem_pocketmart` | Lime pocket with a stitched edge |
| `emblem_cellar` | Wine-red arch with a barrel |
| `emblem_clearline` | Green slanted broom stroke |
| `emblem_lastcall` | Night-blue bell |
| `emblem_northgate` | Dark gate with a gold star above |

**Lead faces.** The saved name must fit the face. Default by first name: Ada, Nia `01`; Ravi, Omar `02`; Mina, Yuki `03`; Tomas, Pavel `04`; Lena, Freya `05`; Kofi `06`; Iris `07`; Sana, Leila `08`; Ezra, Hugo `09`; Asha `10`; Bruno, Dario `11`; Mei `12`. If that face is already shown in the same list or is a hired lead, take the next free one of the same group (group A: 01, 03, 05, 07, 08, 10, 12; group B: 02, 04, 06, 09, 11).

Reviewer mood: score 7 or more happy, under 5 cross, else calm. Bosses are angry after `RivalReaction` and in price wars.

### 2.5 Package (e): `scenes` (57)

Cards and events are 640 x 360, opaque, one clear focus in the middle 60%, nothing important in the outer 8% (the UI crops). `bg_*`, `set_stage_*` and `set_awards` are 960 x 432 opaque, rooms 1280 x 576 opaque, `empty_*` 384 x 256 transparent. Use the shared phone, people and Pip shapes for figures in scenes.

| File | Picture |
|---|---|
| `card_defectstory` | Cracked phone beside a newspaper with a magnifier on it |
| `card_crunchrequest` | Desk at night, three empty mugs, a tired engineer, big clock |
| `card_exampromo` | Stack of school books, pencil, phone with a price tag |
| `card_radiojingle` | Studio microphone, headphones, music notes, phone on the desk |
| `card_lostphone` | Phone left alone on a cafe table, a hand reaching for it |
| `card_cellsale` | Market stall with crates of blue batteries under a big discount tag |
| `card_pocketgame` | Phone screen with a tiny block maze, two kids leaning in |
| `card_olderhands` | Older hands holding a phone with very large keys, reading glasses |
| `card_filmcrew` | Film camera, clapper board, phone under a lamp |
| `card_joboffer` | Engineer at the door, a shiny gold envelope held out from outside |
| `card_tunecraze` | Dancing phones on a street, notes in the air |
| `card_partsjam` | Port with stuck containers, one crane, a waiting van |
| `card_coldtest` | Phone frozen in an ice block, thermometer, person in a parka |
| `card_colourtalk` | Two phones side by side, one grey, one glowing in colours |
| `card_museumshelf` | Museum plinth with an old phone on a red cushion, spotlight, rope barrier |
| `card_takeback` | Box of old phones with a green round arrow |
| `card_badchargers` | Smoking charger in a wall socket, bucket of sand |
| `bg_bench` | Teal workbench edge, large soft tools, bottom right |
| `bg_research` | Violet lab shelf with flasks and coils |
| `bg_market` | Blue shopping street with awnings |
| `bg_products` | Orange warehouse shelves with boxes |
| `bg_deals` | Pink office with a round table and two chairs |
| `bg_company` | Green office with plants and desks |
| `bg_money` | Golden vault wall with coin stacks |
| `bg_sheet` | Indigo desk top with blueprints |
| `room_garage` | Warm, bright garage at dusk: bench, lamp, shelf, whiteboard, telephone table, roller door, window. Clear, colourful, no dark corners |
| `room_workshop` | Brick workshop: two benches, plants, big window, trophy shelf |
| `room_studio` | Studio lab: tall windows, white tables, orange chairs, prototypes on a wall |
| `room_tech` | Glossy floor with a conveyor, clean room behind |
| `room_campus` | Hall with a garden, a round stage, many desks |
| `set_stage_garage` | Garage door as a stage, bunting, one spotlight, empty centre |
| `set_stage_booth` | Fair hall with coloured stands, empty centre |
| `set_stage_hall` | Big stage with curtains and light beams (also the arena) |
| `set_awards` | Awards stage in violet and gold, three empty plinth places |
| `set_plinth` | Round plinth with a gold ring, transparent, 512 x 256 |
| `set_curtain` | One red curtain half, transparent, 512 x 576 (mirror for the other) |
| `set_envelope` | Cream envelope with a gold seal, half open, transparent, 384 x 256 |
| `ev_prototype` | Finished phone on the bench with sparks and Pip cheering |
| `ev_delivery` | Van at the garage door, boxes coming out |
| `ev_clone` | A pink phone looking into a mirror frame, a blue-grey copy looking back |
| `ev_pricewar` | Two price tags with boxing gloves |
| `ev_soldout` | Empty shelf, one waving customer, a broom |
| `ev_research` | Glowing blueprint coming out of a flask |
| `ev_expo` | Fair entrance with balloons and a golden ticket |
| `ev_holiday` | Snowy shop window with wrapped phones |
| `ev_moneylow` | Piggy bank under a small rain cloud |
| `ev_bankrupt` | Empty garage, a chair, one phone left on the floor, a sunbeam |
| `ev_offer` | Ringing pink telephone on a desk with a big box waiting |
| `ev_moving` | Moving van full of tools, Pip on top |
| `empty_products` | Empty shelf with a pale phone outline and a lamp |
| `empty_deals` | Telephone asleep under a blanket |
| `empty_sales` | Market stall not yet open, stool upside down |
| `empty_saves` | Open drawer with one paper clip |
| `title` | Night garage from outside, warm light under the door, stars; left third calm for the game's name, 1280 x 576 |
| `year_end` | Party table with a calendar losing its last leaf, confetti, 640 x 360 |
| `end_great` | Garage full of friends, trophy, sunrise, a long empty shelf for the player's phones, 1280 x 576 |
| `end_quiet` | Founder and Pip sitting on the garage step with one phone, evening, 1280 x 576 |

**Event to picture**: PrototypeReady `ev_prototype`; BatchDelivered `ev_delivery`; Launched set piece; RivalLaunched the boss + his or her `parts/phone_*`; RivalReaction `ev_pricewar` or the angry boss; RivalClone `ev_clone`; OfferNew `ev_offer`; ResearchDone, TierUnlocked `ev_research`; YearEnd `year_end`; ExpoInvite `ev_expo`; ExpoAwards `set_awards`; LowStock `icons/state_warn` + `icons/stat_stock`; SoldOut `ev_soldout`; OverdraftWarning, Insolvency `ev_moneylow`; Bankrupt `ev_bankrupt`; FacilityUnlocked `ev_moving`; CandidatesRefreshed two lead faces; CardFollowUp that card's picture; holiday weeks `ev_holiday`; EraEnd `end_great` (grade A+, A or B) or `end_quiet`.

**If time runs short**, artists work in this order: what the tutorial shows (§4.2), then the rail and top bar, then year 2000, then the rest. First in package (e): `bg_bench`, `room_garage`, `bg_research`, `bg_products`, `bg_deals`, `set_stage_garage`, `ev_prototype`.

---

## 3. Screen by screen

Legend: `[[ ]]` amber button, `[ ]` other button, `( )` picture, `{ }` well with coloured data, `▒` backdrop.

### 3.0 Shell

- **Rail, Compact: 64 u wide** (was 56), 7 items, each at least 48 tall: picture 28 above a 12 u label. Names: Bench, Research, Market, Products, Deals, Company, Money. The rail has the full safe height: 7 x 48 = 336 u fits the 360 u floor (352 u inside the margin); at 395 u use 52 with a 32 u picture. Items touch each other, their hit boxes do not overlap. Regular: 84 wide, picture 36, label 13. Wide: 88, picture 40, label 13.
- Active item: a tile in the screen's accent colour at 30% with a white label and a 4 u accent bar. Others: full-colour pictures, label `#D9D2E6`. A room with nothing in it yet: picture at 55%, still tappable, opens its empty state.
- Badge: amber count, or `state_new` the first time a room has something.
- **Top bar, Compact, 48 u** (was 44): `(nav_home)` | `(calendar) Jan 2000` | play/pause (amber) | speed | skip | news strip | `(rp) 6.6` | `(cash) $1.50M` | `(news)` | menu. The week number is in the date's tip. The cash coin jumps when money arrives. While another amber button is on the screen, play is drawn in the card colour, so there is one "do this".
- At the 640 u floor the news strip goes and the date shows "Jan 00".
- **News strip**: picture (boss face, emblem or event icon) + 7 words. Toasts the same, with a 40 u picture tile.
- **To-do card** (§4.4): on Home it is a card; elsewhere a 44 u flag button beside the cash.

```
+-------+----------------------------------------------------------------------------------------+
|(bench)| (home) (cal) Jan 2000 [▶][2x][⏭]  (kobbel) K3 now $79   (rp)6.6 (cash)$1.50M (news) ≡ |
| Bench +----------------------------------------------------------------------------------------+
|(flask)|                                                                                        |
|Researc|                                                                                        |
|(stall)|                                                                                        |
| Market|                    screen, in its own colour and with its backdrop                     |
|(box)  |                                                                                        |
|Product|                                                                                        |
|(phone)|                                                                                        |
| Deals |                                                                                        |
| (team)|                                                                                        |
|Company|                                                                                        |
| (pig) |                                                                                        |
| Money |                                                                                        |
+-------+----------------------------------------------------------------------------------------+
```

### 3.1 Lab (Home)

**Becomes a picture**: the whole screen is the room (`room_*` by facility), not a dark box beside a text column. Places in it are tappable, each with a small tag showing its rail picture: bench, whiteboard (research), telephone (deals), shelf (your phones), door (company). The player's phones stand on the shelf in 3D. The "What now" sentences become at most **three round bubbles** with a picture and a badge, over the place they belong to.

**Goes**: the "What now" text, "Nothing on sale yet...", "RESEARCH BAYS", the lab name plate (into the tip), the timer chips' text (they become picture + weeks).

**Best-selling phone card**, right: phone picture, weekly sales, stock bar, price. No phone yet: `phone_unfinished` + `[[Finish it]]`. Hot places are stored per room as fractions of the picture, so they stay right when it is cropped. `LabView`'s vector rooms are kept only as a fallback when a room picture is missing.

```
|▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒ room_garage, full width ▒▒▒▒▒▒▒▒▒▒▒▒▒▒|+----------------------+|
|▒▒   (whiteboard)            shelf with 3D phones             || (goal) Sell 1,000    ||
|▒▒    ( flask ! )              (P1)   (  )                    || {#######----} 640    ||
|▒▒                                                 (window)   |+----------------------+|
|▒▒            ____ bench ____             (telephone)         ||  (3D phone)  4.3k/wk ||
|▒▒           |  (phone)     |              ( 1 )              ||   Pip 1      $149    ||
|▒▒           |______________|                        (door)   ||  (box){#####--} 6 wk ||
|                                                              || [Restock]   [Price]  ||
| (van) 2 wk  (flask) 4 wk                                     |+----------------------+|
```

### 3.2 Bench

**Becomes a picture**: the board is `board_base` with `board_antenna` on its left end and `board_keys` on the right, so it is clearly a phone lying down; parts are their real pictures filling their cells; the battery is a wall of `cell_tile`; dead cells `board_waste`; hot spots `board_hotspot`. The parts list becomes a **shelf of picture tiles** (56 u picture, name, price), dragged or tapped. The Body tab shows the 3D phone at 170 u or taller, front view, with `size_*` pictures on its steppers and `shell_tint` swatches for colours.

**Gauges**: six wells of icon + value, no captions: cost, score, heat bar, battery hours, space, tick or cross. Tap = "Why?" sheet.

**Goes**: "On its side: the top is on the left", "FULL KEYPAD 40 MM", part statistics such as "+18.9 PERF 0.45 W heat -4.1 h" (into the part's sheet), "Tooling $35k, 5 wk" (goes onto the Build button as icons), "Before" (icon `act_compare`), "est 5.9 ±1.5" (star range).

**Tabs** are pictures: Parts, Body, Screen (display and keys), Check, Models. "Start prototype" is now **Build it**.

```
| Pip 1 v   (star) 4-7       [auto][undo][compare][...]    [[ Build it (cash)35k (clock)5 ]] |
| {(coin) $65} {(gauge) 95} {(heat)###--} {(batt) 8.6h} {(space) 25} {(tick)}                |
|+------------------------------------------+ +---------------------------------------------+|
|| (a)[ CHIP  ][waste][c][c][c][c][c] |keys| | (Parts) (Body) (Screen) (Check) (Models)    ||
|| (n)[       ][waste][c][c][c][c][c] |keys| | +--------+ +--------+ +--------+ +--------+ ||
|| (t)[SPEAKER][waste][c][c][c][c][c] |keys| | | (chip) | |(radio) | |(speakr)| | (buzz) | ||
|| (.)[ RADIO ][ buzz][c][c][c][c][c] |keys| | |  Chip  | | Radio  | | Sound  | |  Buzz  | ||
|| (.)[       ][  ir ][c][c][c][c][c] |keys| | | $13  ✓ | | $12  ✓ | | $3   ✓ | | $1   ✓ | ||
|+------------------------------------------+ | +--------+ +--------+ +--------+ +--------+ ||
```

### 3.3 Research

**Becomes a picture**: every tier tile shows its picture (56 u) on the track's colour. Owned: full colour with a tick. Next: bright, amber outline, price in coins, weeks with a clock. Later: 45% with a lock, name hidden. Row heads are `track_*` pictures. The desk (bay) is a picture card on top: `bay_idle` with `[[Pick]]`, or the tier picture with a filling ring and weeks.

**Goes**: "T2 - 40 RP" captions, "6 of 61 tiers", "Bay 1 - Idle: RP lost", "Surcharge" (an icon, only when above zero), empty text in sheets.

**Drawer**: picture 96 u, name, three effect chips in icons ("(batt) 8.6 h to 14 h"), `[[Start $300k]]`. Full numbers behind "?". In the first year only the next tier of each track is shown, as **six big cards**; the full map is behind `[Map]`.

```
| (bay_idle)  Free desk     (rp) 6.6 / week                                    [ Map ]  (?)  |
|+------------+ +------------+ +------------+ +------------+ +------------+ +------------+   |
|| (soc_t2)   | | (process   | | (radio_t2) | | (display   | | (cells_t2) | | (assembly  |   |
||            | |     _t2)   | |            | |      _t2)  | |            | |      _t2)  |   |
|| Faster chip| | Cool chip  | | Text radio | | Grey screen| | Lithium    | | Slim body  |   |
|| {(bolt) +} | | {(heat) -} | | {(puzz) +} | | {(scrn) +} | | {(batt) +} | | {(body) +} |   |
|| (cash)379k | | (lock)2001 | | (cash)...  | | (cash)...  | | (cash)...  | | (cash)...  |   |
|+------------+ +------------+ +------------+ +------------+ +------------+ +------------+   |
```

### 3.4 Market

**Becomes a picture**: the three price bands are `band_*` tiles. The first view is **the shelf as a shelf**: phones standing in price order, each with a sales bar and its maker's emblem; the player's phone is larger with an amber base. Rivals are boss portraits with emblem, one trait icon and a next-launch countdown. "Buyers" shows what people want as the five axis pictures, larger for what matters more. "Soon" is a timeline of pictures.

**Goes**: "SCORE INDEX AT LAUNCH", "MEDIAN VALUE", legends, "How it fights: ..." sentences (one icon + 4 words). The scatter chart stays behind the chart button.

```
| [(coins) Low] [(bag) Middle] [(cushion) High]     (Shelf) (Buyers) (Rivals) (Soon) [chart] |
|                                                                                            |
|    (phone)      (phone)     (( PIP 1 ))      (phone)        (phone)       (phone)          |
|    (kobbel)     (echo)       (star) you      (echo)         (echo)        (vantine)        |
|  ========================================================================================  |
|     $128         $134          $149           $156           $176          $208            |
|    {###}        {####}      {##########}      {###}          {###}         {##}            |
|     1.1k         1.2k          4.3k           1.0k           1.1k          0.9k            |
```

### 3.5 Products

**Becomes a picture**: one large card per phone with the 3D phone at 150 u, a star score, a sales line, and **stock as a pile of boxes** that shrinks. Three round picture actions: Restock, Price, More.

**Goes**: the strip of five totals (moves to Money), "On sale since Wk 9...", "REVIEW (FROZEN)", "SHELF APPEAL (LIVE)", the second column of eight statistics (behind "?"). States are pictures: building (`pip_work`), on the way (`stat_delivery`), on sale, sold out (`state_soldout`), selling off.

**Empty**: `empty_products`, "No phones yet", `[[Build one]]`.

```
|+-------------------------------------------------------------------+ +---------------------+|
||  (3D phone   |  Pip 1                            (star) 5.9       | |  (3D phone, small)  ||
||   150 u,     |  (sales) 4.3k this week     {__/~~~~~\__}          | |   Pip 2             ||
||   in its     |  (heart) 6.2    (megaphone) 69%    (tag) $149      | |  (pip_work) 3 wk    ||
||   colour)    |  (box)(box)(box)(box)(box)( )( )( )    6 weeks     | |  {####------}       ||
||              |  (van) 30k in 2 wk                                 | |                     ||
||              |  [[(box+) Restock]]  [(tag) Price]  [...]     (?)  | |  [ Look ]           ||
|+-------------------------------------------------------------------+ +---------------------+|
```

**Launch sheet**: phone and stage on the left (`venue_*` behind the 3D phone, price tag on it). Right: price as a big stepper with **a crowd of small people** that grows and shrinks, and the takings in coins. A row of picture tiles: Stage (`venue_*`), Ads (`market_*`), Test (`focus_*`). First launch: price only, the rest under `[More]`. The demand curve is behind the chart button.

```
| [x]  Launch                                                                 [[ LAUNCH ]]   |
|+--------------------------+  +--------------------------------------------------------+    |
|| ▒ venue_garage ▒         |  |  [-10] [-]      $149      [+] [+10]           [chart]  |    |
||      (3D phone)          |  |  (man)(woman)(man)(woman)( )( )( )     3.0k a week     |    |
||      with a price tag    |  |  (coin)(coin)(coin)(coin)              $46 each        |    |
||                          |  +--------------------------------------------------------+    |
|+--------------------------+  | (Stage) Garage $25k | (Ads) Flyers $4k | (Test) Free   |    |
```

**Order sheet**: three crates `batch_small`, `batch_medium`, `batch_large` with units, cost and "lasts 9 weeks", plus a stepper for exact numbers; a bar from safe to risky; Rush is a van toggle. The fan chart is behind the chart button.

```
| [x]  How many?                                                       [[ Order (cash)178k ]]|
|  +-------------------+   +===================+   +-------------------+                     |
|  | (batch_small)     |   | (batch_medium)    |   | (batch_large)     |   (van) 4 weeks     |
|  |  5k               |   |  10k   (pip)      |   |  15k              |   [ ] Rush +15%     |
|  |  (cal) 7 weeks    |   |  (cal) 11 weeks   |   |  (cal) 15 weeks   |                     |
|  +-------------------+   +===================+   +-------------------+   [-] 10,000 [+]    |
|   {safe =====================O--------------------------------- risky}          [chart]    |
```

**Price sheet**: the right side of the launch sheet, with the crowd of now and the crowd after.

**Reviews**: three reviewer portraits with their score badge and one line of at most 12 words; the big ring; then "What helps": three picture cards (battery, wider body, screen) with "5.9 to 6.8" and `[Try it]`. "Why" bars use the axis pictures. Tabs: Faces, Why, Next, Shelf.

```
| [x]  Pip 1                                                    (Faces) (Why) (Next) (Shelf) |
|  +-----------------+  +-----------------+  +-----------------+     ,---------.             |
|  | (rev_benchmark) |  | (rev_pocket)    |  | (rev_field)     |    /   5.9     \            |
|  |     (star) 6.0  |  |     (star) 5.7  |  |     (star) 5.9  |   |  * * * . .  |           |
|  | "Good chip for  |  | "Fair price."   |  | "Nice to hold." |    \           /            |
|  |  a first phone."|  |                 |  |                 |     `---------'             |
|  +-----------------+  +-----------------+  +-----------------+   [[ What helps? ]]         |
```

### 3.6 Deals

**Becomes a picture**: a face-to-face table. The caller's portrait (150 u) and emblem, a speech bubble with what they want as a picture sum: boxes x price tag = coins. Patience is **a row of five hearts** and a mood ring round the face. The deadline is a burning fuse (keep today's art, larger). Buttons: `[[Accept]]`, `[Ask for more]` opens the stepper, `[No thanks]`. A dimmed heart shows what the ask would cost before it is sent.

**Goes**: "0 open - 0 decisions", the list of companies with grey bars (moves to a `[People]` sheet of portraits with hearts), "Rules ?", the two paragraphs on what callers wait for.

**Empty**: `empty_deals`, "The phone is asleep", and two picture hints: `(sales) 1,000 a week` and `(box)(box)(box)`.

```
| [(metro) 3 wk] [(card) 2 wk]                                                     [ People ]|
|+--------------------------+   .-----------------------------------------------------.      |
||                          |   |  (box) 19k    x    (tag) $105    =    (cash) $1.95M  |     |
||   (deal_pocketmart)      |  <   "Your Pip 1 sells well. A deal?"                     |     |
||        150 u             |   `-----------------------------------------------------'      |
||   (emblem) Pocketmart    |                                                                |
||   (h)(h)(h)(h)(h)        |    You keep {$41 each}                     (fuse) 3 weeks       |
|+--------------------------+   [[ Accept ]]     [ Ask for more ]          [ No thanks ]      |
```

**Card (dilemma) sheet**: the scene fills the left 55%; right, up to three option tiles with picture, 1 to 3 words (`Short`) and effect chips (icon + signed number; odds as a small pie). Story text of at most 20 words over a dark strip at the bottom of the scene. An option that cannot be paid for is dimmed with its price in red. After choosing: the scene stays, the effects fly in, Pip reacts, one line from `LastCardOutcome.Text`.

```
| [x]  Older hands                                                          (fuse) 2 weeks   |
|+----------------------------------------------+  +----------------------------------------+|
||                                              |  | (box)   Big keys   {(cash)- (heart)+}  ||
||        card_olderhands, 16:9                 |  +----------------------------------------+|
||                                              |  | (tag)   Discount   {(tag)-  (mega)+}   ||
||                                              |  +----------------------------------------+|
|| "A shop wants a phone for its older buyers." |  | (cloud) Skip       {no change}         ||
|+----------------------------------------------+  +----------------------------------------+|
```

**Expo invite**: `expo_none`, `expo_small`, `expo_large` as three big picture cards with price and two chips (known by +3%, trophy yes or no).

### 3.7 Company

**Becomes a picture**: the team is a **row of people**: founder, engineers, leads; empty places are `seat_empty` with a plus. The building card shows `facility_n` now and next side by side with a progress bar and the move button. Lab levels are a shelf of `lab_level_*` with the next one outlined. Morale is the sun face, skill the cap.

**Goes**: the RP curve with its formula chips (behind "?"), "POOL SKILL / MORALE / PAYROLL" captions, trait sentences (a trait chip of 2 words; the sentence is in the tip). Candidates: three portraits at 110 u, five skill stars, one trait, `[Hire $2.3k]`.

```
| (Team) (Hire 3) (Building)                                  (sun) Good   (rp) 6.6 / week   |
|  (founder)  (engineer_1) (engineer_2) (chair +) (chair +)  |   (chair +)      (chair +)    |
|    You          [ - ]        2        [ + ]                |    Chief          Supply      |
|+-----------------------------------------------+ +----------------------------------------+|
|| (facility_1)   ===>   (facility_2)            | | (magnifier)(scope)(microscope)(oven)   ||
||  Garage               Workshop                | |     ✓       next     lock      lock    ||
||  {#########------} (cash) 640k / 1M           | |                                        ||
||  (people) 10  (flask) 2     [[ Move $250k ]]  | |  (rp) +5%          [ Upgrade $50k ]    ||
|+-----------------------------------------------+ +----------------------------------------+|
```

### 3.8 Money

**Becomes a picture**: a big piggy bank with the cash in it, and **two pipes: coins in, coins out**, with thickness by amount. In: phones sold (phone pictures), deals. Out: building phones, team, research, ads, each with its icon. Then the 12-week forecast as one line, with a water level for the lowest allowed (`overdraft`).

**Goes**: the five-figure strip, the P&L table from the first view (it is the `[Table]` view, with icons), "Why these numbers?".

**Loans**: `loan_*` cards with amount, weekly cost, `[Borrow]`.

```
| (Flow) (Forecast) (Loans) (Phones)                        [ This year v ]        [ Table ] |
|   IN                                                                OUT                    |
|  (phone) Pip 1  $7.3M ===========\                    /======= (box)    phones   $4.3M     |
|                                   \   (piggy bank)   /-------- (flask)  research $304k     |
|  (hands) Deals  $0    -------------->   $1.70M   --->--------- (mega)   ads      $113k     |
|                                         +$2.6M       \-------- (people) team     $72k      |
|  {forecast  ____/~~~~~~~  $6.4M in 12 weeks           lowest allowed (overdraft) .......}  |
```

### 3.9 Menu, settings, save, new game, title

- **Title** (`title`, full screen): the game's name in Chakra Petch 48 at left, the player's best past phones on the garage sill in 3D (from the shelf file), `[[Continue]]`, `[New company]`, `[Load]`, a gear. Shown on every start **except the first one ever**, which opens straight on the bench (§4), and except when the phone closed the app in the middle of play (then the exact resume stays as today).
- **New company**: the garage with a big door; 12 swatches paint the door, one name field, a dice button, `[[Open garage]]`, and a switch "With lesson" (on while no lesson has ever been finished, else off). The world seed is under `[More]`.
- **Menu**: a 2 x 3 grid of picture tiles (Resume, Save, Load, New company, Settings, Shelf), not a column of grey bars. Company card with phone and cash on the left. "Save and quit" on Windows only.
- **Save / Load**: rows with the phone picture, company colour, month and year, cash. Empty: `empty_saves`.
- **Settings**: rows with icons. New rows: "Play the lesson again", "Show Pip's cards again".
- **Bankrupt**: `ev_bankrupt`, "The garage is closed", what took the money as three picture bars, `[[Try again]]`, `[Load]`.

```
|▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒ title ▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒|
|▒▒  SOLDERLINE                                      ▒▒▒  garage, light under the door ▒▒▒▒▒|
|▒▒                                                  ▒▒▒     (3D phones on the sill)    ▒▒▒▒|
|▒▒  [[ Continue   (phone) Pip & Co.  Jul 2000 ]]    ▒▒▒                                ▒▒▒▒|
|▒▒  [ New company ]   [ Load ]                      ▒▒▒                    (pip_wave)  ▒▒▒▒|
|▒▒                                                                                  (gear) |
```

### 3.10 Set pieces

| Piece | Picture change |
|---|---|
| Power-on | `bg_bench` glowing in the company colour, phone 280 u, Pip `pip_wow` then `pip_cheer`. Five axis pictures with bars instead of labels. Buttons `[[Next]]`, `[Chime]` with `act_sound` |
| Launch | `set_stage_*` by venue behind the 3D phone on `set_plinth`; `set_curtain` opens; callouts are part pictures with one word; the crowd is a row of round heads |
| Review reveal | Portrait cards flip; mood face by score; ring; then one picture tip |
| Sold out | `ev_soldout` toast, not a pause |
| Year end | `year_end` header; four pages with one picture chart each and one sentence of at most 10 words: money (pipes), phones (podium), rivals (bosses by height), next year (picture timeline) |
| Expo night | `set_awards`, `set_envelope`, `trophy_*`; the winning rival's boss stands beside the plinth |
| Moving day | `ev_moving`, then the new `room_*`; what is new as five pictures with a number |
| Clone card | `ev_clone`, `boss_echoline`, axis pictures compared with arrows, three buttons |
| **Ending 2002** | `end_great` or `end_quiet` full screen; the player's phones walk in on the shelf; first beside best; three medals (loved, profit, outsold) stamp in; grade; toughest rival's portrait with one line. Two equal buttons: `[Keep playing]` with `display_t4`, `[New company]` with `nav_home` |

```
|▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒ end_great ▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒|
|   The garage years                 (P1) (P2) (P3) (P4) on the shelf             Grade  A   |
|   (heart) Loved ✓        (stairs) Profit ✓        (flag) Outsold ✓                         |
|   (first phone) 5.9   ===>   (best phone) 7.8            (boss_kobbel) "You got me."       |
|                                                                                            |
|            [ Keep playing (screen) 2003 ]             [ New company (garage) ]             |
```

### 3.11 Regular and Wide

- **Regular**: same frames and the same pictures, larger. Research shows the six cards above the map. Bench shows board and phone side by side with the parts shelf along the bottom. Deals shows the table with the People list beside it.
- **Wide**: the current column layouts stay, in the new colours, with pictures at the Wide sizes of §1.3. Numbers hidden on Compact may be visible, still with icons. Never more than 80 words before a tap.
- Everything hidden behind a tap on touch is also reachable by a click with a mouse; hover may show it earlier.

---

## 4. The tutorial

### 4.1 How it behaves

- **First launch ever** (no save, no shelf): no title, no form. Fade in on the bench with Pip's phone and one glowing empty socket: `NewGame(new NewGameOptions { Tutorial = true })`. The company is "Pip & Co." in pink until step `name_company`.
- **One step at a time, one bubble at a time.** While the lesson runs, `Pip.Say`, tips, toasts, the to-do card, news and queued cards are held back.
- **Spotlight**: the screen dims to 62% `#0E0C26` except a rounded hole 8 u larger than the target. Only the hole and `[Skip]` take input. A tap elsewhere pulses the hole once with a soft tick; never an error message. Scrolling is off; the target is scrolled into view first.
- **The hand** (`hand_tap`, `hand_drag`) plays the gesture after 0.6 s, then every 2.5 s until the finger goes down. *Tap*: comes in, presses (scale .92), a ring spreads. *Drag*: pinches at the source, glides to the goal in 0.9 s with a dotted trail, lets go. Reduce motion: the hand stands still at the goal with a static ring, or at the source with the dotted line.
- **Pip** is 96 u tall (Compact) in the free lower corner away from the target, with one bubble at most 260 x 72 u, Fs 16. The bubble never covers the hole. A line stays until its step is done. No "Next" button on action steps.
- **Slow player**: after 8 s the hand plays again and Pip hops; after 20 s the ring grows. Nothing else happens, there is no time limit.
- **The clock** is stopped except in rows marked *runs*. Waits are sped up to 0.8 s a week with calendar leaves flying, and need no input.
- **Every finished step**: tick stamp, a short rising note (one step higher each time), one haptic tick, and a thin 20-part progress line fills at the top.
- **Skip** (44 u, top right, always there; Android Back opens the same question): "Skip the lesson?" `[[Keep going]]` `[Skip]`. Skipping calls `SkipTutorial()`, puts in the missing radio if needed, and goes to Home with the to-do card. Nothing is lost.
- **Resumable**: the step is worked out from the game, not from a counter. The core states come from `Game.Tutorial()`; steps marked *screen* are done when their screen is open or their value is set. Save after every finished step. After a restart Pip says "Back again. We were here." (`pip_wave`, 1.5 s) and the current step starts from its beginning, with an open sheet opened again on the recommended values.
- **Replay**: Settings, "Play the lesson again" starts a separate practice company in its own save slot. The current company is not touched. "Show Pip's cards again" resets §4.5.
- **Old saves and "With lesson" off**: `TutorialOn` is false and nothing of this shows, except the to-do card.
- All ways to do a step count: tap or drag, or a keyboard key on Windows. On Wide with a mouse the hand becomes a pointer ring.

### 4.2 The steps

"Core state" is `TutorialStep` in the core. *screen* marks steps the client detects itself. Element names are listed in §5.

| # | id | Core state | Screen | Spotlight | Pip says | Pose | Hand | Done when | Locked |
|---|---|---|---|---|---|---|---|---|---|
| 1 | `place_radio` | FillSocket | Bench | radio tile `part-radio` and the empty socket (`Bench.FirstSocket`): two holes | This phone needs a radio. Drag it in. | `pip_point` | drag from tile to socket; a tap on the tile flies it in too | the radio is on the board (`PlaceFirstPart` or a legal drop) | everything else; the drop snaps from 60 u away |
| 2 | `pick_body` | PickBody | Bench, two big cards | `choice-0` and `choice-1` | Big screen, or longer talk? You choose. | `pip_think` | tap, moving between the two | `ChooseFirstPhone` | all but the two cards and a row of 7 shell colours under them (optional, no text) |
| 3 | `build_it` | BuildIt | Bench | `bench-build` | Looks good! Now let's build it. | `pip_happy` | tap | a product is Prototyping | rest of the bench |
| 4 | `go_research` | StartResearch, *screen* | Bench | `rail-Research` | While they build, let's invent something. | `pip_point` | tap | Research is open | all other rail items |
| 5 | `pick_research` | StartResearch | Research, six cards | Lithium card `res-Cells`, then `res-start` | A better battery! Tap it, then Start. | `pip_wow` | tap card, then tap button | `StartResearch(Cells)` | the other cards, dimmed |
| - | *wait 1* | Wait | Lab | none | They're building. Watch the calendar fly! | `pip_work` | none | PrototypeReady; clock *runs*, about 5 weeks in 4 s | all |
| 6 | `power_on` | PowerOn | Set piece | `power-key` on the 3D phone | Moment of truth. Press the power button. | `pip_wow` | tap | tapped, Power-on plays 5 s, then `MarkTutorial(PowerOn)` | all; no spec numbers |
| 7 | `name_company` | *screen* | Set piece | name field and `name-ok` | It works! What is our company called? | `pip_cheer` | tap on the button | `RenameCompany`; the name is pre-filled, 12 colours below it | rest; the keyboard opens only when the field is tapped |
| 8 | `set_price` | PlanLaunch, *screen* | Launch sheet, price only | tags `price-low`, `price-mid`, `price-high` and the crowd | Pick a price. Watch the crowd change. | `pip_think` | tap along the three tags | a tag is chosen and `price-ok` tapped | stepper, stage, ads and tests are hidden |
| 9 | `order_stock` | PlanLaunch | Order sheet, simple | crates `batch-0`, `batch-1`, `batch-2`, then `order-commit` | How many shall we make? Medium is safe. | `pip_point` | tap on the middle crate, then on Order | `OrderBatch` | stepper, rush and chart are hidden |
| 10 | `launch` | PlanLaunch | Launch sheet | `launch-commit` | Boxes are coming. Let's put on a show! | `pip_cheer` | tap | `CommitLaunch` | all else |
| - | *wait 2* | Wait | Lab, then the show | none | (no line) | none | none | the batch lands; clock *runs*, about 4 weeks in 3 s; launch show, short version 5 s | all; a tap skips the show |
| 11 | `press_play` | FirstSales | Lab | play button in `speeds` | Press play. Time sells your phones. | `pip_point` | tap | first sales are in; clock *runs* at 1.5 s a week for 3 weeks; coins fly to the cash, the box pile shrinks | speed, skip, rail |
| 12 | `read_review` | ReadReview | Review reveal | the three face-down cards, one after another | The critics tried it. Turn the cards. | `pip_worried`, then by score | tap | three cards turned, ring filled, `MarkTutorial(ReadReview)` | tabs; one tip card shows the battery as "next time" |
| - | *wait 3* | Wait | Lab | ring on `home-stock`, no dimming | Our boxes are selling. Keep an eye on them. | `pip_happy` | none | the state becomes Restock; clock *runs* at 1 s a week | nothing is locked: the player may look around |
| 13 | `go_restock` | Restock, *screen* | any | `rail-Products` | Boxes are running low! Go to Products. | `pip_worried` | tap | Products is open | rest; clock stops |
| 14 | `restock` | Restock | Products, then Order sheet | `product-restock`, then `batch-1`, then `order-commit` | New boxes need four weeks. Order now. | `pip_point` | tap | `OrderBatch` | rest |
| 15 | `go_deal` | *screen* | any | `rail-Offers` | The phone rings! Someone wants to buy lots. | `pip_wow` | tap | Deals is open | rest; clock stops |
| 16 | `answer_deal` | *screen* | Deals | `deal-accept` and `deal-ask` | Accept, or ask a little more. Hearts show patience. | `pip_think` | tap between the two | the offer is accepted, refused or walked | nothing on the sheet; the stepper opens at +5% |
| 17 | `next_phone` | NextPhone, *screen* | Lab | `rail-Bench` | Time for phone two. Let's beat the first! | `pip_happy` | tap | a copy of the first phone is open (the successor flow) | rest |
| 18 | `improve_it` | NextPhone, *screen* | Bench | battery tile `part-battery` with a `state_new` badge | Put in your new battery. See it jump. | `pip_wow` | tap | the design uses Cells tier 2; the hours count up | other tabs |
| 19 | `build_next` | NextPhone | Bench | ring on `bench-build`, no dimming | Change anything you like. Then build it. | `pip_think` | tap, only after 8 s without a touch | a second product is Prototyping | nothing: the player's first free design |
| 20 | `done` | Done | Lab | `todo-card` | You know the trade. Now surprise me! | `pip_cheer` | none | the card slides in with confetti; tap or 4 s; `FinishTutorial` | nothing |

Rules for the content of the steps:
- **Step 8**: the middle tag is `FirstLaunchAdvice().Price`, the low one about 15% less, the high one about 20% more, rounded to end in 9. The crowd and coin numbers come from the real forecast at that price. Test that all three prices with all three crates survive the first year.
- **Step 9**: the middle crate is `FirstLaunchAdvice().Batch`; small is half, large is one and a half times, never more than the cash allows. The recommended one has a Pip face on it.
- **Steps 15 and 16** are not in the core sequence. They run when a bulk offer is open. **Request to the core engineer**: `bool OpenLessonDeal(int productId)`, a Fair retailer bulk order for a small part of the stock on the way, once, after `Restock` is done. Until it exists: after step 14 the clock runs for at most 6 weeks; if no offer comes, go on with step 17 and play 15 and 16 when the first real offer arrives.
- **Step 18** when the battery research is not finished: the clock runs until it is, at 0.8 s a week, for at most 4 weeks. If it still is not, the spotlight goes to the body thickness and Pip says "Make it a bit thicker. More battery fits."
- If the player was quicker than the lesson, a step that is already done is passed without a line.
- **Not taught here**: marketing, stages, tests, heat, rivals, hiring, loans. They wait for §4.5.

### 4.3 Time budget to the first sale

| Part | Seconds, usual | Seconds, slow reader |
|---|---|---|
| 1 place + reward | 14 | 30 |
| 2 choose + reward | 12 | 28 |
| 3 build | 4 | 8 |
| 4, 5 research | 12 | 26 |
| wait 1 | 4 | 4 |
| 6 power on | 9 | 12 |
| 7 name | 6 | 25 |
| 8 price | 12 | 28 |
| 9 stock | 9 | 20 |
| 10 launch, wait 2, show | 12 | 16 |
| 11 play to the first coin | 5 | 9 |
| **Total** | **99** | **206** (limit 240) |

These are design estimates; time them with real first-time players. The whole lesson should take 5 to 7 minutes.

### 4.4 Goals: the to-do card

After `done`, and from the start in companies without a lesson, one goal at a time through the first in-game year.

- **Card**: picture 56 u on a tile, 2 to 4 words, a thick progress bar with the number. Tap: goes to the right screen and rings the place once. The chevron folds it to a flag button. The next goal is hinted as a small dark picture behind it.
- **Reward feel**: at 100% the card flips, a sticker stamps in, a 4-note rising chime, a short burst of confetti, one haptic, Pip `pip_cheer` for 2 s. Stickers go on the garage whiteboard and stay. No cash and no bonus, so the balance does not move. The next card comes 1.5 s later. Never during a sheet or set piece; it queues.
- Goals already met when their turn comes are stamped quickly in a row, at most three; the rest are stamped silently.
- The game never punishes ignoring them. `[Later]` in the folded card skips one.
- In old saves that are past their first year the card stays away.

| id | Words | Picture | Progress |
|---|---|---|---|
| `g_sell_1k` | Sell 1,000 phones | `icons/stat_sales` | total units / 1,000 |
| `g_research_1` | Finish a research | `research/bay_done` | research points / cost |
| `g_restock` | Never run out | `icons/stat_stock` | weeks on sale without a gap / 8 |
| `g_deal` | Close a deal | `icons/nav_deals` | 0 / 1 |
| `g_phone_2` | Launch phone two | `parts/phone_unfinished` | designed, built, launched / 3 |
| `g_better` | Beat your score | `icons/star` | best new score / first score |
| `g_desk_busy` | Keep research busy | `research/bay_busy` | busy weeks / 10 |
| `g_million` | Earn $1M | `icons/cash` | lifetime revenue / $1M |
| `g_workshop` | Move house | `research/facility_2` | cash / price |
| `g_lead` | Hire a lead | `people/lead_01` | 0 / 1 |
| `g_expo` | Visit the Expo | `scenes/ev_expo` | open from week 36; 0 / 1 |
| `g_profit` | End the year up | `icons/stat_profit` | profit so far; closes with the year report |

A goal that cannot be reached any more (Expo missed) is passed over. After the first year the three ending marks (loved, profit, outsold) are the only goals shown, until the ending.

### 4.5 First-time introductions

One card the first time a system is opened or happens, after the lesson. Picture at the top (120 u), at most 12 words, one button "Got it", nothing else on it. The clock is paused. At most one per 20 s, never on top of another sheet: it queues with `Flows.WhenClear`. Seen cards are stored in the save.

| id | When | Picture | Pip says |
|---|---|---|---|
| `i_market` | Market opened | `parts/band_main` | Every phone on sale, by price. Yours is the big one. |
| `i_company` | Company opened | `research/facility_1` | More people think faster. They also want paying every week. |
| `i_money` | Money opened | `icons/nav_money` | Coins in, coins out. Never let Piggy go under. |
| `i_map` | Research map opened | `research/track_silicon` | Six roads. Each step makes one part better. |
| `i_heat` | first hot spot on a board | `parts/board_hotspot` | Two hot parts touching? Move them apart. |
| `i_why` | first "Why?" sheet | `people/pip_think` | Every number has a reason. Tap the question mark. |
| `i_stage` | second launch sheet | `research/venue_booth` | A bigger show means more people know you. |
| `i_ads` | Ads tile opened | `research/market_flyers` | Ads work every week, until you stop paying. |
| `i_test` | Test tile opened | `research/focus_panel` | Ask people first. A bigger group guesses better. |
| `i_rival` | first rival launch | `people/boss_kobbel` or the boss who launched | A rival! They watch your price and your sales. |
| `i_clone` | first copy | `scenes/ev_clone` | They copied you. Cheaper, too. Make something better. |
| `i_card` | first card | `scenes/card_exampromo` or that card | Life happens. Pick one. The price is on it. |
| `i_soldout` | first sold out | `scenes/ev_soldout` | Empty shelves sell nothing. Order a bit earlier. |
| `i_lead` | hiring opened | `people/lead_05` | Leads bring a talent. Look at their badge. |
| `i_move` | Workshop can be bought | `scenes/ev_moving` | We have outgrown the garage. Time to move! |
| `i_loan` | Loans opened | `research/loan_small` | Money today, a little back every week. |
| `i_low` | cash below zero | `scenes/ev_moneylow` | We are in the red. Sell stock or borrow. |
| `i_expo` | first invitation | `scenes/ev_expo` | Only phones on a stand can win trophies. |
| `i_mini` | first shrink pick | `research/assembly_t2` | Shrink one part. It frees space for good. |
| `i_ending` | January 2002 | `scenes/end_quiet` | Last garage year. Make them remember us. |

---

## 5. Build notes and checks

**Who builds what**
1. Artists: §2, in the order at the end of §2.5.
2. Foundation: `Theme` screen palettes and wells, `Kit.Gradient`, `Pic`, `Kit.PicTile`, `Kit.StatChip(iconKey, value)`, `Kit.PicTabs`, card and button edges, the postprocessor, the shell (§3.0).
3. Screens: §3.1 to §3.10, against missing-art tiles until the PNGs arrive.
4. Lesson: `Client/Tutorial/Lesson.cs` (steps as data), `Spotlight.cs` (dimming with holes, input filter), `Hand.cs`, `Goals.cs`, `Intro.cs`. `Pip.cs` loses its guided steps and keeps `Say`.
5. Core: where the introductions seen and goals stamped are stored in the save (empty in old saves), and `OpenLessonDeal`.

**Element names the lesson needs** (new): `part-<kind>` (`part-radio`, `part-battery`), `choice-0`, `choice-1`, `bench-build`, `res-<track>`, `res-start`, `power-key`, `name-ok`, `price-low`, `price-mid`, `price-high`, `price-ok`, `batch-0`, `batch-1`, `batch-2`, `order-commit`, `launch-commit`, `product-restock`, `deal-accept`, `deal-ask`, `home-stock`, `todo-card`, `lesson-skip`. `rail-<ScreenId>` and `speeds` exist. The board socket and the 3D power key are not elements: their widgets return a rect.

**Checks in the smoke run**
- `missingArt` is empty; total PNG size under 25 MB; no file over its limit (§2).
- Word count per screenshot within §1.4 at Compact, 100%.
- Layout rules R1 to R6t at zero, at 100% and 150% UI size, on the 640 x 360 floor phone too. The rail shows all 7 items with labels.
- The lesson runs from a clean folder to `done` by taps only and by drags only; and is killed and reopened in every step.
- Reduce motion on: every step can still be understood and finished.
- An old save (version 3) opens with no lesson, the new look and no errors.
- **The real test**: a person who has never played such a game reaches the first sale without help, and can say what each rail picture means.
