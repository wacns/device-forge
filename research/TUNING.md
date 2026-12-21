# SOLDERLINE balance tuning (M1 slice, 2000–2002)

This file records the headless balance harness (GAME_DESIGN §16), the slice gate targets (§15.2 M0 + M1), what each one measured
before and after tuning, every rule change and why, and what is still open.

## Running the harness

```
dotnet test Tests/DeviceForge.Core.Tests --filter BalanceReport --logger "console;verbosity=detailed"
```

- `HARNESS_SEEDS` sets the seeds per bot (default 200, about 75 s). 1,000 seeds take about 6 minutes.
- `HARNESS_OUT=<path>` also writes the report to a file.
- The report never fails the build. The hard gates have their own tests in `HarnessTests.cs`:
  - T2 `JunkRatesBelowThree`
  - T4 `Pip1InsideTheT4Band` (BenchTests also pins Pip 1 exactly)
  - T9 `RatingAndCostAreMonotonic`
  - `EveryBotPlaysTheSlice`
  - `SimulationIsDeterministic`

### Code

Everything is under `Tests/DeviceForge.Core.Tests/Harness/`. Bots act only through public Game verbs: StartPrototype,
OrderBatch, CommitLaunch, StartResearch, Ask, AcceptOffer, DeclineOffer, ChooseDilemma, UpgradeFacility, BuyExpoStand,
NewDesign and Discontinue. They read the game through its public queries.

| File | What it holds |
|---|---|
| `Bots.cs` | `BotKind`, `BotPolicy.For(kind)` and `Bot`, which plays one game week by week |
| `Designer.cs` | The bots' designer. It samples legal boards on the shared Bench, prices them by the bot's rule, rates them with the real `RateNow` and keeps the best by the bot's goal, then hill-climbs |
| `Runner.cs` | `Play`, `PlayMany` (parallel), the guided opening (`Opening`, `PlayGuidedPipeline`), §12.2's careless opening (`Careless`), and the median and quantile helpers |
| `Calibration.cs` | §8.2 static cases (Pip 1, junk) and the T9 property checks |
| `Report.cs` | `Report.Build(seeds)` measures every target and prints the full report |

### Bots (§16)

All bots launch handsets, restock, retire the old model when the new one ships, and handle offers and dilemmas. The
"sensible" bots (every bot except careless and random) only order batches they can pay for on delivery, using up to $400k
of overdraft. They also keep 10 weeks of stock money back before spending on research or a facility. They cover an
accepted bulk order with an extra batch.

| Bot | Definition used |
|---|---|
| greedy | Designs for the best weekly profit (forecast units × margin) in any band. Prices at x ≈ 1.1. Researches cheapest-first. Its first device waits for the first research project (as the guided opening does with Li-ion) |
| cautious | Mainstream only, prices at ref, batches of 6 weeks, larger cash buffer, no Expo stand |
| careless | Mainstream, prices 20% over ref. Designs for rating, not cost. First batch and every restock are 2.5 × 8 weeks of forecast, and restocks use the launch forecast even when sales fall. No research after 2001. Ignores cash when ordering. **Turns down liquidators** ("it will sell"); its bankruptcy rate depends on this |
| focused | Greedy, but researches only Cells and Radio |
| random | Random band, design, price, batch size (2–20 weeks), research (10% a week when it has the cash), offers, dilemmas and Expo |
| accept-all | Greedy, but accepts every offer at its opening, liquidators included |
| judge-each | Greedy, but haggles: asks 12% over the opening, accepts at "We're close", otherwise steps 2–4% over the counter. Takes liquidators only when holding 30+ weeks of stock (10+ in clearance) |

## Targets: before and after

- **Before** is the untouched Core with the final bots and report, built from a copy of the original Core files, so the two
  columns compare the rules only. It uses 200 seeds per bot and 100 opening seeds.
- **After** uses 1,000 seeds per bot (200 seeds gave the same picture: careless 33%, random 21%).
- A band with fewer than 30 rival launches counts as not measured, so it fails T1.

| # | Target | Before | After | Status |
|---|---|---|---|---|
| T1 | Rival launch median 5.5 ± 0.3 per band | V 5.77, M 5.78, **F none (0 launches)**. Rival products fell a band through $x.99 rounding, and every rival used tier-2 parts from 2000 | **V 5.68, M 5.62, F 5.63** (n 22k / 74k / 7k) | pass |
| T2 | Junk < 3 | 2.27 | 2.27 | pass |
| T3 | Greedy median 6.5–7.5; top 10% ≥ 8.5 | 6.55 / p90 6.89 | **6.98** / p90 7.46 (max 8.7 in 4,000) | median passes; p90 open (below) |
| T4 | Pip 1 R 5.5–6.5, $60–70 | 5.90, $65.36 | 5.90, $65.36 (in game Pip 1 now launches at 5.89, was 5.76) | pass |
| T5 | Bankrupt by end 2002: careless 15–35%, greedy and cautious < 3%, random < 30% | 2% / 0% / 3% / 34% | **29% / 0% / 0% / 28%** | pass (careless and random near their limits) |
| T6 | Rating inside the free focus-group range ≥ 90% | 99% | 99% | pass |
| T7 | Guided opening: low $0.35–0.65M at weeks 8–10; above $1.5M by weeks 20–32; ≥ $3.5M at week 53 | $463k @ wk 9 / wk 29 / $2.87M (7% of seeds meet all three) | **$474k @ wk 9 / wk 22 / $3.62M** (54% of seeds) | pass on the median; see open item 1 |
| §12.2c | Careless opening: 25k Pip 1 at $179, low about −$0.41M inside the floor, liquidator about week 13, survivable | −$443k @ wk 10; liquidator wk 21 (94% of seeds); 0% bankrupt | −$436k @ wk 10; liquidator wk 17 (53%); 0% bankrupt | pass, but only $64k inside the new $500k floor |
| T7* | Opening with the restock rule counting units on order (diagnostic) | $2.98M | $6.10M (low and recovery as in T7) | diagnostic |
| T9 | Monotonicity on 10k random designs | 0 / 0 / 0 | 0 / 0 / 0 | pass (part added in place; see open item 5) |
| T10 | Median product peaks at weeks 12–30 | 19 | 17 | pass |
| T12a | 1 offer per 6–10 weeks in E1 | 20.0 weeks | 16.5 weeks | open (below) |
| T12b | Accept-all never beats judge-each on net worth | −$2.59M, t −6.9 | −$3.23M, t −17.3 (accept-all ahead in 26% of seeds) | pass |
| T13 | No bot above 1.5 × the median net worth (end 2002) | careless 1.97 × | focused 1.29 × (careless 1.16 ×) | pass |

Median net worth at the end of 2002, after tuning (1,000 seeds): greedy $18.2M, cautious $11.1M, careless $21.1M (p10 $2.2M),
focused $23.4M, random $1.1M, accept-all $16.8M, judge-each $20.1M. That is above T11's first-pass "2002 ≥ $8M" for greedy.

## What changed and why

### Rules bugs fixed (Core)

1. **Rivals had tier-2 parts from day one** (`Game.Frontier`). The week was clamped to 0, so a lagged rival ("now − 1.5
   years") read the 2000 frontier. Tier 2 of Silicon, Radio, Display and Cells is dated 2000, so every rival, starting
   products included, shipped t2. §7.5 says starting products use t1 parts and rivals see the frontier at now − lag.
   `Frontier` now returns tier 1 for any week before the start. Effects:
   - starting rivals rate 5.1–6.6 instead of 5.7–6.6;
   - the player can win a first-ever tier bonus again;
   - Kobbel reaches tier 2 in mid-2001, Vantine in mid-2000.
2. **Rival products fell out of their band** (`RivalDesign`). Two steps could drop a product a band: the value floor could
   lower the price below the band's floor, and the shelf rounding `Math.Round(price) − 0.01` turned $250 into $249.99 and
   $100 into $99.99. The product was then designed against one band's medians and rated and sold in the band below. Before
   the fix there were no Flagship rival launches. The price now stays inside the band it was built for, and the shelf
   rounding is skipped when it would cross the band floor.
3. **Fallback medians used the fractional year** (`Game.Medians`). §7.2 uses Med0 × g^(y − 2000) with "2000 uses Med0
   exactly, as Pip 1's numbers assume". `ValueMedian` and the rival designer already used the calendar year. Pip 1
   launched at 5.76 in game against 5.90 on the bench; it now launches at 5.89.
4. **Weeks of stock counted units promised to a bulk order** (`Game.WeeksOfStock`). §9 says those units go ahead of
   retail, so they are not on the shelf. With them counted, a 17k bulk order made an empty shelf read as full. The
   restock beat, the low-stock warning and the guided script never fired, and seed 42 sold nothing for 9 weeks.
   `WeeksOfStock` now uses stock less `BulkReserved`. This alone moved T7's week-53 cash from $3.11M to $3.48M at the same
   offer rate.
5. **The exam-season student discount never ended** (`Resolve`, `Dilemmas`). It now lasts 6 weeks, as its card says. The
   price goes back unless the player repriced in between. New Product fields: `PromoUntil`, `PromoFromPrice`, `PromoPrice`.
   A ticker line marks the end.
6. **A liquidator could buy a healthy product's stock** (`Offers`).
   - The trigger divided stock by the trailing 4-week average. A launch ramp, or a restock that lands after stock-out
     weeks, looked like 20–99 weeks of stock.
   - The new `Game.OverstockWeeks(p)` divides stock less bulk-reserved units by a selling rate: the best of the 4-week
     average, last week, and 75% of the best week in the last 8.
   - **This departs from §7.3's literal "stock ÷ trailing 4-week average"** for the liquidator only; `WeeksOfStock` keeps
     the §7.3 rule.
   - The minimum age is now 4 weeks (`LiquidatorMinAge`; it was 8 in code, and the design has none), so §12.2's careless
     order draws its liquidator at about week 17.
   - Before: 1 liquidator offer in 100 guided openings, which the script accepts, selling all stock at 35–70% of cost.
     After: 0.
7. **"Brand" penalties hit awareness instead of loyalty.** §8.1 says "brand ±x" outside §7.4 means Loyalty. Dumping more than
   20k units to a liquidator (−0.02) and a denied defect scandal (−0.1) lowered BrandAwareness, which then pulled every new
   product's starting awareness down. They now lower `S.Loyalty` in that band. The Offers screen already words it as
   "Brand −0.02 … buyers in this band", which fits.
8. **The bulk-order trigger read a stock-out week as a slump.** "≥ 1,000 units a week" now reads `Game.BulkRate(p)`: the
   better of last week and the 4-week average.
9. **A clone the rival cannot build.** Echoline cloned top-selling player products in any band. A clone of a cheap
   Flagship device (often the random bot's) was built with lagged parts and rated 2.8. A clone far under the band's
   medians (qx < `RivalMinQx`) now becomes an ordinary release.

### Tuning (Core constants and the rival designer)

| Change | Where | Why |
|---|---|---|
| Rival **value ceiling**: Kobbel 1.15, Vantine 0.90, Echoline 1.00 (new `RivalDef.ValueCeiling`), not applied in Flagship | Defs, RivalDesign | Rivals' cheap boards clamped up to the band floor got x of 1.3–1.6 and V of +1 to +1.4, so rival launches rated about 6.0. Now, if x at the markup price is above the personality's ceiling, the rival raises its price within the band until x reaches it. The floor rule (§7.5 step 4) is unchanged. In Flagship no slice board reaches the medians, so the band-floor price stays and V pays for the shortfall. T1 moved from about 5.8 to 5.6–5.7 |
| Rival designer stops at its target | RivalDesign | §7.5 step 3: "buys points until qx reaches ambition". The sampled search took the cheapest board over the target, often 15–30% over. It now prefers a board within +10% of the target, then the least overshoot. Far over target, it takes points back (clock, screen, thickness, height, extras) while qx stays at or above the target |
| Rival band feasibility, `RivalMinQx = 0.80` | RivalDesign | A band where the rival's best board is under 0.8 of the band's medians is skipped for its next-best band. This stops tier-1 Flagship boards rated about 3 |
| `OverdraftFloorMin` $750k → **$500k** | Defs | §12.2 names the overdraft floor as a T5 knob. At $750k, careless went bankrupt in 2–10% of seeds and survived 9 weeks at −$2M. At $500k: careless 29%, greedy and cautious 0%, random 28% (1,000 seeds). At $600k (200 seeds): 30% and 32% |
| `OfferWeightScale = 1.0` (new constant, design weights kept) | Game.Offers | A scale of 3.5 brought T12a to 12.3 weeks. It also pushed the T7 median under $3.5M, because the guided script accepts every bulk order and each one empties the shelf. T7 is an M0 gate and T12a misses either way, so the design weights stay |

Kept from the design: Pip 1, every rating formula, Bass awareness, the share model, e_s, U0, Fresh, holding 0.5%, the
insolvency clock, the rival table (band weights, ambition, markup, cadence, lag, floors), and the offer triggers and terms.

## What remains open

1. **T7 is close.** The median clears $3.5M ($3.62M), but only 54% of seeds meet all three parts at once; week-53 cash runs
   $3.2M–$4.0M (p10–p90). Two things cap it:
   - **Supply.** The script (`OpeningTests.PlayGuided`, also `SmokeRunner`) reorders 10k only when no batch is in flight.
     With a 4-week lead time that is about 2.5k units a week, while demand runs at 1.3k (week 13), 2.2k (week 21) and
     3.9k (holiday), close to §12.2's script.
   - **Bulk orders.** The script accepts every bulk order, whose units go ahead of retail.
   - With the restock counting units on order (T7*), week 53 is $6.1M, but the low point drops out of range in about a
     third of seeds, and units reach 150k against §12.2's 103k. That variant is not a drop-in T7 fix.
   - The demand is generous partly because Flagship demand spills to Mainstream products (item 3).
2. **T3 top 10% ≥ 8.5 (p90 7.46, max 8.7 in 4,000 greedy launches).**
   - At x ≈ 1.1, V is +0.3, so 8.5 needs Q ≈ +1.4 (qx ≈ 1.9), F +0.25 and I +1.0 together.
   - A rating-maximising search with 700 boards per band peaks at R 8.9 at the reference price (x ≈ 1.5) with t2 parts,
     and about 8.2 when forced to x ≈ 1.1.
   - §8.2's "very strong 8.7" case is priced at ref with brand +0.3.
   - Recommendation: for the slice, measure T3's top decile against 8.0 (the Expo hit line), or re-state the greedy bot's
     price rule as "x ≈ 1.1 or ref, whichever rates higher".
3. **Flagship is thin in the slice.** No board buildable with slice parts reaches the Flagship fallback medians.
   - Best qx in Flagship: 0.79 at tier 1, 0.97 at tier 2, 1.17 at tier 3. BUILD tops out near 20 against a median of 40
     until metal shells (M2).
   - Rival Flagship launches rate 5.6 only because they price at the band floor; 2002 Flagship launches drift to 4.9.
   - Flagship demand (15% of handset buyers) mostly goes to Mainstream products through spillover.
   - Recommendation: lower the Handset Flagship Med0 for 2000 (for example BUILD 40 → 22, FEATURES 56 → 44).
4. **T12a (16.5 weeks per offer against 6–10).** The bulk trigger (age 2–30 weeks, shelf appeal ≥ 6, ≥ 1k units a week) holds
   for only about half the weeks a product is on sale, and each offer waits out the 5-week gap. The full Era-1 set of
   offer types (M2) should close most of it. If it must close in the slice, raise `OfferWeightScale` only after the
   guided script stops accepting every bulk order, or after bulk orders deliver in parts (item 6).
5. **T9 with re-arranging.** Adding a part and re-running auto-arrange can lower unit cost: in 445 of 28,739 checks the new
   part pushed the battery rectangle down by a row or more, and the cells lost saved more than the part cost (for example
   Li-ion II at $0.57 a cell). With the part placed in free cells and the board unchanged, there are 0 violations, which
   is the property the test checks. It is a design question whether the cost readout should explain this ("−6 battery
   cells: −$3.4").
6. **Bulk orders blank the shelf.** An accepted bulk order reserves stock ahead of retail (§9) and delivers all at once, so
   orders of 4–10 weeks of sales (up to 86k units in the logs) leave retail at zero for weeks. About 45–48% of the
   sensible bots' empty-shelf weeks have units held for a bulk order. Consider partial deliveries, or capping N at the
   stock plus one batch.
7. **The patience readout reveals the reservation.** `PatienceCost` returns 0 for any ask at or under the reservation, and
   §10.2 shows the cost before sending, so a player can find the reservation for free by moving the slider. The
   judge-each bot does not use this.
8. **Rival awareness saturates.** Rival products climb to A ≈ 0.85–0.9 within about 6 months. Their marketing (4–8% of
   revenue) maxes p_mkt, and word of mouth with δ halved holds the equilibrium near 0.8 whatever the spend. This follows
   the §7.4 formulas. Rival ratings fell (T1), so Pip 1 now sells as §12.2 expects.
9. **U0 for a new category.** §7.1 says a category uses U0 = ln 5 for its first two years, but `Game.U0()` always returns
   ln 2, Handset 2000–2001 included. Adding it would cut 2000–2001 sales by about a third and needs re-tuning T5 and T7.
   It is left as is.
10. **T5 sits near its limits** (careless 29% against 35%, random 28% against 30%). Both bot definitions are loose. The
    $500k floor leaves §12.2's careless opening only $64k inside it.

## Changes needed in files this work does not own

- `Client/Screens/FinanceScreen.cs:119` hard-codes "the larger of $750k". Use `Game.Money(Defs.OverdraftFloorMin)`.
- `Client/Screens/OffersScreen.cs` (trigger checklist, about lines 1019–1042) should read the same quantities as the rules:
  - `G.BulkRate(p)` for "a week";
  - `G.OverstockWeeks(p)` for the liquidator's weeks of stock;
  - `Game.LiquidatorMinAge` (4) for the liquidator's age.
- `Tests/DeviceForge.Core.Tests/OpeningTests.cs` and `Client/SmokeRunner.cs`: optional. Read item 1 before changing the
  restock rule.
- `Client/Screens/DilemmaModal.cs`: if the exam-promo card shows a duration, it is now 6 weeks, and the price returns
  afterwards. Core's option text says so.
