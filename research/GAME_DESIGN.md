# SOLDERLINE: Game Design (definitive)

Project codename: DeviceForge. Date: 2026-12-21. Status: **build from this.** It supersedes `design/draft-depth.md`, `design/draft-feel.md` and `design/draft-longevity.md`.

**How this was made.** The base is the systems-depth draft, which both judges preferred for its Board grid, soft heat zone, deterministic negotiation and script-checked opening. On top of it sit the feel draft's quality model, device screen and set pieces, and behind it the longevity draft's long-game structure (era dawns, charters, forks, earned automation, lineage, New Game+). Every contradiction is settled in place with a one-line **Decision:** note, and §19 collects the main ones.

**Numbers.** Numbers marked **[script]** were re-checked for this document with throwaway Python (bench model, per-axis rating, logit share, Bass awareness, RP budget) against static rivals. The M0 harness replaces those scripts and must reproduce the numbers within the tolerances in §16. All constants live in data files under `StreamingAssets/rules/*.json`, and each table below names its file.

**Originality.** All names, part taxonomies, rules, layouts and text are our own. The reference games supplied only the shapes of their economies: ratio laws, curve forms and rough magnitudes. Every brand is fictional, and a trademark search is required before any public use.

---

## 1. Fantasy, hook and title

**Fantasy.** You start at a garage bench in January 2000 with a soldering iron, two engineers and $1.5M. Over thirty years you design the pocket devices of the age part by part, and you outlast rivals who answer every launch you make.

**Hook.** Every device is a small physical puzzle in which parts fight for board space, heat and battery. It goes on a shelf next to rivals' devices, a living market judges it there, and the game always tells you exactly why it won or lost.

**Title: *Solderline*.** The bench is the solder line, and the company is a line of products. DeviceForge stays as the repository codename. *Shipped* is the fallback title if the trademark search fails.

---

## 2. Pillars

| # | Pillar | The test a feature must pass |
|---|---|---|
| 1 | **The bench is a puzzle, not a form.** | Does this choice move at least two of cost, score, heat, power and space at once? Can you *see* it on the board or the shell? |
| 2 | **Every number explains itself, for free.** | Can the player click it and see its terms, with causes in plain words and the rival it was compared with? |
| 3 | **The market answers back.** | Does a rival, a buyer segment or a counterparty respond to what the player did, with a named cause? |
| 4 | **Bets with visible stakes.** | Is money committed before the outcome, with a forecast range shown? |
| 5 | **New eras bring new rules and new choices.** | Does an era change a constraint, a must-have or a strategy, not just a number? |
| 6 | **Crafted, calm and respectful.** | Is it polished, original and code-drawn? Is it offline with no ads and no purchases? Does it avoid padding, prefer presets and earned automation to repetition, and make failure teach? |

---

## 3. Time and pacing

### 3.1 Clock

The simulation ticks **weekly** inside the pure rules assembly. The UI interpolates days for animation only. A year is 52 weeks: four 13-week quarters, and twelve "months" in a 4-4-5 pattern for payroll and reports. **Speed never changes outcomes**: deadlines are counted in game weeks.

(builder call) All cash flows (payroll, rent, marketing, holding, interest, loan payments, revenue) settle in the week they occur; the 4-4-5 months only group reports. Every *yearly* step in this document (deflation, 2% inflation of bands, tooling, salaries and research cash, fallback-median growth g, comfort mass, T_ref) uses the integer calendar year, so it steps on 1 January. Smooth curves (Adopt, Mix, ω keyframes) use the fractional year y = year + (week − 1)/52.

| Speed | Key | Real seconds per game week | One game year | Use |
|---|---|---|---|---|
| Pause | Space | 0 | n/a | Every design, price and negotiation action is allowed while paused |
| 1× | 1 | 12 s | 10.4 min | Launch weeks, early game |
| 2× (default) | 2 | 6 s | 5.2 min | Normal play |
| 3× | 3 | 2.5 s | 2.2 min | Waiting on research or sales |
| Skip to next event | 4 | at most 0.25 s | n/a | Runs until something needs you: an offer, finished research, a prototype ready, a stock-out, a launch, era news or a dilemma |

**Auto-pause** (each one can be switched off in Settings) fires on an offer, a dilemma, prototype ready, batch delivered, a review reveal, stock below 2 weeks of sales, year-end, an era dawn, and the overdraft warning.

### 3.2 Campaign

| Item | Value |
|---|---|
| Standard campaign | Week 1 of 2000 to week 52 of 2032: 33 years, 1,716 ticks |
| Short start | Jan 2010 (Glass era open, Handset and Media Player unlocked, $12M, 6 engineers), about 9 h |
| After the end | The Legacy review, then endless free play (procedural "future" tiers from the same formulas) or retirement into New Game+ (§11.8) |
| Running clock | About 1,716 × 6 s ≈ 2.9 h at a mostly-2× mix |
| Paused decision time | About 15 min per game year in E1, rising to about 35 min in E4–E5, about 13 h in total |
| **Target first campaign** | **15 to 20 h** |
| Target session | 45 to 90 min, which is 1 to 1.5 game years early and 2 to 3 later. The natural stop is the year-end report, which is also the autosave and the "previously on" summary when you return |

**Decision:** Standard is 2000–2032, plus a 2010 short start; the longevity draft's Long mode (to 2052) is cut. A 36-year calendar adds hours without adding new rules.

### 3.3 What it feels like

| When | Game time | Feel | What happens |
|---|---|---|---|
| **First 10 minutes** | Jan to Apr 2000 | "I built a thing and I know why it scored that." | You fill three pulsing gaps on the starter board (radio, battery, display) and pick a colour. You drag price on a live demand curve, order 10k units, and start Li-ion research. Power-on comes at about minute 5, the garage launch at about 8, and the review reveal at about 9. |
| **First hour** | 2000 to mid-2001 | "I understand the levers, and the market moves." | Two handsets on sale (the second made with Duplicate). A first restock beat, a first bulk order haggled on the patience meter, and Kobbel cutting a price at you by name. Two tracks at tier 3, the move to the Workshop with the tier-up set piece, a first dilemma. At the first Expo you lose to a named rival for a visible reason. |
| **Hour 5** | about 2006–2008 | "The rules are changing and I saw it coming." | The Glass era dawn. The 'what changes' card shows that two of your handsets will miss the touch must-have in 2009. You choose a charter, and the Media Player line is fading. |
| **Hour 10** | about 2014–2017 | "I run a company, not a phone." | Three or four categories, an own factory, 6 leads and auto-restock earned. You pick which shelf to attack with which bet. Echoline has cloned your hit, a carrier wants an exclusive, the splash-seal must-have costs 15% of your cooling, and you have taken a research fork. |
| **Hour 15 and later** | about 2022 on | "My bets are big and mine." | Line managers draft yearly refreshes for your approval. The fab is 40% funded, IPO guidance is due, and the Lineage Wall has a ten-generation series. Then New Game+ or a scenario. |

---

## 4. Device categories and eras

### 4.1 Eras (`eras.json`; one record per era)

An era record holds its date range, category unlocks, must-haves, segment-profile keyframes, demand parameters, new tracks and tier gates, new offer and dilemma types, rival behaviour changes, its room light grade and its three charters. **Widening the game means adding records, not rewriting rules.**

| Era | Years | Categories and form factors that unlock (rule) | Rule changes (the point of the era) | Room light grade |
|---|---|---|---|---|
| **E1 Pocket** | 2000–2006 | Handset (start). Media Player (2002, or 50k handsets shipped, whichever is later) | The front face splits into a keypad zone and a screen zone. The radio must touch an edge. Battery chemistry is a choice. Firmware is bundled. | Tungsten 3200 K, warm amber |
| **E2 Glass** | 2007–2013 | Slab form factor (Assembly t6). Tablet (2010, and Firmware/Platform t5) | The keypad zone goes away under the touch layer. Screen-to-body enters BUILD. Firmware becomes **Platform**, and app count feeds FEATURES. T_ref falls 1 mm a year. Carriers appear (exclusive offers). | Cool fluorescent 4300 K |
| **E3 Sensor** | 2014–2019 | Watch (2015). Earbuds (2017) | **Sealing** cuts cooling by 15%. Deep camera stacks add a bump (BUILD −2% per mm) unless T grows. Suppliers and shortages, acquisitions, the IPO and research forks switch on. | Daylight studio 5600 K |
| **E4 Fold** | 2020–2025 | Foldable form factor (Hinge t1). Handheld Console (2021) | Two-board foldables with a flex cable and hinge defects. Active fans on consoles. Three regional markets. **Repairability score** (0–10) on the bench. | Neon accents (magenta/cyan rims) |
| **E5 Lens** | 2026–2032 | AR Glasses (2027, or Optics t3) | **Mass caps** (glasses 80 g). Face-heat cap H ≤ 0.8 C. On-device AI is required. Rivals merge. | Soft holographic (iridescent rim) |

Every category has three price bands (Value, Mainstream, Flagship). The bench (§5.9) and demand (§7.1) give the per-category differences.

(builder call) The touch layer input comes with Assembly t6 (Slab); the must-have override in §6.3 dates that tier 2007. A category's market opens on its unlock year (rivals may enter then); an "or X shipped, whichever is later" clause only gates the *player's* access to the category.

### 4.2 Must-haves (`must_haves.json`)

A missing must-have costs **M = −0.6 rating each, capped at −1.8**. It is its own term, no longer folded into fit, so obsolescence always has a named cause. Each one appears on the bench checklist, the Market board and the year-end "next year" card **one year before it applies**, dated. They phase in by band over 2 to 3 years, so no line dies without warning.

| From | Category | Bands | Must-have | Satisfied by |
|---|---|---|---|---|
| 2003 | Handset | Mainstream, Flagship | Colour display | Display t3 or higher |
| 2004 | Handset | Flagship | Camera | Any camera part |
| 2005 | Handset | Mainstream | Camera | Any camera part |
| 2006 | Handset | All | 8 h stamina | Stamina hours ≥ 8 |
| 2009 | Handset | All | Touch layer | Input = touch layer |
| 2010 | Handset | Mainstream, Flagship | App platform | Platform t2 or higher |
| 2011 | Handset | Value | Colour display | Display t3 or higher |
| 2012 | Handset | Flagship | Screen-to-body ≥ 70% | Bench derived |
| 2013 | Handset, Tablet | Mainstream, Flagship | Link-6 radio | Radio t6 or higher |
| 2015 | Handset | Mainstream, Flagship | Biometric unlock | Modules: biometric |
| 2017 | Handset | Flagship | 2+ cameras | Two camera parts |
| 2018 | Handset, Watch | All | Splash seal | Modules: seal |
| 2020 | Handset | Flagship | High-refresh display | Display t9 or higher |
| 2021 | Handset, Tablet | Mainstream, Flagship | Link-8 radio | Radio t8 or higher |
| 2023 | Handset | Value, Mainstream | Repair score ≥ 5 | Bench derived |
| 2027 | All | All | On-device AI unit | Silicon t11 or an AI module |
| 2028 | Glasses | All | Mass ≤ 80 g | Bench derived |

### 4.3 Era dawn and charters (after the slice; data in `eras.json` and `charters.json`)

At each dawn (E2 to E5) the clock pauses for the **Era Dawn** set piece (§13.3). A **'what changes' card** applies the new rules to your live lines ("Pip 7 will miss 2 must-haves in 2009: touch layer, app platform"). Then three **Era Charters** are dealt, and you pick one. Each charter has a goal over the era, a perk while it is active, and Legacy points if the goal is met. Missing the goal costs only the Legacy points (and board confidence after an IPO).

| Era | Charter A | Charter B | Charter C |
|---|---|---|---|
| E2 | **Platform House**: your Platform on 60% of devices shipped by 2013. Perk: Platform tiers −20% RP. Legacy 15 | **Value King**: 25% of Handset Value units in 2013. Perk: −5% unit cost in Value. Legacy 12 | **Design House**: average Flagship rating ≥ 8.0. Perk: BUILD ×1.05. Legacy 15 |
| E3 | **Full Stack**: own SoC design in 3 categories. Perk: Silicon RP −15%. Legacy 18 | **Ecosystem**: 3 categories each with ≥ 10% share. Perk: +0.1 loyalty carry-over across categories. Legacy 18 | **Camera Crown**: Device of the Year twice. Perk: Imaging RP −20%. Legacy 15 |
| E4 | **Foundry**: fab at ≥ 70% utilisation for 8 quarters. Perk: fab build time −25%. Legacy 22 | **Repair Pioneer**: repair score ≥ 8 on every line. Perk: Field Notes weight on F +0.2. Legacy 18 | **Public Giant**: IPO, then beat 8 quarterly guidances. Perk: loan rates −2 points. Legacy 20 |
| E5 | **Moonshot**: finish one moonshot. Perk: moonshot odds +10 points. Legacy 25 | **Lens First**: 30% of Glasses share. Perk: Optics RP −20%. Legacy 22 | **Consolidator**: acquire two rivals. Perk: acquisition premium 25% → 10%. Legacy 22 |

---

## 5. The bench (Handset, Era 1)

The bench has two linked views. The **Board** is a top-down Painter2D grid of the device's insides, where you drag parts into place. The **Shell** is a 3D turntable of the outside, with an **X-ray** toggle that fades the shell to 15% and shows the actual board layout as coloured blocks inside it, so the two views read as one object. Five live **gauges** run along the bottom: Unit cost, Score index (with an axis stack), Heat vs Cooling, Power and Stamina, and Space. Every edit updates every gauge within one frame; the rules code allocates nothing in the hot path.

### 5.1 Axes and the Score index

Each part adds points to one or two of five **axes**:

| Axis | Colour | Fed by |
|---|---|---|
| PERF | Solder Amber `#FFB02E` | SoC (its memory is part of the Silicon tier), radio (30%) |
| SCREEN | Signal Teal `#2EC4B6` | Display tech and area |
| STAMINA | Cell Blue `#4C9BFF` | Battery hours (derived): 4 points per hour |
| BUILD | Alloy Violet `#A47CFF` | Shell, thinness, mass, screen-to-body (E2 on) |
| FEATURES | Lime `#9BD94C` | Radio (70%), camera, audio, extras, input, firmware |

**Per-axis quality.** For each axis k, `r_k = min(2.0, a_k / Med_k,s)`. Here a_k is the device's axis points, and Med_k,s is the median of axis k over products launched in segment s in the last 52 weeks, the player's and rivals' together. The segment's **ideal weights** ω_k,s sum to 1. The **quality index** is `qx = Σ ω_k × r_k`, and the bench shows **Score index = 100 × qx** (100 means "at the segment median on what it values"). The 2.0 cap per axis stops one huge axis from carrying the device. STAMINA levels off sooner: above the median it counts as 1 + 0.5 × tanh((r − 1) / 0.5), so never more than 1.5. (builder call) Each design carries a planned price, which defaults to the Ref of its target band, and the bench scores it against the buyers at that price (§7.2, "Between two bands"). The Launch modal edits the same price.

**Decision:** per-axis ratios replace the depth draft's single summed S against one bar. PERF grows faster than STAMINA or BUILD, so a summed bar turns into a processor contest. The per-axis version keeps 2000 and 2030 devices on one readable scale.

### 5.2 Chassis and the board grid

| Characteristic | E1 range (starting cap) | Research that moves it | Effect |
|---|---|---|---|
| Width W | 42 to 62 mm, 1 mm steps | Assembly: min −2 mm per tier | Board columns = floor((W − 6) / 8) |
| Height H | 95 to 140 mm | Assembly: max +5 mm per tier | Board rows = floor((H − 10 − keypad zone) / 8) |
| Thickness T | 16 to 26 mm, 0.5 mm steps; min −1.5 mm per Assembly tier | Assembly | Battery depth = T − 5 mm; outer surface; BUILD thinness factor |

Cell size is 8 mm. W 50 × H 115 with the full keypad (zone 40 mm) gives 5 × 8 = **40 cells**. With the compact keypad (Assembly t3, zone 28 mm) it gives 5 × 9 = 45 cells.

(builder call) Every Assembly tier from t2 on applies all three steps (W min −2 mm, H max +5 mm, T min −1.5 mm) on top of the unlock listed for it in §6.3. Row 1 is the top row (nearest the earpiece/camera end); the keypad zone is at the bottom of the front face.

### 5.3 Parts (`parts.json`)

Tier-1 points are **s1 = r × c1**, where r is the part's score-to-cost ratio: 2.0 by default, higher for efficient parts, below 1 for necessities. Each later tier stores its own values: **points ×1.40 and intro cost ×1.10 per tier** for SoC, radio and display (heat and draw per the table). A new tier is more efficient than its predecessor *was*, but less efficient than that predecessor after a couple of years of deflation, so new parts start relatively inefficient and early adopters pay for the Innovation term. Points are fixed at introduction. Cost then **deflates with age** (§5.4), so old tiers become efficient Value-shelf parts.

| Part | Footprint (cells) | Set on the bench | c1 (USD) | r → axis | Heat t1 (W) | Draw t1 (W) | Per tier beyond cost and points |
|---|---|---|---|---|---|---|---|
| **SoC** (one 2×2 part: core plus on-package memory) | 2×2, anywhere | Clock 60–100% of the tier rating | core 8 + memory 3 | core 2.0 → PERF (scaled by clock); memory 2.0 → 60% PERF / 40% FEAT (not scaled by clock) | 0.55 | 0.14 | points ×1.40, cost ×1.10, heat ×1.25, draw ×1.15. Clock k: core points ×k, heat ×k², draw ×k^1.5 |
| **Radio** | 2×2, must touch the top or bottom edge | none | 10 | 2.0 → 30% PERF / 70% FEAT | 0.30 | 0.10 | points ×1.40, cost ×1.10, heat ×1.15 |
| **Display** (tech and density merged) | front face, 0 cells | Diagonal from 1.4" to the cap | 3 + 0.55 per cm² (tech) + 0.15 per cm² (density) | tech cost × 1.8 and density cost × 2.2 → SCREEN | 0.006 per cm² | 0.008 per cm² | points per cm² ×1.40, $ per cm² ×1.10 per tier; bezel −0.5 mm per tier |
| **Camera** (from M2) | 2×2, top third of rows | Resolution step inside the tier | 9 | 2.0 → FEAT | 0.10 | 0.03 | Imaging track |
| **Audio** | 1×2, must touch any edge | none | 2 | 2.0 → FEAT | 0 | 0.01 | Modules track |
| **Battery** | fills the **largest free rectangle** | chemistry from the Cells tier | 1.10 per Wh | → STAMINA (derived) | 0 | 0 | density ×1.18, $/Wh ×0.95 |
| **Shell** | outer surface | Colour, finish (cosmetic) | 0.035 per cm² | 2.0 → BUILD | dissipation factor ABS 0.8 (slice); metal 1.3 (Materials t3, M2) | — | Materials track (M2) |
| **Thermal sheet** | 0 cells | none | 0, then 1.5 per tier | **0.6** → BUILD (a necessity) | cooling +0.25 W per tier | — | Thermal track (M2) |
| **Input** | front zone | Full keypad (40 mm) / compact (28 mm, Assembly t3) / slider (20 mm, Assembly t5) | 3 | 1.0 → FEAT | 0 | 0 | E2: touch layer, 0 mm |
| **Extras** | 1 cell each, with a placement rule | Vibration (anywhere), IR port (edge), card slot (1×2, edge), torch LED (top row) | 1 to 4 | **3.0** → FEAT (efficient) | 0 to 0.05 | 0 to 0.02 | Modules track; slice has vibration and IR only |
| **Firmware** | none | none | 0 per unit | FEAT +4 per tier, and multiplier ×(1 + 0.02 t) on all axes | — | −2% draw per tier | E2: Platform |

(builder call) Values the table leaves open, all reconciled against the Pip 1 numbers in §5.6:
- **SoC clock** scales core points, heat and draw only; SoC cost does not change with clock.
- **Display**: E1 panels are 3:4 portrait, so area A = 0.48 × d² (d in cm; 1.9" gives 11.18 cm²). The $3 base counts as tech cost, so SCREEN points = 1.8 × (3 + 0.55 A) + 2.2 × 0.15 A at t1. The base and both per-cm² rates scale together per tier (points ×1.40, cost ×1.10). Heat and draw per cm² do not change with tier. Later eras set their own aspect in `categories.json`.
- **Radio** draw ×1.10 per tier.
- **Extras** (cost / heat / draw / mass): vibration $1 / 0.02 W / 0.01 W / 2 g; IR port $2 / 0.01 W / 0.01 W / 1 g; card slot $3 / 0 / 0.005 W / 2 g; torch LED $4 / 0.05 W / 0.02 W / 1 g.
- **Firmware** draw factor is ×(1 − 0.02 t), the mirror of its ×(1 + 0.02 t) axis multiplier, so t1 gives ×0.98.
- **Battery chemistry** is picked on the bench from any researched Cells chemistry; older chemistries stay available.

The **Process** track is the efficient lever. Each tier multiplies SoC heat and draw by 0.80 at the same cost, which is how a player escapes a heat wall without a bigger body.

**Decision:** Memory folds into Silicon and Density folds into Display. Fewer, chunkier tiers mean each one visibly changes the board.

### 5.4 Derived quantities (each gauge has a "Why?" popover)

- **Battery Wh** = battery cells × 0.64 cm² × (T − 5 mm)/10 × density. Density is 0.15 Wh/cm³ for NiMH (Cells t1) and 0.25 for Li-ion (Cells t2), then ×1.18 per tier.
- **Draw** W = 0.03 base + Σ part draw (display draw is area × rate).
- **Stamina hours** = Wh / Draw. **STAMINA points = 4 × hours.**
- **Heat** H = Σ part heat + 0.15 W for each hot-spot pair.
- **Cooling** C = 0.010 W/cm² × outer surface × shell factor + thermal sheet bonus. A 50 × 115 × 18 mm ABS body gives 174 cm² × 0.010 × 0.8 = 1.40 W.
- **Mass** g = shell (~~0.9~~ **0.20 g/cm²** for ABS (builder call): 0.9 would make Pip 1's shell alone 157 g and cut its BUILD by about 18%, contradicting §5.6) + parts + 18 g/Wh (NiMH) or 7 g/Wh (Li-ion). BUILD loses 1% per 5 g above the band's comfort mass: Value 140 g, Mainstream 120 g, Flagship 110 g in 2000, each falling 2 g a year.
  - (builder call) Part masses: SoC 2 g, radio 4 g, display 0.4 g/cm², camera 3 g, audio 2 g, extras as in §5.3, keypad full 6 g / compact 5 g / slider 8 g, firmware 0. The penalty is continuous: mass factor = max(0.5, 1 − 0.002 × max(0, mass − comfort)).
- **Volume** cm³ = W × H × T. Above what a pocket takes (127 / 120 / 110 cm³ in Value / Mainstream / Flagship) the rating loses 0.025 per cm³, at most 1.5 (§8.1, C). This is what makes a big body a trade-off.
- **Outer surface** (builder call) is the bounding box, 2 × (WH + WT + HT) in cm², ignoring corner radius (50 × 115 × 18 mm gives 174 cm²).
- **BUILD** = shell points × (1 + 0.04 × (T_ref − T)), with T_ref = 20 mm until 2006, then −1 mm a year to a floor of 7 mm.
  - (builder call) Full composition: BUILD = (shell points + any other BUILD part points, such as the thermal sheet) × thinness factor × mass factor × the all-axis multipliers. From E2, **screen-to-body** STB = display area ÷ (W × H).
- **Multipliers on all axes**: firmware ×(1 + 0.02 t); cool-and-quiet ×1.03 (rule 10). PERF alone is throttled ×(C/H)^1.5 (rule 7).
- **Unit cost** = [Σ part costs + Wh × $/Wh + shell + assembly ($3 + $0.60 per placed part)] × deflation × (1 − 0.02 × track mastery) × factory factor. Deflation for each part is `max(0.35, 0.86^(year − tier intro year))`. The factory factor is ×1.12 for the contract maker, or (1 − 0.04 f) for your own factory at level f.
  - (builder call) "Placed parts" counts every part in the design, including shell, input, display, battery and firmware. This is the same count as tooling's distinct parts (Pip 1 has 10, so assembly is $9). Deflation and the mastery discount apply per part, using that part's tier date and its own track's mastery level. The tier intro year is the tier's date gate, not the year you researched it.

**Decision:** feel's deflation `max(0.35, 0.86^age)` *replaces* depth's learning curve `max(0.6, 1 − 0.08 × age)`; using both would double-discount. Tier-1 parts are dated 2000, so they carry no deflation in the opening, and the opening numbers below hold. **Decision:** intro cost grows ×1.10 per tier, not ×1.45, as in the feel draft. A rival at a fixed lag always buys a tier of about the same age, so with ×1.45 its costs would climb more than 4× by 2020. **[script]** A lag-1 Mainstream build costs $69 (2000), $68 (2006), $55 (2012), $90 (2020) and $82 (2031) nominal, which is flat to falling in real terms against a band that inflates 2% a year (target T8).

### 5.5 Physical-fit rules (hard = cannot ship; soft = a penalty with a reason)

| # | Rule | Type | Consequence (as shown) |
|---|---|---|---|
| 1 | Parts may not overlap and must sit inside the board | hard | Red outline |
| 2 | The radio touches the top or bottom edge | hard | "No signal path" |
| 3 | The camera sits in the top third of rows | hard | "Lens would sit under your thumb" |
| 4 | Audio, IR and the card slot touch an edge; the torch sits in the top row | hard | "Needs an opening in the shell" |
| 5 | Screen width ≤ W − 2 × bezel (4 mm at Display t1, −0.5 mm per tier); screen height ≤ H − keypad zone − 14 mm | hard | The display gauge shows the largest diagonal that fits |
| 6 | The battery is a single rectangle of ≥ 6 cells | hard | "No room for a battery" |
| 7 | **H > C: throttling.** PERF × (C/H)^1.5, plus context −0.25 (−0.5 if H > 1.2 C); defects ×1.5 | soft | The heat gauge turns orange: "Runs hot: throttles to 82%" |
| 8 | **H > 1.4 C** fails certification | hard | "Fails heat certification" |
| 9 | **Hot spot**: SoC orthogonally adjacent to the radio or battery adds +0.15 W; battery adjacency also costs STAMINA −5% | soft | Red glow on the shared edge |
| 10 | **Cooling margin** C ≥ 1.25 H: ×1.03 "cool and quiet" on all axes | bonus | Green tick |
| 11 | **Dead space**: free cells outside the battery rectangle are waste | info | Hatched cells, "3 cells wasted" |

**The puzzle in one line.** Every cell a part takes is a cell the battery loses, so a camera costs STAMINA as well as dollars, and where it sits decides the battery's shape. Thickness buys battery and cooling at the cost of BUILD and mass.

(builder call) **Battery placement.** The player drops the battery on any free cell. It then expands to the largest free rectangle that contains that cell (from Li-poly, the largest union of two rectangles sharing an edge). Ties go to the larger height, then to the topmost-leftmost origin. Moving other parts re-runs the expansion from the same anchor cell. Auto-arrange uses the same rule with the anchor it chooses.

**Auto-arrange** (key A) is a deterministic greedy packer: good, not optimal. The target is that a careful player beats it by 2 to 5 cells on a 40–60-cell board (harness and playtest target T17). The *Packer* lead trait improves it.

**Decision:** the soft throttle zone stays (cooling slightly below heat is legal and costs PERF; above 1.4 C is a hard fail). Hot, aggressive flagships are a legitimate bet, which the feel draft's hard H ≤ C rule forbade.

### 5.6 Bench check: the guided starter "Pip 1" [script]

Pip 1 has W 50, H 115, T 18, a full keypad and an ABS shell. Its parts are: SoC t1 at 90% clock, Link-1 radio on the top edge, a 1.9" mono display, audio, vibration, IR, NiMH battery, and firmware t1.

| Quantity | Value |
|---|---|
| Board | 5 × 8 = 40 cells. Parts take 12 (SoC 4, radio 4, audio 2, vibration 1, IR 1), the battery rectangle 25, and 3 cells are dead. That is the best possible here: any 5 × 6 battery leaves only 10 cells for 12 cells of parts |
| Battery | 25 × 0.64 × 1.3 × 0.15 = 3.1 Wh |
| Draw and stamina | 0.36 W → 8.6 h → STAMINA 34.4 points |
| Layout (builder call) | Battery in rows 4–8 (5 × 5). Radio at rows 1–2, columns 1–2; audio upright in column 3, rows 1–2; SoC at rows 1–2, columns 4–5; vibration and IR in row 3, IR on a side edge. No hot spots |
| Draw (builder call, reconciled) | (0.03 base + SoC 0.120 + radio 0.10 + display 0.089 + audio 0.01 + vibration 0.01 + IR 0.01) × 0.98 firmware = 0.36 W |
| Display | 1.9" at 3:4 = 11.18 cm²; heat 0.067 W |
| Mass (builder call) | Shell 34.9 + battery 56.2 + parts 21.5 = **113 g**, under the 120 g Mainstream comfort mass, so no BUILD loss |
| Heat and cooling | 0.84 W against 1.40 W: margin 66%, so ×1.03 applies |
| Unit cost | $58.34 in parts, shell and assembly, × 1.12 contract = **$65.3** |
| Axis points (× 1.02 firmware × 1.03 cool) | PERF 25.2, SCREEN 21.2, STAMINA 36.1, BUILD 13.8, FEAT 38.2 |
| Against the 2000 Mainstream medians (24 / 26 / 36 / 18 / 38) | r = 1.05 / 0.82 / 1.00 / 0.77 / 1.01 → **qx 0.945, Score index 94** |
| Rating at $149 | **5.9** (Q −0.12, V +0.03, F −0.01, newcomer I +0.5); at $139: 6.1; at $179: 5.4 |

Pip 1 is deliberately weak on SCREEN and BUILD, the two axes the first research tiers (Display t2, Assembly t2) fix. The guided rating sits inside the 5.5–6.5 target band.

### 5.7 Presets, duplicate, variants, successors, lineage

- **Duplicate** (Ctrl+D) copies any design. It is the default start for every design after the first. A diff strip shows changed values in amber.
- **Presets**: up to 20 per category, saved with a thumbnail. Slot 1 is always "last shipped". The slice ships three starters: Brick (cheap, long stamina), Everyday (Pip 1), Slim (thin, short stamina).
  - (builder call) Brick: W 54, H 125, T 24 (6 × 9 = 54 cells), SoC t1 at 70% clock, Link-1, a 1.6" mono display, audio, vibration, NiMH, aimed at Value. Slim: W 46, H 110, T 16 (5 × 7 = 35 cells), SoC t1 at 100%, Link-1, a 2.0" mono display, audio, NiMH, aimed at Mainstream. Their gauges come from the bench function. The only design check is that each one is legal at Assembly t1.
- **Derive variant (Lite / Pro)** keeps the chassis, so tooling costs 40%. The board shows ghost outlines and green or red deltas on every gauge. Variants count as one line for the cooldown.
- **Compare** (key C) opens any design, including rival products on sale, in a second gauge column.
- **Upgrade to current** (key U) bumps every part to its best researched tier and *reports* what broke (heat, fit) instead of fixing it silently.
- **Successor diff.** Marking a design as the successor to a shipped model shows "+18% PERF, −3% STAMINA vs Pip 6". If qx gains less than 10%, the **"no real upgrade"** context term (−0.3) is shown before launch.
- **Lineage** (M2): a series (builder call: a chain of designs linked by "successor", all sharing one base shell colour) that ships 3 or more generations in the same colourway family, each rated ≥ 7.0, earns +0.1 rating per qualifying generation (cap +0.4) and +10% opening awareness. One generation under 6.0 halves it. The **Lineage Wall** (M2) lights every model on a timeline.

### 5.8 The device's own screen

The 3D display is an inset quad under glass. Its texture is a **render texture of the device's own UI drawn with Painter2D**, and its fidelity follows the Display and Firmware tiers, so research visibly improves the object.

| Display / Firmware | Screen look | Render texture |
|---|---|---|
| Display t1 (mono) | Green-backlit 1-bit pixel grid with ghosting on scroll; 4×5 glyph menu; signal and battery bars | 96 × 64 px, upscaled with a point filter and a scanline mask |
| Display t2 (4-grey) | Grey levels; a small company mark at boot | 128 × 96 |
| Display t3 (colour passive) | 256 colours, icon row, slight smear on motion | 128 × 128 |
| Display t4–t5 (colour active) | Smooth colour icons, a wallpaper from the company colour | 176 × 208 |
| Platform t1–t3 (E2) | App grid, which fills as the app count grows | 320 × 480 |
| Display t9+ (high refresh) | Fluid animated grid, depth parallax | 512 × 1024 |

(builder call) Each row applies from its threshold until the next row's threshold, so Display t6–t8 use the t4–t5 look at 240 × 320, and Platform t4+ keeps the app grid at the display's resolution.

The same render is used on the turntable, at Power-on, on keynote pedestals, on the Museum shelf and on Expo plinths.

### 5.9 How other categories differ (data in `categories.json`)

| Category (milestone) | Cell size | Board changes and binding limit |
|---|---|---|
| **Media Player** (M2) | 8 mm | Storage is a big part (2×3, Silicon tier storage share). A thumb-ring input zone takes 30 mm. Binding limit: storage against battery. Demand declines ×0.75 a year after 2011. |
| **Tablet** (M3) | 12 mm | The board is mostly battery. Mass is the binding limit (comfort 650 g); the display is the main cost. |
| **Watch** (M4) | 4 mm, round or square mask | Corner cells on the round mask are unusable. Stamina is shown in days. The strap is a BUILD part with no cells. Skin heat cap H ≤ 0.9 C. |
| **Earbuds** (M4) | 3 mm, one bud board mirrored plus a case board | One placement, two copies. Total stamina = bud hours × (1 + case charges). A Fit axis replaces SCREEN. |
| **Foldable** (M5) | 8 mm × 2 boards | A flex cable (2 cells each side, must line up). The hinge tier sets base defects and crease. Two displays. |
| **Console** (M5) | 10 mm | An active fan part (4 cells, +60% cooling, +0.3 W draw; noise lowers BUILD). Grip zones on the left and right take no tall parts. |
| **AR Glasses** (M6) | 3 mm × 2 temple boards | Mass cap 80 g. Optics bridge part (no cells). H ≤ 0.8 C. The two temple batteries must balance within ±10% or BUILD is penalised. |

**Decision:** the special boards (mirrored buds, flex-cable folds, temple balance, grip zones) wait until the Handset grid has passed slice sign-off. Media Player and Tablet ship first, as plain cell-size variants.

---

## 6. Research (`tracks.json`, `tiers.json`)

Research raises **caps** and unlocks **tiers**; the bench sets exact values inside the cap. Tier 1 of every track is free and known at the start (or at the category unlock).

### 6.1 Tracks

| Track | Kind | Tiers | drp | K (cash) | t2 → last date gate | Milestone | Feeds |
|---|---|---|---|---|---|---|---|
| **Silicon** | core | 12 | 40 | 1,500 | 2000 → 2031 | **M1** | SoC core and memory tiers; storage share for players |
| **Process** | core, efficient | 8 | 40 | 1,500 | 2001 → 2030 | **M1** | SoC heat and draw ×0.80 per tier |
| **Radio** | core | 9 | 40 | 1,500 | 2000 → 2029 | **M1** | Link-1 … Link-9 radios |
| **Display** | core | 12 | 40 | 2,500 | 2000 → 2031 | **M1** | Panel tech, density, max diagonal, bezel |
| **Cells** | core | 10 | 40 | 1,200 | 2000 → 2030 | **M1** | Battery density and chemistry |
| **Assembly** | core | 10 | 25 | 1,200 | 2000 → 2029 | **M1** | W/H/T caps, keypad zones, form factors, **miniaturise one part family per tier (player picks)** |
| Imaging | core | 10 | 40 | 2,500 | 2001 → 2030 | M2 | Camera parts, module count |
| Materials | minor | 7 | 25 | 1,200 | 2001 → 2027 | M2 | Shell tiers (metal, glass, ceramic), mass, finishes |
| Thermal | minor | 7 | 25 | 1,200 | 2003 → 2026 | M2 | Sheets, heat pipes, vapour chamber, fan, sealing |
| Modules | minor | 10 | 25 | 1,200 | 2001 → 2030 | M2 | Extras: torch, card slot, GPS, biometric, seal, wireless charge, AI unit |
| Firmware / Platform | core, no unit cost | 12 | 40 | 3,000 | 2000 → 2031 | M2 | FEAT and the all-axis multiplier; app count from E2 |
| Manufacturing | company | 8 | 25 | 1,200 | 2000 → 2026 | M2 | Unit cost −3% per tier, defects −10% per tier, line speed |
| Market Insight | company | 5 | 25 | 1,200 | 2000 → 2016 | M2 | Free focus-group width −0.2 per tier; rival intel (§8.5) |
| Audio Fit / Wrist / Hinge / Optics | category | 5 each | 25 | 3,000 | from the category unlock | M2–M6 | Category parts |

(builder call) Category tracks have t2 dated at the category unlock and the last tier at unlock + 10 years, capped at 2032.

That gives **140 tiers in total and 123 purchasable**, plus **16 fork nodes** (§6.5). A focused player buys about **85–90%** of what is available (target T14). This replaces about 3,000 micro-steps in the reference games, and every tier visibly changes the board, the shell, the screen or a gauge.

**Decision:** the 14+ track and roughly 190-tier plan is trimmed. Memory merges into Silicon, Density into Display, and Features becomes Modules, so each tier is a visible, chunky change.

### 6.2 Cost formulas

- **RP per tier (base):** rp(2) = 40, rp(3) = 60, rp(L) = 60 + drp × (L − 3) for L ≥ 4. The capstone (last tier) adds a further +drp and grants a visible reward: a form factor, a category gate or a trophy part.
- **Era multiplier on RP:** ×h(era of the tier's date gate), with **h = 1.0, 2.4, 3.0, 4.2, 5.0** for E1 to E5.
- **Cash per tier:** `cash = K × rp^1.5 × 1.02^(year − 2000)`, where rp already includes h. This is RP early and cash late, with no rule change.
- **Duration:** RP accrues weekly into the bay. Minimum 3 weeks per tier.
- **Bays:** one per facility tier (Garage 1 … Campus 5). Cash is paid at the start. RP is pooled and split by bay priority (High 50%, Normal 30%, Low 20%, renormalised). **RP with no active bay is lost**, so keeping bays busy is a decision. Cancelling refunds 50% of the cash and keeps the RP earned.
  - (builder call) To enforce the 3-week minimum, a bay takes at most rp/3 RP a week. Any excess spills to the other active bays by the same priority weights and is lost only if every bay is full or idle. Launch field data (§6.4) goes to active bays on the device's tracks in equal parts, then to the general pool for that week.
- Late examples: Silicon t12 (2031) = 2,300 RP and about $306M; Display t12 about $510M. The whole tree costs about $7.5B in cash, roughly a strong player's cumulative profit (target T15), so late cash also binds.

**Decision:** the longevity draft's ×13 RP and ×30 cash era multipliers are flattened to h ≤ 5 and 2% inflation. A $1B research tier and an $8B building read as noise.

### 6.3 Slice tracks, every Era 1 tier (`tiers.json`; dates are hand-set for E1)

| Track | Tier | Name | Date | RP | Cash | Effect on the bench |
|---|---|---|---|---|---|---|
| Silicon | t1 | Mote | 2000 | — | — | SoC core $8 / memory $3; points 16 + 6; heat 0.55 W |
| Silicon | t2 | Mote II | 2000 | 40 | $0.38M | points ×1.40, intro cost ×1.10; heat ×1.25, draw ×1.15 |
| Silicon | t3 | Quill | 2001 | 60 | $0.71M | as above; memory share now unlocks a "+storage" variant (+$2, FEAT +4) |
| Silicon | t4 | Quill II | 2002 | 100 | $1.56M | as above. **Mastery gate:** 20k units shipped with Silicon t3 |
| Silicon | t5 | Arc | 2004 | 140 | $2.69M | as above. Gate: 32k units with t4 |
| Silicon | t6 | Arc II | 2006 | 180 | $4.08M | as above. Gate: 51k units with t5 |
| Process | t1 | N-350 | 2000 | — | — | baseline |
| Process | t2 | N-250 | 2001 | 40 | $0.39M | SoC heat and draw ×0.80 |
| Process | t3 | N-180 | 2003 | 60 | $0.74M | ×0.80 again |
| Process | t4 | N-130 | 2005 | 100 | $1.66M | ×0.80 again; gate 20k units with t3 |
| Radio | t1 | Link-1 (voice) | 2000 | — | — | $10, 20 points, 0.30 W |
| Radio | t2 | Link-2 (voice + text data) | 2000 | 40 | $0.38M | points ×1.40, cost ×1.10, heat ×1.15 |
| Radio | t3 | Link-3 (packet data) | 2002 | 60 | $0.73M | as above |
| Radio | t4 | Link-4 (fast packet) | 2004 | 100 | $1.62M | as above; gate 20k units with t3 |
| Radio | t5 | Link-5 (broadband) | 2006 | 140 | $2.80M | as above |
| Display | t1 | Mono | 2000 | — | — | $3 + $0.70/cm²; bezel 4.0 mm; max 2.0" |
| Display | t2 | 4-Grey | 2000 | 40 | $0.63M | points/cm² ×1.40, $/cm² ×1.10; bezel 3.5 mm; max 2.2" |
| Display | t3 | Colour Passive | 2001 | 60 | $1.19M | as above; satisfies the 2003 colour must-have; max 2.4" |
| Display | t4 | Colour Active | 2003 | 100 | $2.65M | as above; max 2.6"; gate 20k units with t3 |
| Display | t5 | Fine Active | 2005 | 140 | $4.57M | as above; max 2.8" |
| Cells | t1 | NiMH | 2000 | — | — | 0.15 Wh/cm³, $1.10/Wh, 18 g/Wh |
| Cells | t2 | Li-ion | 2000 | 40 | $0.30M | 0.25 Wh/cm³, $1.05/Wh, 7 g/Wh |
| Cells | t3 | Li-ion II | 2002 | 60 | $0.58M | density ×1.18, $/Wh ×0.95 |
| Cells | t4 | Li-poly | 2004 | 100 | $1.30M | as above; the battery may be L-shaped (two rectangles sharing an edge) |
| Assembly | t1 | Hand line | 2000 | — | — | W 42–62, H 95–140, T 16–26 |
| Assembly | t2 | Fine pitch | 2000 | 40 | $0.30M | W min −2, H max +5, T min −1.5; **miniaturise pick #1** |
| Assembly | t3 | Compact keys | 2001 | 60 | $0.57M | compact keypad (28 mm zone); T min −1.5 |
| Assembly | t4 | Tight build | 2002 | 85 | $0.98M | **miniaturise pick #2**; T min −1.5 |
| Assembly | t5 | Slider | 2004 | 110 | $1.50M | slider input (20 mm zone); T min −1.5 |

**Tier dates after E1** follow `date(L) = t2 date + (last − t2) × ((L − 2)/(N − 2))^1.3`, rounded to a year, with one override rule: the tier that satisfies a must-have (§4.2) is dated at least 2 years before the must-have applies.

**Miniaturise picks** are lasting choices: the SoC goes from 2×2 to 2×1, the radio from 2×2 to 1×2 (still on an edge), the camera from 2×2 to 1×2 (M2), or audio from 1×2 to 1×1. **The slice** contains the tiers dated up to 2002: 13 purchasable tiers, 725 RP and about $8.7M of cash, against about 1,250 RP generated over 2000–2002. The binding limits in the slice are bay time and cash, not RP.

**Hover preview.** Hovering any tier tile previews its effect on the current bench design, for example "+4.1 Score index, +$2.10 unit cost, +0.06 W, −2 cells (battery −0.4 h)". This uses the pure bench function, not text.

### 6.4 RP generation

**RP/week = 4 × N^0.55 × (0.5 + 0.1 × skill) × morale × (1 + 0.05 × LabLevel) × trait modifiers + field data.**

- N is engineer headcount (the founder counts as one), with skill 1 to 10 as the pool average. Morale runs 0.7 to 1.1. LabLevel runs 0 to 10 and costs $50k × 1.35^n, capped at 2 × facility tier + 2.
- The concave N^0.55 is shown ("the next engineer adds +0.4 RP/week"), so headcount has diminishing returns and is not busywork.
- (builder call) The founder has skill 4. Leads are not counted in N; they act through their seat effects. Morale starts at 1.0 and drifts 0.01 a week toward 1.0. Event shifts stack on top: crunch −0.1 for 12 weeks, an award +0.05, a product rated ≥ 8.0 +0.03. New hires join at skill 4 + 0.1 × (year − 2000), capped at 10, and the pool skill is the head-weighted average. Hiring is free. Removing an engineer costs 4 weeks of that engineer's salary.
- **Launch field data:** each launch grants 10 × era number RP (E1 = 10), split across the tracks the device uses. Shipping feeds research.
- **Focused-bot schedule [script, approximate; E1 dates hand-set]:** 2000 6.6 RP/wk (3 people, skill 4); 2006 15; 2014 31; 2022 49; 2032 64. That is about 68k RP over the campaign against a catalogue of about 74k with one fork branch each.

### 6.5 Gates, mastery, forks and anti-specialisation

| Gate | Rule | Shown as |
|---|---|---|
| Date | Tier date ≤ the current date | "Available Mar 2002" |
| **Mastery (shipped units)** | For L ≥ 4: units shipped of devices using tier L−1 of this track ≥ 20,000 × 1.6^(L−4) | A progress bar on the tile ("31,200 / 32,000 shipped") |
| Staff (M3) | A lead seat or N engineers | "Needs a Chief Engineer" |
| Market (M3) | Category or charter milestones | "Needs 250k handsets lifetime" |

**Track mastery** (levels 0 to 5 at 20k, 80k, 250k, 750k and 2M units shipped containing that track's parts at your top tier or one below) gives −2% unit cost and −15% defects per level, shown as pips on every part chip.

(builder call) Some tracks put no part on the board: Assembly, Process, Manufacturing, Market Insight and Firmware/Platform. For these, a unit "uses tier L" if it shipped while the company held tier L or higher on that track. This rule serves both the mastery gate and track mastery.

**Forks** (M4; replay signature). At four points a track splits into two 2-tier branches. The branch you take first costs normally; the other then costs ×1.5.
(builder call) Branches are side nodes: the main line of the track goes on after a fork. Branch node 1 costs the same as the main-line tier dated in the fork year, and node 2 the same as the next main-line tier. Branch effects multiply on top of the main-line tiers.

| Year | Track | Branch A | Branch B |
|---|---|---|---|
| 2010 | Display | **Emissive** (SCREEN points ×1.2, draw ×0.85, cost ×1.2) | **Bright backlit** (cost ×0.8, outdoor bonus FEAT +5) |
| 2015 | Cells | **Density** (Wh/cm³ ×1.2) | **Fast charge** (STAMINA counts charge speed: +6 points; battery cells −2) |
| 2016 | Silicon | **Big cores** (PERF ×1.25, heat ×1.3) | **Efficient cores** (draw ×0.75, heat ×0.8) |
| 2018 | Imaging | **Computational** (camera 1×2, needs the AI module, FEAT ×1.2) | **Optical** (camera 2×3, FEAT ×1.35, adds a bump) |

**Teardown** (M2): buy a rival device for 50 × its retail price. It reveals the device's board and axis profile, and cuts the RP of each tier it has that you lack by 30%. Cash is traded for catching up.

**Anti-specialisation surcharge** (on cash only): `1 + 1.0 × max(0, share_track − 1/N_open)`. share_track is the track's share of research cash over 52 weeks, and N_open is the number of tracks with an open tier. Each tile shows it ("+18% focus surcharge: 41% of this year's research went to Silicon"). It is in the rules from M1 but first taught in M2, because the slice has only 6 tracks. The counterweight is the **newcomer bonus** (§8.1).

---

## 7. Market

### 7.1 Demand D_seg(t) (`categories.json`, `segments.json`)

D_seg(t) is potential buyers per week in segment s:

**D_seg(t) = D0_cat × Adopt_cat(y) × Mix_seg(y) × Season(w) × Shock(t) × Decline_cat(y)**

- `Adopt_cat(y) = [1 + (G − 1) / (1 + e^(−k (y − y_mid)))] / Adopt_cat(y_unlock)`, a logistic adoption curve set to 1 at unlock. After saturation, replacement demand holds it flat.
- `Mix_seg(y)` is interpolated linearly between keyframes.
- `Season(w)`: weeks 40–50 ×1.35, weeks 1–8 ×0.85, otherwise ×1.0.
- `Shock(t)`: event multipliers (recession ×0.85 for 26 weeks, a hit-app boom ×1.15), always shown on the Market board.
- `Decline_cat`: ×0.75 a year after the decline year (Media Player 2011).
- **New-category ramp:** for its first 2 years a category uses outside option U0 = ln 5, so demand stays untapped until good products arrive; after that U0 = ln 2.
- (builder call) Shock = 1.0 throughout M1. From M2, `eras.json` lists seeded shock windows: one recession per era, with its start jittered ±8 weeks around a listed week, and, from E2, a hit-app boom every 2–3 years. Each one appears on the Market board 4 weeks before it starts.
- (builder call) Handset bands and refs inflate 2% a year from 2000 to 2007. They then move linearly to the 2013 values (the Glass shift) and inflate 2% a year after 2013. Other categories inflate 2% a year from their unlock row. For rival pricing, the Flagship band's upper clamp is 2 × Ref_F.

| Category | Unlock | D0 (buyers/wk) | G | k | y_mid | Mix V/M/F at unlock → keyframe |
|---|---|---|---|---|---|---|
| Handset | 2000 | 38,000 | 6.0 | 0.45 | 2008 | 45/40/15 → 35/40/25 (2012) → 33/40/27 (2024) |
| Media Player | 2002 | 12,000 | 3.0 | 0.6 | 2006 | 30/50/20; declines from 2011 |
| Tablet | 2010 | 20,000 | 3.5 | 0.7 | 2013 | 30/45/25 |
| Watch | 2015 | 15,000 | 3.0 | 0.6 | 2019 | 35/40/25 |
| Earbuds | 2017 | 25,000 | 3.0 | 0.8 | 2020 | 50/35/15 |
| Console | 2021 | 8,000 | 1.8 | 0.5 | 2024 | 20/50/30 |
| AR Glasses | 2027 | 3,000 | 8.0 | 0.6 | 2032 | 10/40/50 |

Handset Mainstream in 2000 is 38,000 × 0.40 = **15,200 buyers a week**.

### 7.2 Price bands and per-axis medians

Bands are nominal USD, inflated 2% a year. A product is listed in its own band, and is also seen in the neighbouring band with a utility handicap of up to −1.2 (spillover).

| Category (year) | Value | Mainstream | Flagship | Ref V / M / F |
|---|---|---|---|---|
| Handset 2000 | ≤ $99 | $100–249 | ≥ $250 | $69 / $159 / $349 |
| Handset 2013 (after the Glass shift) | ≤ $199 | $200–499 | ≥ $500 | $149 / $329 / $649 |
| Media Player 2002 | ≤ $99 | $100–249 | ≥ $250 | $79 / $179 / $299 |
| Tablet 2010 | ≤ $249 | $250–549 | ≥ $550 | $179 / $399 / $749 |
| Watch 2015 | ≤ $149 | $150–349 | ≥ $350 | $99 / $249 / $499 |

**Segment ideal weights ω** and **fallback medians** (`segments.json`). The live Med_k,s is the 52-week median of launched products. When fewer than 3 products exist, the fallback is Med0 × g_k^(y − 2000), with growth g = PERF 1.24, SCREEN 1.18, STAMINA 1.06, BUILD 1.08, FEATURES 1.14.

| Handset segment | ω PERF / SCREEN / STAM / BUILD / FEAT (2000) | ω in 2010 | ω in 2020 | Med0 in 2000 (axis points) |
|---|---|---|---|---|
| Value | .12 / .14 / .30 / .14 / .30 | .12 / .20 / .28 / .12 / .28 | .14 / .22 / .26 / .12 / .26 | 14 / 15 / 30 / 14 / 28 |
| Mainstream | .16 / .18 / .26 / .14 / .26 | .16 / .24 / .22 / .16 / .22 | .18 / .24 / .20 / .16 / .22 | 24 / 26 / 36 / 18 / 38 |
| Flagship | .20 / .22 / .18 / .20 / .20 | .22 / .24 / .14 / .20 / .20 | .22 / .24 / .14 / .18 / .22 | 40 / 42 / 42 / 24 / 48 |

These **trend** shifts appear on the Market board a year ahead ("SCREEN weight +6 points by 2008").

(builder call) **Median rules.**
- ω moves linearly between the 2000, 2010 and 2020 keyframes and stays flat after 2020.
- Only products launched *after the game starts* count toward the "3 products" threshold and the live medians. The starting rival products do not count, so 2000 uses Med0 exactly, as Pip 1's numbers assume.
- The product being rated is left out of its own medians.
- A product counts in its launch band only, not in spillover bands.
- The **V-term fallback**, used while fewer than 3 products count, is median(qx / P) = 1 / Ref_s, which is a median product at the reference price. This reproduces Pip 1's V of +0.03 at $149.
- Live V uses each counted product's launch qx and its current price.
- Non-Handset categories use g^(y − unlock year) against their own Med0.

**Between two bands.** Buyers do not change at a dollar line. Between the reference prices of two neighbouring bands (on a log scale) a phone is judged partly by each: medians, ω, the value median, comfort mass, pocket size, loyalty, cooldown, expectation and must-haves all slide. At $149 the starter phone is judged 92% as Mainstream and 8% as Value. No $1 step moves a rating by more than 0.15 (tested), and a cheaper price never lowers V. A dearer band never expects less than a cheaper one. The band's name still changes at the edge.

(builder call) **Spillover.** A product keeps one R_eff in every band and uses each band's e_s and Ref_s. The handicap slides with the price: 0 within 0.3 of a band's place on the price scale (Value 0, Mainstream 1, Flagship 2), 1.2 from 0.7 on, and out of sight beyond 1.

### 7.3 Utility and share (awareness counted once)

For product i in segment s:

**U_i = 0.9 × (R_eff,i − 5.5) − e_s × ln(P_i / Ref_s) + Loyalty_brand,s + Fresh(age_i) + Bundle_i**

**share_i = A_i × e^(U_i) / (e^(U0_s) + Σ_j A_j × e^(U_j))**, and **units_i = min(stock_i, D_s × share_i)**

| Constant | Value | Meaning |
|---|---|---|
| e_s | Value 2.5, Mainstream 1.5, Flagship 0.8 | Price sensitivity |
| U0_s | ln 2 (mature); ln 5 for a category's first 2 years | "No purchase" is worth 2 (or 5) median products |
| Fresh(age) | −1.0 × clamp((age − 13)/52, 0, 1) | Buyers prefer new models after one quarter |
| **R_eff (Shelf appeal)** | The launch rating with **Q, V and M recomputed weekly** against current medians, band value and must-haves; all other terms frozen | Two numbers are shown: "Review 7.4 (frozen) · Shelf appeal 6.1 (live)" |
| Loyalty | 0 to 0.5 per brand and segment; +0.02 × (R − 6.5) per launch; decays 5% a year | Reputation over years |
| Bundle | 0 to +0.2 | A rival special edition, or a player promo |
| Channel cut | 25% of retail; own stores (M4) cut it to 10% on their share | Revenue = units × P × 0.75 |

Awareness enters **only** as the consideration weight A_i.

(builder call) Further share rules:
- The R_eff used in U leaves out the C "brand + loyalty" sub-term, because U already adds Loyalty directly. Without this, loyalty would count 1.9 times, the same fault §7.3 fixes for awareness.
- When stock is short, units are cut in proportion across the product's own and spillover bands.
- Unmet demand is lost; it does not move to other products.
- Revenue is received in the week the units sell.
- Rivals' production is abstracted: rivals never run out of stock and pay unit cost per unit sold.
- "Weeks of stock" (auto-pause, restock beat, liquidator trigger) = stock ÷ the trailing 4-week average of weekly units, or ÷ the forecast before the product has 4 weeks of sales.

**Decision:** R_eff is recomputed from the live Q, V and M terms, replacing depth's single log ratio, so a product ages for the same named reasons a new one is judged by. ANALYSIS §10.4.5's double count is removed by keeping A out of U.

### 7.4 Awareness and marketing (Bass, per product)

**A(t+1) = A + (p + q × A)(1 − A) − δ × A**, with A0 = 0.5 × BrandAwareness_s (0.03 for a new company; +10% with the Lineage bonus). (builder call) A new company starts with BrandAwareness_s = 0.06 in every segment, so A0 = 0.03. A rival starts with BrandAwareness_s equal to the A of its starting product in that segment.

- **p = p_launch (first 4 weeks only) + p_mkt + 0.005**
  - **p_launch** by launch event: none 0; Garage demo 0.02 ($25k); Expo booth 0.04 ($150k, Workshop); Keynote hall 0.07 ($1.2M, Studio); Arena 0.10 ($8M, Campus). A Showman lead adds +0.02.
  - **p_mkt = 0.04 × (1 − e^(−M / (0.30 × D_s)))**, where M is weekly spend in dollars. It saturates. The slider draws the curve and a readout ("next $1k a week buys +0.2% reach per week").
- **q = 0.02 × max(0, R_eff − 4)**: word of mouth, 0.07 at R 7.5 and 0.10 at R 9. A stock-out cuts q by 30% for 4 weeks.
- **δ = 0.015** when the product is more than 26 weeks old, halved while M > 0.
- **BrandAwareness_s** moves 2% a week toward the highest A of the company's products in s. An Expo award adds +0.05, a first sell-out +0.02 on the next launch (the "Sold out" headline).

**[script] Pip 1, Mainstream 2000** (D 14.4k; 4 static rival products at R 5.0–6.0, A 0.35–0.55; $4k a week marketing; reorder 10k units at under 5 weeks of stock): about 1.4k units a week at week 13, 2.5k at week 21, about 3.9k in the holiday peak, and 103k units in 44 weeks on sale. A careless R 5.4 at $179 sells about 700 a week at week 13. **Lifecycle target** (T10): a median product peaks at weeks 12–30 and falls below 25% of peak by weeks 70–90 *with live rivals*. With static rivals the tail ran long, so Fresh and δ are the first knobs.

### 7.5 Rivals (`rivals.json`)

Four rivals at the start (the slice has three), and seven by 2021 through entrants. Rivals use **the same bench, rating and finance code as the player**. Their products are real boards, so they can be compared, scattered and (from M2) torn down.

| Rival | Personality | Band weight V/M/F | Ambition (qx target) | Markup on cost | Cadence (weeks, ±20%) | Tech lag (years) | Reaction | Milestone |
|---|---|---|---|---|---|---|---|---|
| **Kobbel** | Budget brawler, chunky saturated shells | 0.7 / 0.3 / 0 | 0.85 | ×1.35 | 20 | 1.5 | Price cut 12% on share loss. **Price war** if undercut by > 15% in Value: matches −3% for 12 weeks while its cash > 8 weeks of burn | M1 |
| **Vantine Atelier** | Premium design house, thin chamfered shells | 0 / 0.3 / 0.7 | 1.15, BUILD ω +0.08 | ×2.2 | 52 | 0.5 | Never cuts price; answers with a special edition (Bundle +0.2) | M1 |
| **Echoline** | Fast follower | 0.3 / 0.5 / 0.2 | 0.95 | ×1.6 | 26, plus an answer trigger | 0.8 | **Clones** your best-selling profile 12–16 weeks later at 0.9 × your price | M1 |
| **Ostrel Labs** | Silicon innovator | 0 / 0.5 / 0.5 | 1.10, PERF ω +0.08 | ×1.8 | 39 | 0 (sometimes ships first-ever tiers) | Rushes its next release by up to 8 weeks when beaten; ships hot (margin 0–10%) | M2 |
| Corvane (enters 2007) | Incumbent, high starting loyalty 0.3 | 0.3 / 0.4 / 0.3 | 1.0 | ×1.5 | 52 | 1.0 | Marketing surge ×2 for 8 weeks on share loss | M3 |
| Pellucid (2014) | Ecosystem bundler | 0 / 0.5 / 0.5 | 1.05 | ×1.7 | 39 | 0.5 | Bundles across categories (+0.15) | M4 |
| Zhurav (2021) | Volume giant | 0.5 / 0.4 / 0.1 | 0.95 | ×1.25 | 16 | 0.8 | Floods a band: 2 launches within 8 weeks | M5 |

**How a rival builds a product (deterministic, seeded).**
1. **Band** = argmax of weight × opportunity, where opportunity = D_b × (1 − leader share in b) / (1 + own products in b).
2. **Tech** = on each track, the world frontier tier at (now − lag).
3. **Design**: a greedy designer on the player's bench model buys points in order of ω-weighted points per dollar until qx reaches ambition × N(1, 0.06), then runs auto-arrange and the fit rules.
4. **Price** = clamp(cost × markup, band), lowered toward the personality's value floor (x ≥ 1.1 Kobbel, 1.0 Echoline, 0.85 others), never below cost × 1.34 (rivals keep 75% of the price, so they break even at 1.333).
5. **Marketing**: launch tier and spend by personality, scaled by the rival's cash.

**Reactions** (checked weekly; cooldown per rival = 8 weeks × (1 − meter/200)):
- **Share loss**: units below (0.60 + 0.002 × meter) of forecast for 4 straight weeks → its listed reaction.
- **Answer launch**: you launch in band b with R ≥ the rival's best live R in b + 1.0 → it pulls its next release forward by min(8, remaining/2) weeks and raises ambition by +0.1.
- **Rivalry meter** (0–100, on each rival card; M2): +2 per share point you took from it in a quarter, +10 when you launch into a band it leads, −5 per quarter. A higher meter means faster and more sensitive reactions.
- Every reaction posts a **ticker** line that names its cause ("Kobbel cuts the K3 by 12% after losing a third of its Value share to your Pip 2"), and its scatter dot slides along a dashed trail.
- **Rival finance**: revenue from the same share model and costs from the same formulas. A rival goes bankrupt after 26 weeks below zero, and is an acquisition target from E3.

(builder call) **Rival rules the table leaves open.** Starting values are placeholders, to be tuned in M0 against T1 and T13.
- **Frontier.** The world frontier tier at date d is the highest tier whose date gate ≤ d. Rivals do not research or face mastery gates. Ostrel uses lag 0.5, but on each release a seeded 30% roll puts one track at lag 0, which can give it a first-ever tier.
- **Starting products.** At New Game each rival's 2 starting products are generated by the rival designer from t1 parts against Med0. They have launch weeks spread over the 26 weeks before start, and their A is seeded at 0.35–0.55.
- **Money.** Starting cash: Kobbel $3M, Vantine $5M, Echoline $3M, Ostrel $4M; entrants bring 2 × their first-year tooling and marketing. Weekly overhead is $8k + 1.5% of trailing-52-week revenue ÷ 52. "Burn" is overhead plus marketing.
- **Marketing.** Launch venue p_launch: Kobbel 0.02, Echoline 0.02, Vantine 0.04, Ostrel 0.04, all at the matching venue cost. Weekly marketing as a share of the product's revenue: Kobbel 4%, Echoline 5%, Vantine 8%, Ostrel 6%. This drops to 0 while cash < 8 weeks of burn.
- **Price.** "Lowered toward the value floor" means: if x at the markup price is below the personality floor, lower the price until x reaches the floor. The cost × 1.34 floor holds for every rival price, including price wars and cuts.
- **Share-loss forecast.** The forecast is the units the share model gives that product this week with the player's products removed. "Share loss" therefore always means loss to the player, and the "lost to each rival" machinery is reused.
- **Undercut** (Kobbel's price war) means a player Value product priced more than 15% below Kobbel's cheapest live Value product.
- **Echoline's answer trigger** fires when a player product is in the top 2 of its band by units for 4 straight weeks and has not yet been cloned. The clone replaces Echoline's next scheduled release. Its designer targets that product's per-axis points ×0.95–1.0 with Echoline's lagged tiers.
- **Vantine's special edition** lasts 13 weeks.
- **"Best live R"** in the answer-launch reaction means R_eff.
- **Rivalry meter.** It is 0 in M1; the meter arrives in M2.
- **Launch windows.** Rival launch windows are shown at ±8 weeks without Market Insight t2.

### 7.6 Product lifecycle and "Where did my sales go?"

Draft → Prototyping (3 weeks + 1 per part tier the company has never shipped, −1 with the Industrial Designer; (builder call) tier-1 parts count as already shipped here and in the defect formula, and the company's first-ever prototype takes +2 weeks to set up, which keeps Pip 1's prototype at 5 weeks as §12.2 assumes) → Ready (hype builds if announced) → On sale → Clearance → Discontinued. On sale you can restock, reprice (a cut of more than 20% within 8 weeks costs loyalty −0.03), change marketing, discontinue, derive a variant or mark a successor. There is **no shelf life**; Discontinue is suggested when sales stay below 5% of peak for 6 weeks.

(builder call) **Launch timing.** Launch is committed in the Launch modal once the prototype is Ready. The product goes On sale, with its set piece, review reveal and frozen review R, in the week its first batch arrives; Pip 1's week 9 is one example. **Clearance** is a stage the player chooses: no restocks, price cuts carry no loyalty penalty, and it moves to Discontinued when stock reaches 0. The **"Where did my sales go?"** comparison runs against the product's peak week. Terms are swapped one at a time back to their peak-week values in a fixed order (D, A, Q, V, M, price, Fresh, loyalty, stock), then each rival's product is removed in turn. Any remainder shows as "other".

The **"Where did my sales go?"** panel on each product decomposes last week's units into named terms: segment demand D (and its season or shock), awareness A, the shelf-appeal contribution with its Q, V and M parts, price, Fresh, loyalty, stock-outs, and **lost to each rival** (the units you would have sold if that rival's product were absent, from re-running the share function). Example: "−410 units a week since week 30: Echoline E5 (clone of your Pip 2) took 260; Fresh −1.0 took 150."

---

## 8. Rating and reviews

### 8.1 Formula (`constants.json`; rivals use the same formula)

**R = clamp(5.5 + Q + V + F + M + I + C + Hy, 1.0, 10.0)**, shown to one decimal.

| Term | Range | Formula | Cause line shown (example) |
|---|---|---|---|
| **Q** Quality vs the market | −2 to +1.5 (builder call: qx ≤ 2.0, so +1.5 is the true maximum; clamp at −2) | 1.5 × log2(qx), with qx = Σ ω_k × min(2, a_k / Med_k) | "Score index 118 vs the Mainstream median 100: +0.36" |
| **V** Value vs the shelf | −2 to +2 | 2 × tanh(1.5 × (x − 1)), with x = (qx / P) ÷ median(qx / P) in the band over 52 weeks | "18% more score per dollar than the band median (Kobbel K3 is the median)" |
| **F** Dealbreakers | −1.5 to +0.25 | 0.25 − 4.0 × Σ ω_k × max(0, 1 − r_k) | "SCREEN at 82% of the median, and Mainstream buyers weight it 18%: −0.13" (builder call: 4.0 × 0.18 × 0.18; it read −0.03) |
| **M** Must-haves | −1.8 to 0 | −0.6 per missing must-have | "No colour display (expected in Mainstream since 2003): −0.6" |
| **I** Innovation | 0 to +1 | +0.5 first-ever tier on sale in the market; +0.25 first use of a new tier in this line; +0.25 new form factor; **newcomer** +0.5 / +0.35 / +0.2 / +0.05 for the company's 1st–4th device in a category; cap +1 | "First Link-3 radio on sale: +0.5" |
| **C** Context | −2 to +0.9 | cooldown −0.75 × max(0, 1 − weeks since the last same-band release in the category / 26); expectation −0.25 × max(0, average of the last 3 ratings in the line − 7); obsolete part −0.25 each (a tier ≥ 4 years old with 2+ newer tiers on sale; cap −0.75); throttling −0.25 / −0.5; defect reputation −0.3 if the last product's defect rate > 6%; no real upgrade −0.3 (both phones on today's shelf; in full under +5%, fading to 0 at +10%); too big for a pocket −0.025 per cm³ over the limit (≤ −1.5, §5.4); brand + loyalty (≤ +0.5); Lineage +0.1 per qualifying generation (≤ +0.4) | Each sub-term on its own row |
| **Hy** Hype check | −0.5 to 0 | −0.25 × max(0, hype − R_pre − 1), where R_pre is R without Hy and hype = the announced estimate midpoint + 0.5 × venue tier (0–4) | "Announced at the Arena as a revolution; it isn't: −0.25" |

(builder call) **Clamps and definitions.**
- Each term is clamped to the range in its row, so F stops at −1.5, C at [−2, +0.9] and Hy at −0.5.
- **I**: "+0.25 first use of a new tier in this line" applies only when the line has a predecessor, so a first device earns only the newcomer bonus, as Pip 1 assumes. "New form factor" means the company's first product in a researched form factor (Slab, Foldable); the starting handset does not count.
- **C**: "brand + loyalty" is the company's Loyalty_brand,s in that segment.
- **Hy** is 0 for a product that was not announced. The venue tier is none 0, Garage 1, Expo 2, Keynote 3, Arena 4.
- **Scope of "brand"**: anywhere else in this document, "brand ±x" changes Loyalty_brand,s, in the named band, or in every segment when none is named.

**Decision:** F becomes shortfall-only ("dealbreakers") instead of TVD over profile shares. Per-axis Q already rewards level against what the segment weights, so TVD would double-count shape and drift as raw point scales diverge.

**Decision:** must-haves leave F and become their own term at −0.6 each (cap −1.8), so "obsolete because of X" is always one readable bar.

### 8.2 Calibration [script]

The rival population was modelled as per-axis lognormal σ 0.15 around ambition lognormal σ 0.18, with price lognormal σ 0.15 tied to qx^0.6.

| Case | Result | Target |
|---|---|---|
| Rival population, all three Handset bands | p10 4.0, **p50 5.56**, p90 6.8, p99 7.7 | Median 5.5 ± 0.3 ✓ |
| Junk: every axis at 0.6 × median, priced 20% over ref | **1.8** | < 3 ✓ |
| Strong: every axis at 1.45 × median, at ref, first-ever tier | **8.2** | ≥ 8.0 (the Expo hit line) ✓ |
| Very strong: 1.5 × median at ref, first-ever tier, brand +0.3 | **8.7** | 8.5+ reachable for the top 10% of skilled-bot launches (T3) |
| Pip 1 at $149 | **5.9** | 5.5 to 6.5 ✓ |

The **Expo hit line is 8.0**. Monotonicity checks run in M0: more points at the same price never lower R, and a lower price never lowers V. The cases above are on the fixed medians of one band; in the game the starter phone at $149 rates 5.88.

### 8.3 The free breakdown

The Reviews screen draws R as a **waterfall** from 5.5, one bar per term, with sub-terms and cause lines on hover. Below it:
- **Counterfactuals**: the top 3, found by re-running the pure rating function and ranked by Δrating per dollar of unit cost ("At $129: 6.3 (+0.4)"; "Display t2: +0.3 for +$1.80"; "Launched 6 weeks later: +0.4 (cooldown)").
- The **shelf view**: the band's qx-against-price scatter with named rival dots and the median value line.

Nothing is ever behind a currency.

### 8.4 Reviewer personas (`personas.json`, `review_lines.json`)

Each persona's score is **5.5 + Σ_t w_p,t × term_t** (Hy at weight 1). Every term's weights average exactly 1.0 across the active personas, so **the mean of the persona scores equals R** before the clamp. Each card clamps for display, and the headline is the clamped mean of the unclamped scores.

**Slice (3 outlets):**

| Outlet (fictional) | Voice | Q | V | F | M | I | C |
|---|---|---|---|---|---|---|---|
| **The Benchmark** | Spec sheets, charts, "per dollar" tables | 1.4 | 0.6 | 0.8 | 1.0 | 1.3 | 1.0 |
| **Pocket Money** | A value columnist with a budget | 0.7 | 1.6 | 0.8 | 0.8 | 0.6 | 1.0 |
| **Field Notes** | A week of daily use | 0.9 | 0.8 | 1.4 | 1.2 | 1.1 | 1.0 |

**From M2 (4 outlets; weights renormalised):**

| Outlet | Q | V | F | M | I | C |
|---|---|---|---|---|---|---|
| The Benchmark | 1.4 | 0.6 | 0.8 | 1.0 | 1.0 | 1.0 |
| Pocket Money | 0.7 | 1.6 | 0.8 | 0.8 | 0.6 | 1.0 |
| Field Notes | 0.9 | 0.9 | 1.6 | 1.4 | 0.4 | 1.2 |
| **Wavefront** (industry and trends; joins 2003) | 1.0 | 0.9 | 0.8 | 0.8 | 2.0 | 0.8 |

Each review is 3 lines: a headline from the persona's largest weighted positive term, a "but" from its largest negative, and a closer by score bucket (≤ 3.9, 4–5.4, 5.5–6.9, 7–8.4, ≥ 8.5). Templates carry numbers and **named rival products** ("12% more screen than the Kobbel K3 for $20 less"). The slice has **about 120 lines** (3 personas × 8 term keys × 5 buckets); v1 has about 500. (builder call) The 8 keys are Q, V, F, M, I, C, Hy and the closer. Before 2003 the 3-outlet table applies even in M2. Any effect that raises one persona's weight, such as Press early look or the Repair Pioneer perk, scales the other personas' weights for that term down so the average stays 1.0 and the headline still equals R. A unit test checks that no template contradicts the sign of its term.

### 8.5 Pre-launch estimate

The **focus group** on the Launch screen shows R_est ± w as a soft glow, centred on the true R at today's medians plus seeded noise N(0, w/3).

| Spend | Width w |
|---|---|
| Free | ±1.5 (−0.2 per Market Insight tier, floor ±0.7) |
| $20k | ±1.0 |
| $60k | ±0.6 |
| $150k | ±0.3 |

It warns when rival launches are due ("Echoline due in about 5 weeks: the bar may move"). Market Insight t2 narrows rival launch windows to ±4 weeks, t3 shows their target band, and t4 halves teardown cost. **Harness check (T6):** the actual rating falls inside the shown range at least 90% of the time.

---

## 9. Production and supply (`production.json`)

| Aspect | Rule |
|---|---|
| **Tooling** | One-off per design: $15k + $2k per distinct part, × 1.02^(y−2000). Pip 1 has 10 parts, so $35k. Lite/Pro variants pay 40%; a finish-only change pays nothing. |
| **Batch** | Minimum 2,000 units. Cost = units × unit cost × max(0.80, (units/10,000)^−0.06). **30% is paid on order and 70% on delivery.** |
| **Lead time** | Contract maker: 4 weeks + 1 week per 10k units above its 15k-a-week capacity. Rush: +15% cost, −50% lead. A batch can be ordered during prototyping; it arrives at max(prototype done, order + lead). |
| **Restock** | Always allowed, at the current unit cost (deflation and mastery included). The restock beat shows "reorder now? lead time 4 weeks · 3.1 weeks of stock left". |
| **Holding** | 0.5% of stock value a week, shown as "Warehouse". |
| **Own factory** (M3) | Workshop tier, $1.5M. Each line builds one product at 8k units a week (+15% per line level). No 12% markup; unit cost × (1 − 0.04 f) for factory level f ≤ 10, which costs $400k × 1.35^f. Lead time 3 weeks, falling to 1. Changeover 1 week. |
| **Defects** | d = 3% × 1.25^(parts at a tier the company has never shipped) × (1 − 0.15 × average track mastery) × (1 − 0.10 × Manufacturing tier) × 1.5 if throttling. Returns arrive over 8 weeks at unit cost + $5 each. **Above 6%, the Defect story dilemma fires.** Pip 1 (all tier 1, first ship) is at 3%. |
| **Suppliers** (M4, E3+) | 2–3 per part family: price index 0.9–1.15, lead +0 to +2 weeks, defects ×0.8–1.3, weekly capacity. A **shortage** cuts one supplier by 50–90% for 8–26 weeks; you redesign, pay spot (×1.4) or ration. Chosen per part chip; the default is the cheapest with capacity. |
| **Repair score** (M5, E4) | 0–10 on the bench: +3 replaceable battery (+1 cell), +2 screwed shell (+$1.50, BUILD −2%), +2 modular camera (+1 cell), +3 parts programme (−1% margin). |

(builder call) Further production rules:
- Extra lead time = ceil((units − 15,000) / 10,000) weeks, never negative. Concurrent batches do not share capacity in M1.
- Returned units cost unit cost + $5 each, and revenue is not refunded.
- Bulk-order units come out of stock (or the next arriving batch) ahead of retail. They are extra demand on top of D_seg.

The order dialog shows the batch bet as a **forecast fan**: 10/50/90% units over 26 weeks from the share model and the focus-group range, with the break-even line, so "is 25k too many?" can be read off the chart.

---

## 10. Offers and events

### 10.1 Generation (`offers.json`)

Each week every offer type checks its **trigger predicate** against the simulation, and each true predicate adds weight w = base × strength (strength 1.0–2.0 from how far the trigger is exceeded). One offer spawns when `rand < min(0.35, Σw)`, provided at least 5 weeks have passed since the last offer (3 weeks after 2010) and fewer than 3 are open (4 after the Studio tier). Expected frequency: one every 6–10 weeks in E1, and one every 3–5 weeks later (target T12). Offers pause while the game is paused. (builder call) When an offer spawns, its type is drawn in proportion to w, and it is attached to the product or rival that best satisfies the trigger. Strength = clamp(value ÷ threshold, 1.0, 2.0) on the trigger's main quantity. Counterparties come from a seeded roster per offer type in `offers.json` (for example 4 named retailers and 2 liquidators), and relationship is tracked per roster entry. Every card has a **"Why you're getting this"** line quoting the trigger ("Your Pip 2 sold 4,100 units last week, top 2 in Mainstream") and a deadline drawn as a burning fuse.

| Offer | Trigger | Base w | Opening terms | Deadline | Consequences | Milestone |
|---|---|---|---|---|---|---|
| **Retail bulk order** | Age 2–30 weeks, R_eff ≥ 6, ≥ 1,000 units a week | 0.10 | N = 4–10 × weekly units at P × 0.75 × (0.85–0.95) | deliver in 3–6 weeks | Cash; A +0.03. Late delivery: −20% and relationship −2 | **M1** |
| **Liquidator** | Stock ≥ 12 weeks of sales, or discontinued with stock | 0.08 | All stock at unit cost × (0.35–0.70) | 2 weeks | Cash now. If > 20k units: brand −0.02 in that band ("dumped stock") | **M1** |
| **Corporate fleet** | From 2001, every 20–40 weeks; company has shipped ≥ 1 device | 0.05 | A minimum spec (e.g. "STAMINA ≥ 40, Link-2, unit price ≤ $120") × N units at a fixed price | 6 weeks to deliver | A bench puzzle: derive a variant to fit. Missed spec: rejected batch, relationship −2 | M2 |
| **Carrier exclusive** (E2) | R ≥ 7.5, top 3 in band | 0.06 | Up front 0.15 × forecast 26-week revenue | 2 weeks | Product D ×0.70 for 26 weeks; A +0.15; loyalty +0.05. Both forecasts shown | M3 |
| **White-label OEM** | A design with qx ≥ 1 in Value; spare capacity | 0.04 | N a week for 26 weeks at cost × 1.20–1.35 | 3 weeks | Uses capacity, gives no awareness; the clone competes in Value (cannibalisation shown) | M3 |
| **Licensing request** | You lead a rival by ≥ 1 tier on a track | 0.05 | 0.4 × that tier's cash × (1 + years ahead), or a royalty per unit | 4 weeks | The rival gains the tier, and your Innovation for it ends; relationship +1 | M2 |
| **Press early look** | A pre-launch product with R_est ≥ 7 | 0.05 | p_launch +0.03 | before launch | That persona's weights ×1.2 on this launch; rivals see your R 2 weeks early | M2 |
| **Supplier price lock** (E3) | ≥ 50k units of a part family in 26 weeks | 0.05 | −10 to −15% on that family for 52 weeks for a minimum of N units | 3 weeks | Shortfall penalty: 20% × missing units × unit cost | M4 |
| **Bridge investor** | Cash < 8 weeks of burn, or the insolvency clock | 0.30 | 26 weeks of burn for 8–20% equity | 4 weeks | Board target: profit within 4 quarters, or a forced cost cut | M1 (insolvency only) |
| **Line buyout** (E3) | A rival with cash > 2 × your line's yearly revenue while that line's share falls | 0.03 | 2.5 × the line's yearly revenue × health | 4 weeks | You sell the category line (tracks kept, products gone) | M4 |
| **Poach** | A lead with skill ≥ 8 and morale < 1.0 | 0.04 | A rival offers your lead a raise | 2 weeks | Match, give equity, or let them go (the rival's tech lag −0.3 years) | M3 |

### 10.2 Negotiation with a patience meter (deterministic)

The counterparty has a hidden **reservation** Res. Its opening is O = Res × (1 − g), where g depends on its temperament, which is shown: Tight 0.05–0.10, Fair 0.10–0.18, Generous 0.18–0.25. **Patience** starts at 100 (+20 with the Deal Maker, ±10 per relationship point). The player sets an ask A with a slider (bounded at 1.5 × O); the patience cost is shown *before* sending.

- **A ≤ Res → accepted at A. Always.**
- **A > Res** → Patience −= 20 + 200 × (A/Res − 1). The counterparty replies with C_k = Res − (Res − O) × 0.5^k at round k, plus a **tone band**: "Well above what we can do" if A/Res > 1.15, "We're close" if A/Res < 1.05, otherwise neutral. The Deal Maker shows the tone one step earlier.
- (builder call) The player may accept the latest counter C_k at any time. The ask is always the value the player receives: price per unit for orders, or cash raised for the fixed equity stake with the bridge investor.
- Patience ≤ 0 → they **walk**: the offer is gone and relationship −1. Relationship runs −3 to +3 per counterparty. It shifts future g by ±0.03 and frequency by ±15% per point. Three walks mean no offers from them for 52 weeks.

Worked example: O = $900k, Res = $1.0M (Fair). An ask of $1.10M costs 40 patience and draws $950k with "We're close"; a second ask of $1.0M is accepted. A greedy first ask of $1.30M costs 80 patience and leaves one try. The skill is reading the tone and stepping down. Later, **offer rules** (§11.6) automate this with the same mechanics.

**Decision:** acceptance inside the reservation is certain. The feel draft's dice roll (0.4 + 0.6 × patience) made fair asks fail at random.

### 10.3 Dilemmas (`dilemmas.json`)

Money amounts are for a company with up to $6M of yearly revenue; they grow with it, × 5 at the most. An option the company cannot pay for is shown but cannot be picked. The last option is always free.

At most 1 every 8 weeks (expected about 1 every 11), and none in the first 20 weeks or during the lesson's gentle start. (builder call) Once 8 weeks have passed since the last dilemma, each week with at least one true trigger spawns one with p = 0.25, picking among the true triggers by weight: base × how well it fits × how new it is to this company. Each story year has its own cards (below). "A rival due" in Crunch request means that rival's scheduled release falls within the next 8 weeks. Every option shows its cost and, where there is one, its probability. Consequences surface later in the news ("Because you recalled the Pip 4, Field Notes calls you 'the honest brand'"). Each card has a Painter2D vignette header.

| Dilemma | Trigger | Options (costs and odds shown) | Milestone |
|---|---|---|---|
| **Defect story** | A product's defect rate > 5%, from 5 weeks after launch | Recall ($ = units sold × 0.25 × unit cost; loyalty +0.02) / Repair programme (half the cost; 50%: loyalty −0.1) / Deny (free; 40%: scandal, brand −0.1 and C −0.5 next launch) | **M1** |
| **Crunch request** | A prototype with ≤ 3 weeks left and a rival due in the same band | Crunch (−2 weeks; morale −0.1 for 12 weeks) / Hold | **M1** |
| **Exam-season promo** | Weeks 30–34, a Value or Mainstream product on sale | Student discount (−10% price for 6 weeks, A +0.04) / from the second year: help schools ($20k, loyalty +0.03) / from the third: a quiet mode ($25k, loyalty +0.04) / Skip. It names last year's answer | **M1** |
| On the air (radio jingle) | 2000, a phone on sale | Give the tune away (A +0.05) / Sell it ($15k, A +0.01) / Keep it | **M1** |
| Lost and found | 2000, 2,000 sold | Tell the papers ($10k, A +0.05) / Thank the driver ($1k, loyalty +0.02, comes back after 10 weeks) / Nothing | **M1** |
| Battery bargain | 2000, a phone on sale | Buy all ($40k, batches −7% for 26 weeks) / A few for the lab ($6k, +6 RP) / Nothing | **M1** |
| The secret game | 2000, a phone on sale | Show it (A +0.04, morale +0.05) / Polish it ($20k, loyalty +0.04) / Back to work (+8 RP, morale −0.05) | **M1** |
| Bigger keys, please | 2001, a phone on sale | Big keys ($30k, loyalty +0.03, pays $60k after 12 weeks) / Teach a class (A +0.03, morale −0.03) / Nothing | **M1** |
| Lights, camera | 2001, a phone on sale | Show all (A +0.07; 35%: loyalty −0.04) / Rehearse ($25k, A +0.04) / Nothing | **M1** |
| A golden envelope | 2001, engineers | Bonus ($25k, morale +0.08) / Course ($35k, skill +0.4) / Trust them (40%: skill −0.3, morale −0.05) | **M1** |
| Everybody hums | 2001, 5,000 sold | Free tunes ($30k, loyalty +0.05) / Sell tunes ($0.80 a phone sold, loyalty −0.03) / Nothing | **M1** |
| Stuck at the port | 2001, a batch on its way | Plane ($35k) / Van (+1 week, morale −0.04) / Wait (+3 weeks) | **M1** |
| The ice test | 2002, stock on the shelf | Enter (A +0.08; sure from 11 h of stamina, else 15% + 7% an hour) / A wool coat ($20k, A +0.04) / Nothing | **M1** |
| Will it be in colour? | 2002, first half | Promise (A +0.06; after 26 weeks loyalty +0.06 if a colour phone is on sale, else −0.06) / Pay the lab ($40k, +15 RP) / Grey is fine (loyalty +0.01) | **M1** |
| A place in history | 2002, first phone a year old | Give number one (loyalty +0.04, morale +0.05) / Birthday edition (+$45k, loyalty −0.01) / Nothing | **M1** |
| Old phones pile up | 2002, a phone on sale | Take back ($40k, loyalty +0.05) / Open them up ($10k, +10 RP) / Say no (50%: loyalty −0.02) | **M1** |
| Smoke! | 2002, 8 weeks on sale | Swap free ($45k, loyalty +0.05) / Warn ($12k, loyalty +0.01) / Look away (40%: loyalty −0.05) | **M1** |
| Battery swelling | Battery adjacent to the SoC on a shipped design | Firmware throttle (PERF −10%, reviews updated) / Replacement programme ($) | M2 |
| Prototype left in a café | A Flagship design in prototyping | Deny / Embrace (hype +0.5, Hy risk) / Sue the outlet ($100k, brand −0.02) | M2 |
| Teardown exposé | A shipped part ≥ 3 tiers below the band median | Ignore (C −0.2 next launch) / Price cut 10% / Statement ($50k, 50%: neutralised) | M2 |
| Patent claim | You shipped a first-ever tier | Settle (5% of the line's revenue for 2 years) / Fight ($400k; 60% win, otherwise a 10% royalty) | M2 |
| Rival price war | Kobbel's war trigger | Match (margin shown) / Hold (share loss shown) / Bundle (+0.2 for $X a unit) | M2 |
| Staff idea | A lead with *Tinkerer* | Fund ($200k; 50%: a free tier, otherwise +20% RP on that track for 13 weeks) / Decline (morale −0.05) | M3 |
| Contract maker strike | Contract maker in use, 2001+ | Pay 8% more for 26 weeks / Wait 4 weeks / Move the line (own factory only) | M3 |
| Copycat | Echoline clone within 10% of your profile | Patent suit ($, 12 weeks, 40% block) / Cut price / Out-innovate (+1 bay for 26 weeks at 2× cost) | M3 |
| Component shortage | Supplier event (E3) | Redesign / Spot price ×1.4 / Ration stock | M4 |
| Data leak | Own Platform, E4 | Investigate ($1M, 70%) / Notify users (brand −0.05) / Hide (40%: brand −0.25) | M5 |
| Regulator inquiry | E4, repair score < 5 in a regulated band | Redesign / Lobby ($5M, 50%) / Leave the band | M5 |
| Founder burnout | Crunch for ≥ 12 of the last 26 weeks | Sabbatical (RP −20% for 8 weeks) / Push on (30%: lose a founder trait) | M3 |

---

## 11. Company

### 11.1 Staff and leads (`leads.json`)

**Engineers** are a headcount pool (skill 1–10) set with a stepper, capped by the facility; there is no repeated hiring. Salary is $900 a week × (1 + 0.12 × (skill − 4)), +3% a year, and skill rises +0.1 a year with training on (+$50 a head a week). **Leads** fill up to 6 seats. Each has a seeded name, a vector portrait (§14.4), skill 1–10 and 2 traits from 24, and is chosen from 3 generated candidates that refresh every 13 weeks. Salary is $1,500 + $250 × skill a week.

(builder call) The facility staff cap counts engineers only; the founder and leads are outside it. Otherwise the Garage cap of 4 could not hold 2 engineers and both slice leads. The founder draws $600 a week, which gives §12.1's payroll of $2.4k. The founder has no trait in M1; founder traits arrive with Founder burnout (M3).

| Seat | Main effect | Opens at |
|---|---|---|
| Chief Engineer | +10% RP; meets staff gates; +1% axis points per 2 skill | Garage (**M1**) |
| Ops Lead | Lead time −1 week; defects −10%; required for auto-restock | Garage (**M1**) |
| Industrial Designer | −1 prototype week; BUILD ×1.03 | Workshop (M2) |
| Marketing Lead | p_mkt ×1.15; trends shown a year earlier | Workshop (M2) |
| Deal Maker | Patience +20; tone shown one step earlier | Studio (M3) |
| Finance Lead | Loan rate −2 points; IPO guidance tool | Tech Building (M4) |

Sample traits: *Thermal Whisperer* (cooling +8%), *Packer* (auto-arrange gains 1–2 cells), *Showman* (p_launch +0.02), *Perfectionist* (defects −20%, +1 prototype week), *Tinkerer* (staff-idea events), *Ex-Kobbel* (Kobbel's moves telegraphed 4 weeks early), *Frugal* (−4% unit cost on one family), *Restless* (poachable). Morale (0.7–1.1) moves with crunch, wins, awards and one global holiday policy.

### 11.2 Facilities: the lab grows (`facilities.json`)

| Tier | Name | Unlock condition | Cost | Staff cap | Bays | Unlocks | Visible change in the lab |
|---|---|---|---|---|---|---|---|
| 1 | Garage | start | — | 4 | 1 | Garage demo launch | Folding bench, lamp, roller door, a night street |
| 2 | Workshop | $1M lifetime revenue | $250k | 10 | 2 | Expo booth, own factory (M3), 2 more lead seats | Pegboard wall, first device shelf, whiteboard of research |
| 3 | Studio Lab | 3 devices rated ≥ 7 | $2.5M | 25 | 3 | Keynote hall, own stores (E3), Deal Maker | Big windows on a skyline, photo set, drafting table |
| 4 | Tech Building | $40M revenue a year | $25M | 60 | 4 | IPO, acquisitions, Finance Lead | Glass partition, clean-room glimpse, conveyor through glass |
| 5 | Campus | $400M revenue a year | $250M | 150 | 5 | Arena launches, fab site, line managers | Courtyard, auditorium, drones at night |
| 6 | Skyline HQ | $2B revenue a year | $1.5B | 300 | 5 | Moonshots, Legacy ×1.2 | Tower lit at night, museum atrium |

The **Tier-up** set piece plays on purchase (§13.3).

(builder call) Weekly upkeep replaces rent from Workshop on: 0.2% of the facility's purchase cost a week ($500 a week at the Workshop). The Garage keeps its $300. This is a placeholder for M0 tuning. Revenue-based unlocks use trailing 52-week revenue.

### 11.3 Finance

- **Overdraft** to −max($750k, 12 weeks of expenses) at 18% a year. The cash readout turns amber below zero and warns at half the floor.
- **Insolvency clock**: 8 weeks below the floor opens **restructuring**: sell a facility tier at 50%, sell a track's IP to a rival (rival gains the tier, you get 0.5 × its cash cost), or take the bridge investor.
- (builder call) **How the clock and floor work.**
  - The clock starts the first week cash is below the floor, and the restructuring options open at once.
  - If cash is still below the floor 8 weeks later, the clock has expired.
  - Below the floor, scheduled payments still go through, but voluntary spending is blocked: new orders, research, facilities, marketing increases and hires.
  - "Weekly expenses" for the floor is the trailing 12-week average of payroll, rent or upkeep, marketing, holding, and loan and overdraft payments.
  - Overdraft interest is 0.18/52 of the negative balance each week.
  - Loans repay in level weekly instalments.
  - There is no corporate tax.
  - **Net worth** (harness and UI) = cash − loan principal + stock at unit cost + 50% of facility purchase costs.
- If the clock expires: **bankruptcy**. A **post-mortem** shows the 3 largest cash drains ("25k Pip 3 units ordered at R 5.1: −$1.2M") and offers the rotating autosaves.
- **Loans** (rates and schedule shown up front; early repayment is free):

| Loan | Amount | Rate | Term | Condition |
|---|---|---|---|---|
| Small | $250k | 6% | 2 years | Always |
| Medium | $2M | 9% | 3 years | Trailing revenue ≥ $4M |
| Large | $15M | 12% | 5 years | Trailing revenue ≥ $30M |

- **Saves**: weekly ×4, monthly ×6, yearly ×10, plus manual slots. Versioned JSON with migrations from the first prototype, written atomically (temp file and rename) to `Application.persistentDataPath/saves/`.

### 11.4 Year-end report, Expo and awards

- **Expo stand** (week 40) is an optional bet: none, Small $150k, Large $1M (inflating). It gives A +0.03 / +0.08 to every product, and only stand holders' devices are eligible for the jury awards. (builder call) The stand is bought from an Expo invitation card that arrives in week 36 with a week-39 deadline. Every live rival holds a stand. Awards consider products that went on sale in that calendar year.
- **Awards** (week 51; 5 per category): Device of the Year (top R), Best Value (top V), Design (top BUILD ratio with R ≥ 7), Innovator (most first-ever tiers), Comeback (largest R gain over the predecessor). Nominees show their numbers ("Vantine Sola won at 8.4; your Pip 4 was 8.1: V −0.3 at $279"). A win gives BrandAwareness +0.05, loyalty +0.03, +20% offer frequency for 26 weeks, and a trophy on the lab shelf.
- **Year-end report**: a P&L waterfall, units by product, share by band against rivals, ratings against medians, charter progress, and the **"Next year" card**: must-haves arriving, rival releases due (to the precision Market Insight allows), and the tiers whose date gates open.

### 11.4b The ending of the garage years (2002) and the shelf

- After the year-end report of 2002 the story ends on one page: every phone in a row, the kindest and the harshest review, the best seller, the toughest rival (most units in the bands and weeks you sold in), awards, totals and a grade.
- **Three marks:** Loved (a phone rated 7 or more), In the black (2002 made a profit), Giant slayer (outsold a rival in one band over one year).
- **Grade** from 100 points: best rating 35 (4.5 to 8.5), average rating 15 (4.5 to 7.5), in the black 15, giant slayer 15, net worth 10 (up to $35M), awards 2.5 each up to 10. A+ from 88, A 75, B 58, C 40, else D; a bankrupt company gets a D. (30 seeds each) greedy bot 22 A and 8 B, cautious 8 A and 22 B, random mostly C and D.
- **Two equal answers:** keep the company and play on, or close the book. A closed company stands still and can be opened again.
- **The shelf** keeps the best phone of every company, also of closed and bankrupt ones, outside the saves.

### 11.5 Achievements (`achievements.json`)

About 40, local only, each with a progress bar. Examples: *First Boot*; *Sold Out*; *A Battery-Shaped Board* (≥ 70% battery cells); *Cool Customer* (10 launches with the cool-and-quiet bonus); *Shelf Sweep* (top 3 in a band); *Never a Recall*; *Seven Generations*; *Kingmaker*. Sandbox mode and edited data files disable them, and the game says so before you start. There is no player XP level. **Decision:** mastery and lineage already provide use-to-unlock progress, so a second XP bar would duplicate them.

### 11.6 Automation, earned by doing (M3–M5)

| Automation | Unlocked by | What it does |
|---|---|---|
| Research queue | Workshop | Starts up to 3 queued tiers when a bay frees and funds allow |
| Auto-restock | 10 manual restocks + Ops Lead | "Reorder N when stock < X weeks", with a cash floor |
| Price autopilot | 10 manual price cuts | Lowers price to hold shelf appeal ≥ X, down to a margin floor |
| Offer rules | 25 negotiations | Accept if ≥ X% of list / counter once at +Y% / decline a type (same mechanics, so no free money) |
| Line managers | Campus, a line with 3 generations | Drafts a yearly refresh of the line's board within your constraints (budget, band, must-haves); you approve, edit or reject |
| Portfolio view | 5 active lines | One board with batch actions |

**Decision:** this replaces depth's Campus-tier auto-negotiate. Each automation removes a task the player has already mastered by hand, which is the cure for the grid becoming a chore at hour 15.

### 11.7 Late game: goals that are decisions (M4–M6)

- **Era charters** (§4.3) set the strategic goal of each era.
- **Platform (E2):** your own OS is the Firmware/Platform track. Without Platform t2 you must license a rival's, at $4 a unit from 2010, to meet the app-platform must-have. Your Platform's app count grows with the installed base.
- **Own SoC design** (E3, Silicon t8 + Chief Engineer skill ≥ 6): SoC r becomes 3.0 instead of 2.0, and the SoC can be licensed. Otherwise you buy SoCs at the frontier.
- **IPO** (Tech Building, valuation ≥ $2B): raises 20% of valuation (6% fees). You choose quarterly guidance (conservative, base or aggressive). Beating it raises the share price; missing it raises the poach rate and triggers a cost-cut dilemma.
- **Regions** (E4): Home, Northlands and Southreach, each with its own band mix and must-haves; certification $2M and 6 weeks.
- **Fab megaproject** ($400M over about 3 years, 4 stages): Process lag −0.5 years, SoC cost −15%, immune to shortages, and capacity can be sold to rivals. Utilisation below 70% loses money each quarter.
- **Acquisitions** (E3+): a rival costs 2.5 × revenue × health + 25% (distressed: 1×). You gain its loyalty, its tiers and one lead; the field consolidates.
- **Moonshots** (E5, Skyline HQ): $1–5B in 4 milestones with shown odds (60–85%). Success gives a tier beyond the cap and I +1.0; failed milestones refund 30%.
- **Sink check** (T16): from 2015 on, the best available sink costs 20–80% of current cash at every year-end.

### 11.8 Scenarios and New Game+ (M7)

| Scenario | Start | Twist | Goal (bronze / silver / gold) |
|---|---|---|---|
| The Garage | 2000, standard | — | Legacy score |
| Late Entrant | 2009, $8M, no mastery | Glass era, entrenched rivals | Handset share 5 / 10 / 15% by 2015 |
| Fallen Giant | 2014, Corvane's lines and $300M debt | Turnaround | Profitable 1 / 2 / 3 years running |
| Chip House | 2014, Silicon-only company | Sells SoCs to rivals; no devices until 2017 | Top SoC supplier by 2020 |
| Sandbox | Any year | Free cash, every lever | None (achievements off) |

**Legacy** = floor(10 × sqrt(lifetime value / $10M)) + charter rewards, where lifetime value is peak valuation plus cumulative profit. It is earned at campaign end, on retiring, or on accepting an acquisition offer for your company (valuation > $5B). Legacy buys **sidegrade perks** for the next run: a founder trait, a returning lead, +1 mastery level in one track, start cash ×1.5, or one fork branch known. Perks stay under about +15% power. **Challenge modifiers** (no loans, rivals' ambition +0.1, must-have warning 6 months, Kobbel aggressive) multiply Legacy by ×1.1 to ×1.5.

**Decision:** longevity's sqrt-of-value Legacy replaces depth's floor(sqrt(valuation/$1M)), because it scales the same way but also folds in charters.

---

## 12. Opening economics and the guided first hour

### 12.1 Start state (Jan 2000)

| Item | Value |
|---|---|
| Cash | **$1,500,000**; overdraft floor −$750k |
| People | Founder plus 2 engineers (skill 4); lead seats open (Chief Engineer, Ops Lead), candidates refresh at week 13 |
| Burn | $2.7k a week (payroll $2.4k, garage rent $0.3k) |
| Research | All tracks at t1; six slice tracks with t2 open; 6.6 RP a week |
| Rivals | Kobbel, Vantine Atelier and Echoline, with 2 products each at A 0.35–0.55 and R 5.0–6.0 |

### 12.2 First device "Pip 1" and first year [script]

Pip 1 (§5.6): unit cost **$65.3**, Score index 94 in Mainstream, price **$149**, R **5.9**. The free focus group shows 4.4–7.4. Tooling is $35k, the batch is 10k units, the launch is a Garage demo ($25k), marketing is $4k a week, and the guided first research is Li-ion (Cells t2, 40 RP, $0.30M).

| Week | Event | Cash |
|---|---|---|
| 0 | Start Li-ion ($300k); tooling $35k | $1.17M |
| 5 | Prototype done; Power-on; order 10k (30% deposit, $196k) | ≈ $0.96M |
| 9 | Delivery (70%, $457k); Garage demo $25k; first sales | **$0.50M** (the low point, shown in advance on the cash forecast) |
| 13 | ~1.4k units a week; restock beat ("reorder now? 4-week lead") | $0.76M |
| 21 | ~2.5k a week | $1.22M |
| 29 | ~2.9k a week | $2.28M |
| 45 | Holiday ×1.35: ~3.9k a week | $4.13M |
| 53 | ~103k sold in total; shelf appeal falling as medians rise | **$4.86M** |

The first device funds the Workshop ($250k) and 4–6 tier-2/3 projects, so the opening product pays for the next 2–3 meaningful upgrades and a move. A **careless** player who orders 25k units at $179 (R 5.4) bottoms out at **−$0.41M** in week 9, inside the floor. At week 13 they hold more than 30 weeks of stock, so a liquidator offer arrives. The failure is survivable and explained. In the static-rival script that player still sells out by about week 37. Whether *repeated* over-ordering bankrupts (T5) is an open tuning target for M0, to be tested with live rivals. The knobs are holding cost, Fresh, the liquidator floor and the overdraft floor.

### 12.3 Guided first hour (teaching through play; Pip the multimeter)

**The start (decided after the first playtest).** No form. The game opens on the bench with Pip 1 missing one part, its radio. Then comes a choice of two finished phones that score the same: a big screen (2.0", 18 mm, 8.4 h, 5.95) or long talk (1.8", 22 mm, 11.6 h, 5.92). The company is "Pip & Co." until the player names it. The order of the lesson is: radio, choice, build, Li-ion, power on, price and batch, first sales, review, restock, second phone. Where the player stands is read from the game, never from a counter.

**The gentle start** (lesson games only). Rivals hold their launches until the first phone is out (at most 40 weeks). Until 8 weeks after it there are no dilemmas, price wars, copies or bankruptcy. The shop next door puts the first phone in its window and sells at least about 700 a week for 8 weeks; the ticker says so.

**Pip**, the founder's battered multimeter, speaks in one-line captions placed next to the thing it means. There are no text boxes and no walls. Every step is a real action, every step can be skipped, and Settings has "Pip: off".

| # | Step (real action) | Pip says (example) | Teaches |
|---|---|---|---|
| 1 | Fill the one pulsing gap on the starter board (the radio, on an edge) | "Radios need an edge. Physics, not me." | Board, fit rules |
| 2 | Drag the battery's neighbour; watch the stamina gauge | "Every cell you take, the battery loses." | The core puzzle |
| 3 | Pick a shell colour and compose the 4-note boot chime; Power-on plays | "Sketch's done. Let's make it real." | Ownership |
| 4 | Drag the price dot on the demand curve | "Mainstream buyers notice price: −10% ≈ +16% units." | Bands, elasticity |
| 5 | Set the batch (the fan chart and break-even line appear) | "Too many is worse than too few." | The batch bet |
| 6 | Garage launch, then the review reveal | — | The set pieces |
| 7 | Open the breakdown; only Q, V, F and I (the +0.5 newcomer) are lit, the rest greyed "you'll meet these" | "Read why, not just what." | Explainability |
| 8 | Start Li-ion; hover preview shows "+5.8 h stamina" (builder call: Pip 1 goes from 3.1 to 5.2 Wh at 0.36 W; the old text read +3.0 h) | "Research raises the ceiling. You still build to it." | Research |
| 9 | Restock when stock runs low | "Four weeks to arrive. Count backwards." | Lead time |
| 10 | First bulk offer: a scripted Fair counterparty, the patience meter explained step by step | "They're close. Don't get greedy." | Negotiation |

(builder call) The chime is 4 steps, each one of 8 notes of a major pentatonic scale over two octaves, played by the FM-bell synth. New Game sets it and step 3 lets you edit it.

Offers, rivals, the Market board, the surcharge and the first dilemma (the gentle Exam-season promo) each get one Pip line the first time they appear. The **Codex** (F1) lists every term met so far with its formula, and every "Why?" link opens its entry.

---

## 13. Screens

### 13.1 Navigation model

**Platforms (decision).** The game is mainly for mobile, **landscape only** (left and right). Windows is a supported second platform. There is one adaptive UI, not separate apps. Sizes are in units of about 1 pt, and every screen re-flows across three size classes: **Compact** (phone, about 900 × 410 units), **Regular** (tablet, about 1200 × 900) and **Wide** (desktop, 1600 × 900 and up). **`docs/LAYOUT.md` is the build spec** for scaling, size classes, safe areas, tokens, the shell per class, every screen's Compact and Regular wireframe, touch rules and the layout checks. Where this section and LAYOUT.md differ on sizes, LAYOUT.md wins. The sketches in §13.2 are the **Wide** layouts.

- **Frame**: Home is the lab. Every other screen is an **instrument** that slides in from the right (320 ms) while the lab dims 40% behind it. On Compact, instruments cross-fade and the lab is not drawn behind them.
- **Left rail**: Bench, Research, Market, Products, Offers, Company, Finance, with badge pips, plus Home (the lab). On Compact the rail is 56 units wide with 7 items, and Home is the ⌂ button at the left of the top bar. On Regular and Wide it is 72 wide with all 8 and Settings. Keys F2–F9 open them on Windows; Esc or Android Back returns.
- **Top bar** (44 / 56 / 60 units by class): company mark, date, speed (Pause / 1× / 2× / 3× / Skip; on Compact Pause, a speed-cycle button and Skip), cash as a rolling counter (with a 12-week forecast sparkline on Regular and Wide), RP a week, the menu `≡`, and on Compact the Wire button.
- **Bottom ticker** (32 units on Regular and Wide): rival moves and headlines with named causes; tapping one opens its source. On Compact it folds into the top bar's Wire button, and new items slide in as a one-line strip under the top bar.
- **Modals only for commitments**: launch and batch order, negotiation, dilemmas, set pieces. On Compact every modal is a full-screen sheet with its commit button in the sheet header. Short confirms are small centred alerts on every class.
- **Scaling**: the panel scale is set at runtime: `scale = dpi / 160` on phones and tablets, times the user UI size (80–150%). (builder call) Desktops use `dpi / 96`, because dpi / 160 would make a 1080p monitor a 3200 × 1800 canvas (LAYOUT.md §1.1). The canvas never drops below 640 × 360 units. Safe areas (notches, rounded corners, gesture bar) are respected. Minimum touch target is 44 units and minimum text is 12 units (body 14). Tips open on tap or press-and-hold on touch, and on hover with a mouse. Details are in LAYOUT.md §1–§2.
- **Keys** (Windows extras; every one also has an on-screen control, LAYOUT.md §5.1): Space, 1–4, Ctrl+D, A, C, U, X (X-ray), R, B, Del, F1 (Codex), Esc.
- (builder call) **Instrument area.** At 1920 × 1080 on Wide, an instrument fills the space between the rail, top bar and ticker: 1848 × 988 units, with 24 padding and a 12-column grid with 16 gutters. Regular uses 8 columns. Compact uses the four frames in LAYOUT.md §2.5. **Reviews** has no rail entry; it opens from a product card or after a review reveal. The **Museum** opens from the lab shelf hotspot. Single-key shortcuts are ignored while a text field has focus.

### 13.2 Screens and layouts

```
HOME (the lab)                                     BENCH
+--+-------------------------------------------+   +--+-----------------------+------------------+
|  | mark  Wk 14 Apr 2000 [||>>>] $1.29M~~ 7RP !|   |  | BOARD (Painter2D grid)| SHELL 3D turntbl |
|R | 3/4 vector lab (tier art, era light)      |   |R | [SoC][Rad] .......    | orbit, [X-ray]   |
|A | props = hotspots: bench->Bench, whiteboard|   |A | [Bat------] hatched   | screen = device  |
|I | ->Research, phone->Offers, shelf->Museum  |   |I | parts bin (drawers,   | UI render        |
|L | timer chips: [batch 2 wks][Li-ion 60%]    |   |L | tier chips, mastery)  | name, colour     |
|  | cards: On sale (units/wk) | Bays | Offers |   |  +-----------------------+------------------+
+--+-------------------------------------------+   |  |COST|SCORE idx+axes|HEAT/COOL|PWR/STAM|SPACE|
| ticker: Kobbel cuts the K3 to $79 after ...  |   |  | must-have checklist (dated) | est 5.9 ±1.5|
+----------------------------------------------+   +--+-------------------------------------------+
RESEARCH                                           MARKET BOARD
+--+-------------------------------------------+   +--+-------------------------------------------+
|  | track rows x tier tiles; gate bars; hover |   |  | band tabs V|M|F; D_seg sparkline; trends  |
|  | preview on the current design             |   |  | qx-vs-price scatter, named dots, median   |
|  | bays: active, priority, ETA; RP breakdown |   |  | value line; per-axis median bars           |
|  | focus surcharge meter                     |   |  | rival cards: lines, shelf appeal, share,  |
+--+-------------------------------------------+   |  | rivalry meter; must-haves coming           |
                                                   +--+-------------------------------------------+
LAUNCH (modal)          REVIEWS                 PRODUCTS                    OFFERS (deal desk)
demand-vs-price curve   reveal, then tabs:      card per product: sparkline inbox (fuses) | card:
+ band + rival pins     Reviews | Breakdown |   stage chip, stock gauge,    "why you got this",
batch slider + fan      Sales                   shelf appeal vs review,     terms, patience ring,
venue cards, mkt curve  waterfall,              actions: restock, price,    ask slider + cost,
focus-group glow bar    counterfactuals,        market, derive, successor,  counter log, tone
hype readout [LAUNCH]   shelf scatter           "Where did my sales go?"
```

Other screens:
- **Company**: lead cards 3 × 2 on the left (portrait, traits, skill); engineer stepper with the RP curve on the right; facility strip with the next tier preview along the bottom.
- **Finance**: monthly P&L table on the left; cash chart with forecast, loans and the overdraft line on the right.
- **Year-end & Expo**: a full-screen sequence (§13.3).
- **Era Dawn** (M3): the what-changes card and charter selection.
- **Museum / Lineage Wall** (M2): a lit shelf of every shipped device on a timeline.
- **Codex**: terms on the left; formula, examples and your history on the right.
- **Also**: Achievements, Settings (UI scale, reduce motion, colour-blind mode, Pip on/off, auto-pause toggles, audio buses, autosave), Main menu, **New Game** (company name, colour from 12, a mark from 24 generated glyphs, chime, start year, ~~length~~, ~~difficulty~~, seed, sandbox) and Save/Load (slot cards with a lab thumbnail and date).
  - (builder call) "Length" is removed because Long mode is cut (§3.2). Start year is 2000 only until the 2010 short start lands in M3. Difficulty is hidden until the open question below is answered. Sandbox appears with M7.

(builder call) **Layouts the sketches above leave open** (all on the 12-column instrument grid):
- **Bench**: Board 7 columns, Shell 5 columns, gauge strip 180 px tall across the bottom, with the checklist and estimate row (48 px) under it. The parts bin is a 220 px drawer column on the Board's left edge. In Compare (C) a second gauge column replaces the Shell.
- **Company**: lead cards 6 columns (3 × 2 cards, 280 × 200 px); engineer stepper and RP-curve chart 6 columns; facility strip 140 px tall across the bottom. The candidate picker is a modal with 3 cards.
- **Finance**: P&L table 7 columns (13-week and 52-week toggles); cash chart 5 columns over a loan-cards row.
- **Year-end report**: full-screen paged sequence (Next / Esc). Page order: P&L waterfall, units by product (bars), share by band (stacked bars against rivals), ratings against medians, charter progress (M3+), then the "Next year" card. The Expo night set piece follows the report.
- **Dilemma modal**: 720 px wide. Vignette header 200 px, a 2-line situation text, then one card per option stacked vertically (cost, odds, consequence line), and a fuse when there is a deadline.
- **Restructuring and post-mortem modals**: the same 720 px frame. Restructuring lists the three options with their cash effect and the weeks left on the clock. The post-mortem shows the 3 largest drains as bars, then the autosave cards.
- **Research tiles**: 120 × 72 px. Each shows name, RP and cash, plus a gate bar and the surcharge badge.

### 13.3 Signature moments (timed beats; every one is skippable with Esc, Android Back, a tap or click, or the on-screen Skip button; Compact layouts in LAYOUT.md §4.10)

All set pieces **replay results the simulation has already computed**. They pause the clock and become a 1 s crossfade under reduce motion.

| Moment | Beats |
|---|---|
| **1. Power-on** (prototype ready, 3 s) | 0.0 the Board dims, and traces light outward from the battery cell by cell. 0.6 cut to the Shell, which turns to face front while the lab dims 30%. 1.0 the screen glows (flickers for mono, clean for later tiers). 1.4 the company mark draws itself stroke by stroke on the device screen. 1.8 the player's 4-note chime plays while the keypad backlight ripples key by key in time. 2.6 a 2 px vibrate shake and "Powered on"; the spec card slides in. |
| **2. Launch / keynote** (full 8 s first time per venue, short 2.5 s afterwards) | 0 lights down on the venue (slice: the garage stage with a spotlight and pedestal). 1 the device rises on the pedestal. 2.5 three callouts draw leader lines to its best parts. 5.5 the price counter rolls down from the band top in large mono figures and locks with a thump. 6.5 the hype meter fills and shows "+opening reach". 7.5 "On sale now", and the device lands on the lab shelf. **Short version**: pedestal, price lock, done. |
| **3. Review reveal** (6–8 s) | Persona cards slide in face down on paper (#F3EEE4), fanned. Each flips in 350 ms (ease-out-back), the most extreme last; its score counts up, a stamp lands with a paper sound, and the pull quote types in. The aggregate ring fills red → amber → green to R and pulses once; at ≥ 8.5 a gold rim sweeps it, and under 4 the ring greys and Pip gives one dry line. Then the waterfall builds term by term with a tick per bar, and the top counterfactual slides in. |
| **4. Rival answers** (1.5 s, does not pause) | A ticker interrupt with the rival's mark; its scatter dot slides to the new price along a dashed trail; the cause line types in. |
| **5. Tier-up** (6 s) | Push in on the old lab, brief white-out, and the new lab's vector props drop in on staggered springs (40 ms apart). The window crossfades, shelved devices and trophies carry over, and an unlock card lists what is new. |
| **6. Expo night** (12–20 s, each award skippable) | The year's revenue chart draws. For each award, three nominee devices (procedural, yours and rivals') stand on plinths, an 0.8 s envelope beat follows, and the winner lifts into a light shaft with one confetti burst. If you lost, the "why" line fades in. |
| 7. Era Dawn (M3, 5 s) | The lab's light crossfades to the new era grade, obsolete must-have chips crack on your line cards, and three charter cards deal out. |

Smaller moments: a *Sold out* stamp slams diagonally across the product card (+0.02 awareness on the next launch); a negotiation close stamps "Deal" in the company colour with a low thump; milestone plaques mark 10k, 100k and 1M units.

(builder call) **Short versions**, which the fatigue rule needs for every moment:
- Power-on 1.2 s: screen glow, chime, "Powered on".
- Review reveal 2.5 s: all cards flip together, the ring fills, and the waterfall appears whole.
- Tier-up 2 s: crossfade, then the unlock card.
- Expo night 1.5 s per award: winner only, plus the "why" line.
- Era Dawn 2 s: light crossfade, then the cards.
- Rival answers is already short.

For moments other than Launch, "per venue" in the rule below simply means per moment.

**Set-piece fatigue**: skips are counted locally per moment. Any moment skipped more than 50% of the time (after 4 views) switches to its short version, and every moment uses its short version after the third viewing per venue.

---

## 14. Look and feel

### 14.1 Art direction: "Instrument panel on a warm night bench"

A craftsperson's lab at night: warm task light on graphite, precise instruments, devices shown like jewellery. Four rules make it one style:
1. **Lit like a product shot.** Key light upper left, cool rim right, soft contact shadows. This applies to 3D devices, Painter2D illustrations (gradients follow the same light) and icons alike.
2. **Hairline precision.** 1 px lines, small-caps labels, tick marks on every slider and gauge, dimension lines on the bench, a blueprint grid behind the Board.
3. **Data colour belongs to the axes.** The five axis hues are used only for data. The chrome is graphite with amber for the player's actions and the company colour for the player's series. **Decision:** the feel draft's per-screen hues are cut, because they would collide with the axis colours.
4. **Era grading.** Lab light and accents shift per era (§4.1), so the game's own look advances with its devices.

### 14.2 Palette (`ui_tokens.json`)

| Token | Hex | Use |
|---|---|---|
| Ink | `#101317` | App background |
| Panel | `#1A1E24` | Cards, instruments |
| Raised | `#232933` | Hover, buttons |
| Hairline | `#313945` | Dividers, grid |
| Text / Text-dim | `#E8ECF1` / `#8C96A3` | Primary / secondary text |
| **Solder Amber** | `#FFB02E` | Signature accent, primary buttons, PERF |
| Signal Teal | `#2EC4B6` | SCREEN, positive deltas |
| Cell Blue | `#4C9BFF` | STAMINA, power |
| Alloy Violet | `#A47CFF` | BUILD |
| Lime | `#9BD94C` | FEATURES, profit |
| Heat Red | `#FF5A4E` | Heat, negatives, errors |
| Warn | `#FFD166` | Warnings (paler than amber) |
| Board Green / Trace Copper | `#1F3B2E` / `#C8894A` | Bench board substrate and traces |
| Paper / Paper Ink | `#F3EEE4` / `#1C1B19` | Review cards, Expo programme (the one light surface) |

Rivals use fixed colours outside the axis hues (Kobbel `#E0603A`, Vantine `#D9C8A9`, Echoline `#7A8CA3`, Ostrel `#3FB8E8`). The player's company colour (one of 12) marks their products on every chart and shelf. (builder call) The 12 company colours live in `ui_tokens.json`. Each must be at least CIEDE2000 20 away from every axis, rival, Heat Red and Warn colour, and a unit test enforces this. A colour-blind mode swaps the axes to an Okabe-Ito set and adds hatching to the axis stack.

### 14.3 Typography (OFL, shipped with their licence files in `Licenses/`)

| Role | Font | Use |
|---|---|---|
| UI | **Inter** | Body, labels, buttons |
| Figures | **JetBrains Mono** (tabular) | Money, specs, counters, so rolling numbers do not jitter |
| Display | **Archivo** (Condensed and Expanded widths) | Headlines, venue titles, award names, era cards |

An editor script builds the UI Toolkit FontAssets. Sizes are 13/15/18/24/32/56/96 u on Wide (desktop); Compact and Regular use their own rows of the type table in docs/LAYOUT.md §2 (never below 12 u). **Decision:** Archivo is chosen over Space Grotesk for its width axis, which venue and award titles need.

### 14.4 How things are drawn (all from code)

- **Devices**: procedural 3D in C#. A `DeviceMeshBuilder` extrudes a superellipse profile (W, H, T, corner radius, exponent) with a 4–8-segment bevel, split into front frame, back and side band. Keys, buttons, camera island and ports are instanced primitives **placed from the Board layout**. **X-ray** fades the shell to 15% and shows the layout as coloured blocks.
- **Materials**: URP Lit with procedural normal noise (gloss, matte, brushed), plus a logo and model-name decal rendered from vector paths.
- **Lighting**: three lights plus a **procedural studio cubemap** rendered at load (dark gradient, two soft rectangular softboxes) and a URP Volume built in code (bloom, light vignette).
- **Budget**: under 20k triangles and 4 materials per device. The turntable renders to a 1024 × 1024 RenderTexture inside a VisualElement (512 on mobile). Thumbnails are rendered once per design at 256 × 256 (128 on mobile), with an LRU cache of 96 in memory (48 on mobile) and the rest as PNG files in the save folder.
- **The `Solderline/DeviceLit` shader** (clearcoat, brushed anisotropy, pattern slot, emissive mask) is built **only if** the M0 turntable test shows URP Lit falling short (§15).
- **The lab**: flat three-quarter vector art drawn with Painter2D, in layers (back wall, props, live layers for the whiteboard, phone and conveyor). It is lit by the era grade and has a slow 2 px parallax.
- **UI**: UI Toolkit from C#. Cards have a 12 px radius, 1 px hairlines and a generated soft-shadow 9-slice. A blue-noise grain sits at 4%. Modals use a 70% Ink overlay (no blur).
- **Painter2D** also draws charts, gauges, rings, the Board, icons (24 px grid, 2 px round stroke), dilemma vignettes and **portraits**: a seeded vector face generator with 12 hair silhouettes and palettes, lit from the top left.
- **Particles** (sparks, confetti, paper dust) are a C# list capped at 200.

### 14.5 Motion

| Motion | Duration | Easing |
|---|---|---|
| Hover lift (+2 px, shadow grows) | 120 ms | ease-out cubic |
| Press (scale 0.97) | 80 ms down / 160 ms up | ease-out back |
| Instrument slide-in | 320 ms | ease-out quint |
| Gauge fill | spring, stiffness 220, damping 22 (overshoot < 4%) | spring |
| Counter roll | 400–900 ms, scaled by log of the change | ease-out expo |
| Chart draw-in | 700 ms; points pop 30 ms apart | ease-in-out cubic |
| Card flip | 350 ms | ease-out back (1.4) |
| Toast | 220 ms in, 4 s hold, 180 ms out; at most 3 stacked | ease-out |

Tweens run on an in-house scheduler driven by `schedule.Execute` with unscaled time. Reduce motion replaces everything with 120 ms fades and turns off shake and parallax.

### 14.6 Sound

A small C# synth (oscillators, noise, ADSR, filter, simple reverb) renders AudioClips at load:
- UI: clicks, slider detents whose pitch follows the value, and a relay click on gauge thresholds.
- Bench: a solder "tsss" on part placement.
- Moments: the player's 4-note FM-bell chime, the deal thump, the stamp, a coin roll that rises with the counter, crowd murmur, and the fanfare.

Three mix buses (UI, set piece, music) have sliders. Music in the slice is a short CC0 ambient loop. A generative per-era pad comes after slice sign-off.

---

## 15. Vertical slice and build order

### 15.1 The slice (M1): "Garage to Workshop, 2000–2002, one handset company"

| System | In the slice | Deferred |
|---|---|---|
| Bench | The full Board with **all 11 fit rules**; auto-arrange, duplicate, Lite/Pro variants, compare, upgrade-to-current, 3 presets; Shell turntable with X-ray; device-screen render (mono, 4-grey, colour passive); must-have checklist; successor diff | Camera, metal shells, thermal sheets (M2) |
| Research | 6 tracks (Silicon, Process, Radio, Display, Cells, Assembly), 13 tiers dated ≤ 2002; date and mastery gates; hover preview; miniaturise picks; surcharge in the rules (not taught) | Staff and market gates, teardown, forks |
| Market | Handset, 3 bands, per-axis medians, logit share, Bass awareness, Shelf appeal; **3 rivals** (Kobbel, Vantine, Echoline) with their reactions; Market board; ticker; "Where did my sales go?" | Ostrel, rivalry meter |
| Rating | Full formula (Q V F M I C Hy); waterfall, counterfactuals, shelf scatter; 3 personas, about 120 lines; focus group | Wavefront, lineage |
| Production | Contract maker, batches with deposit and delivery, rush, restock, holding, defects, discontinue | Own factory, suppliers |
| Offers & events | Bulk order and liquidator with the patience meter; Defect story, Crunch request, Exam-season promo | All others |
| Company | Founder + Chief Engineer + Ops Lead; engineer stepper; Garage → Workshop; loans, overdraft, insolvency clock, post-mortem; year-end report + Expo (3 shows: 2000, 2001, 2002) | 4 more seats, automation |
| Presentation | Power-on, Launch (garage stage), Review reveal, Rival answers, Tier-up, Expo night; fatigue rules; synth sound; era-1 lab tiers 1–2 | Keynote hall, Era Dawn, music pad |
| Shell | Generated scene, rail, top bar, ticker, Codex, Settings, New Game, Save/Load (versioned), Pip's 10 steps | Museum, achievements UI |

**Slice exit test** (all must pass):
1. A new player goes from New Game to the 2002 Expo in about 2 h with no external help, no placeholder art and no console errors.
2. Every set piece can be skipped.
3. Performance on devices:
   - 60 fps on a mid-range Android phone (APK release build on the reference device in `docs/LAYOUT.md` §7) on every screen and set piece.
   - 60 fps on Windows (1920 × 1080 on this PC).
   - A full Board edit updates every gauge in under 16 ms **on that phone**.
4. Works on the phone, tablet and desktop size classes (Compact, Regular, Wide):
   - The layout checklist (`docs/LAYOUT.md` §6) passes with zero R1–R9 violations on every preset in its run matrix.
5. The harness meets the M1 gate targets (below §16's table) on 2000–2002.
6. The user plays 2 hours and signs off.

### 15.2 Build order (milestones)

| Milestone | Content | Exit test |
|---|---|---|
| **M0 Foundations** | (a) `Solderline.Rules`: netstandard2.1, no UnityEngine; bench model, rating, share, awareness, rivals, production, offers; seeded PCG32; own Exp/Log/Tanh. (b) JSON data files with schema validation. (c) xUnit golden files for 20 seeds × 3 years and a byte-identical state hash between the .NET test host and a Unity play-mode test. (d) **Headless harness CLI**: 1,000 seeds with all seven §16 bots (builder call: focused and judge-each added, because T12 and T14 need them), writing reports to `harness/out/`. (e) An editor script that generates the scene, PanelSettings and fonts. (f) **Turntable test**: one Pip 1 shell under the rig with the device-screen render, judged by screenshot against §14. | Tests green. The M0 gate targets (below §16's table) are met on 2000–2002. The turntable screenshot is approved before any screen is built |
| **M1 Vertical slice** | M1a Bench (Board, Shell, gauges, X-ray, auto-arrange). M1b Loop (research, price/launch, production, reviews, sales). M1c Answering market (3 rivals, reactions, Market board, ticker, offers, negotiation, dilemmas). M1d Presentation (6 set pieces, motion, sound, lab tiers 1–2, Pip). M1e Polish (Codex, settings, saves, accessibility, perf). | **Slice exit test (§15.1)** |
| **M2 Rest of Era 1** (2003–2006) | Imaging, Materials, Thermal, Modules, Firmware, Manufacturing, Market Insight; Media Player; Ostrel; Wavefront; rivalry meters; corporate fleet, licensing and press early look; 5 more dilemmas; Industrial Designer and Marketing Lead; Studio tier and keynote hall; teardown; Lineage and Museum shelf; surcharge taught | 7-year E1 run in the harness; playtest of the 2003 colour must-have |
| **M3 Era 2 (Glass)** | Era Dawn + charters; touch layer and slab; Platform; Tablet; carrier exclusive, white-label; own factory; Deal Maker; research queue, auto-restock, price autopilot; Corvane; staff and market gates | No E1 line survives 2010 without a redesign, and the what-changes card predicted it |
| **M4 Era 3 (Sensor)** | Watch, Earbuds (special boards), sealing, suppliers and shortages, forks, offer rules, IPO, acquisitions, Tech Building, Pellucid | Fork choice changes the median-bot outcome by ≥ 10% |
| **M5 Era 4 (Fold)** | Foldable, Console, regions, repair score, fab, Campus, line managers, Zhurav | Late-game sink target T16 |
| **M6 Era 5 (Lens)** | AR Glasses, mass caps, AI must-have, moonshots, Skyline HQ, free play past 2032 | A full campaign of 15–20 h measured in playtest |
| **M7 Replay** | Scenarios, New Game+ and Legacy, challenge modifiers, sandbox, full achievements, generative music, modding notes (and which features editing disables) | — |
| **M8 Mobile** | Android and iOS release work: RenderTexture and thumbnail budgets, low-end profile (touch, safe areas and size classes moved into M1, see docs/LAYOUT.md) | 30 fps on a low-end Android device on the Bench |

**Decision:** M1 is the whole slice, with five internal sub-steps so overnight work can check in each one. No Era 2 work begins before slice sign-off.

---

## 16. Simulation targets (the headless harness must hit these)

**Run setup.** 1,000 seeds per bot unless stated otherwise.
**Bots:**
- *greedy*: best qx per dollar, prices at x ≈ 1.1, researches cheapest-first;
- *cautious*: small batches, prices at ref;
- *careless*: orders 2.5× forecast, prices 20% over ref, no research after 2001;
- *focused*: concentrates on 2 tracks;
- *random*;
- *accept-all*: accepts every offer at its opening;
- *judge-each*: haggles toward the tone band.

| # | Target | Tolerance |
|---|---|---|
| T1 | Rival launch ratings: median 5.5 in every era and band | ± 0.3 |
| T2 | Junk device (0.6 × medians, +20% price) rates below 3.0 | always |
| T3 | Top 10% of greedy-bot launches rate ≥ 8.5; median greedy launch 6.5–7.5 | — |
| T4 | Pip 1 recomputed every build: R 5.5–6.5, unit cost $60–70 | fails the build otherwise |
| T5 | **Open tuning target, not yet met by script.** Bankruptcy by end of 2003: careless 25–45% of seeds; greedy and cautious < 3%; random < 30% | — |
| T6 | Actual rating inside the shown focus-group range | ≥ 90% |
| T7 | Guided opening: cash low point $0.35–0.65M at weeks 8–10; cash back above the starting $1.5M by weeks 20–32; ≥ $3.5M cash at week 53 | — |
| T8 | Mainstream median unit cost stays within ±25% of its 2000 value in real (deflated) dollars, every year | — |
| T9 | Monotonicity: more points at the same price never lowers R; a lower price never lowers V; adding a part never lowers unit cost (builder call: reworded from "never raises unit cost negatively") | property tests, 10k random designs |
| T10 | Lifecycle with live rivals: median product peaks at weeks 12–30 and falls below 25% of peak by weeks 70–90 | — |
| T11 | Cash curve of the greedy bot (median): 2002 ≥ $8M; 2006 ≥ $40M; 2012 ≥ $250M; 2020 ≥ $1.5B (first-pass values, re-set in M0); no year-end with cash > 5 × the best available sink after 2015 | ± 30% |
| T12 | Offer frequency: 1 per 6–10 weeks in E1, 1 per 3–5 weeks after 2010; accept-all never beats judge-each on net worth (p < 0.05); greedy haggling has lower expected value than fair haggling | — |
| T13 | **No dominant strategy**: no single bot or pure strategy (e.g. thin Value volume, Flagship only, one-track research) exceeds 1.5 × median net worth by 2010 across seeds | — |
| T14 | Focused bot finishes 85–90% of the available tree by 2032; nobody finishes 100% | — |
| T15 | Research cash: tier 2 is affordable from start cash; total tree cash ≈ cumulative strong-bot profit ± 40% | — |
| T16 | From 2015 on, the best available sink costs 20–80% of current cash at every year-end | — |
| T17 | Auto-arrange is within 2–5 cells of the best of 200 random-restart packings on 40–60-cell boards | — |
| T18 | Era dawns: a competent bot loses < 40% of revenue in the 2 years after a dawn | — |
| T19 | Paused time logged in playtests: 10–20 min per game year in E1; first campaign 15–20 h | playtest log |
| T20 | Determinism: identical state hash after 1,716 weeks on .NET and Unity (x64; ARM64 in M8) | exact |

**Which targets gate which milestone.**
- **M0**: T1, T2, T4, T6, T7, T9 and T20, on 2000–2002.
- **M1**: adds T3, T10 (peak week only), T12 (E1 frequency and accept-all) and T17. It also adds *slice-horizon* versions of T5 (careless bankrupt by end of 2002 in 15–35% of seeds; missed on purpose since the body-size fix, see TUNING.md) and T13 (no strategy above 1.5 × median net worth at end of 2002).
- **M2**: the full T5, T10 and T13, plus T8 to 2006.
- **M3–M6**: T11 and T14–T19 as each era lands.

---

## 17. Risks and what answers them

| Risk | Answer |
|---|---|
| **The bench is fiddly, not fun** | M1a playtest first: a valid board in under 3 min. T17 measures the packer gap. If manual placement never beats auto-arrange, add geometry rules; if it wins by a lot, improve the packer. |
| **The grid is a chore at hour 15** | Earned automation and line managers (§11.6). Target: Bench time below 35% of play after hour 10. |
| **Procedural devices look cheap** | The M0 turntable test gates all screen work. Fallbacks: the DeviceLit shader, then CC0 materials. |
| **The per-axis rating feels opaque** | Cause lines name the axis and the median rival. Playtest: ≥ 70% of "predict the next rating within ±1" answers correct by hour 2. |
| **The lifecycle tail is too long** | T10 with live rivals. Knobs: Fresh and δ. |
| **Overspending is never punished** | T5 is open (§12.2). Test it with live rivals in M0. |
| **Bench and market constants drift apart** | T4 recomputes Pip 1 and the medians on every build. |
| **Offers become free money** | T12; every offer has a costly branch. |
| **Floating-point determinism** | Our own Exp/Log/Tanh plus hash tests. Q32.32 fixed point only if the hashes diverge. |
| **UI Toolkit cost** | M1a stress screen: a 300-cell board, 12 charts and 200 particles at 60 fps. |
| **Scope drift overnight** | Milestones gate on exit tests. Nothing from M2+ enters M1. |
| **Originality** | Check every screen against the notes: no desktop-OS frame, no office-box diorama, no shared names or text. |

---

## 18. Answers to ANALYSIS §10.4

| # | Question | Answer (section) |
|---|---|---|
| 1 | Time scale | 1× = 12 s/week, 2× = 6 s, 3× = 2.5 s, Skip ≤ 0.25 s. 2000–2032 (2010 short start). Campaign 15–20 h; sessions 45–90 min (§3) |
| 2 | Opening | $1.5M cash, −$750k floor. Pip 1 costs $65.3 and sells at $149. First batch 10k units, tooling $35k. Cash low $0.50M at week 9, $4.86M at week 53 (§12) |
| 3 | D_seg(t) | D0 × logistic adoption × mix × season × shock × decline. Handset 38k buyers/week in 2000 (Mainstream 15.2k), G = 6. New categories use U0 = ln 5 for 2 years (§7.1) |
| 4 | RP | 4 × N^0.55 × (0.5 + 0.1 × skill) × morale × (1 + 0.05 × Lab), plus 10 × era per launch. 6.6/week in 2000, 64/week in 2032 (§6.4) |
| 5 | Awareness counted twice | Now only the consideration weight A in the share (§7.3) |
| 6 | Marketing → p | 0.04 × (1 − e^(−M/(0.3 × D))), saturating. Launch venues add p 0–0.10 for 4 weeks (§7.4) |
| 7 | Offers | Weighted triggers; spawn if rand < min(0.35, Σw); at least 5 weeks apart; at most 3 open. Patience cost 20 + 200 × (A/Res − 1); a walk costs −1 relationship (§10) |
| 8 | Rival AI | Cadence 16–52 weeks; band by opportunity; tech at frontier minus lag; greedy design to qx = ambition; price = markup clamped to the band; reactions on 8-week cooldowns scaled by rivalry (§7.5) |
| 9 | Phone layout | 8 mm grid from W/H/T, 11 fit rules, battery = largest free rectangle, soft throttle up to 1.4 C (§5) |
| 10 | Calibration | [script] rival median 5.56, junk 1.8, strong 8.2, Pip 1 5.9; T1–T3 (§8.2) |
| 11 | 3D budget | < 20k triangles, 4 materials. Turntable 1024² (512² on mobile). Thumbnails 256² (128²), LRU of 96 (48) (§14.4) |
| 12 | Unverified reference items | Our own values instead: 6 facility tiers, 15 dilemmas, 11 offers, decay that emerges (no hard window), salaries in §11.1, venue costs in §7.4 |

---

## 19. Decisions log

| Call | Chosen | Rejected, and why |
|---|---|---|
| Base | Depth draft (grid, soft heat, deterministic offers, checked opening) | Slider-over-volume benches: a form, not a puzzle |
| Quality | Per-axis ratios against 52-week medians, capped at 2.0 | Summed S against E × 1.22: becomes a processor contest |
| Fit | Shortfall-only, max +0.25 | TVD: double-counts against per-axis Q |
| Must-haves | Own term, −0.6 each, cap −1.8, shown a year ahead | Folded into F: the cause gets lost |
| Part costs | Points ×1.40 and cost ×1.10 per tier; deflation 0.86^age | ×1.45 cost per tier, or deflation plus a learning curve: prices balloon or are discounted twice |
| Heat | Soft throttle, hard fail at 1.4 C | Hard H ≤ C: rules out hot flagships |
| Negotiation | Deterministic acceptance with tone bands | Dice on fair asks |
| Opening | $1.5M, −$750k floor | $400k with a reach throttle |
| Research | About 140 tiers, h ≤ 5, forks, cannot finish | ×13 RP / ×30 cash multipliers; 190 tiers |
| Campaign | 2000–2032, plus a 2010 start | Long mode to 2052 |
| Slice | 1 category, 6 tracks, 3 rivals, 3 personas, 2 offers, 3 dilemmas | All of Era 1 |
| Lab | Flat Painter2D lab with a spring tier-up | A procedural 3D room |
| Automation | Earned by doing | A Campus-tier unlock |
| Legacy | 10 × sqrt(value / $10M) plus charters | sqrt(valuation / $1M) |
| Title | *Solderline* | *Shipped*, *Benchmark Street* |

---

## 20. Open questions for the product owner

These are only the questions whose answer changes what gets built. Each one has a proposed default, which the builder will use if there is no answer by the milestone shown.

| # | Needed by | Question | Proposed default |
|---|---|---|---|
| 1 | **M1** | **How does announcing a product and building hype work?** §7.6 ("hype builds if announced"), the Hy term, the Launch modal's "hype readout" and the keynote's "hype meter … +opening reach" all assume an announce action, but nothing defines it: when you can announce, how hype grows, or what it adds to awareness. | M1 has no announce action. Hy is coded but always 0, and the hype meter shows the venue's p_launch. Announcing arrives in M2 with the café dilemma: a toggle from Prototyping on, with hype = R_est midpoint + 0.5 × venue tier, and +0.01 A0 per announced week (cap +0.04). |
| 2 | **M1** | **Li-ion strictly beats NiMH.** It is cheaper per Wh ($1.05 against $1.10), 67% denser and 61% lighter, and both are dated 2000. That makes E1's "battery chemistry is a choice" an empty choice. | Li-ion t2 at $1.60/Wh, so NiMH stays the cheap Value option. Pip 1 (NiMH) is unaffected. |
| 3 | **M1** | **What should Difficulty do on the New Game screen?** It is listed there but never defined, and challenge modifiers (§11.8) partly overlap it. | Remove Difficulty. Challenge modifiers (M7) are the only difficulty control. |
| 4 | **M3** | **Tier dates after the hand-set E1 tiers leave multi-year gaps.** The §6.3 formula is anchored at t2, so it gives Silicon t6 2006 → t7 2013, Process t4 2005 → t5 2013, Display t5 2005 → t6 2009 and Cells t4 2004 → t5 2008. That is a 7-year Silicon drought across the Glass dawn. | Re-anchor at the last hand-set tier h: date(L) = d_h + (last − d_h) × ((L − h)/(N − h))^1.3. This moves tiers into cheaper eras, so the T14 and T15 scripts must be re-run. |
| 5 | **M3** | **Several era-rule formulas are missing.** (a) How screen-to-body feeds BUILD (E2). (b) How app count grows and how it feeds FEATURES, and whether rivals license Platforms (E2). (c) Camera-bump depth per stack and what "unless T grows" means (E3). (d) Region band mixes, must-haves, and which bands are "regulated" (E4). (e) Whether the Repair Pioneer perk does anything, now that persona weights must average 1 so the headline equals R. | Write them into `eras.json` as each era's milestone starts, and check them with T18. |
| 6 | **M2–M6** | **Per-category data is only written for Handset.** Missing: ω keyframes, Med0 and g for every other category; price bands for Earbuds, Console and AR Glasses; bands and band mix for the Foldable form factor. | The designer writes each category's rows with its milestone. Until then the category copies Handset ω, and T1 must pass before sign-off. |
| 7 | **M4** | **Valuation and "health" have no formulas**, yet IPO (≥ $2B), acquisitions, Line buyout, takeover offers and Legacy all use them. | Valuation = net worth + 8 × trailing-year profit, floored at net worth. Health = the line's trailing 52-week share ÷ its peak share. |
| 8 | **M3** | **What is in the 2010 short start?** Known tiers and mastery, the starting products, and the rivals' state are all undefined. | Run the greedy bot headless from 2000 to 2010 on the chosen seed. Keep the world (rivals, medians, tier dates). Give the player a fresh company with every tier dated ≤ 2006 known, no mastery, $12M and 6 engineers. |
| 9 | **M2** | **Holiday policy** is named once (§11.1, as a morale lever) and nowhere else. Should it be built or cut? | Cut it. Morale moves only through events (the builder call in §6.4). |
| 10 | **M1** | **Should a product's dealbreakers (F) grow as it ages?** §7.3 recomputes only Q, V and M weekly, so a product never picks up an F penalty as medians rise past it. Q already captures that decline. | Keep the spec as written (F frozen). The question is listed because recomputing F would change the share code. |
