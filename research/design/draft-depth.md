# SOLDERLINE (working title for DeviceForge): design draft, systems-depth angle

Draft date: 2026-12-21. Angle: systems depth. Every few minutes the player makes a priced decision against a market that responds, and every number traces to its cause. Most of the words are in §5 to §10.

Sources: `research/ANALYSIS.md` (cited as ANALYSIS §n) and `research/notes/*.md`. All constants are first guesses kept in data tables (JSON in `StreamingAssets/rules/`), not in code. Numbers marked **[sim]** were checked with throwaway Python scripts that implement the bench model, rating, logit share and Bass awareness below. The M1 harness (§15) replaces them. The part taxonomy, rules, names, layouts and text are original; the reference games supplied only the shapes of their economies.

---

## 1. Fantasy, hook, title

**Fantasy.** You start at a garage bench in 2000 with a soldering iron, two engineers and $1.5M. You design the pocket devices of the next thirty years part by part, and you take on rivals who answer every launch you make.

**Hook.** Every device is a small physical puzzle (parts fight for board space, heat and battery). It enters a market that scores it against the shelf beside it, and the game always tells you exactly why it won or lost.

**Title.** *Solderline* (the bench is the solder line; the company is the line of products). Alternatives: *Benchmark Street*, *Shipped*. Trademark search required before any public use.

---

## 2. Pillars

| # | Pillar | Test a feature must pass |
|---|---|---|
| 1 | **The bench is a puzzle, not a form.** | Does this choice move at least two of cost, score, heat, power and space at once? |
| 2 | **Every number explains itself, for free.** | Can the player click it and see its formula terms with causes in plain words? |
| 3 | **The market answers back.** | Does a rival, a buyer segment or a counterparty respond to what the player did? |
| 4 | **Bets with visible stakes.** | Is the money committed before the outcome, with a forecast range shown? |
| 5 | **New eras bring new rules.** | Does an era change a constraint or a must-have, not just a number? |
| 6 | **Respect the player.** | No padding, presets over repetition, failure that teaches; offline, with no ads and no purchases. |

---

## 3. Time and pacing

### 3.1 Clock

| Speed | Real seconds per in-game week | One in-game year |
|---|---|---|
| Pause (Space) | 0 | n/a |
| 1× (key 1) | 12 s | 10.4 min |
| 2× (key 2), the default | 6 s | 5.2 min |
| 3× (key 3) | 2.5 s | 2.2 min |

The simulation ticks **weekly**; counters interpolate daily for display only. Auto-pause (each switchable) fires on offers, dilemmas, prototype ready, batch delivered, review reveal, year-end and the overdraft warning.

### 3.2 Campaign

- **Standard**: Jan 2000 to Dec 2032, 33 years and 1,716 weeks. Running time at a mostly-2× mix is 1,716 × 6 s ≈ 2.9 h. Paused decision time is about 25 min per in-game year, early years less and later years more, for 33 × 25 min ≈ 13.8 h. **Target total: 15 to 20 h.**
- **Short start**: Jan 2010 (Glass era already open, two categories), about 10 h.
- **Free play**: continues after 2032 using procedural "future tech" tiers built from the same formulas.
- **Target session**: 45 to 90 min, which is about 1.5 in-game years early (more paused decisions) and 2 to 3 years later, when 3× is used more. Save on quit and autosave weekly.

### 3.3 Feel at three points

| When | In-game | What the player is doing |
|---|---|---|
| **First 10 min** | Jan to Apr 2000 | Opens the garage and lays out the first handset on the bench (a guided starter layout with three choices left open). Sets the price with a live demand curve, starts one research tier, and watches the prototype bar. The first review reveal comes at about minute 9. |
| **First hour** | 2000 to mid-2001 | Two handsets on sale. A first restock, a first bulk offer haggled on the patience meter, and a first rival price cut aimed at you. Two tracks at tier 3, the move to the Workshop, a first dilemma. At the Expo you lose an award to a named rival for a visible reason. |
| **10th hour** | about 2016 to 2019 | Four categories, own factory lines, 8 to 12 leads, IPO pending. The question is "which shelf do I attack, with which bet". The Fast Follower is cloning your hit, a carrier wants an exclusive that would shrink your reach, the splash-seal must-have costs 15% of your cooling, and a fab is 40% funded. |

---

## 4. Device categories and eras

### 4.1 Eras

| Era | Years | New categories (unlock rule) | Must-haves introduced (per band; −0.4 rating each if missing) | Rule changes |
|---|---|---|---|---|
| **E1 Pocket** | 2000–2006 | Handset (start). Media Player (2002, or 50k handsets shipped, whichever comes later) | Mainstream: colour display (2003). Flagship: camera (2004) | Front face split into a keypad zone and a screen zone. Radio must touch an edge. Battery chemistry choice. |
| **E2 Glass** | 2007–2013 | Tablet (2010 and Platform tier 3) | All bands: touch layer (2009). Mainstream+: app platform tier ≥ 2 (2010). Flagship: screen-to-body ≥ 70% (2012) | The keypad zone goes; screen-to-body enters BUILD. Firmware becomes **Platform** (app count feeds FEATURES). T_ref falls 1 mm a year. |
| **E3 Sensor** | 2014–2019 | Watch (2015). Earbuds (2017, a two-part bench: buds plus case) | Mainstream+: biometric sensor (2015). Flagship: 2+ cameras (2017). All: splash seal (2018) | **Sealing** cuts cooling by 15%. Deep camera stacks add a bump (BUILD −) unless T grows. Suppliers, shortages, acquisitions and the IPO switch on. |
| **E4 Fold** | 2020–2025 | Foldable handset form factor (Fold track tier 1). Handheld console (2021) | Flagship: high-refresh display (2020). Mainstream+: next-gen radio Band-5 (2021) | Two-board foldables with a flex cable and hinge defects. Console **active fan**. Three regional markets. |
| **E5 Lens** | 2026–2032 | AR Glasses (2027, or Optics tier 4) | All: on-device AI co-processor (2027). Glasses: mass ≤ 80 g | **Mass caps**; a **repairability** term (screws or glue per part); face-heat cap H ≤ 0.8 C. |

Every unlocked category keeps three price bands (Value, Mainstream, Flagship). Must-haves are shown on the Market board a year before they bite, as "trend rising", so the player can see them coming. How the bench differs per category is in §5.7.

---

## 5. The bench (Handset, Era 1)

The bench has two linked views: the **Board**, a top-down Painter2D grid of the insides where parts are dragged into place, and the **Shell**, a 3D turntable of the outside. Five live **gauges** run along the bottom: Unit Cost, Score (axis stack), Heat versus Cooling, Power and Stamina, Space. Every edit updates every gauge within one frame (the pure C# rules allocate nothing in the hot path).

### 5.1 Axes

Each part adds score to one or two of five axes. The device score is **S = Σ part scores × Π displayed multipliers**. The axis shares make up the **profile** that segment fit compares against.

| Axis | Colour | Fed by |
|---|---|---|
| PERF | Amber `#FFB02E` | SoC, memory |
| SCREEN | Teal `#2EC4B6` | Display tech, size, density |
| STAMINA | Blue `#4C9BFF` | Battery hours (derived) |
| BUILD | Violet `#A47CFF` | Shell, thinness, mass, screen-to-body (E2+) |
| FEATURES | Lime `#9BD94C` | Radio, camera, audio, extras, firmware |

### 5.2 Chassis and the board grid

| Characteristic | E1 range (starting cap) | Research that extends it | Effect |
|---|---|---|---|
| Width W | 42 to 62 mm | Assembly: −2 mm min per tier | Board columns = floor((W − 6) / 8) |
| Height H | 95 to 140 mm | Assembly: +5 mm max per tier | Board rows = floor((H − 10 − keypadZone) / 8) |
| Thickness T | 16 to 26 mm (min falls 1.5 mm per Assembly tier) | Assembly | Battery depth = T − 5 mm; outer surface; BUILD thinness factor |

Example: a W 50 × H 115 handset with a full keypad (zone 40 mm) gives a 5 × 8 = **40-cell** board. With the compact keypad (Input tier 2, zone 28 mm) it gives 5 × 9 = 45.

### 5.3 Parts (tier 1 values; per-tier growth)

Cost growth uses the analysis shape: **c(t) = c1 × 1.45^(t−1)**. Score is **s = r × c**, where r is the part's score-to-cost ratio (2.0 by default, higher for efficient parts, below 1 for necessities). The lock is broken on purpose (ANALYSIS §6.2).

| Part | Footprint (cells) | Set on bench | E1 tiers / total | c1 (USD) | r → axis | Heat t1 (W) | Draw t1 (W) | Per tier beyond cost |
|---|---|---|---|---|---|---|---|---|
| **SoC** | 2×2, anywhere | Clock 60–100% of tier rating | 4 / 12 | 8 | 2.0 → PERF | 0.50 | 0.12 | heat ×1.25, draw ×1.15. Clock k: score ×k, heat ×k², draw ×k^1.5 |
| **Memory** | 1×2 | Capacity: 3 steps inside the tier (×1, ×1.5, ×2 cost) | 4 / 12 | 3 | 2.0 → 60% PERF / 40% FEAT | 0.05 | 0.02 | heat ×1.1 |
| **Radio** | 2×2, must touch top or bottom edge | — | 3 / 10 (Band-1 to Band-10) | 10 | 2.0 → 30% PERF / 70% FEAT | 0.30 | 0.10 | cost ×1.5, heat ×1.15 |
| **Display tech** | front face | Diagonal 1.4" to cap | 3 / 10 | 3 + 0.55 per cm² | 1.8 → SCREEN | 0.006 per cm² | 0.008 per cm² | quality ×1.5 per tier, $/cm² ×1.35 |
| **Display density** | — | — | 3 / 8 | +0.15 per cm² | 2.2 → SCREEN | — | +5% per tier | — |
| **Camera** | 2×2, top third, back | Resolution step inside the tier | 0 at start, 2 in E1 / 12 | 9 | 2.0 → FEAT | 0.10 | 0.03 | — |
| **Audio** | 1×2, must touch any edge | — | 4 | 2 | 2.0 → FEAT | — | 0.01 | — |
| **Battery chemistry** | fills the **largest free rectangle** | none (derived) | 2 / 10 | 1.10 per Wh | STAMINA (derived) | — | — | density ×1.18, $/Wh ×0.95 |
| **Shell material** | outer surface | Colour, finish (cosmetic) | 2 / 8 | 0.035 per cm² | 2.0 → BUILD | dissipation factor 0.8 (ABS) to 1.3 (metal) | — | — |
| **Thermal layer** | sheet, 0 cells | — | 1 / 7 | 0, 1.5, 3, … | **0.6** → BUILD (a necessity) | cooling +0.25 W per tier | — | — |
| **Input** | front zone | Full keypad / compact keypad / slider | 2 / 4 (E2: touch layer) | 3 | 1.0 → FEAT | — | — | keypad zone 40, 28 or 20 mm |
| **Extras** | 1 cell each, placement rule | Toggles: vibration, IR port (edge), card slot (edge, 1×2), FM tuner (0 cells), torch LED (top) | unlocked by the Features track | 1 to 4 | **3.0** → FEAT (efficient) | 0 to 0.05 | 0 to 0.02 | — |
| **Firmware** | none | — | 3 / 12 (E2: Platform) | 0 per unit (research only) | FEAT +4 per tier, and multiplier ×(1 + 0.02 t) on S | — | — | — |

The **process node** (Silicon Process track) is the efficient lever: each tier multiplies SoC heat and draw by 0.80 at the same cost. It is how a player gets out of a heat wall without a bigger body.

### 5.4 Derived quantities (all shown on the gauges, each with a "why" popover)

- **Battery Wh** = cells_battery × 0.64 cm² × (T − 5 mm)/10 × density. Density: NiMH 0.15, Li-ion 0.25 Wh/cm³ (tier 2), and ×1.18 per tier after that.
- **Draw** W = 0.03 base + Σ part draw (the display's draw is its area × its per-cm² rate).
- **Stamina hours** = Wh / Draw. **STAMINA score = 4 × hours.**
- **Heat** H = Σ part heat (+0.15 W for each hot-spot pair, see the fit rules).
- **Cooling** C = 0.010 W/cm² × outer surface × shell factor + thermal layer bonus. A 50 × 115 × 18 ABS body gives 174 cm² × 0.010 × 0.8 = 1.40 W.
- **Mass** g = shell (cm² × density) + parts + 18 g/Wh (NiMH) or 7 g/Wh (Li-ion). BUILD loses 1% for every 5 g above the band's comfort mass (Value 140 g, Mainstream 120 g, Flagship 110 g in 2000, all falling 2 g a year).
- **BUILD** = shell score × (1 + 0.04 × (T_ref − T)), with T_ref = 20 mm in 2000.
- **Unit cost** = Σ parts + Wh × $/Wh + shell + assembly ($3 + $0.60 per placed part) + contract markup (12%), × learning curve per part, `max(0.6, 1 − 0.08 × years since that tier first shipped anywhere)`.

**Bench check: the guided starter "Pip 1" [sim]** (W 50, H 115, T 18, full keypad; SoC t1 at 90%, memory t1, Band-1 radio, 1.9" mono display, audio, vibration, IR, NiMH, ABS, firmware t1):

| Quantity | Value |
|---|---|
| Board | 5 × 8 = 40 cells. Parts take 14; the battery rectangle takes 25 (1 dead cell) |
| Battery | 25 × 0.64 × 1.3 × 0.15 = 3.1 Wh |
| Draw and stamina | 0.36 W, so 8.6 h, STAMINA 34 |
| Heat and cooling | 0.84 W against 1.40 W: margin 66%, so the ×1.03 bonus applies |
| Unit cost | $57.8 in parts, shell and assembly, ×1.12 contract markup = **$64.7** |
| Score | **S ≈ 135**. Profile P19 / S16 / St27 / B10 / F28 |
| Fit | TVD 0.06 against the Mainstream ideal, so F = +1.05 |

The starter fits its band well on purpose. Its weaknesses are Q and V (§8.2), which the player can raise through research and pricing.

### 5.5 Physical-fit rules (hard = cannot ship; soft = a penalty with a reason)

| # | Rule | Type | Consequence |
|---|---|---|---|
| 1 | Parts may not overlap and must sit inside the board | hard | red outline |
| 2 | The radio touches the top or bottom edge | hard | "No signal path" |
| 3 | The camera sits in the top third of rows | hard | "Lens would sit under your thumb" |
| 4 | Audio, IR and the card slot touch an edge | hard | — |
| 5 | Screen width ≤ W − 2 × bezel (bezel 4 mm at E1, −0.5 mm per Display Density tier); screen height ≤ H − keypad zone − 14 mm | hard | The screen gauge shows the largest diagonal that fits |
| 6 | The battery is a single rectangle of at least 6 cells | hard | "No room for a battery" |
| 7 | **H > C**: throttling. PERF score × (C/H)^1.5, plus rating context −0.25 (−0.5 if H > 1.2 C) | soft | The heat gauge turns orange |
| 8 | **H > 1.4 C**: fails certification | hard | — |
| 9 | **Hot spot**: the SoC orthogonally adjacent to the radio or the battery adds +0.15 W, and battery adjacency costs STAMINA −5% | soft | Red glow on the shared edge |
| 10 | **Cooling margin** ≥ 25% (C ≥ 1.25 H) gives a ×1.03 "cool and quiet" multiplier on S | bonus | Green tick |
| 11 | **Dead space**: free cells outside the battery rectangle count as waste, shown hatched | info | Teaches packing |

The puzzle in one line: every cell a part takes is a cell the battery loses, so a camera costs STAMINA as well as dollars, and where it sits decides the battery's shape. Thickness buys battery and cooling at the price of BUILD and mass. **Auto-arrange** (key A) is a deterministic greedy packer: good, not optimal. The target is that a careful player beats it by 2 to 5 cells on a 45-cell board; the "Packer" trait improves it.

### 5.6 Presets, duplicate and variants

- **Duplicate** (Ctrl+D) copies any design, including a torn-down rival layout (capped at your tiers). **Presets** are per category; "last shipped" is always slot 1.
- **Derive variant** (Lite / Pro) keeps the chassis, so tooling costs 40%. The board shows ghost outlines and green or red deltas on every gauge.
- **Compare** (key C) puts any design, including rival products on sale, in a second gauge column.
- **Upgrade to current** (key U) bumps every part to its best researched tier and reports what broke (heat, fit) instead of fixing it silently.

### 5.7 How other categories differ on the bench

| Category | Cell size | Changes |
|---|---|---|
| Media Player | 8 mm | Storage is a big part (2×3) on the Storage track. A thumb-ring input zone takes 30 mm. Cooling is rarely binding: the puzzle is storage against battery. |
| Tablet | 12 mm | The board is mostly battery. Mass is the binding limit (comfort 650 g). The display is the main cost. |
| Watch | 4 mm, round or square mask | Board corners on a round mask are unusable. Battery "days" = hours / 24. The strap is a BUILD part with no cells. Skin-contact heat cap H ≤ 0.9 C. |
| Earbuds | 3 mm × 2 boards | The buds are mirrored (one placement, two copies). The case board's battery adds full recharges: total stamina = bud hours × (1 + case charges). Fit score replaces SCREEN. |
| Console | 10 mm | Active fan part (4 cells, +60% cooling, +0.3 W draw, noise lowers BUILD). Grip zones on the left and right are unusable for tall parts. |
| Foldable | 8 mm × 2 boards | Flex cable (2 cells on each side, must line up). Hinge tier sets base defects and crease. Two displays. |
| AR Glasses | 3 mm × 2 temple boards | Mass cap 80 g. Optics part (bridge, no cells). H ≤ 0.8 C. Battery split across the temples must balance (±10%, or a BUILD penalty). |

---

## 6. Research

### 6.1 Tracks

Research raises **caps** and unlocks **tiers**. The bench sets exact values inside the cap (ANALYSIS §6.2, "chunky research, fine design").

| Track | Kind | Tiers (E1 available / total) | K (cash constant) | Feeds |
|---|---|---|---|---|
| Silicon | core | 4 / 12 | 1,500 | SoC tiers |
| Silicon Process | core, efficient | 2 / 10 | 1,500 | SoC heat and draw ×0.80 per tier |
| Memory and Storage | core | 4 / 12 | 1,200 | Memory, storage |
| Radio | core | 3 / 10 | 1,500 | Band tiers |
| Display Tech | core | 3 / 10 | 2,500 | Panel tech, max diagonal |
| Display Density | minor | 3 / 8 | 2,500 | ppi, bezel |
| Imaging | core | 2 / 12 | 2,500 | Camera, later optics |
| Cells | core | 2 / 10 | 1,200 | Battery density |
| Materials | minor | 2 / 8 | 1,200 | Shells, mass |
| Thermal | minor | 1 / 7 | 1,200 | Spreaders, fan, sealing (E3) |
| Assembly | minor | 3 / 10 | 1,200 | Thinness, W/H caps, **miniaturise one part family per tier (player picks)** |
| Features | minor | 3 / 10 | 1,200 | Extras, biometrics, seal |
| Firmware / Platform | core, no unit cost | 3 / 12 | 3,000 | FEAT and the S multiplier; app count in E2+ |
| Manufacturing | minor | 2 / 10 | 1,200 | Unit cost −3% per tier, defects −10% per tier |
| Category tracks (Hinge, Optics, Audio Fit, Wrist) | late | — / 6 to 8 each | 3,000 | Category-specific parts |

In total there are **about 190 purchasable tiers** (about 150 base, 40 category), against about 3,000 micro-steps in the reference games. Assembly's "miniaturise" pick is a lasting decision: each tier shrinks one chosen family by a cell (SoC 2×2 to 2×1, or camera 2×2 to 1×2).

### 6.2 Cost formulas

- **RP per tier**: rp(2) = 40, rp(3) = 60, rp(L) = 60 + drp × (L − 3) for L ≥ 4, with drp = 40 (core) or 25 (minor). The last tier of a track adds a further +drp, which makes the final step 2 × drp, and grants a visible reward (a new form factor, category or a trophy part).
- **Cash per tier**: cash(L) = K × rp(L)^1.5.

| Tier L | 2 | 3 | 4 | 6 | 8 | 10 | 12 (capstone) |
|---|---|---|---|---|---|---|---|
| RP (core) | 40 | 60 | 100 | 180 | 260 | 340 | 460 |
| Cash at K = 1,200 | $0.30M | $0.56M | $1.20M | $2.90M | $5.03M | $7.52M | $11.8M |
| Cash at K = 1,500 | $0.38M | $0.70M | $1.50M | $3.62M | $6.29M | $9.40M | $14.8M |
| Cash at K = 2,500 | $0.63M | $1.16M | $2.50M | $6.04M | $10.5M | $15.7M | $24.7M |

- **Bays**: one per facility tier (1 to 5). Cash is paid at start and RP accrues weekly. Cancelling refunds 50% of the cash and keeps the RP earned.

### 6.3 RP generation

**RP/week = Σ_engineers (1.5 + 0.5 × skill) × morale × (1 + 0.10 × LabLevel) × trait modifiers.**

- Start: two engineers at skill 4 give 3.5 + 3.5 = **7 RP/week**, so tier 2 (40 RP) takes 6 weeks, about 35 s at 2×.
- Mid game (2012): 12 engineers at skill 7 with LabLevel 5 give 12 × 5 × 1.5 = **90 RP/week**, so a tier 8 (260 RP) takes about 3 weeks.
- Late game (2025): 40 engineers at skill 8 with LabLevel 10 give 40 × 5.5 × 2.0 = **440 RP/week**. At this point RP is no longer the limit and cash is, which is the intended crossover (ANALYSIS §4.9).
- RP is pooled and split by bay priority (High 50%, Normal 30%, Low 20%, renormalised).

### 6.4 Gating variety (four kinds, each shown with a progress bar on the tier card)

| Gate | Rule | Example |
|---|---|---|
| Date | Tier year ≤ current year | Imaging tier 3 from 2003 |
| **Mastery (shipped units)** | Units shipped of devices using tier L−1 of this track ≥ 20,000 × 1.6^(L−4), for L ≥ 4 (tiers 2 and 3 have no mastery gate) | Silicon tier 5 needs 32k units shipped with Silicon tier 4 |
| Staff | Needs a lead with a named speciality, or ≥ N engineers | Platform tier 4 needs 8 engineers; Hinge needs a lead with "Mechanisms" |
| Market | Category or segment milestones | Tablet track tier 1 needs Platform tier 3 and 250k handsets lifetime |

**Track mastery** (levels 0 to 5, at shipped-unit thresholds of 20k, 80k, 250k, 750k and 2M) also lowers that family's unit cost by 2% per level and its defects by 15% per level.

**Teardown shortcut**: if a rival has shipped a tier you lack, a teardown (50 × its retail price) cuts that tier's RP by 30% and reveals the rival's board: cash traded for catching up. **Spin-off**: a completed tier has an 8% seeded chance of a 20% RP credit on a named related track.

### 6.5 Anti-specialisation

**Surcharge on cash and RP = 1 + 1.0 × max(0, share_track − 1/N_open)**: share_track is the track's share of research cash over 52 weeks, and N_open counts tracks with an open tier. Each tier card shows it ("+18% focus surcharge: 41% of this year's research went to Silicon"). The counterweight is the **newcomer bonus**: a first device in a new category gets +0.5 Innovation, falling 0.1 a year after the unlock.

---

## 7. Market

### 7.1 Segments and demand D_seg(t)

Each category has three price segments. **D_seg(t)** is the number of potential buyers per week:

**D_seg(t) = D0_cat × Adopt_cat(y) × Mix_seg(y) × Season(w) × Shock(t)**

- **Adopt_cat(y)** = [1 + (G − 1) / (1 + e^(−k (y − y_mid)))] normalised to 1 at the unlock year: a logistic adoption curve. After saturation, replacement demand holds it flat.
- **Mix_seg(y)** is interpolated linearly between keyframes.
- **Season(w)**: weeks 40 to 50 (holiday) ×1.35, weeks 1 to 8 ×0.85, otherwise ×1.0.
- **Shock(t)**: event multipliers (recession ×0.85 for 26 weeks, a hit-app boom ×1.15), always shown on the Market board.

| Category | Unlock | D0 (buyers/week) | G | k | y_mid | Mix V/M/F at unlock → later |
|---|---|---|---|---|---|---|
| Handset | 2000 | 36,000 | 6.0 | 0.45 | 2008 | 45/40/15 → 35/40/25 (2012) |
| Media Player | 2002 | 12,000 | 3.0 | 0.6 | 2006 | 30/50/20; **declines** ×0.75 a year after 2011 (absorbed by handsets) |
| Tablet | 2010 | 20,000 | 3.5 | 0.7 | 2013 | 30/45/25 |
| Watch | 2015 | 15,000 | 3.0 | 0.6 | 2019 | 35/40/25 |
| Earbuds | 2017 | 25,000 | 3.0 | 0.8 | 2020 | 50/35/15 |
| Console | 2021 | 8,000 | 1.8 | 0.5 | 2024 | 20/50/30 |
| AR Glasses | 2027 | 3,000 | 8.0 | 0.6 | 2032 | 10/40/50 |

### 7.2 Price bands (nominal USD, inflated 2% a year; refs used by elasticity)

| Category (unlock year) | Value | Mainstream | Flagship | Ref V / M / F |
|---|---|---|---|---|
| Handset 2000 | ≤ $99 | $100–249 | ≥ $250 | $69 / $159 / $349 |
| Handset 2013 (after the Glass shift) | ≤ $199 | $200–499 | ≥ $500 | $149 / $329 / $649 |
| Tablet 2010 | ≤ $249 | $250–549 | ≥ $550 | $179 / $399 / $749 |
| Watch 2015 | ≤ $149 | $150–349 | ≥ $350 | $99 / $249 / $499 |

The band is set by price. A product is listed in its own band and, with a −1.2 utility handicap, in each adjacent band (spillover).

### 7.3 Utility and share (single place for awareness)

For product i in segment s:

**U_i = 0.9 × (R_eff,i − 5.5) − e_s × ln(P_i / Ref_s) + 1.0 × Loyalty_brand,s + Fresh(age_i) + Bundle_i**

**share_i = A_i × e^(U_i) / (e^(U0_s) + Σ_j A_j × e^(U_j))**

**units_i = min(stock_i, D_s × share_i)**

| Constant | Value | Meaning |
|---|---|---|
| e_s elasticity | Value 2.5, Mainstream 1.5, Flagship 0.8 | Price sensitivity |
| U0_s outside option | ln 2 for mature categories (the Handset starts mature in 2000, because basic phones already sell); ln 5 for the first 2 years of a category unlocked later | "No purchase" is worth two median products; new categories leave demand untapped |
| Fresh(age) | −1.0 × clamp((age − 13)/52, 0, 1) | Buyers prefer new models after one quarter |
| R_eff (Standing) | R_launch − 1.5 × log2(E_s(now) / E_s(launch)) | The launch rating ages as the bar rises. Shown as "Standing 6.1 (launched 7.4)" |
| Loyalty | 0 to 0.5 per brand per segment | +0.02 × (R − 6.5) per launch; decays 5% a year |
| Bundle | 0 to +0.2 | Rival "special edition" response, or a player promo |
| Channel cut | 25% of retail | Own stores (E3) cut this to 10% on their share of sales |

Awareness appears **only** as A_i inside the share (a consideration set), which removes the double count in ANALYSIS §10.4.5.

### 7.4 Awareness (Bass-style, per product)

**A(t+1) = A + (p + q × A)(1 − A) − δ × A**, with A0 = 0.5 × BrandAwareness_s (0.03 for a new company).

- **p** = p_launch (first 4 weeks only) + p_mkt + 0.005.
  - p_launch by launch event: none 0, press day 0.02 ($25k), expo booth 0.04 ($150k, available from the Workshop tier), keynote 0.07 ($1.2M, Studio), arena 0.10 ($8M, Campus).
  - **p_mkt = 0.04 × (1 − e^(−M / (0.30 × D_s)))**, where M is weekly spend. Saturation is visible: the marketing slider shows a curve and a "next $10k buys +0.3% reach" readout.
- **q = 0.02 × max(0, R_eff − 4)**: word of mouth. It is 0.07 at R 7.5 and 0.10 at R 9. A stock-out cuts q by 30% for 4 weeks.
- **δ = 0.015** when the product is more than 26 weeks old, halved while M > 0 (shelf presence fades).
- BrandAwareness_s moves 2% a week toward the max A of the company's products in s, and +0.05 for an Expo award.

**[sim]** Mainstream handset, D = 14.4k buyers a week, 2000 rivals as in §12, 10k batches with a reorder rule. Pip 1 at R 6.0 and $149 peaks at about 3.3k units a week in the holiday and sells 98k units in its first 44 weeks on sale. R 7.5 at $159 peaks at about 8.5k a week. R 3.0 peaks at about 210 a week (junk barely sells). Tuning target: a median product peaks at weeks 12 to 30 and falls below 25% of peak by weeks 70 to 90. With static rivals the script's tail stays too long even with Fresh at −1.0, so recheck it with live rivals in the harness.

### 7.5 Expectation E_s(t)

**E_s(t)** = median S of products launched in segment s over the last 52 weeks (player and rivals). The fallback when fewer than 3 products exist is the world schedule E0_s × 1.22^(y − y0). Handset E0 in 2000, in S units: Value 95, Mainstream 155, Flagship 270. E and the median value ratio (S/P) are drawn as two lines on the Market board. These are the "moving bar".

### 7.6 Rivals

Slice: 4 rivals. Full game: 7, with entrants at 2007, 2014 and 2021, and exits by bankruptcy or acquisition. All names are fictional (trademark search needed).

| Rival | Personality | Bands (weight V/M/F) | Ambition (S/E) | Markup on cost | Cadence (weeks ±20%) | Tech lag (years) | Reaction |
|---|---|---|---|---|---|---|---|
| **Kobbel** | Budget brawler | 0.7 / 0.3 / 0 | 0.85 | ×1.35 | 20 | 1.5 | Price cut 12% on share loss; starts a **price war** if undercut by >15% in Value (matches −3% for 12 weeks while cash > 8 weeks of burn) |
| **Vantine Atelier** | Premium design house | 0 / 0.3 / 0.7 | 1.15, BUILD-heavy | ×2.2 | 52 | 0.5 | Never cuts price. Answers with a special edition (Bundle +0.2) |
| **Echoline** | Fast follower | 0.3 / 0.5 / 0.2 | 0.95 | ×1.6 | 26, plus an answer trigger | 0.8 | **Clones** your best-selling profile within 12 to 16 weeks at 0.9 × your price |
| **Ostrel Labs** | Silicon innovator | 0 / 0.5 / 0.5 | 1.10, PERF-heavy | ×1.8 | 39 | 0 (sometimes −0.3: first-ever tiers) | Rushes the next release by up to 8 weeks when beaten. Ships hot (margin 0 to 10%) |

Later entrants use the same columns: *Corvane* (2007, incumbent with high starting loyalty), *Pellucid* (2014, ecosystem bundler) and *Zhurav* (2021, volume giant at ×1.25 markup on a 16-week cadence).

**How a rival builds a product (deterministic, seeded):**

1. **Band**: weight × opportunity, with opportunity = D_b × (1 − leader share in b) / (1 + own products in b).
2. **Tech**: on each track, the world frontier at (now − lag).
3. **Design**: the player's bench model and fit rules, run by a greedy designer toward the band's ideal profile at S_target = E_b × ambition × N(1, 0.06). Rival products are real boards that can be torn down.
4. **Price**: P = clamp(cost × markup, band), lowered toward the personality's value floor (Kobbel x 1.1, Echoline 1.0, others 0.85) but never below cost × 1.15.
5. **Marketing**: launch tier and spend from personality, scaled by cash.

**Reactions** (checked weekly, with an 8-week cooldown per rival):

- **Share loss**: a product's units below 60% of its forecast for 4 straight weeks leads to a price cut (sizes in the table).
- **Answer launch**: you launch in band b with R ≥ (the rival's best live R in b) + 1.0, and the rival has the trait. It pulls its next release forward by min(8, remaining/2) weeks and raises ambition by +0.1.
- Each reaction posts a **News ticker** item that names the cause ("Kobbel cuts the K3 by 12% after losing a third of its Value share to your Pip 2").
- **Rival finance**: revenue from the same share model and costs from the same formulas. Bankrupt after 26 weeks below zero. Acquisition target from E3 (§11).

### 7.7 Product lifecycle

Draft → Prototyping (3 weeks + 1 per new-to-you part, −1 with the Designer) → Ready (hype builds if announced) → On sale → Clearance → Discontinued. On sale, the player can restock, reprice (a cut of more than 20% within 8 weeks costs loyalty −0.03), market, discontinue or derive a successor. There is no shelf life; discontinuing is suggested below 5% of peak for 6 weeks.

---

## 8. Rating and reviews

### 8.1 Formula

**R = clamp(5.5 + Q + V + F + I + C + Hy, 1.0, 10.0)**, displayed to one decimal.

| Term | Range | Formula | Plain-language cause shown |
|---|---|---|---|
| **Q** Quality versus the bar | −2 to +2.5 | 1.5 × log2(S / E_s) | "Score 118 vs Mainstream bar 100: +0.36" |
| **V** Value versus the shelf | −2 to +2 | 2 × tanh(1.5 × (x − 1)), x = (S/P) / median(S/P)_s,52w | "18% more score per dollar than the band median" |
| **F** Segment fit | −1.5 to +1.5 | clamp(1.5 − 7.5 × TVD(profile, ideal_s), −1.5, 1.5) − 0.4 × missing must-haves | "Too little STAMINA for Mainstream (19% vs ideal 26%)" |
| **I** Innovation | 0 to +1 | +0.5 first-ever tier in the market; +0.25 first use of a new tier in this line; +0.25 new form factor; + newcomer bonus; cap +1 | "First Band-3 radio on sale" |
| **C** Context | −2 to +0.5 | cooldown −0.75 × max(0, 1 − weeks since last same-band release in category / 26); expectation −0.25 × max(0, avg of last 3 ratings in line − 7); obsolete part −0.25 each (tier ≥ 4 years old with 2+ newer tiers on sale); throttling −0.25 or −0.5; defect reputation −0.3 if the last product's defect rate > 6%; brand loyalty + up to 0.5 | each sub-term on its own row |
| **Hy** Hype check | −0.5 to 0 | −0.25 × max(0, hype − R_pre − 1) | "Announced as a revolution; it isn't" |

TVD is the total-variation distance, 0.5 × Σ|p_a − q_a| over the five axes. Ideal profiles (P/S/St/B/F) in 2000: Value 12/14/30/14/30; Mainstream 16/18/26/14/26; Flagship 20/22/18/20/20. They drift with **trends** that the Market board shows a year ahead (for example "SCREEN +4 points by 2008").

### 8.2 Calibration **[sim]**

| Case | Result | Target |
|---|---|---|
| Rival population: S/E lognormal σ 0.22, price lognormal σ 0.18 tied to S^0.6, TVD around 0.2 | p10 4.2, **p50 5.5**, p90 6.9, p99 8.1 | Median about 5.5 ✓ |
| Junk: S/E 0.6, priced 20% above ref, TVD 0.35 | **2.0** | < 3 ✓ |
| Excellent player device: S/E 1.45, at ref, TVD 0.08, first-ever part | **8.9** | 8.5+ reachable ✓ |
| Pip 1 from the bench model (§5.4): S 135 against E 155, $149, TVD 0.06 | **6.0** (Q −0.30, V −0.21, F +1.05) | "Decent start" ✓ |

The **Expo "hit" line is 8.0** (not 8.5): with rivals at p99 8.1, a player who designs well should clear it about once every 2 or 3 launches. To verify in the harness: the median rival lands at 5.5 ± 0.3 in every era, the top 10% of player launches (greedy-bot player) reach 8.5 or more, and no device with S/E ≥ 1 and x ≥ 1 rates below 5.

### 8.3 The free breakdown

The Reviews screen draws R as a **waterfall** from 5.5, one bar per term, with sub-terms and the cause line on hover. Below it are the top 3 **counterfactuals**, found by re-running the pure rating function and ranked by Δrating per dollar of unit cost ("At $129: 6.2 (+0.3)", "With a camera: +0.4"), and a **shelf view**: the band's S-against-P scatter with named rival dots and the median value line.

### 8.4 Reviewer personas

The headline R is the mean of four personas. The weights are chosen so that the mean of each term's weights is 1.0, which makes the mean equal to R exactly (before the 1 to 10 clamp; if an outlet clamps, the headline is computed from the unclamped mean).

| Outlet (fictional) | Voice | Q | V | F | I | C |
|---|---|---|---|---|---|---|
| **The Benchmark** | Spec sheets and charts | 1.4 | 0.6 | 0.8 | 1.0 | 1.0 |
| **Pocket Money** | Value columnist | 0.7 | 1.6 | 0.8 | 0.6 | 1.0 |
| **Field Notes** | A week of daily use | 0.9 | 0.9 | 1.6 | 0.4 | 1.2 |
| **Signal** | Industry and trends | 1.0 | 0.9 | 0.8 | 2.0 | 0.8 |

Each review has 3 lines: a headline from the persona's largest weighted positive term, a "but" from its largest negative, and a closer by score bucket. Templates carry numbers and **named rival products** ("12% more screen than the Kobbel K3 for $20 less"). About 500 original lines at v1; a test checks that no template contradicts its term's sign.

### 8.5 Pre-launch estimate

The **Focus group** shows R_est ± w, centred on the true R (at today's E and median value) plus seeded noise N(0, w/3). Width by spend: free ±1.5, $20k ±1.0, $60k ±0.6, $150k ±0.3. It warns of rival launches due before yours ("Echoline due in about 5 weeks: the bar may move").

---

## 9. Production and supply

| Aspect | Rule |
|---|---|
| **Tooling** | One-off per design: $15k + $2k per distinct part (Pip 1, with 10 parts, costs $35k; Lite/Pro variants pay 40%). |
| **Batch** | Minimum 2,000 units. Cost = units × unit cost × max(0.80, (units/10,000)^−0.06). **30% paid on order, 70% on delivery.** |
| **Lead time** | Contract manufacturer: 4 weeks + 1 week per 10k units over weekly capacity (15k a week). Rush: +15% cost, −50% lead. |
| **Restock** | Always allowed at current unit cost (including learning-curve savings). There is an optional **auto-restock rule** (unlocked with the Ops lead): "reorder N when stock < X weeks". |
| **Holding** | 0.5% of stock value per week, shown as "Warehouse". |
| **Own factory** | Workshop tier, $1.5M. Each line builds one product, 8k units a week (+15% per line level). No 12% markup; unit cost −4% per factory level (max 10, $400k × 1.35^n); lead 3 weeks falling to 1; changeover 1 week. |
| **Defects** | d = 3% × 1.25^(parts at a tier you have never shipped) × (1 − 0.15 × avg track mastery) × (1 − 0.10 × Manufacturing tier) × (1.5 if throttling). Returns arrive over 8 weeks at unit cost + $5 each. Above 6%, the **Defect story** dilemma fires. |
| **Suppliers (E3+)** | 2 to 3 per part family: price index 0.9 to 1.15, lead +0 to +2 weeks, defects ×0.8 to ×1.3, weekly capacity. A **shortage** cuts one supplier by 50 to 90% for 8 to 26 weeks: redesign, pay spot (×1.4) or ration. Chosen per part card (default: cheapest with capacity). |

The order dialog shows the batch bet as a **forecast fan** (10/50/90% units over 26 weeks, from the share model and the focus-group range) with the break-even line, so "is 20k too many?" can be read off the chart.

---

## 10. Offers and events

### 10.1 Generation

Each week every offer type checks its **trigger predicate** against the simulation state, and each true predicate adds weight w = base × strength. One offer spawns when **seededRand < min(0.35, Σw)**, if at least 5 weeks have passed since the last offer (3 weeks after 2010) and fewer than 3 are open. Every offer card has an **"Why you're getting this"** line that quotes its trigger ("Your Pip 2 sold 4,100 units last week, top 2 in Mainstream").

### 10.2 Offer types

| Offer | Trigger predicate | Base weight | Terms (opening) | Deadline | Consequences |
|---|---|---|---|---|---|
| **Retail bulk order** | Age 2 to 30 weeks, R_eff ≥ 6, ≥ 1,000 units a week | 0.10 | N = 4 to 10 × weekly units; price P × 0.75 × (0.85 to 0.95) | Deliver in 3 to 6 weeks | Cash, A +0.03. A late delivery costs 20% and relationship −2 |
| **Carrier exclusive** | R ≥ 7.5, top 3 in band | 0.06 | Up front: 0.15 × forecast 26-week revenue | 2 weeks | Product D ×0.70 for 26 weeks; A +0.15; loyalty +0.05. Both forecasts shown |
| **Liquidator** | Stock ≥ 12 weeks of sales, or discontinued with stock | 0.08 | All stock at unit cost × (0.35 to 0.70) | 2 weeks | Cash now. If > 20k units: brand −0.02 in that band ("dumped stock") |
| **White-label OEM** | A design with S ≥ E_Value; spare capacity | 0.04 | N a week for 26 weeks at cost × 1.20 to 1.35 | 3 weeks | Uses capacity, no awareness. The clone competes in Value (cannibalisation shown) |
| **Licensing request** | You lead a rival by ≥ 1 tier on a track | 0.05 | 0.4 × the tier's cash × (1 + years ahead), or a per-unit royalty | 4 weeks | The rival gains the tier; your Innovation bonus for it ends; relationship +1 |
| **Supplier price lock (E3+)** | ≥ 50k units of a part family in the last 26 weeks | 0.05 | −10 to −15% on that family for 52 weeks; minimum commitment of N units | 3 weeks | Shortfall penalty 20% × missing × unit cost |
| **Press early look** | A pre-launch product with R_est ≥ 7 | 0.05 | p_launch +0.03 | Before launch | The outlet's persona gets weight ×1.2; rivals see your R 2 weeks early (answer-launch risk) |
| **Bridge investor** | Cash < 8 weeks of burn | 0.30 | 26 weeks of burn for 8 to 20% equity | 4 weeks | Board target: profit within 4 quarters, or a forced cut |
| **Buyout / line sale (E3+)** | A rival with cash > 2 × your line's yearly revenue and that line's share falling | 0.03 | 2.5 × yearly revenue of that line × health | 4 weeks | Sell the category line (tracks kept, products gone) |
| **Poach** | A lead with skill ≥ 8 and morale < 1.0 | 0.04 | A rival offers your lead a raise | 2 weeks | Match the salary, give equity, or let them go (the rival's tech lag shrinks by 0.3 years) |

### 10.3 Negotiation with a patience meter

The counterparty has a hidden **reservation** price Res. Its opening is O = Res × (1 − g), where g by temperament is: Tight 0.05 to 0.10, Fair 0.10 to 0.18, Generous 0.18 to 0.25 (the temperament is shown). **Patience** starts at 100 (+20 with a "Negotiator" lead).

The player sets an ask A with a slider (bounded at O × 1.5) and presses Counter:

- **A ≤ Res** leads to acceptance at A.
- **A > Res** leads to Patience −= 20 + 200 × (A/Res − 1). The counterparty replies with C_k = Res − (Res − O) × 0.5^k, where k is the round. Its tone gives a band: "Well above what we can do" if A/Res > 1.15, "We're close" if < 1.05, otherwise neutral.
- Patience ≤ 0 means they **walk**: the offer is gone and relationship −1.
- Relationship (−3 to +3 per counterparty) shifts future g by ±0.03 per point and future frequency by ±15% per point. After 3 walks there are no offers from that counterparty for 52 weeks.

Worked example: O = $900k, Res = $1.0M (Fair). An ask of $1.10M costs 40 patience and draws a counter of $950k with the tone "We're close". A second ask of $1.0M is accepted. A second ask of $1.04M instead costs 28 more patience and draws $975k. A greedy first ask of $1.30M costs 80 patience and leaves one more try. The skill is reading the tone and stepping down.

Late game (Campus tier) unlocks **auto-negotiate rules**: "accept if ≥ X% of list", "counter once at +Y%", "decline all liquidators". The rules use the same mechanics, so they are not free money.

### 10.4 Dilemma events

There is at most 1 dilemma every 8 weeks (expected about 1 every 12), and none in the first 20 weeks apart from the scripted tutorial one. Every option shows its cost and, where there is a probability, the probability.

| Dilemma | Trigger | Options (costs and odds shown) |
|---|---|---|
| **Defect story** | A product's defect rate > 6% | Recall ($ = units sold × 0.25 × unit cost; loyalty unchanged) / Repair program (half the cost, 50% chance of −0.1 loyalty) / Deny (free, 40% chance of a scandal: brand −0.1, rating context −0.5 on the next launch) |
| **Battery swelling** | Battery adjacent to the SoC on a shipped design | Firmware throttle (PERF −10% on units sold, reviews updated) / Replacement program ($) |
| **Component shortage** | Supplier event (E3+) | Redesign (back to prototyping) / Spot price ×1.4 / Ration stock (lost sales) |
| **Crunch request** | A prototype with ≤ 3 weeks left and a rival launching in the same band | Crunch (−2 weeks, morale −0.1 for 12 weeks) / Hold |
| **Patent claim** | You shipped a first-ever tier | Settle (5% of that line's revenue for 2 years) / Fight ($400k, 60% win, otherwise 10% royalty) |
| **Rival price war** | Kobbel's war trigger | Match (margin) / Hold (share loss shown) / Bundle (+0.2 for a cost) |
| **Exam-season promo** | Weeks 30 to 34, a Value product on sale | Student discount (−10% price for 6 weeks, +0.04 A) / Skip |
| **Staff idea** | A lead with "Tinkerer" trait | Fund a side project ($200k, 50% chance of a free tier, otherwise lessons learned) / Decline (morale −) |

---

## 11. Company

**Staff.** Engineers are a headcount pool (skill 1 to 10) that produces RP (§6.3). Salary is $900/week × (1 + 0.12 × (skill − 4)), +3% a year. Hiring is one click from 3 shown candidates. **Leads** fill 6 named seats, each with a procedural name, a vector portrait and 2 of 24 traits:

| Seat | Main effect |
|---|---|
| Chief Engineer | +10% RP; meets staff gates |
| Industrial Designer | −1 prototype week; BUILD ×1.03 |
| Ops Lead | Lead time −1 week; auto-restock rules; defects −10% |
| Marketing Lead | p_mkt ×1.15; trends shown a year earlier |
| Deal Maker | Patience +20; tone shown one step earlier |
| Finance Lead | Loan rate −2 points; IPO guidance tool |

Example traits: *Thermal Whisperer* (cooling +8%), *Packer* (better auto-arrange), *Showman* (p_launch +0.02), *Perfectionist* (defects −20%, +1 prototype week), *Tinkerer* (staff-idea events), *Ex-Kobbel* (Kobbel moves telegraphed 4 weeks early), *Mechanisms* (Hinge gate). Morale (0.7 to 1.1) moves with crunch, wins, awards and one global holiday policy.

**Facilities (the home screen grows).**

| Tier | Name | Cost | Staff cap | Bays | Unlocks |
|---|---|---|---|---|---|
| 1 | Garage | start | 4 | 1 | Press day |
| 2 | Workshop | $250k | 10 | 2 | Own factory, expo booth, Ops and Marketing leads |
| 3 | Studio Lab | $2.5M | 25 | 3 | Keynote, own stores (E3), Deal Maker |
| 4 | Tech Building | $25M | 60 | 4 | IPO, acquisitions, Finance Lead |
| 5 | Campus | $250M | 150 | 5 | Arena launches, auto-negotiate, fab |
| 6 | Skyline HQ | $1.5B | — | 5 | Prestige, legacy multiplier |

LabLevel costs $50k × 1.35^n, capped at 2 × tier + 2.

**Finance.** The overdraft runs to −max($750k, 12 weeks of expenses) at 18% a year, warning at half. Below the floor an 8-week **insolvency clock** offers restructuring: sell a facility tier at 50%, sell a track's IP to a rival, or take the bridge investor. If it expires, a **post-mortem** shows the 3 largest cash drains. Loans: Small $250k at 6% over 2 years (always); Medium $2M at 9% over 3 years (trailing revenue ≥ $4M); Large $15M at 12% over 5 years (≥ $30M). Saves: weekly ×4, monthly ×6, yearly ×10 plus manual slots, versioned JSON with migrations, atomic temp-and-rename writes under `AppData/LocalLow/<studio>/Solderline/saves/`.

**Year-end and Expo.** The report shows a P&L waterfall, units by product, share by band against rivals, and ratings against E. The Expo then gives 5 awards per category: Device of the Year (top R), Best Value (top V), Design (top BUILD share with R ≥ 7), Innovator (most first-ever tiers), Comeback (largest R gain over the predecessor). Nominees show their numbers ("Ostrel N7 won at 8.4; your Pip 4 was 8.1"). A win gives brand awareness +0.05, loyalty +0.03 and +20% offer frequency for 26 weeks. An Expo stand (Small $150k, Large $1M) is an optional bet.

**Late game and sinks.**

- About 40 local achievements, such as "A battery-shaped board" (≥ 70% battery cells), "Shelf sweep" and "Never a recall".
- **IPO**: you set quarterly guidance. Beating it raises the share price; missing it raises the poach rate and triggers a cost-cut dilemma.
- **Regions** (E4): Home, Northlands and Southreach, each with its own band mix. Certification costs $2M and 6 weeks.
- **Fab megaproject** ($400M, about 3 years): Process lag −0.5 years, SoC cost −15%, licensable to rivals.
- **Acquisitions**: a rival costs 2.5 × revenue × health + 25%. You gain its loyalty and tiers, and the field consolidates.
- **Legacy**: selling the company gives floor(sqrt(valuation / $1M)) points for founder perks.

---

## 12. Opening economics and the guided first hour

**Start state (Jan 2000)**: $1.5M cash; founder plus 2 engineers (skill 4); Garage. Burn $2.7k a week (payroll $2.4k, rent $0.3k). All tracks at tier 1. Tier 2 is open on Silicon, Display Tech and Cells. 4 rivals with 2 products each, at awareness 0.35 to 0.55 and ratings 5.0 to 6.0.

**Guided first device "Pip 1"** (§5.4): unit cost **$64.7**, S 135 against a Mainstream bar of 155, price $149, R about 6.0. The free focus-group range is 4.5 to 7.5.

**Worked first year [sim]** (Mainstream D = 14.4k buyers a week; reorder 10k units when stock falls below 5 weeks of demand; $4k a week marketing):

| Week | Event | Cash |
|---|---|---|
| 0 | Start Silicon tier 2 ($380k); tooling $35k | $1.09M |
| 5 | Prototype done; order 10k units (30% deposit, $194k) | ≈ $0.88M |
| 9 | Delivery (70%, $453k); press day $25k; first sales | **$0.40M** (the low point, shown in advance on the cash forecast) |
| 13 | About 1.3k units a week; the restock beat ("reorder now? lead time 4 weeks") | $0.58M |
| 21 | About 2.3k a week; 19k sold | $1.55M |
| 29 | About 2.6k a week; 39k sold | $2.44M |
| 45 | Holiday ×1.35: demand outruns stock and the product stocks out (q −30% for 4 weeks) | $4.36M |
| 53 | 98k sold; Standing 5.6 and falling | ≈ $5.0M |

So the first device funds the Workshop and 4 to 6 tier-2/3 projects, which meets the target that the opening product pays for the next 2 or 3 meaningful upgrades plus a move. A careless player who orders 25k units at $179 (R ≈ 5.6) bottoms out at **−$0.49M** at week 9, inside the $750k overdraft floor. That player sells about 800 a week, holds more than 12 weeks of stock by about week 20, and so receives a liquidator offer. The failure is survivable and is explained.

**Guided first hour (teaching through play, with no text walls)**:

1. **Starter board with three pulsing gaps** (radio slot, battery area, display). Filling each one moves one gauge, with a one-line caption. Heat appears only when the clock goes above 90%.
2. **Price**: drag a dot on the demand curve and watch units and profit change ("Mainstream buyers notice price: −10% price ≈ +16% units").
3. **Research**: one tier card glows. The surcharge is explained when it first appears.
4. **Reviews**: the waterfall introduces Q, V and F first; the other terms are greyed ("you'll meet these").
5. **First restock and first offer**: a scripted Fair bulk order with the patience meter explained step by step. The first dilemma is the gentle exam-season promo.
6. **Codex** (F1): every term met so far, with its formula. Every "Why?" link opens its entry.

---

## 13. Screens

### 13.1 Navigation model

Landscape, 1920 × 1080 reference, PanelSettings scale-with-screen (match 0.5), user UI scale 80 to 150%. A collapsible **left rail** holds Home, Bench, Research, Market, Products, Offers, Company and Finance. The **top bar** shows the date, speed, cash with a 12-week forecast sparkline, RP/week and alerts. A **right drawer** holds the news ticker and the "Why?" panel. Modals only for commitments (launch, batch order, negotiation). Keys: 1 to 3, Space, F1, Ctrl+D, A, C, Esc. On mobile the rail shrinks to icons, targets are at least 44 pt, and press-and-hold replaces hover.

### 13.2 Screen list with sketches

```
HOME (Workshop)                                   BENCH
+--+------------------------------------------+   +--+----------------------+------------------+
|R | top bar: date | >> | $ 1.29M ~~ | 7 RP | !|   |R | BOARD (Painter2D grid)| SHELL 3D turntbl |
|a |  isometric-ish vector lab (tiered art)   |   |a |  [SoC][Rad]  ....     |  (RenderTexture) |
|i |  hotspots: bench, lab bays, loading dock |   |i |  [Bat-------]  hatch  |  colour, finish  |
|l |------------------------------------------|   |l | parts bin (tabs/tiers)| spec card        |
|  | cards: On sale (units/wk) | Bays | Offers |   |  +----------------------+------------------+
+--+------------------------------------------+   |  | COST | SCORE stack | HEAT/COOL | PWR | SPACE|
                                                  +--+-------------------------------------------+
RESEARCH                                          MARKET BOARD
+--+------------------------------------------+   +--+-------------------------------------------+
|  | track rows (14) x tier chips, gate bars  |   |  | band tabs V|M|F   D_seg sparkline, trend  |
|  | bays panel: active projects, priorities  |   |  | S-vs-P scatter, median value line, E line |
|  | focus surcharge meter, RP/week breakdown |   |  | rival list: products, standing, share bars|
+--+------------------------------------------+   +--+-------------------------------------------+
LAUNCH (modal)               REVIEWS              PRODUCTS (lifecycle)       OFFERS / NEGOTIATION
price curve + band           4 outlet cards       table: units/wk, stock,    inbox list | card with
batch slider + forecast fan  waterfall breakdown  standing, margin, actions  "why you got this",
event tier, marketing        counterfactuals      restock/price/discontinue  patience bar, ask slider
focus-group range            shelf scatter        per-product chart          counter log, tone line
```

Other screens, one line each:
- **Company**: lead cards in a 3 × 2 grid on the left, engineer pool and morale on the right, a facility-upgrade preview strip along the bottom.
- **Finance**: monthly P&L table on the left, cash chart and loans on the right.
- **Year-end and Expo**: a full-screen sequence.
- **Codex**: a term list on the left, formula and history on the right.
- **Achievements**.
- **Settings**: UI scale, reduce motion, colour-blind mode, auto-pause, autosave.
- **Main menu and New game**: start year, length, difficulty, seed, sandbox.
- **Save/Load**: slot cards with a lab thumbnail.

### 13.3 Signature moments (animation beats)

| Moment | Beats (seconds) |
|---|---|
| **Power-on** (prototype ready) | 0.0 the board dims · 0.3 traces light outward from the battery · 0.9 the 3D screen wakes with the logo · 1.4 the spec card slides in |
| **Launch** | 0.0 the tiered stage · 0.5 a spotlight on the turntable · 1.2 the price drops onto a placard · 2.0 week-one units count up as an awareness ring fills |
| **Reviews reveal** | 4 outlet cards flip at 0.4 s each, the most extreme last · the headline rolls · +1.0 s the waterfall builds bar by bar, with a tick per bar |
| **Rival answers** | A ticker interrupt with the rival's logo; its scatter dot slides to the new price on a dashed trail |
| **Negotiation close** | The patience bar drains in steps, then freezes; a handshake stamp scales from 1.2 to 1.0; cash ticks up |
| **Expo night** | Nominee cards on a dark stage · a 0.8 s envelope beat · the winner lifts · if you lost, the "why" line fades in |

---

## 14. Look and feel

**Direction: "Instrument panel on a warm bench."** Matte graphite panels, hairline 1 px dividers, amber as the only warm accent, schematic line art. The home lab is flat vector art in three-quarter view (Painter2D) that grows through 6 tiers. Backgrounds are procedural: a blueprint grid, seeded circuit traces and radial vignettes. UI Toolkit has no live blur, so modals use a 70% ink overlay, optionally over a downsampled snapshot.

| Token | Hex | Use |
|---|---|---|
| Ink | `#101317` | App background |
| Panel | `#1A1E24` | Cards |
| Panel-2 | `#232933` | Raised and hover |
| Line | `#313945` | Dividers, grid |
| Text | `#E8ECF1` | Primary text |
| Text-dim | `#8C96A3` | Secondary text |
| Solder Amber | `#FFB02E` | Accent, PERF, primary buttons |
| Signal Teal | `#2EC4B6` | SCREEN, positive deltas |
| Cell Blue | `#4C9BFF` | STAMINA, power |
| Alloy Violet | `#A47CFF` | BUILD |
| Lime | `#9BD94C` | FEATURES, profit |
| Heat Red | `#FF5A4E` | Heat, negatives, warnings |
| Board Green | `#1F3B2E` | Bench board substrate |

A colour-blind mode swaps the axes to an Okabe-Ito-derived set and adds hatches to the axis stack.

**Typography (OFL)**: *Inter* for UI, *JetBrains Mono* (tabular figures) for numbers, and *Space Grotesk* for display. Font assets are generated from the TTFs, and the licences ship in `Licenses/`.

**Devices**: procedural 3D from C#. The shell is a superellipse-profile rounded box (W, H, T, corner radius, chamfer) of 2 to 6k triangles, with an inset emissive screen. Keypad, camera island, buttons and ports are primitives placed from the board layout, so the outside shows the inside. URP Lit materials provide colour and finish (gloss, matte, brushed via procedural normal noise), plus a logo decal drawn from vector paths. A 3-point rig with a generated gradient environment replaces an HDRI. The turntable renders to a RenderTexture inside a UI Toolkit element, and thumbnails are cached at 256 × 256. Rivals use the same generator with style parameters (Vantine thin and chamfered, Kobbel chunky and saturated).

**Motion**: 120 to 250 ms ease-out, counters roll over 0.6 s, charts draw in over 0.4 s. Reduce motion turns rolls into fades. Particles only for Expo confetti and launch sparks.

**Sound**: a small C# synth (oscillators, noise, ADSR, filter, reverb) renders AudioClips at load: UI ticks, gauge relay clicks, a solder "tsss", a power-on chord and a fanfare. CC0 ambience is optional. Music is CC0 tracks or a generative pentatonic pad that follows game speed.

---

## 15. Vertical slice and milestones

**Slice (build first and polish to final quality):** Era 1 only (2000 to 2006), **Handset only**, 3 bands, 4 rivals (Kobbel, Vantine, Echoline, Ostrel), 8 research tracks (Silicon, Process, Memory, Radio, Display Tech, Cells, Materials, Assembly) up to their E1 tiers, the full bench with all fit rules, auto-arrange, duplicate and variants, the full rating with the waterfall, counterfactuals and 4 personas (about 200 lines), contract manufacturing with batches, restock and defects, 3 offer types (bulk order, liquidator, licensing) with the patience meter, 5 dilemmas, Garage → Workshop, 3 leads, loans and overdraft, year-end report plus Expo, the guided first hour, and save/load. Screens: Home, Bench, Research, Market, Products, Launch, Reviews, Offers, Finance (light), Year-end, Settings. Signature moments: Power-on, Launch, Reviews reveal, Rival answers.

| Milestone | Content | Exit test |
|---|---|---|
| **M0 Rules core** | Pure C# `Solderline.Rules` (netstandard2.1, no UnityEngine): bench model, rating, share, awareness, rivals, seeded PCG32 RNG, own deterministic math (Exp, Log, Tanh as polynomial/series on double with no fused multiply-add assumptions) | xUnit: golden files for 20 seeded 7-year runs; a byte-identical state hash between the .NET test host and a Unity play-mode test |
| **M1 Headless harness** | CLI that runs 1,000 seeds with bot players (greedy, cautious, random) | Calibration targets from §7.4, §8.2 and §12 met within tolerance; a report written to `/harness/out` |
| **M2 Bench vertical** | Editor script builds the scene; UI Toolkit shell; Board (Painter2D) plus gauges plus the 3D turntable | 60 fps at 1080p; a full edit loop under 16 ms; every gauge has a "why" |
| **M3 Loop vertical** | Price, launch, reviews reveal, sales, restock, research | A new player ships 2 devices in 30 min with no external help (playtest by the user) |
| **M4 Answering market** | Rivals' reactions, Market board, news ticker, offers plus the patience meter, dilemmas | Each reaction traceable from the ticker to the cause |
| **M5 Slice polish** | Home lab tiers 1 and 2, signature moments, sound, Expo, tutorial, settings, saves | **Slice sign-off**: 2 hours of play with no dead ends |
| **M6 Era 2 + Media Player** | Touch shift, Platform, must-have pipeline | Players adapt designs; ratings explain the obsolescence |
| **M7 Tablet, own factory, staff** | Factory lines, 6 leads, morale, facilities to Studio | — |
| **M8 E3: Watch, Earbuds, suppliers, IPO, acquisitions** | — | — |
| **M9 E4/E5, regions, fab, legacy, sandbox, modding docs** | — | — |

---

## 16. Risks and what to prototype or simulate

| Risk | Answer it with |
|---|---|
| **Bench fiddly, not fun** | Painter2D prototype in M2. Measure how far manual placement beats auto-arrange (target 2 to 5 cells on 40 to 60-cell boards). If manual never wins, add geometry rules; if it wins by a lot, improve the packer |
| **Dominant strategy** (for example a thin Value phone in volume) | Harness bot per strategy over 1,000 seeds: none above 1.5× median net worth by 2010. Kobbel's price war and Echoline's cloning are the designed counters |
| **Rating feels arbitrary** | Harness monotonicity checks (more S at the same price never lowers R; a lower price never lowers V). Playtest: "could you predict the next rating within ±1?" |
| **Lifecycle tail too long** | **[sim]** showed a long tail with static rivals. Tune Fresh and δ with live rivals to peak at weeks 12 to 30 and fall below 25% of peak by weeks 70 to 90 |
| **Bench and market constants disagree** | §5.4 and §8.2 were reconciled by script once. The harness must recompute Pip 1 and E0 every build and fail if the starter leaves R 5.5 to 6.5 |
| **Offers become free money** | Every offer has a costly branch. An "accept all" bot must not beat a "judge each" bot, and greedy haggling must have a lower expected value than fair haggling |
| **Floating-point determinism** (.NET, Mono, IL2CPP, x64, ARM64) | Own Exp, Log and Tanh; state-hash tests in both runtimes; Q32.32 fixed-point fallback for share and awareness if the hashes diverge |
| **Procedural 3D looks cheap** | A one-day look-dev spike in M2 (3 shells, 3 finishes, the rig) judged against the palette before anything is built on it |
| **Late-game emptiness** | Harness target: from 2015 on, the best available sink costs 20 to 80% of current cash |
| **Scope drift in overnight work** | Milestones gate on exit tests; no E2 work before slice sign-off |
| **UI Toolkit limits** (no blur; Painter2D cost) | M2 stress test: a 300-cell board at 60 fps, with static layers redrawn only on change |
