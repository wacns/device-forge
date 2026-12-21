# DeviceForge design draft: feel and presentation angle

Date: 2026-12-21. Author angle: **feel and presentation**. This is a complete design. Its weight sits on the bench, the launch and review set pieces, the home screen and the look. It builds on `research/ANALYSIS.md` (cited as "A§n"). Economy constants come from A§6.3 unless a change is stated here.

**Where this draft departs from ANALYSIS, and why**
- A§7.2 suggested store kits and a character kit. No purchased assets exist, so every visual is a procedural mesh, a text-written HLSL shader, a Painter2D drawing or a generated texture, plus CC0 assets and OFL fonts only.
- A§9.3 deferred the keynote and review reveal. This draft pulls them and the bench "first boot" into the vertical slice: they are the "not a trash game" test.
- A§6.3g counted awareness twice. Here awareness is used once, as a weight on the logit (section 7).
- A§6.3e grew one expectation number at 1.22 per year with no cost deflation. That would push prices up 22% a year, and because silicon scores grow far faster than shells or batteries, one summed score would end up measuring only the processor. Here part costs deflate with age (section 5.4), and quality is judged **per buyer axis against that axis's market median** (section 8.1).
- The clock runs 8 s per week at 1×, and most play happens paused at the bench, by design.

---

## 1. Fantasy, hook and title

**Fantasy.** You start in 1999 with a soldering iron, a rented garage and a phone sketch on a napkin. Thirty years later you run the company whose devices sit in every pocket, on every wrist and in every ear.

**Hook.** Every device is a physical object you shape on a lit turntable. Every slider moves cost, score, heat and space together. Each launch ends in a keynote, a stack of reviews that explain themselves line by line, and a sales curve you can read.

**Working title: Solderline.** It is short and ownable, it suggests both craft (solder) and scale (a production line), and the home screen can grow along that line. "DeviceForge" remains the fallback. The title is used below.

---

## 2. Pillars

| # | Pillar | Test it must pass |
|---|---|---|
| 1 | **The bench is the game.** Designing is a tactile puzzle that yields an object the player names and is proud of. | A player rotates their device just to look at it, with nothing left to decide. |
| 2 | **Every number explains itself, for free.** Every rating term, sale and offer is attributed on screen. | Every number has a "why" (hover or tap) reaching an attributed cause in one step. |
| 3 | **A market that answers back.** Value is relative to rivals, segments and the era, and rivals react. | Launching the same device a year later scores at least 1 point lower. |
| 4 | **Bets you can see.** Price, batch, launch venue and deals are committed before the outcome, and the outcome is shown in detail. | Post-launch, the player can say which bet paid and which did not. |
| 5 | **Every moment lands.** Counters roll, charts draw, the room grows, and nothing just appears. Skippable, and reduce-motion is respected. | No state change over 1% of cash or rating appears without a transition. |
| 6 | **Respect the player.** Local, no ads, no purchases, no padding, presets over repetition, failure that teaches. | No screen exists only to make the player wait. |

---

## 3. Time and pacing

### 3.1 Clock

The simulation ticks **once per in-game week** and is deterministic (seeded PCG32, money as `long` cents). The UI shows days: counters and charts interpolate across 7 visual sub-steps per tick, so numbers move continuously although the rules step weekly.

| Speed | Key | Real seconds per week | 1 year | Use |
|---|---|---|---|---|
| Pause | Space | n/a | n/a | Bench, menus, set pieces (auto) |
| 1× | 1 | 8 s | 6.9 min | Launch weeks, watching sales |
| 2× | 2 | 4 s | 3.5 min | Default when nothing is pending |
| 3× | 3 | 2 s | 1.7 min | Waiting for research or a batch |

Auto-pause (each a setting): set pieces (always), new offer, dilemma, batch arrival, cash below the floor warning. A research tier completing shows a toast and does not pause.

### 3.2 Campaign

- **Start:** January 1999. Start years 2006 and 2013 unlock after a first campaign, with matching tech and cash.
- **Length:** 30 years, to the end of 2028, judged at the 2028 Annual show. Free play continues on "speculative" tiers extrapolated from the formulas.
- **Real-time budget:** about 1.7 h of running clock at 2× (3.5 h at 1×). The rest of an **18 to 25 hour** campaign is paused decision time: about 250 launches at 3 to 4 minutes each (bench, price, set pieces), plus research, offers and line management. A same-line cooldown of 26 weeks is about 1.7 minutes at 2×, so with two or three lines there is always a design in progress.
- **Session:** 45 to 90 minutes. The natural stop is the Annual show, which always auto-saves.

### 3.3 How it should feel

| When | Calendar | Feel |
|---|---|---|
| Minutes 0 to 2 | Jan 1999 | Garage at night, bench lamp clicks on. The napkin sketch becomes a clay handset on the turntable. Name the company, pick its colour. |
| Minutes 2 to 6 | Jan to Feb 1999 | Guided first design with three sliders, a screen and a battery. First boot: the screen glows and the 4-note chime you picked plays. Price against a live demand curve. |
| Minutes 6 to 10 | Mar to May 1999 | 4,000 units roll off a contract line, garage keynote on a folding table, three reviews flip, first sales week ticks, first research queued. |
| Hour 1 | to mid-2001 | 3 to 4 handsets, about 8 research tiers, first hire, first haggled offer, first dilemma, tier-up from Garage to Workshop, first Annual show. |
| Hour 10 | about 2011 | Slates and a tablet beside a legacy keypad line, 5 rivals, own factory, 2 research slots, restock, price cuts and Lite variants. |
| Hour 20 | about 2024 | 4 to 5 categories, wearables and folds, a fab megaproject, IPO targets, a rival bought, automation rules doing the clicking. |

---

## 4. Device categories and eras

One category at the start. Each era adds a category or form factor **and** changes rules: what is a must-have, which axis buyers value, and which constraint binds.

| Era | Years | New categories / form factors | Must-haves added (by segment) | Rule change that matters |
|---|---|---|---|---|
| 1. Pocket | 1999 to 2004 | **Handset (keypad bar)**; Flip and Slider form factors (2002, research capstones) | 2001: text messaging chip (all). 2003: colour display (Mainstream, Premium) | Space binds. Internal antenna (2000) frees face space. External antenna becomes obsolete in Premium from 2003. |
| 2. Media | 2005 to 2009 | **Touch slate** form factor (2007 capstone) | 2005: camera of at least 1 MP (Mainstream). 2006: music playback. 2007: 3G radio (Premium) | Portability axis weight rises 50%. Thin is valued. A new reviewer joins (design, see section 8). |
| 3. Touch | 2010 to 2014 | **Tablet** (2010) | 2010: capacitive touch (Premium). 2011: Wi-Fi (all). 2012: 4G (Premium) | Keypad is obsolete in Premium (−0.25 each). Heat binds: fast chips need thermal research. The firmware tier now weighs as much as the processor. |
| 4. Connected | 2015 to 2020 | **Wrist** (2015), **Buds** (2017), Fold form factor (2019) | 2015: fingerprint (Premium). 2017: water sealing (Premium). 2018: wireless charging (Premium) | Supplier shortages start (section 9). Battery life becomes a must-have floor per category. |
| 5. Ambient | 2021 to 2028 | **Glasses** (2023) | 2021: 5G (Premium, Mainstream 2023). 2022: repairability score shown | Sustainability term joins the rating (−0.3 to +0.3). On-device AI accelerator is a new part family. Weight binds on Glasses (80 g cap). |

Categories appear by date **and** need one capstone research (the last tier of a family, A§6.3a), so a player can be late into tablets but never early.

---

## 5. The bench (handset first)

### 5.1 What the player sees

The device sits on a lit turntable **in the centre** of the screen, under the bench lamp, with dimension lines drawn to its edges. The player orbits it freely (drag, wheel to zoom) and can toggle **X-ray**, which fades the shell to 15% and shows parts as coloured blocks packed inside, with free volume as a grey void. There are no fixed view buttons.

- **Left:** a vertical instrument stack with four capsule gauges (Unit cost, Score index, Heat, Space) and the six-axis **radar**, which morphs live over a ghost of the target segment's ideal.
- **Bottom:** a **parts tray** of drawers (Body, Display, Silicon, Power, Radio, Media, Extras, Finish). Opening one slides it up over the lower third and lifts the turntable to stay in view.
- **Right edge:** a narrow price-and-segment strip with the live rating estimate.

Every change animates on the model, gauges and radar within 150 ms.

### 5.2 Device model: axes and gauges

A design produces:
- **Part points** on six buyer axes: Performance, Display, Endurance, Portability, Build and Features. Each part adds its score to one axis (table below). Portability is computed from size and weight.
- **Unit cost** in dollars.
- **Heat H** against **Cooling C**, in watts, and **Space used U** against **Interior V**, in cc.
- **Battery life** in hours (Wh divided by average draw) and **weight** in grams.

The bench shows a **Score index**: 100 means "at the target segment's median on the axes that segment cares about" (section 8.1). Raw part points stay under the hood and in tooltips. This keeps a 1999 handset and a 2028 fold on the same readable scale.

### 5.3 Handset characteristics (start of 1999 and what research raises)

Costs are 1999 dollars at introduction. `d` = display diagonal in inches. Tiers are research tiers.

| # | Characteristic | Control | Start range or tier (1999) | Research raises to (by 2028) | Unit cost | Score (axis) | Heat W | Power W | Space cc |
|---|---|---|---|---|---|---|---|---|---|
| 1 | Body width | slider, 0.5 mm | 42 to 60 mm | 36 to 82 mm | shell rate × surface | via Portability | sets cooling area | n/a | sets V |
| 2 | Body height | slider, 1 mm | 100 to 135 mm | 85 to 172 mm | as above | via Portability | as above | n/a | sets V |
| 3 | Body depth | slider, 0.1 mm | min 19.0 mm, max 26 | min 6.8 mm (Miniaturisation, 10 tiers) | as above | Portability | as above | n/a | sets V |
| 4 | Shell material | tier | Polycarbonate | Soft-touch poly, Aluminium (2003), Magnesium (2008), Glass-and-steel (2011), Ceramic (2019) | $3, 5, 9, 12, 18, 26 base + $0.010 per cm² | 4, 7, 14, 20, 30, 42 (Build) | cooling factor 0.012, 0.012, 0.020, 0.022, 0.016, 0.015 W/cm² | n/a | wall factor 0.70, 0.70, 0.76, 0.78, 0.74, 0.75 |
| 5 | Display diagonal | slider, 0.05 in | 1.3 to 1.8 in | to 6.9 in (slate), 8.0 in folded | $4 × d² × tech | 6 × d² × tech (Display) | 0.04 × d² × tech | 0.04 × d² × tech | 1.1 × d² |
| 6 | Display technology | tier | Mono LCD | 4-grey, 256-colour passive (2001), 65k active (2002), 262k (2005), OLED (2009), high-refresh OLED (2017), low-power OLED (2021) | tech multiplier 1.0, 1.2, 1.8, 2.6, 3.0, 3.6, 4.2, 4.6 | 1.0, 1.4, 2.4, 3.6, 4.4, 5.8, 7.0, 8.0 | 1.0, 1.0, 1.5, 2.0, 2.0, 1.6, 2.0, 1.4 | same as heat | same |
| 7 | Processor clock | slider, 1 MHz, up to cap | 8 to 26 MHz | cap to 3,200 MHz equivalent (14 tiers) | $2 + 0.12 × MHz × node cost | 0.30 × MHz × node efficiency (Performance) | 0.006 × MHz × node heat | 0.008 × MHz × node heat | 0.8 |
| 8 | Process node | tier | 350 nm | 12 tiers to 3 nm | node cost ×1.0 falling 6% per tier | node efficiency ×1.0 rising 18% per tier | node heat ×1.0 falling 22% per tier | as heat | n/a |
| 9 | Memory | tier | 1 MB | 15 tiers (doubling) to 1 TB | $1.5 × 1.35^tier | 3 × 1.45^tier (Performance) | 0.02 | 0.02 | 0.5 |
| 10 | Battery capacity | slider, 10 mAh | 500 to 1,100 mAh | to 5,500 mAh (slate), with chemistry | $3 + $4 per Wh × chemistry cost | 8 × Wh (Endurance) | n/a | stores Wh | Wh ÷ density |
| 11 | Battery chemistry | tier | NiMH (0.18 Wh/cc) | Li-ion (2000, 0.30), Li-polymer (2004, 0.42), high-density (2012, 0.62), silicon-anode (2022, 0.85) | cost per Wh 1.0, 1.4, 1.6, 1.8, 2.4 | n/a | n/a | n/a | density |
| 12 | Radio | tier | 2G voice | 2G + data (2000), 2.5G (2002), 3G (2004), 3.5G (2007), 4G (2011), 5G (2019) | $6, 8, 11, 16, 20, 26, 34 | 5, 7, 10, 16, 22, 30, 42 (Features) | 0.15 up to 0.9 | 0.12 up to 0.9 | 3 falling to 1.5 |
| 13 | Antenna | choice | External stub | Internal (2000), Multi-band internal (2006) | $1, $3, $5 | n/a; external −1.0 Portability, +5% radio score | n/a | n/a | 0 outside; 2.5 inside |
| 14 | Input | tier | Standard keypad | Backlit (2000), Domed (2001), Full keyboard (2004), Resistive touch (2005), Capacitive touch (2007) | $2, 3, 4, 7, 6, 12 | 2, 4, 5, 8, 7, 16 (Features) | n/a | 0.01 to 0.08 | keypad face ≥ 38 mm; touch 0.5 |
| 15 | Camera | slider (MP within cap) + optics tier | none (unlocks 2001 at 0.1 MP) | 200 MP cap, 9 optics tiers, up to 4 modules | $3 + $2 × MP^0.5 × optics | 4 × MP^0.5 × optics (Features) | 0.05 per module | 0.08 per module | 1.2 per module; adds depth |
| 16 | Audio | tier | Buzzer | Polyphonic (2000), Music playback (2003), Stereo (2008), Spatial (2018) | $1, 2, 4, 6, 9 | 1, 3, 6, 9, 13 (Features) | n/a | 0.02 to 0.10 | 0.6 to 1.8 |
| 17 | Thermal | tier | none (+0 W) | Graphite sheet (2003, +0.6 W), Heat pipe (2009, +1.5 W), Vapour chamber (2014, +3.0 W) | $0, 1, 4, 7 | 0 | adds cooling | n/a | 0, 0.3, 1.0, 1.4 |
| 18 | Extras | toggle each | Vibration motor | IR link (2000), Short-range radio (2001), FM radio (2002), LED flash (2004), GPS (2006), Wi-Fi (2008), NFC (2011), Fingerprint (2013), Water sealing (2016), Wireless charging (2017), AI accelerator (2022) | $1 to $12 each | 2 to 14 each (Features) | some | some | 0.4 to 2.0 each; sealing −10% cooling |
| 19 | Firmware | tier (no unit cost; adds 1 week dev time per tier) | Menu v1 | 10 tiers | $0 per unit | multiplier m_fw = 1 + 0.03 × tier on all Features scores | n/a | −2% draw per tier | n/a |
| 20 | Finish | cosmetic | 8 swatches, matte or gloss | custom hue, brushed, soft-touch, patterns, two-tone, translucent (2000s nostalgia, 2024 revival) | $0 to $2 | +0.1 brand term if it matches the year's trend colour | n/a | n/a | n/a |

Cosmetic placement (logo position on snap points, model-name print, key colour, accent trim) costs nothing and does not change score. It makes the device the player's own, and the keynote and box art use it.

**Derived values**
- Surface `A = 2(WH + WD + HD)` in cm². Cooling `C = A × material factor + thermal part bonus`, then × 0.9 if water-sealed.
- Interior `V = W × H × D × wall factor`, in cc. A fixed **mainboard** takes 30 cc at the start, falling 10% per Miniaturisation tier. Every part's space is counted in U.
- Battery life `= Wh ÷ (0.10 + Σ power_i)` in hours. The base draw is 0.10 W. Wh = mAh × 3.6 V ÷ 1000.
- Weight `= A × 0.05 × material density (1.0 poly, 1.4 aluminium, 1.1 magnesium, 2.0 glass, 2.4 ceramic) + Σ part grams (≈ 1.5 g per cc)`.
- Portability `= 40 × (E_vol ÷ vol)^0.6 × (E_wt ÷ wt)^0.4`, where E_vol and E_wt are the year's median rival volume and weight.
- Unit cost `= (Σ part costs + shell) × (1 + 0.04 × number of extras) × factory factor (section 9)`.

### 5.4 Cost deflation and the learning curve

A part tier introduced in year `y0` costs `c_intro × max(0.35, 0.86^(year − y0))`. Each new tier has about 1.35× the points of the previous one at 1.10× the intro cost. So band prices stay roughly flat (2% yearly inflation), older tiers become the budget shelf, and being first to ship a tier earns the innovation term but costs more per point. Per-axis frontier growth differs by axis (Performance fastest, Endurance and Build slowest); the rating handles that by comparing each axis with its own market median.

### 5.5 Physical-fit rules

Hard rules make the design invalid (gauge turns red, a red crack line on the shell, Build disabled):
1. **Space:** `U ≤ V`.
2. **Heat:** `H ≤ C`.
3. **Face:** keypad bars need `H_body ≥ display height + keypad 38 mm + 14 mm` (10 mm at Miniaturisation 5). Flip and slider split the face; touch removes the keypad.
4. **Width:** `display width ≤ W − 2 × bezel` (bezel 4.0 mm, down to 0.8 mm).
5. **Depth:** `D ≥ thickest part + 2 × wall` (wall 1.2 mm down to 0.5; battery cell 4.5 mm). A camera may exceed it as a **bump** at −1 Build per mm.

Soft rules warn and affect the rating:
- Heat at 85 to 100% of cooling: "runs warm", defects +50%, −0.2 to −0.5 context.
- Battery life under the era floor (handset: 6 h in 1999, 10 h by 2005, 14 h by 2012, 18 h by 2020): a missing must-have.
- Cooling margin of 20% or more: ×1.05 on all axis points ("runs cool").

Gauges are capsules whose fill moves on a spring; the end cap glows amber at 85% and red over 100%. Hovering a gauge lists contributors in order ("Processor 0.12 W, Radio 0.15 W..."); clicking one opens its drawer.

### 5.6 Presets, duplicate, derive

- **Duplicate last model** (Ctrl+D) is the default start for every design after the first, with a diff strip showing changed values in amber.
- **Presets:** save any design; five starter presets (Budget brick, Everyday, Thin flagship, Battery king, Camera first).
- **Derive Lite / Pro:** from a shipped model, move three chosen characteristics two tiers down or up and suggest a band. A family launch shares the venue cost and gives +10% opening awareness to both.
- **Design history:** every shipped design with its rating; compare two on twin turntables.

### 5.7 How other categories differ

| Category | Binding constraint | New characteristics |
|---|---|---|
| Touch slate (Handset form factor) | Heat and battery volume | Screen-to-body ratio, camera island on a snap grid, refresh rate |
| Tablet | Battery volume and price | Stylus, keyboard cover, speaker count |
| Wrist | Space (interior often under 8 cc) | Case diameter, strap, sensors (heart, oxygen, GPS), crown |
| Buds | Space and battery per bud | Driver size, noise cancelling, charging case |
| Glasses | 80 g weight cap, 1.5 W heat near the face | Waveguide display, frame style, battery split in the arms |
| Fold (form factor) | Hinge depth, crease durability | Hinge tier, inner and outer displays; the model opens on the turntable |

Display aspect ratio is fixed per era and form factor (4:5 keypad bars, 3:4 sliders and flips, 9:16 slates from 2007, 9:20 from 2018), so diagonal sets both display width and height for the fit rules.

---

## 6. Research

### 6.1 Tracks and tiers

Research raises **caps and unlocks**. The bench sets exact values inside the caps (A§6.2). Tiers are chunky, and each tier shows on the model or the gauges ("Graphite sheet: +0.6 W cooling", with the sheet drawn inside a cut-away).

| Family (cost class) | Tracks (tiers over the campaign) | Total tiers |
|---|---|---|
| Body (K = 1,200) | Shell material (6), Miniaturisation (10), Form factors: Flip, Slider, Slate, Fold (4 capstones), Water sealing (3) | 23 |
| Display (K = 2,500) | Display technology (8), Size cap (8), Pixel density cap (8) | 24 |
| Silicon (K = 1,500) | Processor cap (14), Process node (12), Memory (15), AI accelerator (5) | 46 |
| Power (K = 1,200) | Chemistry (5), Capacity cap (10), Charging (5), Thermal (4) | 24 |
| Radio (K = 1,500) | Radio generation (7), Antenna (3), Extras radios: IR, short-range, GPS, Wi-Fi, NFC (5) | 15 |
| Media (K = 2,500) | Camera resolution cap (12), Optics (9), Audio (5) | 26 |
| Software (K = 1,500) | Firmware (10), Signature chime and boot screen (4, cosmetic, cheap) | 14 |
| Category (K = 3,000) | Tablet (6), Wrist (8), Buds (8), Glasses (8) | 30 |
| **Total** | | **about 200** |

That is about 200 meaningful tiers against about 3,000 micro-steps in the reference games.

### 6.2 Cost formulas

- RP: `rp(L) = 40 + drp × (L − 2)`, with drp = 40 (Body, Display, Silicon, Media) or 25 (others). Tiers 2 and 3 use drp/2. A family's last tier uses 2 × drp.
- Cash: `cash(L) = K_family × rp(L)^1.5 × antiSpec`. Examples at K = 1,500: rp 40 gives $0.38M, rp 120 gives $1.97M, rp 520 gives $17.8M.
- Time: `t(L) = 5 + 5 × (L − 1)` days, × 0.85 if the lead assigned has the Tinkerer trait.
- Slots: 1 at start, a 2nd at Lab Floor (home tier 4), a 3rd at Campus (tier 6).
- **Anti-specialisation:** `antiSpec = 1 + 1.0 × max(0, share_family − 1/N_active)` over the last 52 weeks of research spend. It is shown on each card as a small "+18% focus surcharge" chip with a hover that names the share.

### 6.3 RP generation

`RP_week = (3 + Σ lead research skill + 0.5 × team size) × (1 + 0.15 × lab level) × crunch`

- The founder starts with research skill 4, so the opening is 7 RP a week. With one hire it is about 11.
- `crunch` is 1.25 while a "crunch week" toggle is on. It costs 2 morale per week, and below 40 morale a lead may quit (dilemma).
- RP is pooled; starting a tier spends RP and cash, then it runs `t(L)` days.

### 6.4 Gating variety

| Gate | Example | Count (about) |
|---|---|---|
| Date | Active-matrix colour display from 2002 | every tier |
| Shipped units | Optics tier 3 needs 50,000 camera handsets shipped | 35 |
| Mastery | Process node tier 6 needs Silicon mastery 3 | 40 |
| Lead skill | Fold hinge needs an Industrial Design lead with skill 7 or more | 15 |
| Capstone | Tablet category needs Display size cap tier 6 | 8 |

**Mastery from shipping.** Each family has mastery 0 to 5. Mastery XP = units shipped with that family at its current top tier × (rating ÷ 7). Levels need 20k, 80k, 250k, 700k and 2M XP. Each level gives −3% unit cost and −12% defect rate for that family. Mastery levels-up pop as gold pips on the research card with a chime.

---

## 7. Market

### 7.1 Segments

Every category has three segments: **Budget, Mainstream, Premium**. Each has a reference price, a price band, an elasticity, an outside-option utility and an ideal axis profile that drifts by era (shown as a ghost radar on the bench).

| Handset segment | Band (1999 $) | ref_seg | Elasticity e | U0 | Ideal profile (Perf/Disp/Endur/Port/Build/Feat), 1999 | Drift by 2015 |
|---|---|---|---|---|---|---|
| Budget | 49 to 119 | 89 | 2.5 | 1.2 | 10/10/35/20/10/15 | Display +10, Endurance −10 |
| Mainstream | 119 to 229 | 159 | 1.5 | 1.6 | 15/20/20/20/10/15 | Performance +5, Display +10, Endurance −15 |
| Premium | 229 to 599 | 329 | 0.8 | 2.0 | 20/20/10/20/15/15 | Display +10, Build +5, Endurance −15 |

Bands inflate 2% a year. After 2010 the Premium band widens to $1,499 for slates and folds.

### 7.2 Demand: D_seg(t)

`D_seg(t) = Dmax_cat × L_cat(t) × split_seg(t) × season(week) × event_mult`

- `L_cat(t) = 1 / (1 + exp(−(year − y_mid) / s))`, then × `0.97^(year − y_peak)` after `y_peak` for categories that fade.
- `season`: ×1.35 in weeks 46 to 52, ×0.80 in weeks 1 to 6, ×1.0 otherwise.
- `split_seg`: Budget 50%, Mainstream 35%, Premium 15% in 1999, moving to 40/38/22 by 2015.
- `event_mult`: 1.0, or for example 0.85 for 26 weeks during a recession event.

| Category | Dmax (buyers per week) | y_mid | s | Fade after |
|---|---|---|---|---|
| Handset | 600,000 | 2005.5 | 2.2 | never (replacement market) |
| Tablet | 120,000 | 2012.5 | 1.5 | 2016, ×0.97 a year |
| Wrist | 90,000 | 2017.0 | 1.8 | never |
| Buds | 160,000 | 2019.0 | 1.5 | never |
| Glasses | 60,000 | 2027.0 | 2.0 | never |

Check: handset buyers per week are about 30,000 in 1999, about 145,000 in 2003, about 450,000 in 2008, and about 570,000 in 2012. Buyers here are in-market shoppers in our one fictional market. Regions (later) split it.

### 7.3 Share: awareness-weighted logit

`w_i = A_i × exp(0.9 × (R_i − 5) − e_seg × ln(P_i / ref_seg) + 0.3 × loyalty_i)`

`share_i = w_i / (exp(U0_seg) + Σ_j w_j)`, and `units_i = min(stock_i, D_seg × share_i)`.

- R_i is the published rating. A_i is awareness (0 to 1), used **only here**, as a weight.
- `loyalty_i` (0 to 1) is the company's fan level in that segment.
- Stock-outs lose the demand and multiply word-of-mouth `q` by 0.7 for 4 weeks, but a first sell-out prints a "Sold out" headline worth +0.02 awareness to the next launch.

### 7.4 Awareness

`A(t+1) = A + (p + q × A / Amax) × (Amax − A)`: Bass diffusion with a ceiling.

- `Amax` = brand reach: 0.30 for the garage, +0.05 per home tier, +0.10 per Expo award (cap 0.95), shown as "Reach 30%".
- `p = 0.02 + 0.10 × (1 − exp(−M / M_ref))`, with M the weekly marketing spend and `M_ref = 0.5%` of the segment's weekly value (`D_seg × ref_seg`; about $9k in 1999 Mainstream). The slider shows the saturating curve.
- `q = 0.04 × max(0, R − 4)`.
- The launch sets an opening awareness `A0 = venue factor × Amax`.
- After 26 weeks on sale with no marketing, A decays 1% a week.

| Venue tier | Name | Cost (1999 $, +3% a year) | Venue factor | Hype points |
|---|---|---|---|---|
| 1 | Garage demo | 5k | 0.25 | 5 |
| 2 | Hotel ballroom | 60k | 0.35 | 6 |
| 3 | Convention hall | 400k | 0.45 | 7 |
| 4 | Arena | 3M | 0.55 | 8.5 |
| 5 | Campus auditorium (needs Campus) | 1M | 0.65 | 9 |

Teasers before launch add +0.5 hype per week (max 4 weeks) and +0.02 to A0 per week. Hype feeds the hype check in the rating.

Check (scratch run, 1999 Mainstream, final constants): a rating 6.7 handset at $139, garage launch, no marketing, opens at 230 units a week, reaches about 560 by week 10 and sells out 4,000 units in 11 weeks; with $6k a week of marketing, 9 weeks.

### 7.5 Rivals

Five founding rivals, plus up to two startups per era when a segment has fewer than 4 active models. Rivals design on the same bench rules and are rated by the same formula, so their breakdowns open like the player's.

| Rival (fictional) | Personality | Segments | Index aim | Price factor | Cadence | Reaction |
|---|---|---|---|---|---|---|
| **Brumm** | Budget brawler | Budget, Mainstream | 90 | 0.80 | 26 wk | Undercuts by 10% within 4 weeks any player product over 15% of its segment |
| **Kestrel & Vane** | Premium design house | Premium | 105, Build-heavy | 1.25 | 52 wk | Doubles marketing for 8 weeks after a player Premium launch rated 8+ |
| **Mirrorfield** | Fast follower | all | best recent launch +3 | 0.95 | 30 wk | Ships a near-copy 10 to 16 weeks after a player launch rated 8+ |
| **Halvard Labs** | Silicon innovator | Mainstream, Premium | 115, Performance-heavy | 1.10 | 40 wk | Pulls its next research forward when the player ships a tier first |
| **Tidewell** | Volume mainstreamer | Mainstream | 100 | 1.00 | 26 wk | Cuts price 8% when its share falls 30% below its 8-week average |

**Release choice:** pick parts greedily from the rival's own research (scripted pace ±15%) to reach the index aim, then price at `ref_seg × factor × (index / 100)^0.5`, rounded to a $9 ending. A rival under 1% total share for 104 weeks goes bankrupt or becomes an acquisition offer.

### 7.6 Product lifecycle

There is no hard shelf life. A product card shows its stage, computed from weekly units against peak: **Launch** (weeks 0 to 4), **Peak**, **Mature**, **Fading** (under 30% of peak) and **Legacy** (under 5%, with a discontinue suggestion). Actions: price cut (instant, triggers a "price cut" news line and a smaller re-rating of Value only), restock, marketing push, derive successor, discontinue (unsold stock goes to a liquidator offer).

---

## 8. Rating and reviews

### 8.1 Formula

`R = clamp(5.5 + Q + V + F + I + C + H, 1, 10)`, shown to one decimal. Rivals use the same formula.

**Per-axis ratios.** For each axis k, `r_k = a_k / Med_k`, where `a_k` is the device's axis points and `Med_k` the median of that axis over the segment's releases in the last 52 weeks (fallback: a 1999 base × a per-axis yearly growth, for example Performance 1.27, Display 1.18, Features 1.12, Build 1.08, Endurance 1.07; Portability is already relative). The segment's ideal profile gives weights `ω_k` that sum to 1 (section 7.1). The quality index is `qx = Σ ω_k × r_k`, and the bench Score index is `100 × qx`.

| Term | Range | Formula |
|---|---|---|
| Q quality vs market | −2 to +2.5 | `1.5 × log2(qx)` |
| V value vs band | −2 to +2 | `2 × tanh(1.5 × (x − 1))`, `x = (qx / P) ÷ median (qx / P)` in the band |
| F fit | −1.5 to +0.3 | `+0.3` if no axis with `ω_k ≥ 0.15` is below `r = 0.9`; minus `2.0 × Σ ω_k × max(0, 1 − r_k)`; minus 0.4 per missing must-have |
| I innovation | 0 to +1 | +0.5 first-ever part in the market, +0.25 first in the segment, +0.25 new form factor |
| C context | −2 to +0.5 | cooldown `−0.75 × max(0, 1 − weeks since same-line launch / 26)`; expectation `−0.25 × max(0, mean of last 3 same-line ratings − 7)`; −0.25 per obsolete part; runs warm −0.2 to −0.5; defects up to −0.5; brand up to +0.3; trend finish +0.1; newcomer +0.3 for a company's first device in a category, falling 0.1 per later launch |
| H hype check | −0.5 to 0 | `−0.5 × clamp((hype − R_pre) / 2, 0, 1)`, where `R_pre` is R before this term and hype is the venue's points plus teasers |

Q rewards being above the market on what the segment values; F punishes dealbreakers (weak on an axis the segment cares about). Big venues raise hype, so they demand a device that can carry it.

**Calibration targets for the harness:** median release about 5.5 to 6.0, top decile 8.5 or more, and a junk device (`qx` 0.5 at a Premium price) below 3.

### 8.2 The free breakdown

Every review screen has a **Breakdown** tab. Each term is a horizontal bar from a centre line (left red, right green) with its value and a sentence that names its cause, for example: "Value +0.56: you give 19% more score per dollar than the Mainstream median (Tidewell T40 is the median)." Under the bars are **counterfactuals**, computed by re-running the formula: "At $129: +0.2", "With Li-ion: +0.3 (Endurance)", "Released 6 weeks later: +0.4 (cooldown)".

### 8.3 Reviewer personas

The published R is the mean of the persona scores. Each persona score is `R + tilt_k − mean(tilt)` plus seeded noise of ±0.2, with tilt = the persona's emphasis × the relevant terms, capped at ±0.8.

| Persona (outlet) | Joins | Emphasis |
|---|---|---|
| **Circuit Weekly** | 1999 | Q × 1.3, Performance |
| **The Thrift Column** | 1999 | V × 1.5 |
| **Pocket Daily** | 1999 | F × 1.5, Endurance, Portability |
| **Glossline** | 2005 | Build, finish, trend |
| **Loop Reel** (video) | 2013 | I × 2, hype |

Each review gives 2 strengths and 1 weakness, from the largest positive and negative terms, using about 40 in-house templates per persona with value slots ("The {display} panel is {pct}% sharper than the band median"), stored in a local data file.

### 8.4 Pre-launch estimate

On the launch screen a **focus group** gives a range. It is free at ±1.5, $15k at ±0.8, and $60k at ±0.3 (prices scale with inflation). The range shows which terms are uncertain: "V depends on whether Brumm launches before you." The range bar shows the centre as a soft glow, not a number, so the reveal still lands.

---

## 9. Production and supply

| Item | Rule |
|---|---|
| Tooling | One-off per design: `$40k × 1.06^(year − 1999) × (1 + 0.1 × extras)`. Duplicates with only Finish changes reuse tooling. |
| Batch cost | `units × unitCost × max(0.70, (units / 10,000)^−0.08)` (A§6.3c). Paid at order. |
| Lead time | `2 + units / line capacity` weeks. Contract assembler capacity 1,500 a week; own factory level f: `2,500 × 1.6^(f − 1)` a week. |
| Factory factor | Contract assembler: unit cost × 1.15. Own factory level f: × `(1 − 0.04 f)`, f up to 10. |
| Factory cost | First own factory $2.5M (a home-tier event). Level n: `$1.2M × 1.3^n`. |
| Defects | Base 4% of units × 0.88^mastery × (1.5 if heat 85% or more). Defective units come back over 6 weeks as refunds and −0.1 C per 2% over 4%. Over 8% with heat 95% or more triggers a recall dilemma. |
| Restock | Any time at current unit cost (deflation applies, so older products get cheaper to build). Auto-restock rule at factory level 3: "when stock under N weeks of sales, order M". |
| Discontinue | Frees the line. Leftover stock goes to a liquidator offer at 40 to 60% of unit cost. |

**Suppliers (era 4, optional):** 3 fictional suppliers per family with price, reliability and capacity. Shortages cut one supplier for 8 to 20 weeks; affected parts get a hazard stripe on the bench and a swap suggestion.

---

## 10. Offers and events

### 10.1 Offer types

| Offer | Trigger | Terms | Consequence |
|---|---|---|---|
| Retail bulk order | Product rated 7+ in its first 12 weeks | 20 to 60% of a batch at 70 to 90% of retail, delivered in 4 to 8 weeks | Uses line capacity; a missed delivery costs 20% and relationship |
| Carrier exclusive | Mainstream or Premium launch rated 7.5+ | 15 to 30% of D_seg for 12 weeks at 85% price; no price cuts meanwhile | Steady sales, price lever locked |
| Corporate fleet | Every 20 to 40 weeks from 2001 | A minimum spec and quantity at a fixed price | A spec puzzle: derive a model to fit |
| Liquidator | 26+ weeks of overstock, or discontinue | Rest of stock at 40 to 60% of unit cost | Cash now, −0.1 brand for 26 weeks |
| Licensing | Your tier is 2 ahead of a rival's | Royalty per rival unit for 2 years, or a lump sum | Income; that rival improves |
| Expo stand | Every September | Stand at $50k / $150k / $400k (inflating) | Awareness, award nomination chance |
| Investor | Cash under 2 months of costs, or 50% growth | 5 to 25% equity for cash, with a board target | Missed targets cost morale and reach |

**Frequency:** one new offer per 6 weeks × (1 + 0.1 × home tier); at most 2 open in year 1, 4 later. Each has a 2 to 6 week deadline shown as a burning fuse.

### 10.2 Negotiation with patience

Every counterparty has a hidden reservation price `Rv` and a **patience** of 100. The card shows the opening offer, a temperament label (Firm, Fair, Haggler, Hurried) and the patience ring.

- A counter at `ask` costs `20 + 120 × |ask − current| / current` patience. Small steps are cheap; greedy jumps drain the ring.
- If `ask` is within `Rv`, the counterparty accepts with probability `0.4 + 0.6 × patience / 100`. Otherwise it moves toward you by 30% (Firm) to 60% (Haggler) of the gap.
- At patience 0 the counterparty walks: relationship −1 (out of 5) and no offers from it for 26 weeks.
- Hurried counterparties lose 15 patience a week. A Diplomat lead adds +25 starting patience.
- Feel: each counter animates as the two numbers sliding toward each other on a rail; an accept stamps "Deal" in the company colour with a low thump.

### 10.3 Dilemmas (12 in v1)

Each is a card with a Painter2D vignette header and 2 to 4 priced options, each with a one-line consequence preview.

| Dilemma | Trigger | Options |
|---|---|---|
| Running hot | Product at 90% heat or more, after 8 weeks | Fix in next batch / replacement program (+brand) / deny (40% leak risk: −0.3 C on next 2 launches) |
| Poached | Lead skill 7+, morale under 60 | Counter-raise / let go / promote |
| Prototype left in a café | Premium design in development | Deny / embrace (+hype) / sue the outlet (−brand) |
| Teardown exposé | A part 3+ tiers below band median | Ignore / price cut / statement |
| Patent claim | You shipped a tier first | Settle / fight (60%, 12 weeks) / license |
| Contract factory strike | Contract assembler in use | Pay more / wait 4 weeks / move line |
| Counterfeit clones | Product rated 8+ | Lawyers / ignore / budget variant |
| Firmware flaw | Firmware tier 3+ | Patch now (−1 week) / patch later (risk) |

Four more (supplier "gift", rival's public jab, price-fixing invite, charity drive) follow the same pattern.

---

## 11. Company

### 11.1 Leads

Up to seven named leads, one per role, opened by home tier: Founder (you), Hardware, Industrial Design, Silicon, Operations, Marketing, Software. Each has skill 1 to 10, morale and two traits from a list of 14. Teams behind leads are a number limited by facility capacity, not hired one by one. A new lead is chosen from 3 generated candidates.

| Trait (sample) | Effect |
|---|---|
| Perfectionist | +3% points on their family, +20% dev time |
| Frugal | −4% unit cost on their family |
| Showman | +0.05 venue factor |
| Tinkerer | −15% research time |
| Diplomat | +25 starting patience |
| Burnout-prone | +10% output, morale falls twice as fast |

Leads gain 0.1 skill per launch rated 7 or more. Salaries: lead `$1,500 + $250 × skill` a week; team member $1,100 a week; both +3% a year.

**Development time** for a design: `3 weeks + 1 per part tier the company has not shipped before + 0.5 per firmware tier gained`, × 1.2 with a Perfectionist lead. A duplicate with only finish or price changes takes 1 week.

### 11.2 Home tiers (the room that grows)

| Tier | Name | Unlock condition | Cost | Visible change on home screen | Capacity |
|---|---|---|---|---|---|
| 1 | Garage | start | n/a | Folding table, bench lamp, roller door, a street at night | 3 team, 1 research slot |
| 2 | Workshop unit | $1M revenue | $0.4M | Pegboard wall, first shelf of devices, a whiteboard | 8 |
| 3 | Studio loft | 3 devices rated 7 or more | $1.5M | Big windows on a skyline, drafting table, product photo set | 20 |
| 4 | Lab floor | $20M revenue a year | $6M | Glass partition, clean-room glimpse, 2nd research slot | 45 |
| 5 | R&D building | first own factory level 3 | $25M | Two floors, a lift, conveyor visible through glass | 90 |
| 6 | Campus | $500M revenue a year | $120M | A courtyard and an auditorium (keynotes move here), 3rd slot | 200 |
| 7 | Campus with fab tower | fab megaproject | $1.5B | Clean-room tower glowing at night, drones | 400 |

### 11.3 Finance

- **Loans:** Small ($0.5M, 6% a year), Medium ($3M, 9%), Large ($15M, 15%); scaled by inflation; repaid weekly over 3 years, or early without a fee.
- **Overdraft floor:** −3 months of fixed costs. Below zero the cash turns amber; 8 weeks below the floor triggers **restructuring** (sell a line, sell IP to a rival, or a bridge investor). If none works, bankruptcy shows a **post-mortem** of the 3 decisions that hurt most and offers a rotating autosave.
- **Autosaves:** weekly ×4, monthly ×6, year-end ×10, plus manual slots. JSON with a version number and migrations.

### 11.4 Year-end show and awards

Every first week of January a set piece: the year's revenue chart draws, then the **Solderline Expo Awards** (in-world name: "Pocket Awards") present six categories: Device of the Year per category, Best Value, Design, Innovation, Breakout Brand, Company of the Year. Nominees are the top 3 by a score of rating × log(units). A win gives +0.10 reach, +0.2 loyalty in the segment and a trophy on the home shelf.

### 11.5 Achievements, goals and sinks

- About 40 local achievements ("First boot", "Sold out", "Perfect ten", "Thin is in", "Dethroned"). No online services.
- **Late goals:** lead every active category for a year; IPO (from 2012) with quarterly targets at 1.1× trailing revenue; buy two rivals; the fab megaproject (5 stages, $0.3B to $1.5B: own silicon at −20% cost plus licensing income); a 10.0 rating.
- **Sinks:** home tiers, factory levels, the fab, acquisitions, Expo stands, marketing, and a cosmetic **Museum hall** where every shipped device stands on a lit pedestal.

---

## 12. Opening economics and the guided first hour

### 12.1 Numbers

| Item | Value |
|---|---|
| Starting cash | $1,500,000 |
| Fixed costs | Founder draw $1,000 + 2 team × $1,100 + garage $300 = $3,500 a week |
| First design (guided) | 48 × 118 × 22 mm polycarbonate bar, 1.5 in mono LCD, 20 MHz, 1 MB, 900 mAh NiMH, 2G voice, external antenna, keypad, buzzer, vibration |
| Unit cost | Parts $46.70 (battery $16, display $9, shell $4.90, processor $4.40, radio $6, rest $5.50) × 1.04 extras × 1.15 contract = **$56** |
| Heat / cooling | 0.38 W of 2.2 W |
| Space | about 56 cc of 87 cc |
| Battery life | 3.24 Wh ÷ 0.52 W ≈ 6.2 h (floor 6 h; Pip points at it) |
| Development | 3 weeks |
| Price | $139 (Mainstream, under ref $159) |
| First batch | 4,000 units: $241k (small-batch premium ×1.076) + $40k tooling |
| Launch | Garage demo, $5k |
| Expected rating | about 6.7: Q +0.06 (index 103), V +0.52, F +0.3, newcomer +0.3 |
| Expected sales | 230 a week rising to about 560; sold out in about 11 weeks (9 with $6k a week of marketing) |
| Result | Revenue $556k; margin after batch, tooling and venue about $270k; fixed costs about $40k over the run |
| First research | Li-ion chemistry: 40 RP (about 6 weeks) and $0.30M |

The batch sells out slightly before the run ends, so the restock decision in week 10 is the second lesson.

### 12.2 Tutorial through play

No text walls. **Pip**, the founder's battered multimeter, gives one-line captions next to the thing it means. Every step is a real action and can be skipped:

1. Drag height: the clay model stretches ("Sketch's done. Let's make it real.").
2. Set display size; Space and Score gauges move.
3. Hover the Heat gauge; its contributor list opens.
4. Compose the 4-note boot chime; the first boot plays.
5. Move price; the demand curve and rating estimate move.
6. Set batch size ("Too many is worse than too few.").
7. Watch the garage keynote and the review reveal.
8. Open the breakdown ("Read why, not just what.").
9. Restock when stock runs low.
10. Start Li-ion research.

Offers, hiring, the market board and rivals each get one Pip line the first time they appear, spread across the first hour.

---

## 13. Screens

### 13.1 Navigation model

- **Frame:** the home screen is the room. Every other screen is an **instrument** sliding in from the right (320 ms) while the room dims and drifts, staying as context.
- **Left rail** (64 px): instrument icons, each tinted with its system hue (section 14.2), with badge pips for attention. Keys 1 to 9 jump to instruments; Esc goes back to the room.
- **Top bar** (56 px): company mark, date (week and month), speed control, cash (rolling counter), RP, reach, and a bell with unread count.
- **Bottom ticker** (28 px): rival launches, price cuts and headlines; click to open the source.
- **Scaling:** reference 1920 × 1080, scale-with-screen (match 0.5), UI scale 80 to 150%, 44 pt minimum targets for later touch.

### 13.2 Screen list and layout sketches

**Home (the room)**
```
+--------------------------------------------------------------------+
| [mark] SOLDERLINE   Wk 3 Mar 1999  [||][>][>>][>>>]  $1.24M  RP 31 |
+---+----------------------------------------------------------------+
|   |  window: street / skyline / campus (by tier)   shelf of shipped |
| R |                                                devices (lit)    |
| A |   whiteboard: research in        bench with turntable: current  |
| I |   progress (live)                 design or last launch spins   |
| L |   phone / terminal: offers        through the glass: the line   |
|   |   (blinks on arrival)             running when a batch builds   |
|   |  [Next: batch in 2 wks]  [Next: research 60%]  (timer chips)   |
+---+----------------------------------------------------------------+
| ticker: Brumm cuts the B7 to $79 ... Tidewell announces T40 ...     |
+--------------------------------------------------------------------+
```
Every prop is clickable and opens its instrument. The timer chips keep the overlapping arcs visible.

**Bench (design)**
```
+---+----------+------------------------------------------+---------+
| R | COST $56 |        dimension lines                   | PRICE   |
| A | [=====]  |          +--------+                      | $139    |
| I | SCORE 103|          | device |  (orbit, zoom)       | Mainstr.|
| L | [====]   |          |  3D    |                      | est 6.7 |
|   | HEAT 17% |          +--------+   [X-ray]            | +-1.5   |
|   | SPACE 64%|     ___turntable___                      |         |
|   | radar    | name: Volt 1  [Duplicate] [Preset]       |[Next ->]|
|   +----------+------------------------------------------+---------+
|   | [Body][Display][Silicon][Power][Radio][Media][Extras][Finish] |
|   |  drawer opens upward: sliders with tick marks and tier chips  |
+---+---------------------------------------------------------------+
```

**Price and launch:** demand-vs-price curve with the price handle on it, band markers, rival price pins, the focus-group range bar, batch slider (cost, lead time, weeks of stock), marketing slider with its saturating curve, venue cards, Launch.

**Lab board (research):** family columns of tier tiles, slots with progress rings at the top. Locked tiles show their gate with progress ("31,200 / 50,000 shipped"). Hovering a tile previews its effect on the current bench design ("+4.1 points, +$2.10, +0.06 W").

**Market board:** a shelf per segment of product boxes (thumbnails) sorted by index per dollar, yours outlined in company colour, a demand bar, the median line, a share donut and the rival roster. Any box opens its review breakdown.

**Line-up:** a card per product on sale with sparkline, stage chip, stock gauge and actions (restock, price, push, derive, discontinue).

**Factory:** a side-on conveyor strip per line, batches as boxes, capacity, defects, mastery, auto-restock rules.

**Deal desk:** offer cards with burning fuses; the selected card opens the negotiation rail and patience ring.

**Also:** People (lead cards, portraits, traits), Ledger (cash line, P&L bars, loans, revenue by category), Reviews (reveal, then Reviews / Breakdown / Sales tabs), Annual, Museum hall, Trophies, Settings, Saves, New game (name, colour, a mark from 24 generated glyphs, start year, difficulty, length).

### 13.3 Signature moments

All set pieces replay results the simulation already computed. They pause the clock, skip with Esc, and become a 1-second crossfade under reduce-motion.

**1. First boot (bench, 3 s).** Turntable turns to face front and the room dims 30% (0.0 s). The screen glows from black, flickering for mono LCD, clean for OLED (0.4 s). The company mark draws stroke by stroke on the device screen (0.8 s). The player's chime plays while the keypad backlight ripples key by key in time (1.2 s). A 2 px vibrate shake and "Powered on" (2.4 s).

**2. Keynote (launch, 8 to 12 s).** House lights down over a Painter2D venue silhouette with depth fog (0 s). Spotlight; the device rises on a pedestal (1 s). Three callouts draw leader lines to parts and play their demos (2.5 s). The price counter rolls down from the band top in huge mono figures and locks with a thump (6 s). The hype meter fills on crowd noise and shows "+opening reach" (7.5 s). "On sale now": the camera pulls back and the device lands on the home shelf (9 s).

**3. Review reveal (6 to 9 s).** Persona cards slide in face down, fanned. Each flips (350 ms, slight overshoot), its score counts up, a stamp lands with a paper sound, and the pull quote types in. The aggregate ring fills to R (red through amber to green) and pulses once. Breakdown bars grow from the centre line one term at a time with their cause sentences. At 8.5+, a gold rim sweeps the ring and the device's shelf spot lights up; under 4, the ring greys and Pip gives one dry line.

**4. Launch-week ticker (first 4 weeks).** A chart card pinned top right extends daily. Milestones (1k, 10k, 100k, 1M units) stamp plaques; a sell-out flashes "Sold out" diagonally.

**5. Tier-up (10 s).** The camera pushes into the old room, a brief white-out, and the new room assembles with props dropping in on staggered springs (40 ms apart). The window view crossfades, every shelved device carries over, and a card lists the unlocks.

**6. Annual show (15 to 25 s, each part skippable).** The year's revenue chart draws, then each award shows three nominee boxes on pedestals; the winner's rises into a light shaft. Player trophies fly to the home shelf.

---

## 14. Look and feel

### 14.1 Art direction: "night bench"

A craftsperson's workshop at night: warm task light on a dark room, precise instruments, devices as jewels. Three rules make it one style:
1. **Lit like a product shot.** Key light upper left, cool rim right, soft contact shadows, for 3D devices, Painter2D illustrations (gradients follow the same light) and icons alike.
2. **Hairline precision.** 1 px lines, small-caps labels, tick marks on every slider and gauge, dimension lines on the bench.
3. **Era grading.** The room light and a few accents change per era: tungsten 1999, fluorescent 2005, daylight studio 2010, neon accents 2015, soft holographic 2021. The game's own look advances with its devices.

### 14.2 Palette

| Role | Hex | Use |
|---|---|---|
| Ink (background) | #0F1216 | Room shadows, screen background |
| Panel | #171B21 | Instrument panels |
| Raised | #20262E | Cards, buttons |
| Hairline | #2E3640 | Borders, grid |
| Text | #ECEEF1 | Primary text |
| Muted | #8792A1 | Labels, secondary |
| **Solder amber (signature)** | #FFB02E | Primary actions, your highlights, bench lamp |
| Research teal | #2EC4B6 | Lab board |
| Market coral | #FF6F59 | Market board |
| Production blue | #5B8CFF | Factory, line-up |
| Finance green | #4FD18B | Ledger, profit |
| Offers violet | #A88BFA | Deal desk |
| People rose | #F27AB0 | People |
| Good / warn / bad | #4FD18B / #FFD166 / #FF5A5F | States (warn is a paler yellow than the amber accent) |
| Paper (review cards, Annual) | #F3EEE4 with ink #1C1B19 | The one light surface: print-like reviews |

The player's company colour (chosen at start from 12) is used for their products on every chart and shelf. Rivals have fixed colours that avoid the system hues.

### 14.3 Typography (open licence)

| Role | Font | Licence | Use |
|---|---|---|---|
| UI text | **Inter** | OFL | Body, labels, buttons |
| Display | **Archivo** (Expanded and Condensed widths) | OFL | Headlines, venue titles, award names, the era title cards |
| Figures | **JetBrains Mono** | OFL | Money, specs, counters, all with tabular digits so rolling numbers do not jitter |

The fonts ship in the project as TTF with their licence files. An editor script builds the UI Toolkit FontAssets at generation time. Sizes: 13/15/18/24/32/56/96 pt at the reference resolution.

### 14.4 How things are drawn

**Devices (procedural 3D, URP).**
- A `DeviceMeshBuilder` builds the shell from a **superellipse profile** (corner radius and exponent) extruded with a rounded bevel of 4 to 8 segments, split into front frame, back cover and side band, each with its own material.
- The display is an inset quad under glass. Its texture is a small render texture of the **device's own UI**, drawn with Painter2D: a mono pixel grid with green backlight and ghosting in 1999, colour icons from 2002, app grids from 2007. Fidelity follows Display and Firmware tiers, so research visibly improves the screen.
- Keys, buttons, camera rings and antennas are generated primitives, instanced. Key legends use a signed-distance texture generated from the figures font.
- One `Solderline/DeviceLit` shader (HLSL as text): base colour, roughness, metalness, clearcoat, brushed anisotropy, a procedural pattern slot (stripes, dots, weave, fade) and an emissive backlight mask. Logo and model name are decals rendered from text.
- Lighting: three lights plus a **procedural studio cubemap** rendered at load (dark gradient, two soft rectangular softboxes). A CC0 HDRI is optional. A URP Volume (bloom, light vignette) is created from code.
- Feature demos are tweens and shader pulses: vibrate shake, sound rings, camera flash into bloom, hinged flip and slide, droplets from a generated normal map.
- Budget: under 20k triangles and 4 materials per device. The bench renders to a render texture shown in a VisualElement. Thumbnails are rendered once per design to cached 256 × 256 textures.

**The room.** Procedural boxes, planks and an instanced pegboard under the same light rig, rendered once per tier with a slow parallax drift; small live layers animate the conveyor, whiteboard and offer phone.

**UI (UI Toolkit, all from C#).**
- Cards: 12 px radius, 1 px hairlines, a generated soft-shadow 9-slice under raised cards, and a tiled blue-noise **grain** at 4% opacity. Modals get a pre-blurred snapshot of the room render texture (blurred in a render pass, not in UI Toolkit).
- Charts, gauges, rings, radar, venue silhouettes, dilemma vignettes, icons (24 px grid, 2 px round stroke) and portraits are Painter2D. Lines draw in as a growing partial path; areas fill at 18% alpha; the player's series is thicker, in their colour, with a glow from two wider low-alpha strokes.
- **Portraits:** a seeded vector face generator (head, 12 hair silhouettes, palettes, glasses), lit top-left. Particles (sparks, confetti, paper dust) are a C# list drawn with Painter2D, capped at 200.

### 14.5 Motion

| Motion | Duration | Easing | Notes |
|---|---|---|---|
| Hover lift | 120 ms | ease-out cubic | +2 px, shadow grows |
| Press | 80 ms down, 160 ms up | ease-out back | scale 0.97 |
| Instrument slide-in | 320 ms | ease-out quint | room dims 40% |
| Gauge fill | spring (stiffness 220, damping 22) | spring | overshoot allowed under 4% |
| Counter roll | 400 to 900 ms (scales with log of change) | ease-out expo | tabular figures |
| Chart draw-in | 700 ms | ease-in-out cubic | then points pop 30 ms apart |
| Card flip | 350 ms | ease-out back (1.4) | |
| Toast | 220 ms in, 4 s hold, 180 ms out | ease-out | stack of max 3 |

Tweens run on a small in-house tween scheduler driven by `schedule.Execute` and unscaled time. Reduce motion replaces all motion with 120 ms fades and turns off shake and parallax.

### 14.6 Sound

- **Synthesised in code** (AudioClip.Create from generated PCM): click (5 ms filtered noise), slider detents (pitch follows value, one tick per step), gauge warning (two soft sine beeps), coin roll (granular ticks rising in pitch with the counter), deal thump, stamp, boot chime (the player's 4 notes on an FM bell), crowd murmur (filtered noise with amplitude modulation).
- **Music:** a generative ambient pad per era (slow chords from a small synth in code), ducked under set pieces. A CC0 track list may replace it later.
- Mix: three buses (UI, set piece, music) with sliders in settings.

---

## 15. Vertical slice and milestones

### 15.1 The slice (build and polish first)

**Scope: Garage to Workshop, January 1999 to December 2001, handsets only.**

| System | In the slice |
|---|---|
| Bench | Body sliders, Material (3 tiers), Display size and tech (4), Processor, Memory, Battery and chemistry (2), Radio (3), Antenna, Input (2), Audio (2), Vibration, Finish (8 swatches, logo position); gauges, radar, X-ray, duplicate, 3 presets |
| Device art | Full DeviceLit shader, bar form factor, mono and 256-colour screen UI, first boot |
| Research | 8 tracks × 3 to 4 tiers, Lab board with effect previews, anti-specialisation, mastery 0 to 2 |
| Market | 3 segments, Brumm, Tidewell and Kestrel & Vane with one reaction each, market board |
| Rating | Full formula, 3 personas, breakdown with counterfactuals, focus group |
| Launch | Garage and ballroom venues, keynote, review reveal, launch-week ticker |
| Production and offers | Contract assembler, batches, restock, discontinue, defects; bulk order and liquidator with patience; 4 dilemmas |
| Company and shell | Founder plus 2 leads, home tiers 1 and 2 with tier-up; top bar, rail, ticker, versioned saves, settings, Pip's 10 steps, a 3-award Annual show |

**Exit test:** a 40-minute session from New game to the 2001 Annual show with no placeholder art, no console errors, every set piece skippable, 60 fps at 1080p, and the harness matching section 8.1's calibration and section 12.1's opening within ±20%.

### 15.2 Milestones (M0 to M3 build the slice)

| Milestone | Adds |
|---|---|
| M0 | Pure C# core (sim, rating, market, research) with xUnit tests and a headless 30-year harness that prints pacing curves. Scene-generation editor script. |
| M1 | Bench plus device rendering ("turntable test": the bar handset must look good in a screenshot before anything else is built). |
| M2 | The slice loop end to end with placeholder screens. |
| M3 | Slice polish: set pieces, motion, sound, Pip. **The slice exit test.** |
| M4 | Era 2: Flip and Slider, camera, music, Glossline, Mirrorfield and Halvard Labs, Studio Loft, own factory, offers: carrier exclusive and corporate fleet. To 2009. |
| M5 | Era 3: Touch slate and Tablet, firmware weight, heat binding, Lab Floor, 2nd research slot, loans and restructuring, market board drill-down. To 2014. |
| M6 | Era 4: Wrist, Buds, Fold, suppliers and shortages, automation rules, R&D building. To 2020. |
| M7 | Era 5: Glasses, sustainability term, IPO, acquisitions, fab megaproject, Campus tiers, Museum hall. To 2028. |
| M8 | Start-year choice, scenarios, free sandbox, local data-table modding notes, achievements, accessibility pass. |
| M9 | Android and iOS: touch input, safe areas, render-texture budgets, thumbnail cache limits. |

---

## 16. Risks and what to prototype

| Risk | Prototype or simulation that answers it |
|---|---|
| Procedural devices look cheap, and the look is the user's main ask | M1 turntable test: one bar handset with the full shader and light rig, judged in a screenshot before anything else is built. |
| UI Toolkit juice costs too much frame time, especially on mobile | A stress screen with 12 animated charts, 40 rolling counters and 200 particles, profiled on this PC and a low-end Android phone. |
| Economy pacing stalls or explodes over 30 years | Headless harness with greedy and random bots over 50 seeds: cash curve, tiers per year, rating distribution, rival share, per-axis growth against the fallback medians. |
| Ratings still feel random | Playtest: after each review, can the tester say why? If not, fix the breakdown sentences before the formula. |
| Market too easy or too hard | Harness sweep over U0, elasticity and the rating weight: first device sells out in 6 to 12 weeks, and a junk product sells under 10% of a good one. |
| Set-piece fatigue | Count skips in a local file; shorten any moment skipped more than half the time, and offer short versions after the third viewing. |
| Originality | Check every screen against the notes: no desktop-OS frame, no office diorama box, no shared names, taxonomies or text. |

