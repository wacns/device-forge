# DeviceForge design draft: the progression and longevity angle

Date: 2026-12-21. Author angle: **progression and longevity** (hour 1 to hour 30). It is a complete design, weighted toward eras, mastery, vertical integration, late-game decisions, automation, scenarios and New Game+.

Inputs: `research/ANALYSIS.md` and the notes in `research/notes/`. Every number below is ours: a first guess to be checked in the headless simulation harness. Where this draft keeps or changes a formula from ANALYSIS §6.3, it says so (**kept** or **changed**) so that drafts can be compared.

Currency is a generic "$". The calendar is fictional but shaped like history. Brands, people and products are invented.

---

## 1. Fantasy, hook and title

**Fantasy.** You start in 1999 with a soldering iron, a garage and one idea for a pocket phone. Over 36 years you grow a hardware house that designs its own chips, runs its own platform and, if you choose, builds its own fab, while the rules of the market change under you every era.

**Hook.** Every device is a physical puzzle you can see and hold, and every launch is a bet whose score explains itself. Every era then takes away the strategy that won the last one.

**Working title: *Ship Date*.** It names the moment the whole game builds toward (commit, launch, verdict) and it works on a box. The product family tree inside the game is called the **Lineage Wall**. "DeviceForge" stays the code and repo name. The title needs a trademark search before it is used publicly.

---

## 2. Pillars

| # | Pillar | In practice |
|---|---|---|
| 1 | **The bench is the game** | Every characteristic moves cost, score, heat, power and volume at once, on a live 3D model. No 90-step sliders. |
| 2 | **Every number explains itself** | Rating, sales, offers and rival moves carry a free "why" breakdown with causes. |
| 3 | **The market answers back** | Value is relative to rivals, segments and the era; rivals react; nothing stays good forever. |
| 4 | **Each era changes the rules** | Eras add categories, must-haves, constraints and strategic layers, and retire old ones. |
| 5 | **Late game is decisions, not waiting** | Big money buys options with trade-offs (fab, platform, IPO, moonshots); automation removes repetition you have mastered. |
| 6 | **Respect the player** | Local only, no ads, no purchases; presets, duplicate, restock, free time controls; failure that teaches and can be recovered from. |

---

## 3. Time and pacing

### 3.1 Clock

- **Simulation tick: one week.** The rules assembly advances in whole weeks. The UI interpolates days for animation only. A year has 52 weeks: 4 quarters of 13 weeks, and 12 "months" on a 4-4-5 pattern for payroll and reports.
- **Speeds** (real seconds per in-game week):

| Speed | Seconds / week | One year takes | Use |
|---|---|---|---|
| Pause | 0 | - | All design, pricing and negotiation is allowed while paused |
| 1× | 10 s | 8.7 min | Launch weeks, early game |
| 2× | 5 s | 4.3 min | Normal play |
| 3× | 2.5 s | 2.2 min | Waiting on research or sales |
| Skip to next event | up to 0.25 s | - | Runs until something needs you (offer, finished research, stock-out, launch, era news) |

- **Auto-pause rules** (each can be toggled in settings): a new offer, a finished development, reviews arriving, stock under 2 weeks of sales, cash under the overdraft warning line, an era dawn.
- **Speed does not change outcomes.** The simulation is identical at every speed. Deadlines are in in-game weeks, and offers pause while the game is paused.

### 3.2 Campaign

| Item | Value |
|---|---|
| Start | Week 1 of 1999 (standard scenario) |
| Campaign end | Week 52 of 2034: 36 years, 1,872 weekly ticks |
| After the end | "Legacy review" screen, then continue without limit (endless) or retire into New Game+ |
| Target first campaign | 18 to 24 hours |
| Target total | 30+ hours: one campaign, plus scenarios and one New Game+ run |
| Target session | 45 to 90 minutes. Natural stopping point: the year-end report, which is also the autosave and a "come back here" summary |

**Closing the time budget.** At a mix of 30% 1×, 50% 2× and 20% 3×, a week averages 6 s of running time, so 1,872 weeks take about 3.1 hours of running clock. The rest is paused decision time. A device design takes 3 to 6 minutes; with 1 to 2 launches a year early and 5 to 8 a year late (several lines and categories), plus reviews, offers and the year-end, paused time averages about 30 minutes per in-game year. 36 × 30 min = 18 h, plus 3 h of running, gives about 21 hours. The harness must log real paused time from playtests to confirm this.

**Length modes** (separate from difficulty): *Standard* as above. *Long* stretches the calendar: each era runs 1.5× as many years (campaign 1999 to 2052), research tiers have 1.4× RP, and E_seg grows at the 1.5th root of its standard yearly rate. *Short* starts in 2006 (Touch era) and ends in 2026.

### 3.3 What it feels like

| Moment | Feel | What happens |
|---|---|---|
| **First 10 minutes** | "I built a thing and people judged it." | A pre-filled handset; you change colour, battery and price under the hint strip; garage demo at about minute 6, reviews at 8, first sales week at 9, first research tier at 10. |
| **First hour** | "I understand the levers, and the market moves." | 1999 to mid-2001: three handsets (one via duplicate), first restock, first negotiated retail deal, first dilemma, a rival price cut, the Workshop, the first year-end and Expo. Pocket Player unlocks. |
| **Hour 5 to 6 (2006 dawn)** | "Everything I knew is wrong." | Keypad phones lose must-haves; phones need an OS (license or build); the player starts to decline. A deliberate crunch before line managers exist. |
| **Hour 10 (about 2011)** | "I run a company, not a phone." | Three categories, 20 to 40 staff, own OS v2, carrier deals, a copycat rival, auto-restock. You plan in years: which line to refresh, which to let die. |
| **Hour 20 (about 2024)** | "My bets are huge and mine." | Own chips, perhaps a fab under construction, IPO guidance, ecosystem fights, repairability rules. Repetition is automated; you spend time on charters, deals and flagships. |
| **Hour 30** | "Again, but differently." | New Game+ with legacy perks and challenge modifiers, or a scenario (Late Entrant, Fallen Giant, Spatial Bet). |

---

## 4. Device categories, eras and rule changes

### 4.1 Eras

Each era is **one data record**: date range, category unlocks, must-have checklists per segment, segment-profile keyframes, D_seg parameters, new research tracks and tier date gates, new offer and event types, rival behaviour changes, and the era's three charters (§11.6). Widening the game means adding records, not rewriting the simulation.

| Era | Years | Name | New categories / form factors | Rule changes (the point of the era) |
|---|---|---|---|---|
| I | 1999-2005 | **Pocket** | Handset (bar, keypad); Flip form factor 2001; **Pocket Player** 2001 | **Reach is the bottleneck.** You sell through a few shops; retail deals grow reach. OS is bundled firmware (no platform layer). Endurance dominates Everyday and Value. The Business segment exists (full keyboards). |
| II | 2006-2012 | **Touch** | Slab touch form factor 2007; **Tablet** 2010 | **Platform layer:** every handset and tablet must run an OS. License one from a rival (per-unit fee) or found your own (an OS team; ecosystem score grows with installed base). Pocket Player demand falls 25% a year from 2008. Carriers appear as a channel (exclusivity offers). Business segment merges into Flagship in 2012. |
| III | 2013-2019 | **Silicon** | **Watch** 2014; **Earbuds** 2017 | **Heat becomes the binding limit** (thin bodies, fast chips). **Own chip design** (fabless) unlocks. Suppliers get allocations and shortages; integrated rivals keep their best chips for themselves. **Ecosystem bonus** for owning several categories on one platform. Camera weight in segment profiles rises sharply. |
| IV | 2020-2026 | **Fold** | **Handheld Console** 2020; Fold form factor 2021 | **Supply shock** (2021, scripted era event, then random shortages). **Own fab** megaproject. **Repairability regulation**: from 2023, Everyday and Value need a repair score ≥ 5 in the regulated region. Repair score (0-10) is derived on the bench: +3 replaceable battery, +2 screwed (not glued) shell, +2 modular camera, +3 parts-programme toggle, each with a volume or cost price. Take-back programmes as an option. IPO becomes available. |
| V | 2027-2034 | **Ambient** | **Glasses** 2027 | **On-device AI compute** (neural units) becomes a must-have. Glasses have extreme heat and weight limits. Privacy regulation events. Moonshot research. Rivals consolidate (mergers). |

### 4.2 Categories

| Category | Unlock | Gate besides date | Segments | Character |
|---|---|---|---|---|
| Handset | Start | - | Value, Everyday, Flagship; Business (to 2012); Creator (2016+) | The deepest bench. The vertical-slice category. |
| Pocket Player | 2001 | 15,000 handsets shipped, or 2002 | Value, Everyday, Audiophile | A simple bench (storage, battery, audio, body). It teaches running two lines, then dies; the player must decide when to let it go. |
| Tablet | 2010 | Own or licensed touch OS; Display track tier 5 | Value, Everyday, Pro | A big screen: weight, battery volume and display cost dominate. |
| Watch | 2014 | Handset mastery (Assembly) 3 | Fitness, Everyday, Luxury | Tiny volume, sensors, all-day endurance. Ecosystem pull: sells best paired with your handset. |
| Earbuds | 2017 | Watch shipped, or 2018 | Value, Everyday, Premium | High volume, low margin, defect-sensitive. The Ops automation showcase. |
| Handheld Console | 2020 | Silicon tier 8 | Family, Enthusiast | Active cooling allowed. Performance-heavy. A games-catalogue term uses your platform score. |
| Glasses | 2027 | Display tier 8 and own chip | Early Adopter, Pro | Heat ≤ 1.5 W and weight ≤ 80 g hard caps. Moonshot-adjacent. |

### 4.3 Must-haves (handset)

A missing must-have costs **−0.6 rating each, to a maximum of −1.8** (term M in §8). Must-haves are shown on the bench as a checklist with dates **one year in advance** ("From 2003: camera expected in Everyday"). This is the main tool for making old designs obsolete with a visible cause.

| From | Segment(s) | Must-have |
|---|---|---|
| 2002 | Everyday, Flagship | Colour display |
| 2003 | Flagship | Camera |
| 2004 | Everyday | Camera |
| 2008 | Everyday, Flagship | 3rd-gen radio, Wi-Fi module |
| 2009 | Everyday, Flagship | Touch slab or slider form; app platform (OS ecosystem score ≥ 20) |
| 2010 | Value | Colour active display |
| 2012 | All | 14 h typical-use endurance |
| 2015 | Flagship | Biometric unlock |
| 2016 | Flagship | Water seal tier 2 |
| 2017 | Flagship | 2+ camera modules |
| 2021 | Everyday, Flagship | 5th-gen radio |
| 2021 | Flagship | High refresh display (≥ 90 Hz) |
| 2023 | Everyday, Value (regulated region) | Repair score ≥ 5 |
| 2028 | Everyday, Flagship | Neural unit tier 2 |

### 4.4 Era transitions as events

Each era opens with an **Era Dawn** moment (§13.3). The board offers three **Era Charters** (pick one; §11.6). A "what changes" card applies each new rule to your current line-up ("Ember 7 will miss 2 must-haves in 2009"). Must-haves land in stages over 2 to 3 years, so no line dies without warning.

---

## 5. The bench

### 5.1 Aspects and score

The bench scores a device on six **aspects**. Every characteristic feeds one or two of them. The aspect mix is what segments judge (fit), and the sum is the device score S.

| Aspect | Short | Fed by |
|---|---|---|
| Performance | PRF | chip tier × clock, storage |
| Display | DSP | display tech, screen area, pixel density, refresh |
| Endurance | END | derived: battery energy ÷ average power |
| Imaging | IMG | camera tier and module count |
| Build | BLD | material, size fit, thinness, weight, form factor |
| Connect & Features | CNF | radio, modules, OS ecosystem |

`S = (Σ aspect points) × Π m_k`. The m_k are displayed multipliers: cooling margin over 20% gives ×1.03, the ecosystem bonus up to ×1.05, and the thermal throttle at a margin under 5% gives ×0.95 on PRF only. **Kept** from §6.3b.

**Tier economics** (**changed** from §6.3b, because our tiers are few and long):
- Unit cost of a tier part when introduced: `c(t) = c0 × 1.30^(t−1)`.
- Points of a tier part: `s(t) = r × c0 × 1.55^(t−1)`. r is 2 by default, 3 to 5 for "efficient" parts (marked with a spark icon) and 0.5 to 1 for necessities.
- Learning curve, **kept** from §6.3d: `cost × max(0.6, 1 − 0.08 × (year − y_intro))`.
- A new tier therefore costs about 2× the mature previous tier at launch for 1.55× the points: worse value at first, better within about 4 years. Early adoption is a choice (first-ever innovation bonus against margin).
- The market bar fallback E grows **×1.14 a year** (**changed** from 1.22), matched to a core tier about every 3 years (1.55^(1/3) ≈ 1.157). A player who keeps researching stays slightly ahead of the bar; one who stops falls behind at about 14% a year.

### 5.2 Handset characteristics

1999 values are where the game starts. "Cap" is the late-game research limit. Volumes are in cm³, heat in sustained watts, power in average mW of typical use.

| # | Characteristic | Range: start → cap | Raised by | Unit cost | Points | Heat | Power | Volume |
|---|---|---|---|---|---|---|---|---|
| 1 | Height H | 90-175 mm, step 1 | (free) | via shell area | BLD size fit | - | - | sets V_int |
| 2 | Width W | 42-82 mm, step 1 | (free) | via shell area | BLD size fit | - | - | sets V_int |
| 3 | Thickness T | min 20 → 6.5 mm, max 26 | Assembly | via shell area | BLD +2.5/mm under era reference, −1.5/mm over | - | - | sets V_int |
| 4 | Packing efficiency η | 0.45 → 0.80 (not a slider) | Assembly | - | - | - | - | `V_int = H·W·T/1000 × η` |
| 5 | Shell material | 6 tiers: moulded plastic, soft-touch polymer, aluminium frame, glass sandwich, ceramic, titanium | Materials | $0.012/cm² ×1.30^(t−1) of surface | BLD s(t), c0-ratio 3 (efficient) | conductivity 0.008, 0.009, 0.016, 0.011, 0.010, 0.013 W/cm² | - | wall 1.2 → 0.6 mm |
| 6 | Form factor | bar-keypad, keyboard, flip (2001), slider (2004), touch slab (2007), fold (2021) | Assembly / Modules | +$0 / 4 / 6 / 7 / 5 / 60 | BLD +0 / 3 / 8 / 6 / 10 / 25 (era-scaled) | fold +0.2 | - | keypad 6, keyboard 9, hinge 3, slider 4, fold 8 |
| 7 | Display tech | 8 tiers: mono segment, mono matrix, passive colour (2001), active colour (2003), touch panel (2007), emissive (2010), adaptive emissive (2018), micro-emitter (2028) | Display | $2.0/in² × 1.30^(t−1) | DSP 4.0/in² × 1.55^(t−1) | 0.04/in² | 15, 25, 60, 80, 90, 70, 55, 40 mW/in² | `area cm² × 0.45` |
| 8 | Screen diagonal | 1.0 in → fit limit | Assembly (screen-to-body 0.30 → 0.93; bezel 6 → 1 mm) | via display tech | via display tech | via tech | via tech | via tech |
| 9 | Pixel density | 80 → cap 110 / 140 / 180 / 230 / 300 / 400 / 500 / 600 ppi by Display tier | Display | +0.4% panel cost per ppi over 80 | DSP × (ppi / era ref)^0.5 | - | +0.1% per ppi | - |
| 10 | Refresh rate (era IV) | 60 / 90 / 120 / adaptive | Display tiers 9-10 | +$3 / 6 / 9 | DSP +6% / 10% / 14% | - | +12% / 20% / 8% display power | - |
| 11 | Chip tier | 1-12 (supplier catalogue in eras I-II, own design later) | Silicon | $9 × 1.30^(t−1) | PRF 22 × 1.55^(t−1) | 0.25 W × 1.35^(t−1) × node factor | 15% duty × heat | board 6 × 0.92^(t−1) |
| 12 | Clock | 70-130% of nominal | (free) | binning: +1% defects per 10% over 100 | PRF × clock | × clock^2.2 | × clock^1.6 | - |
| 13 | Storage | log slider to cap 2 MB → 4 TB (8 tiers) | Storage | $/GB falls 30% a year | PRF and CNF: 3 × log2(GB / era ref) | - | - | 0.5 |
| 14 | Battery | 400 mAh → volume limit; energy density 230 → 750 Wh/L (8 tiers) | Power | $1.60/Wh in 1999, learning curve to $0.15 | END (derived, below) | - | - | `Wh / density × 1000` |
| 15 | Radio | 6 generations: voice (start), data (2002), 3rd (2006), 4th (2012), 5th (2020), 6th (2030) | Radio | $6, 9, 14, 20, 28, 40 | CNF r = 2 | 0.15 → 0.9 W peak | 45, 60, 80, 90, 95, 85 | 6 → 3 |
| 16 | Camera tier | 10 tiers from 2002 | Imaging | $4 × 1.30^(t−1) per module | IMG s(t) for the first module; 60%, 40%, 25% for modules 2-4 | 0.1 W per module while active | 10 per module | 0.8 × 1.15^(t−1) per module; may protrude 2 mm (BLD −2) |
| 17 | Camera modules | 0-4; max 1 until Imaging 5, 2 at 5, 3 at 7, 4 at 9 | Imaging | per module | as above | as above | as above | as above |
| 18 | Thermal | none, graphite sheet, copper spreader, vapour chamber (fan: console and glasses only) | Thermal | $0, 1, 3, 6 | - | cooling +0, +0.5, +1.0, +1.8 W | - | 0, 0.2, 0.6, 1.2 |
| 19 | Modules (toggles) | vibration, stereo speakers, Wi-Fi (2003), positioning (2007), contactless (2011), wireless charge (2012), biometric (2013), water seal 1-3 (2014+), neural unit 1-3 (2025+), satellite link (2029) | Modules (one-level unlocks) | $1-12 each | CNF r = 2; some are must-haves | 0-0.4 W | 0-40 | 0.3-2.0 |
| 20 | OS (era II+) | licensed (pick a licensor) or own OS version | Platform | licence fee $6-25 per unit, or $0 for own | CNF + ecosystem score / 10 | - | - | - |
| 21 | Look | two colour zones + accent, finish (matte, gloss, brushed, textured), logo on 1 of 3 anchors, model name | (cosmetic unlocks by Materials) | $0-1 | none, except the Lineage bonus (§5.5) | - | - | - |
| 22 | Base build | (not a slider) | Manufacturing | $14 in 1999 (board, assembly, box, charger), −3% a year; × 1.12 at a contract manufacturer | - | - | - | - |

**Segment ideals (handset, 1999 keyframe).** Aspect mix used by F (§8), and the starting bar E0:

| Segment | PRF | DSP | END | IMG | BLD | CNF | E0 |
|---|---|---|---|---|---|---|---|
| Value | .15 | .10 | .35 | 0 | .20 | .20 | 70 |
| Everyday | .20 | .15 | .30 | 0 | .20 | .15 | 100 |
| Flagship | .25 | .20 | .15 | 0 (.10 from 2003) | .25 | .15 | 160 |
| Business | .20 | .10 | .25 | 0 | .15 | .30 | 140 |

Later keyframes move weight toward IMG and DSP (Flagship 2017: .20 .20 .10 .25 .15 .10).

**Derived Build terms** (era- and segment-specific ideals live in the era record):
- Size fit: `12 × (1 − min(1, |H − H*| / 40 + |W − W*| / 20))`. Ideals H*×W* move from 108×46 (1999 Everyday) to 115×60 (2010) to 150×71 (2020).
- Thinness: +2.5 per mm under the era reference thickness T_ref (22 mm in 1999, 11 in 2010, 8.5 in 2020), −1.5 per mm over it.
- Weight (from material density and component masses): −1 per 10 g over the segment ideal.

**Endurance:**
- `hours = 0.85 × Wh / P_avg`, where `P_avg = 0.010 W + display + chip + radio + modules`.
- `END = 40 × (hours / H_ref)^0.7`, with H_ref = 24 h (1999), 12 h (2008), 16 h (2015) and 20 h (2025).
- Hours are shown in big numbers, since players understand them directly.

### 5.3 Physical-fit rules

| Rule | Check | Over the limit | Near the limit |
|---|---|---|---|
| Volume | Σ component volumes ≤ V_int | Invalid: the fill bar turns red and parts shown in the cutaway overlap | Fill 90-100%: "tight packaging", +1 week of development, +1 pp defects |
| Screen | screen w ≤ W − 2·bezel, h ≤ H − chin, area ≤ s2b × H·W | Invalid: the screen outline clips on the model | - |
| Heat | sustained heat ≤ cooling, where cooling = surface cm² × material conductivity + thermal tier W | Invalid | Margin under 5%: PRF ×0.95 throttle and a "runs warm" review line. Margin over 20%: ×1.03 and −1 pp defects |
| Power | peak draw ≤ Wh × discharge rate (2C → 5C by Power tier) | Invalid. This rarely binds on handsets; it matters on consoles and glasses | - |
| Stack | T ≥ cell 3.0 + display 1.5 + board 1.2 + 2 × wall | The thickness slider will not go lower; a tooltip names the thickest layer | - |
| Weight caps | watch ≤ 70 g, glasses ≤ 80 g | Invalid | - |
| OS minimums | chip tier and storage ≥ the OS version's minimums | Invalid with a "needs" chip | - |

**Worked check (the 1999 starter handset, "Ember 1").**
- Body: 112 × 47 × 21 mm, plastic. V_int = 110.5 × 0.45 = 49.7 cm³.
- Volume: battery 850 mAh = 3.15 Wh at 230 Wh/L = 13.7 cm³; display 1.6" = 3.6 cm³; board 6; radio 6; keypad 6; speaker and vibration 3. Total 38.3 cm³, a 77% fill.
- Heat: about 0.45 W sustained against cooling of 172 cm² × 0.008 = 1.38 W, a margin of 3×. Heat is not the early constraint; volume and cost are. By 2015 a thin glass flagship (surface 250 cm² × 0.011 = 2.75 W, plus a 1.0 W spreader) faces a chip near 3 W, and heat becomes the puzzle, as the Silicon era intends.
- Endurance: P_avg = 10 + 31 (display) + 37 (chip) + 45 (radio) = 123 mW, giving 21.8 h and END = 40 × (21.8/24)^0.7 ≈ 37.
- Score: PRF 25, DSP 8, END 37, BLD 19 (material 6, size fit 10, thinness 2.5), CNF 16, so S ≈ 105. Its mix sits at L1 distance 0.18 from the Everyday ideal.

### 5.4 Development time, presets, duplicate, variants

- **Development time:** `weeks = 6 + 1 per tier above your previously shipped best + 2 for a new form factor`, × (1 − up to 0.40 from the engineering pool and lead). A batch can be ordered during development; units arrive at max(development end, order + lead time), and launch happens on arrival.

- **Duplicate last model** is one click on the line card. It copies everything, increments the name (Ember 2 → Ember 3) and marks the new model as a successor. It exists from the first device.
- **Presets:** up to 20 per category, saved locally with a thumbnail.
- **Derive variant:** *Lite* drops two chosen parts by one tier and prices about 25% lower. *Pro* raises them. Variants share tooling (half the tooling cost) and count as one line for cooldown purposes.
- **Successor diff:** the bench shows "+18% PRF, −3% END against Ember 6". Under 10% total gain triggers the "no real upgrade" context term (§8), which is shown before launch.

### 5.5 The Lineage bonus (longevity hook)

A model declared as a successor keeps a series name (Ember, Ember 2 ...). If a series ships three or more generations with the same colourway family and each one rates 7.0 or higher, it earns **series recognition**: +0.1 rating per qualifying generation, to a maximum of +0.4, and +10% starting awareness. One bad generation (under 6.0) halves it.

### 5.6 How other categories differ

| Category | Different characteristics | Binding constraint |
|---|---|---|
| Pocket Player | no radio or camera; storage is king; audio DAC tier (Audio track); scroll-ring or touch input | volume (storage plus battery) |
| Tablet | screen 7-13 in; stand or keyboard accessory; no thickness bonus beyond 6 mm | battery volume vs weight (ideal 450-650 g) |
| Watch | round or square face; strap material; sensors (heart, oxygen, temperature: Sensors track) | volume under 12 cm³; END in days |
| Earbuds | case battery; noise cancellation tier (Audio); fit sizes | defect rate (returns dominate) |
| Handheld Console | active fan allowed; controller layout; detachable option; games catalogue term from your platform | heat and power (fan noise reduces BLD) |
| Glasses | optics tier (Optics track); waveguide or birdbath; frame weight | heat ≤ 1.5 W and weight ≤ 80 g |

Each category reuses the bench, the aspect model and the fit engine. A category is data: characteristics, constraints, aspect weights and segments.

---

## 6. Research

### 6.1 Tracks

| Track | Class | Tiers | Date gates (first → last) | Raises |
|---|---|---|---|---|
| Assembly | core | 10 | 1999 → 2028 | packing η, minimum T, bezel, screen-to-body, flip/slider/fold |
| Display | core | 10 | 1999 → 2030 | panel tech, ppi cap, refresh |
| Silicon | core | 12 | 1999 → 2032 | chip tiers you can integrate (bought) or design (own chip) |
| Power | core | 8 | 1999 → 2029 | energy density, discharge rate, fast charge |
| Imaging | core | 10 | 2002 → 2031 | camera tiers, module count |
| Platform | core | 10 | 2007 → 2033 | own OS versions, ecosystem tools, developer programme |
| Process | core | 6 | 2013 → 2031 | node step: heat ×0.82, chip cost ×0.9 (own chip only) |
| Materials | support | 6 | 1999 → 2027 | shell tiers, finishes |
| Radio | support | 6 | 1999 → 2030 | radio generations |
| Storage | support | 8 | 1999 → 2030 | storage caps |
| Thermal | support | 5 | 2006 → 2024 | spreaders, fan |
| Modules | support | 14 one-level | 2001 → 2029 | feature toggles |
| Audio / Sensors / Optics | support | 6 each | from their category unlock | category-specific parts |
| Manufacturing | company | 8 | 1999 → 2026 | factory unlocks, QA, line speed |
| Market Insight | company | 5 | 1999 → 2018 | pre-launch estimate precision, rival intel |

In total about 140 tiers. ANALYSIS measured about 3,000 steps in a reference game; we have under 5% of that, and each tier is a visible change on the bench.

**Forks** are a replay hook. Four tracks split once. You research one branch first, and the other then costs ×1.5. The choice gives each run a different signature.

| Year | Track | Branch A | Branch B |
|---|---|---|---|
| 2010 | Display | Emissive (efficient, costly, deep blacks) | Bright backlit (cheap, outdoor-readable) |
| 2015 | Power | Density (more Wh per cm³) | Fast charge (END counts charging speed; smaller batteries) |
| 2016 | Silicon | Big cores (PRF, hot) | Many efficient cores (END, cool) |
| 2018 | Imaging | Computational (needs neural units; small modules) | Optical (bigger modules, more volume) |

### 6.2 Costs (formulas and constants)

- **RP per tier** (**changed** from linear, because tiers are few): `rp(L) = round(20 × (L − 1)^1.55)` for core tracks, × 0.6 for support and company tracks, × h(era of the tier's date gate) with h = 1, 3, 5, 8, 13. Era I is deliberately generous with RP (cash is the early limit); from era II on, RP is the binding pace. The capstone (last tier) is × 1.6 and grants a visible reward (a form factor, a category gate or an achievement).

| L | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| core base rp (h = 1) | 20 | 58 | 110 | 171 | 242 | 321 | 408 | 503 | 604 | 709 | 822 (× 1.6 = 1,315 as capstone) |

- **Cash per tier** (form **kept**, constants **changed**): `cash = K_track × rp_base^1.5 × g(era of the tier's date gate)`, using the base rp before h.
  - K = 500 (support and company), 700 (core), 900 (Display, Imaging, Platform).
  - g = 1, 2.5, 6, 14, 30 for eras I to V.
  - Checks: Assembly tier 2 = 700 × 89 = **$63k** (affordable from $400k start cash); Silicon 12 = 700 × 47,700 × 30 ≈ **$1.0B**, about 5% of late annual profit.
- **Research time:** `weeks = 2 + L`. The tier runs in a lab slot. Slots: 1 (Garage), 2 (Workshop, Loft), 3 (Tech Park), 4 (Campus), 5 (Spire).
- **Queue:** from Lab tier 2, up to 3 queued tiers start automatically when a slot frees and RP and cash are available. This is the first automation reward.

### 6.3 RP generation

`RP/week = Σ_researchers (1 + 0.4 × skill) × (0.6 + 0.4 × morale) × (1 + 0.08 × labLevel) + Σ lead bonuses`

- Researchers are headcount with an average skill from 1 to 10, not individuals. Skill rises +0.1 per year with the training budget on, and the facility tier caps it (Garage 4, Workshop 5, Loft 6, Tech Park 7, Campus 8, Spire 10).
- Morale runs from 0 to 1 (policy: normal 0.9, crunch 0.6 with +25% development speed).
- **Launch field data:** each launch grants `10 × (1 + era index)` RP.
- **Teardowns:** buy a rival's device for its retail price × 50. You get RP equal to 25% of a tier on every track where that device is ahead of you, and its aspect profile is revealed.

| Year | Target RP/week | Typical source |
|---|---|---|
| 1999 | 5 | founder (skill 4) plus one engineer |
| 2005 | 15 | 5 researchers, skill 5, lab 2 |
| 2010 | 35 | 8, skill 6, lab 4 |
| 2016 | 80 | 15, skill 7, lab 6 |
| 2022 | 150 | 23, skill 8, lab 8 |
| 2030 | 260 | 33, skill 9, lab 10 |

Integrated over the campaign this is about 170k RP (era I 3.6k, II 9k, III 21k, IV 42k, V 92k). The catalogue with h applied totals about 185k (base about 23k: era I 1.5k, II 3k, III 5k, IV 6.5k, V 7.5k). So a focused player finishes 85 to 90% of the tree, less if they take both branches of a fork. **You cannot research everything.** That, with the forks, is a decision that lasts the whole campaign. The harness must confirm both totals.

First 10 minutes: 5 RP a week against a 20 RP tier, so the first tier is affordable at week 4 and done by week 8, about 10 real minutes at 1× to 2×.

### 6.4 Gating variety

| Gate | Example |
|---|---|
| Date (tech frontier) | Display 5 not before 2007 |
| Mastery (shipping) | tier ≥ 4 needs track mastery 1; ≥ 7 needs 2; ≥ 10 needs 3 |
| Shipped units (company) | Pocket Player after 15,000 handsets |
| Facility | Process track needs a Tech Park |
| Lead skill | Own chip needs a Silicon lead with skill ≥ 6 |
| Charter | "Platform House" charter unlocks the developer-fund tier early |
| Moonshot | probability milestones (§11.7) |

**Mastery.** Each track has levels 0 to 5. XP is the units shipped that contain a part from that track at your top tier or one below. The thresholds are 5k, 30k, 150k, 750k and 3M units. Each level gives −3% unit cost on that track's parts, −0.5 pp defects and +5% research speed on that track. Mastery shows as pips on every part chip on the bench.

### 6.5 Anti-specialisation (kept)

`mult = 1 + 1.0 × max(0, share_track − 1 / N_active)`. share_track is the track's share of the last 52 weeks of research cash, and N_active is the number of tracks with an available tier. The research screen shows the multiplier, with "Spread your research to remove the +40% surcharge on Silicon". It applies to cash only, not RP.

---

## 7. Market

### 7.1 Demand: D_seg(t)

`D_seg(t) = D_cat(t) × σ_seg(t) × season(week)`, in units per week, worldwide in our fictional market.

- **Category demand:** `D_cat(t) = Peak / (1 + e^(−k (t − t_mid))) × decline(t)`, with t in years.
- **Decline:** `decline(t) = 1` until the category starts dying, then `× 0.75` per year (the Pocket Player from 2008).
- **Segment split:** σ_seg(t) is interpolated linearly between the era keyframes.
- **Season:** × 1.35 in weeks 46 to 51 and × 0.85 in weeks 1 to 8.

| Category | Peak (units/week) | t_mid | k | Value in its first year |
|---|---|---|---|---|
| Handset | 3.0M | 2006 | 0.35 | 1999: 240k |
| Pocket Player | 0.6M | 2005 | 0.8 | 2001: 23k |
| Tablet | 0.9M | 2013 | 0.9 | 2010: 57k |
| Watch | 0.5M | 2018 | 0.7 | 2014: 29k |
| Earbuds | 1.6M | 2021 | 0.8 | 2017: 63k |
| Handheld Console | 0.25M | 2022 | 0.9 | 2020: 35k |
| Glasses | 0.8M | 2033 | 0.6 | 2027: 21k |

**Handset segment split and price bands** (reference price, then band edges):

| Year | Value | Everyday | Flagship | Business / Creator |
|---|---|---|---|---|
| 1999 | 50%, ref $79 ($39-109) | 32%, ref $149 ($110-219) | 10%, ref $329 ($220-600) | Business 8%, ref $279 |
| 2008 | 42%, $99 | 33%, $249 | 17%, $499 | Business 8%, $449 |
| 2016 | 38%, $149 | 34%, $349 | 22%, $749 | Creator 6%, $599 |
| 2028 | 33%, $179 | 35%, $449 | 26%, $999 | Creator 6%, $799 |

A device belongs to the segment whose band contains its price. Every band shows live demand, the number of competitors, the median score per dollar and the rising bar E_seg.

### 7.2 Choice model

All of these terms are shown on the product's "Where did my sales go?" panel.

- **Utility:** `U_i = 0.8 × appeal_i − e_seg × ln(price_i / ref_seg) + brand_seg`.
- **Share:** `share_i = A_i × e^(U_i) / (e^(U_0) + Σ_j A_j × e^(U_j))`.
- **Units:** `units_i = D_seg × reach × share_i`, capped by stock.

**Changed** from §6.3g: awareness is counted **once**, as a consideration weight A inside the logit, and not also in the utility.

| Constant | Value | Effect |
|---|---|---|
| e_seg (elasticity) | Value 2.5, Everyday 1.5, Flagship 0.8, Business 1.0 | Budget buyers punish price hardest |
| U_0 (outside option) | Value 4.0, Everyday 4.4, Flagship 4.8 | With 6 rivals at appeal 6 and full awareness: appeal 6 takes 13% share, appeal 8 takes 43%, appeal 3 takes 1.3% |
| appeal_i | the launch rating with Q, V and M recomputed weekly against the current E_seg, band median and must-haves | Products age by themselves; both "Review score (frozen)" and "Shelf appeal (live)" are shown |
| brand_seg | 0 to 1.0 per segment (deliberately also in the rating's C term: critics judge reputation, buyers add loyalty): +0.05 × (rating − 6) per launch, decays 5% a year | Premium is built over years |
| reach | 0.10 at the start (a few shops); retail deals +0.05 to +0.20; regions later | The early bottleneck and progression axis |

### 7.3 Awareness

`A(t+1) = A + (p + q × A)(1 − A) − 0.01 × A` (Bass form **kept**, with decay added).

- **p = p_launch + p_mkt.**
  - p_launch: none 0.01, garage demo 0.03, press day 0.06, keynote hall 0.10, arena 0.15. It applies for 4 weeks.
  - `p_mkt = 0.05 × (1 − e^(−spend / S_ref))`, with `S_ref = $20k × 1.15^(year − 1999)` per week. It saturates, and the panel shows the marginal gain.
- **q = 0.04 + 0.04 × max(0, appeal − 5) + 0.1 × brand_seg.** A stock-out halves q for 4 weeks ("buyers could not find it").

### 7.4 Rivals

Six rivals at the start, 9 to 12 by 2020 through entrants and mergers. Every rival runs on the **same bench engine**. A greedy optimiser spends a target unit cost on parts in order of points per dollar, then checks the fit rules.

| Rival | Personality | Tech lag (tiers behind frontier) | Score target (× E_seg) | Price (× ref) | Cadence per line | Reaction when its share drops > 30% vs 8-week average |
|---|---|---|---|---|---|---|
| **Halvard** | Incumbent giant, conservative | 1.0 | 1.05 | 1.05 | 52 weeks | Price cut 8% after 6 weeks; marketing surge |
| **Kestrel & Lune** | Premium design house | 0.5 | 1.25 (BLD-heavy profile) | 1.30 | 52 weeks | Never cuts price; pulls the next release forward 10 weeks |
| **Nimbo** | Budget brawler | 2.0 | 0.85 | 0.75 | 26 weeks | Price cut 12% after 2 weeks |
| **Vexa** | Fast follower | 1.0 | matches your best seller's profile, 1.0 | 0.90 | 26 weeks | Releases a copy of your hit 12 to 20 weeks after it (news: "Vexa unveils the V-Echo") |
| **Orrin Labs** | Silicon innovator | 0 (first-ever parts) | 1.35 | 1.15 | 39 weeks | Licenses its chip to others; from era III, sells chips to you as a supplier |
| **Corvane** | Business and carrier specialist | 1.0 | 1.0 (CNF-heavy) | 1.10 | 52 weeks | Fails in era II unless it adapts (a seeded 30% chance); news-worthy collapse; buyable when distressed |

Seeded entrants arrive in 2007, 2011, 2014 and 2020. Rivals track revenue and cash. They can go bankrupt, merge (era V) or be acquired (§11.7). Each keeps a **rivalry meter** against you (0 to 100). It rises when you take its share and makes its reactions faster.

### 7.5 Lifecycle

There is no hard shelf life. Decline emerges from E_seg rising, must-haves arriving and rival launches. Tools on each line card:
- price cut, with a preview of the new appeal and units;
- restock;
- discontinue, which frees the line, with clearance at −30% for 4 weeks;
- auto-discontinue suggestion when sales fall under 2% of peak.

---

## 8. Rating and reviews

### 8.1 Formula

`rating = clamp(1, 10, 5.5 + Q + V + F + M + I + C + H)`. The base of 5.5 and the forms are **kept** from §6.3f, except where marked.

| Term | Range | Formula | Shown as |
|---|---|---|---|
| Q quality vs era | −2 … +2.5 | `1.5 × log2(S / E_seg)`, with E_seg = median score of the segment's releases in the last 52 weeks; fallback `E0 × 1.14^years` (**changed**) | "41% above the Everyday bar" |
| V value vs band | −2 … +2 | `2 × tanh(1.5 × (x − 1))`, with x = (S/price) ÷ band median (S/price) | "Rivals give 18% more score per dollar" |
| F segment fit | −1.5 … +1.5 | `1.5 × (1 − 2 × d / 0.5)`, clamped, with d = L1 distance between your aspect mix and the segment's ideal mix (0 to 2) | a radar of your mix over the ideal |
| M must-haves (**split out** of F) | 0 … −1.8 | −0.6 per missing must-have | checklist with dates |
| I innovation | 0 … +1 | +0.5 first-ever part in market, +0.25 new tier generation, +0.25 new form factor | "First emissive panel in a phone" |
| C context | −2 … +0.9 | cooldown `−0.75 × max(0, 1 − weeks since last same-line release / 26)`; expectation `−0.25 × max(0, avg of last 3 same-line ratings − 7)`; obsolete parts −0.25 each; heat or defect issues up to −0.5; brand up to +0.5; Lineage bonus up to +0.4 (§5.5) | itemised list |
| H hype check | −0.5 … 0 | if the announced estimate exceeded the outcome: `−0.25 × (estimate midpoint − outcome)`, capped | "Overpromised at the keynote" |

**Calibration targets for the harness.** Median release lands at 5.5 ± 0.3. The top decile reaches 8.5 or more. A deliberately poor design stays under 3.
- Median device: S = E, x = 1, d = 0.25. Rating 5.5.
- Strong flagship: S = 1.6E (+1.02), x = 1.2 (+0.58), d = 0.10 (+0.90), I +0.25, brand +0.3. Rating 8.55.
- Poor device: S = 0.6E (−1.1), x = 0.6 (−1.07), d = 0.4 (−0.9). Rating 2.4.

### 8.2 Free breakdown

Every review screen shows every term with its value, its cause in one sentence, and a **counterfactual line**: "At $139 instead of $159 this would have scored 7.4 (+0.5)" or "A second camera would have removed a must-have penalty (+0.6)". Nothing is behind a currency.

### 8.3 Reviewer personas

Four outlets, original. Each score is the rating plus a persona tilt (weights on terms) plus seeded noise of ±0.3. The headline is the mean. Each writes 2 to 3 lines taken from a bank keyed to its largest positive and negative term. The target is 40 keys × 4 grades × 3 variants, about 500 lines by v1.

| Outlet | Tilt | Arrives |
|---|---|---|
| **The Bench Report** | Q and PRF ×1.4, V ×1.2 | Era I |
| **Pocket Life** | F ×1.5, END ×1.3, M ×1.2 | Era I |
| **Form & Finish** | BLD, DSP and I ×1.4 | Era I |
| **Aperture Weekly** | IMG ×1.6 | 2003 |

### 8.4 Pre-launch estimate

The bench shows a live **estimated rating range**: the true formula evaluated against the current market, widened by uncertainty.
- Base half-width ±1.2. A focus-group study ($10k × g(era)) narrows it to ±0.7. Market Insight tiers take it down to ±0.3.
- It covers expected rival launches during development and reviewer noise. The outcome must fall inside it 90% of the time (a harness check).

---

## 9. Production and supply

| Element | Rule |
|---|---|
| Batch cost | `units × unitCost × max(0.70, (units / 10,000)^−0.08)` (**kept**) plus one-off tooling per design: $15k × g(era) |
| Manufacturer | Start: contract manufacturer. Unit cost +12%, lead time 6 weeks, capacity 2,000 a week per line, 1 line. |
| Own factory | Unlocks at the Workshop ($400k). Lead time 4 weeks, lines 1 → 8, capacity per line 5k → 400k a week by Manufacturing tier. |
| Factory level f | Unit cost × (1 − 0.04f), f ≤ 10 (**kept**). Upgrade cost `$150k × 1.35^f × g(era)`. |
| Restock | Allowed any time at current unit cost, using the same lead time. Auto-restock rules unlock later (§11.8). |
| Defects | `rate = base_era (4%, 3%, 2%, 1.5%, 1%) + tight packaging 1 pp + over-clock binning − 0.5 pp × mastery − 1 pp × QA tier`. Each batch rolls once. Over 6% triggers a defect event (recall dilemma). |
| Returns | Defective units cost a refund and count against C ("reliability issues", up to −0.5) on the next launch in that line |
| Suppliers (era III+) | Each chip or panel tier has 1 to 3 suppliers: price, allocation (units a week), reliability. Shortage events cut allocation by 30 to 70% for 8 to 26 weeks. Price-lock contracts come as offers. Own chip and own fab remove the dependency. |

---

## 10. Offers and events

### 10.1 Offers

Offers come from the simulation state and are evaluated weekly. There are at most 3 open at once. Frequency targets: 1 every 6 to 10 weeks in era I, 1 every 3 to 5 weeks later.

| Offer | Trigger | Terms (initial) | Consequence |
|---|---|---|---|
| Retail listing | appeal ≥ 6, reach < 0.6 | reach +0.05 to +0.20, retail cut +2 to +5 pp | The main early growth path |
| Bulk order | product appeal ≥ 6.5 and stock or capacity | N = 4-12 weeks of sales at 60-85% of price; delivery within W weeks | Late delivery: −1 relationship, brand −0.05 |
| Carrier exclusivity (era II+) | Flagship appeal ≥ 7.5 | upfront = 8-20 weeks of expected net margin; product reach limited to the carrier (0.35) for 26 weeks | Cash now against volume later |
| Liquidator | stock > 12 weeks of sales | buys 30-100% of stock at 35-55% of unit cost | Brand −0.03 (seen at discount stores) |
| Supplier price lock (era III+) | uses a supplier ≥ 26 weeks | −8 to −15% part cost for 2 years for minimum volume X | A penalty if volume falls short |
| Licensing request | own OS or chip ahead of a rival | per-unit royalty × rival volume, for 2 years | Faucet, but the rival gets stronger (Q of their devices +) |
| Bridge investor | cash < 0 for 2 weeks | cash for 15-40% equity plus a board target | Board events if the target is missed |
| Acquisition of you (era IV+) | valuation > $5B | price = 2.5-4× revenue | Accepting ends the run into New Game+ |

**Negotiation: the patience meter.**
- **Patience.** Each partner has `P0 = 100 × temperament`, where temperament (0.6 to 1.4) is seeded and shown as a word ("brisk", "patient") and as a bar.
- **Reservation.** Each partner has a hidden reservation value R, drawn between 5 and 25% better than the opening terms for you. A Deals lead with skill ≥ 6 shows R as a ±5% band.
- **Asking.** A counter asking for change Δ (as a fraction) costs `15 + 250 × Δ` patience. The cost is shown before you send it.
- **Their answer.** If your ask is within R, they accept. Otherwise they counter at the midpoint between their last offer and R.
- **Walking away.** At patience 0 they walk. Relationship −1, and their next offer comes 50% later.
- **Relationship** runs from −3 to +3 per partner and persists. It shifts P0 by ±10% per point and changes offer frequency.
- Greedy asks lose deals, which answers the "always accepted" complaint.

### 10.2 Events and dilemmas

Every dilemma has 2 to 4 priced options and a visible later consequence in the news ("Because you recalled the Ember 9, Pocket Life calls you 'the honest brand'").

| # | Dilemma | Trigger | Options |
|---|---|---|---|
| 1 | Batch defect | defect roll > 6% | Recall ($ = units × cost × 0.6; brand +0.05) / Silent fix (50% chance of a scandal later: brand −0.2) / Ignore (C −0.5 next launch) |
| 2 | Lead poached | lead skill ≥ 7 and a rivalry meter > 50 | Match the salary (+40%) / Promote with a trait reroll / Let go (they join the rival: rival Q +) |
| 3 | Supplier shortage | era III+ random, or scripted 2021 | Pay a 40% premium / Redesign to another tier / Delay the launch |
| 4 | Leaked prototype | launch announced ≥ 8 weeks out | Confirm early (hype +, H risk) / Deny (relationship −) / Sue (cost, 50/50) |
| 5 | Copycat | Vexa copy within 20% of your profile | Patent suit ($, 12 weeks, 40% chance to block) / Cut price / Out-innovate (+1 lab slot for 26 weeks at 2× running cost) |
| 6 | Strike at the factory | factory lines ≥ 3, morale < 0.5 | Raise wages / Wait (lead time +4) / Automate (Manufacturing tier, cost) |
| 7 | Battery swelling reports | Power tier at the frontier, thin body | Free replacement / Software throttle (END −10% on that model) / Deny |
| 8 | Data leak (era IV+) | own OS and a random roll | Investigate / Notify users (brand −0.05) / Hide (40% of a big scandal) |
| 9 | Regulator inquiry (repairability) | era IV, repair score < 5 | Redesign / Lobby (cost) / Leave the regulated region |
| 10 | Founder burnout | crunch ≥ 12 weeks | Sabbatical (RP −20% for 8 weeks) / Push on (risk of a trait loss) |
| 11 | Era bet (era dawn) | each era dawn | Pick one of three charters (§11.6) |

---

## 11. Company and the long game

### 11.1 Staff

There are **named leads** (one per role, at most 6) and **headcount pools** (researchers, engineers, technicians, sales) set with a stepper. Pools are capped by the facility, so there is no repeated hiring busywork. Leads have skill 1 to 10, 1 to 2 traits, a salary and XP. They are hired from a seeded shortlist of 3 candidates that refreshes every 13 weeks.

| Role | Effect per skill point |
|---|---|
| Engineering | +3% development speed; +1% S on the bench |
| Design | +2% BLD and DSP points; unlocks finishes |
| Silicon | +4% Silicon and Process research speed; own chip needs skill ≥ 6 |
| Operations | −0.2 pp defects; −2% lead time; automation unlocks |
| Marketing | +4% p; launch tiers one step cheaper at skill 8 |
| Deals | +1% offer terms; shows R at skill 6 or more |

Traits (about 16 in v1), for example *Thermal Whisperer* (+10% cooling), *Perfectionist* (+0.2 rating, +2 weeks development), *Showrunner* (keynote p +30%) and *Restless* (poachable).

### 11.2 Facilities (the home screen grows)

| Tier | Name | Cost | Staff cap | Lab slots | Unlocks |
|---|---|---|---|---|---|
| 1 | Garage | start | 3 | 1 | bench, contract manufacturer |
| 2 | Workshop | $250k | 12 | 2 | own factory, research queue, press day |
| 3 | Loft Studio | $4M | 40 | 2 | second development slot, showroom (brand +0.05/yr), keynote hall |
| 4 | Tech Park | $60M | 150 | 3 | Process track, regional office, Expo large stand |
| 5 | Campus | $900M | 600 | 4 | arena launches, line managers, own fab site |
| 6 | Spire | $8B | 2,500 | 5 | moonshot lab, IPO tower diorama |

### 11.3 Finance

- **Monthly report.** Revenue by line, costs by kind, and cash charts.
- **Loans.** Three sizes: 6, 12 and 24 months of payroll, at 9%, 11% and 14% a year, over 2 to 4 years. Interest and repayment schedule are shown up front.
- **Overdraft floor.** `−(3 × monthly payroll)`, **kept**. Below zero, a warning band; below the floor for 4 weeks, **restructuring** opens: sell a line, sell a factory, take a bridge investor, or declare bankruptcy, which ends the run with a reload offered.
- **Autosaves.** Rotating local autosaves: weekly ×4, yearly ×6, plus manual slots. Saves are versioned JSON with migrations.

### 11.4 Year-end, Expo and awards

- **Expo stand (week 40).** The yearly Circuit Expo stand is a bet: none, small ($50k × g), medium (×2.5), large (×6). It gives awareness for all lines and is the only way to qualify for the jury awards.
- **Awards (week 52).** Device of the Year per category, Best Value, Design Prize, Innovator and Company of the Year. Each brings brand +0.05 to +0.15 in its segment and better offers for 26 weeks.
- **Year-end report.** Units, share by segment against rivals, best and worst launch, rating distribution, progress on the era charter, and a **"next year"** card that lists the must-haves arriving and the rival releases due.

### 11.5 Achievements

About 40, local, with progress bars (*Garage Days*, *Seven Generations*, *Cool Customer*, *Kingmaker*). Sandbox and custom data disable them, and the game says so first.

### 11.6 Era Charters (late-game goals as decisions)

At each era dawn you pick 1 of 3 charters. A charter is a public strategy with a goal over the era, a perk while it is active, and a legacy reward. Missing it costs board confidence (after an IPO) or nothing (private), but you never earn its legacy points.

| Era | Charter A | Charter B | Charter C |
|---|---|---|---|
| II | **Platform House**: own OS on 60% of shipped devices by 2012. Perk: Platform tiers −20% RP | **Value King**: 25% of Value units. Perk: −5% unit cost in Value | **Design House**: average Flagship rating ≥ 8.0. Perk: Form & Finish tilt +0.2 |
| III | **Full Stack**: own chip in 3 categories. Perk: Silicon lead +1 skill | **Ecosystem**: 3 categories on your OS, each with ≥ 10% share | **Camera Crown**: Device of the Year twice |
| IV | **Foundry**: own fab at ≥ 70% utilisation | **Repair Pioneer**: repair score ≥ 8 on every line | **Public Giant**: IPO and beat 8 quarterly guidances |
| V | **Moonshot**: complete one moonshot | **Glasses First**: Glasses share ≥ 30% | **Consolidator**: acquire two rivals |

### 11.7 Big decisions (sinks that buy options)

| Decision | Available | Cost | Gives | Trade-off |
|---|---|---|---|---|
| Own OS | 2007 | team of 20+ and Platform research | no licence fee; ecosystem score grows with installed base; licensing faucet | Years of weak ecosystem; app gap events |
| Own chip (fabless) | 2013, Silicon lead ≥ 6 | $200M-1B per generation | chip r = 3 (efficient); first-ever innovation; licensing | You must keep it current: an own chip one tier behind the frontier gets "obsolete part" −0.25 |
| Own fab | 2022, Campus | $5-15B over 3 years; fixed cost $150M a quarter | chip cost −30%, immune to shortages, sell capacity to rivals | Utilisation below 70% loses money every quarter |
| IPO | 2020, valuation > $10B | 6% of the raise in fees | cash raise of 20% of valuation; share buybacks as a sink | **Quarterly guidance:** you choose conservative, base or aggressive; beating it raises the stock, missing it triggers board events |
| Acquire a rival | era III+ | 2-4× its trailing revenue; distressed at 1× | its lines, a lead, mastery in its strong track | Brand blend: its fans get −0.1 on your first launch |
| Regions | era III+ | $50M-2B per region: certification and retail | 3 regions with different segment mixes and price refs | Must-haves differ by region (the repairability rule) |
| Moonshot | era V, Spire | $1-5B in 4 milestones, each with a shown success chance (60-85%) | a new tier beyond the cap, first-ever +1.0, sometimes a category | Failed milestones refund 30% |

### 11.8 Automation as a reward

Each unlock is **earned by doing the thing by hand first**, so it removes repetition the player has already mastered.

| Automation | Unlocked by | What it does |
|---|---|---|
| Research queue | Workshop | starts up to 3 queued tiers |
| Auto-restock | 10 manual restocks, Ops lead | reorders when stock < N weeks, capped by cash rule |
| Price autopilot | 10 manual price cuts | lowers price to hold appeal ≥ X until the margin floor |
| Offer rules | 25 negotiations | auto-accept / counter +k% / decline by offer type |
| Line managers | Campus, 3 lines × 3 generations | yearly refresh of a line within your constraints (budget, segment, must-haves); you approve or edit the draft |
| Upgrade-all | Tech Park | buys facility and factory upgrades under a cash floor |
| Portfolio view | 5 active lines | one board with all lines, with batch actions |

### 11.9 Scenarios and New Game+

| Scenario | Start | Twist | Win (medal tiers) |
|---|---|---|---|
| The Garage | 1999, $400k | standard | campaign end, legacy score |
| Late Entrant | 2009, $8M, no mastery | touch era, giants entrenched | 10% handset share by 2015 |
| Fallen Giant | 2013, Corvane's lines, $300M debt | turnaround | profitable 3 years running |
| Chip House | 2013, silicon-only company | sell chips to rivals; no devices until 2016 | top supplier by 2020 |
| Spatial Bet | 2027 | glasses at the start | Glasses Device of the Year |
| Sandbox | any year | free cash, all sliders | none (achievements off) |

**New Game+.** At campaign end, on accepting an acquisition, or on retiring, you earn **Legacy** = `floor(10 × sqrt(lifetime value / $10M))` plus charter rewards. Lifetime value is peak valuation plus cumulative profit. Legacy buys **sidegrade perks** for the next run:
- a founder trait;
- a returning named lead;
- +1 mastery level in one track;
- start cash ×1.5;
- a known fork branch.

**Challenge modifiers** (harder rivals, no loans, a shorter must-have warning, regulated start) multiply legacy by ×1.1 to ×1.5. The square root means doubling legacy needs 4× the value, so each run aims further. The perks stay under about +15% power, so New Game+ is variety, not a steamroller.

---

## 12. Opening economics and onboarding

| Item | Value |
|---|---|
| Start cash | $400k; overdraft floor −$21k (3 × the $7k monthly burn: one engineer $4k, garage $3k, founder unpaid) |
| RP | about 5 a week |
| First device ("Ember 1", a garage prototype 2 weeks from done) | parts about $32 + base build $14, × 1.12 contract manufacturer = **$52**; S ≈ 105 against E_Everyday(1999) = 100 |
| Price | $139 suggested (Everyday, ref $149); retail cut 30% (falls to 20% with reach and brand); net per unit 139 × 0.70 − 52 = $45.30 |
| First batch | 2,500 units, ordered during development: 2,500 × 52 × 1.117 = $145k, plus tooling $15k. It arrives at week 7 (6-week lead), which is the launch week |
| Expected rating | about 6.4: Q +0.1, V +0.4 (x ≈ 1.13), F +0.4 (d ≈ 0.18). The estimate shown is 5.2-7.6 |
| Sales | 77k a week Everyday demand × reach 0.10 × share 4.5% (awareness about 0.3) ≈ 350 a week, rising to about 600. Sells through by about week 13 |
| Payback | 2,500 × $97.30 net revenue = $243k against $160k = **+$83k** by week 14. With restocks, about $250k of cumulative profit by the end of 1999 |

**Guidance through play.** One hint strip above the bottom bar shows one goal at a time and is never modal after the first 30 seconds:
1. Name the phone and pick a colour.
2. Grow the battery into the free volume; endurance hours tick up live.
3. Set a price on the demand curve, with rival prices shown as dots.
4. Order the batch; the slider shows cash left and weeks of sales covered.
5. Garage demo, then the reviews reveal. The breakdown opens once by itself, with the biggest term highlighted.

After that, one dismissible prompt appears per system as it first matters (first research tier, first retail offer, restock when stock is down to lead time plus one week, first rival price cut). A Field Guide glossary keeps every explanation. The first two launches cannot bankrupt you: a $100k founder loan is offered on screen. There are no hidden rubber bands.

---

## 13. Screens

### 13.1 Navigation and screen list

- **Home** is the workshop diorama. A left rail holds 7 instruments (Bench, Lines, Market, Research, Company, Finance, Inbox), opened by keys 1 to 7.
- **Top bar:** date, speed, cash, RP and alerts.
- **Panels:** each screen is a full-height panel over the dimmed, still-living diorama. `Esc` goes back.
- **Modals:** one layer only, used for reviews, dilemmas and negotiation.
- **Breakdowns:** every number has a "?" that opens its breakdown.

| Screen | Landscape layout |
|---|---|
| Title / Saves | left: menu (continue, new, scenarios, legacy, settings) / right: slowly turning last device |
| New Game | left: scenario cards / centre: length, difficulty, seed / right: company name and vector logo builder |
| Home | rail / centre: diorama / bottom: line-card dock, ticker, hint strip |
| Bench | left: grouped part controls / centre: 3D device (orbit, cutaway) / right: live readouts / bottom: actions |
| Price & Launch | left: band board with demand per band / centre: demand-vs-price curve with rival dots / right: batch, launch tier, marketing, estimate |
| Lines | full-width table: model, stock, units a week, appeal sparkline, actions (restock, cut, discontinue) |
| Product detail | top: sales chart / left: "where did my sales go" / right: reviews and breakdown / bottom: successor diff |
| Market board | top: category and segment tabs / centre: price axis with product dots (size = units, colour = brand), E_seg bar / bottom: rival cards with rivalry meters and expected releases |
| Research | rows: tracks as rails of tier nodes with gate icons and forks / right: selected tier detail, cost, anti-specialisation multiplier / bottom: lab slots and queue |
| Company | left: lead portraits (vector) / centre: pools / right: facility tier and automation toggles |
| Finance | top: monthly P&L chart / left: cost breakdown / right: loans, later IPO guidance |
| Inbox / Negotiation | left: offers and news / centre: terms with sliders / right: partner card with patience bar and relationship |
| Reviews reveal | four outlet cards in a row / below: waterfall breakdown from 5.5 / footer: counterfactual |
| Year-end / Expo | left: report charts / right: awards stage, "next year" card |
| Era Dawn | centre: what-changes list applied to your lines / bottom: three charter cards |
| Lineage Wall | horizontal timeline, one row per series, thumbnails joined by threads |
| Settings | tabs: display (UI scale 80-150%, reduce motion, blur off), time (speeds, autopause rules), keys, audio |

### 13.2 Sketches

```
HOME
+--------------------------------------------------------------------------------+
| [logo] SHIP DATE  Wk 14 1999  > >> >>>  $412,300  RP 23  (!)3                  |
+----+---------------------------------------------------------------------------+
| B  |           WORKSHOP DIORAMA (3D, three-quarter, grows by tier)             |
| L  |       bench with current device on a turntable, staff silhouettes          |
| M  |                                                                            |
| R  +---------------------------------------------------------------------------+
| C  | [Ember 1  6.4  stock 820  410/wk ▲]  [+ New design]          ticker >>>>   |
| F  | hint: "Restock now: stock left is close to the 6-week lead time"           |
+----+---------------------------------------------------------------------------+

BENCH
+--------------------------------------------------------------------------------+
| < Bench  Ember 2 (successor of Ember 1)     Segment: Everyday v   [Presets]    |
+-----------------------+------------------------------+-------------------------+
| PARTS (grouped)       |   3D DEVICE (orbit, explode)  | Unit cost  $54.10       |
|  Body  H W T  sliders |   cutaway shows parts         | Score S    118 (+12%)   |
|  Material  [chips]    |   coloured by volume use      | Est. rating 6.1-7.3     |
|  Display tech/size/ppi|                               | Volume ███████░ 84%     |
|  Chip tier / clock    |                               | Heat   ██░░░░░ 0.5/1.4W |
|  Battery  mAh         |                               | Endurance 26.4 h        |
|  Radio / Camera       |                               | Radar: mix vs ideal     |
|  Modules / Look       |                               | Must-haves ✓ ✓ ! (2002) |
+-----------------------+------------------------------+-------------------------+
| [Duplicate] [Derive Lite/Pro]        dev 7 wk  tooling $15k  [To Launch >]     |
+--------------------------------------------------------------------------------+
```

### 13.3 Signature moments

| Moment | Beats |
|---|---|
| **Launch** | Lights dim (0.3 s). The venue (garage, press room, keynote hall, arena) is a procedural stage with an instanced crowd. The device rises on a turntable (1.2 s) and its name types on. Three spec beats play feature demos (screen glow, flash, battery fill), and the awareness ring fills. Skippable after the first time per venue. |
| **Reviews reveal** | Four outlet cards flip (0.4 s each) with needle counters. The headline score settles with a bounce, the waterfall builds term by term from 5.5, and the counterfactual slides in. |
| **Era Dawn** | The palette crossfades to the era tint and the diorama gains era props. Obsolete must-have chips crack, and three charter cards deal out. |
| **Expo awards** | Nominee devices (yours and rivals', all procedural) on plinths; a spotlight on the winner; one confetti burst. |
| **Lineage Wall** | Every model lit on its timeline. The New Game+ legacy tally plays over it. |

---

## 14. Look and feel

**Direction: a night-shift engineering lab.** Graphite surfaces, warm task light and glowing instruments. It is not a fake desktop OS and not an office box.

Everything is drawn from code. UI Toolkit with Painter2D draws icons, charts, gauges and panel shadows; shadows are generated 9-slice textures, because USS has no box-shadow. Procedural meshes build devices, venues and the diorama.

| Token | Hex | Use |
|---|---|---|
| bg / panel / raised / line | #14161A / #1D2026 / #262A31 / #343A43 | surfaces and 1 px hairlines |
| text / dim | #E8EAED / #9AA3AE | text |
| accent (solder amber) | #FFB02E | primary actions, your brand in charts |
| good / bad / info | #3DDC97 / #FF5A5F / #4CC3FF | states |
| era tints | I #E0A458, II #6FB7FF, III #B48CFF, IV #46D6B0, V #FF7AC6 | headers, diorama key light |

**Type** (SIL OFL, bundled): Inter for UI, Space Grotesk for headings and device names, JetBrains Mono with tabular figures for numbers.

**Devices: procedural 3D in URP.**
- **Shell generator.** A superellipse rounded box with a bevel, built from H, W, T, corner radius and form factor. It adds a screen inset, key grids, a camera island and hinges.
- **One shader.** Colour zones, finish parameters (roughness, brushed anisotropy, soft-touch micro-normal), an emissive procedural screen UI and a logo decal.
- **Lighting.** A code-generated gradient cubemap and 3 fixed lights, so every device looks consistent.
- **Rendering.** The device renders to a RenderTexture shown in the UI. Thumbnails are rendered once at 256 px and cached.
- **Rivals.** They use the same generator, so the whole world shares one style.

**Motion.**
- Tweens only: panels 180 ms ease-out, rolling numbers, charts drawing in over 400 ms, needles that overshoot.
- Reduce-motion swaps these for fades.

**Sound.**
- Synthesised at runtime: clicks, a relay clunk on commit, a rising chime for good reviews, a low thud for bad ones.
- Optional CC0 ambient loops, one per era.

---

## 15. Vertical slice and widening

### 15.1 The slice: "1999 to 2002, one handset company" (2 to 3 hours of play)

| Area | In the slice |
|---|---|
| Era | Era I 1999-2002, the 2002 colour-display must-have, an Era II dawn teaser |
| Bench | Handset (bar, flip); characteristics 1-9, 11-15, 16-17 (camera from 2002), 19 (3 modules), 21; volume, heat and stack rules; duplicate, presets, successor diff |
| Research | Assembly, Display, Silicon, Power, Radio, Materials and Storage at tiers 1-4; mastery; queue; Market Insight 1-2 |
| Market | 3 segments; 4 rivals (Halvard, Nimbo, Vexa, Kestrel & Lune) with reactions; awareness; reach |
| Rating | the full formula, breakdown and counterfactual; 3 outlets; estimate range |
| Production | contract manufacturer; own factory to level 2; restock; defects |
| Offers / dilemmas | retail listing, bulk order, liquidator with the patience meter; dilemmas 1, 2, 4, 5, 10 |
| Company | 3 leads (Engineering, Design, Deals); Garage → Workshop → Loft; loans, overdraft, restructuring, autosaves |
| Set pieces | launch (garage, press room), reviews reveal, first sales week, year-end with Expo |
| Tech | rules assembly with xUnit; a harness running 1,000 seeded AI-player campaigns; the generated scene; versioned saves |

### 15.2 Milestones

| M | Adds |
|---|---|
| M1 | Harness gates: rating calibration (§8.1), pacing (§3, §6), estimate honesty (§8.4) |
| M2 | Rest of era I: Pocket Player, slider, Business segment, Aperture Weekly, auto-restock |
| M3 | Era II: Era Dawn and charters, OS layer, touch slab, tablet, carriers, Lineage Wall |
| M4 | Automation: price autopilot, offer rules, portfolio view |
| M5 | Era III: own chip, Process, forks, suppliers, watch, earbuds, ecosystem, acquisitions, regions |
| M6 | Era IV: fab, IPO, repairability, console, fold |
| M7 | Era V: moonshots, glasses, campaign end and Legacy review |
| M8 | Scenarios and New Game+ |
| M9 | Sandbox, local modding docs, localisation, Android and iOS layout checks |

---

## 16. Risks and what to prototype

| Risk | Prototype or measure |
|---|---|
| The rating still feels arbitrary | Harness distribution per era. Playtest: can players predict a score within ±1 after 5 launches? |
| Late-game cash runaway | Harness cash curve against sinks. Targets: $15M (2004), $300M (2010), $2B (2016), $8B (2022), $25B (2030). Late decisions must cost 20 to 60% of a year's profit. |
| Era dawns feel punishing, or rivals are passive or overwhelming | Harness: no AI player loses more than 40% of revenue at a dawn; a competent player holds 15 to 35% of a segment |
| Determinism across platforms | Our own deterministic exp, log and pow (or fixed-point) in the rules assembly; one RNG stream per subsystem; golden 10-year runs compared on x64 and ARM |
| Procedural devices look cheap | A one-week art spike (generator, shader, light rig, 6 devices) reviewed against the quality bar before the slice |
| Automation hollows out the late game | Automation drafts and the player approves. Playtest target: at least 12 real decisions per hour at hour 20 |
