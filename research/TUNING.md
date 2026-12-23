# SOLDERLINE balance tuning

## 0.3.0: people, specs and research, 2000 to 2026

**In short.** Bots now play whole companies with people, courses, talents, small upgrades, breakthroughs and extras. The final rules were measured on
400 seeds a bot (100 for the side bots) that were not used for tuning. Of the gates in `docs/DEPTH.md` 11 that bots can measure, these miss:

1. **The sensible bot buys 96% of the breakthroughs.** Wanted: 75 to 95%.
2. **The slow bot waits too long between purchases:** up to 9 weeks to 2012 and 12 to 2026 in nine games of ten. Wanted: 8.
3. **"No best way" passes only as we read it.** Bots that buy Stronger or Leaner *first* end within 1.3 times of the others. Read word for word (only that kind,
   never the other) the gap is 3.7 times in 2012 and 8 in 2026: a clear miss. **The owner should say which reading counts.**

The years after 2012 hold up as well as those before, so nothing here asks for the story to stop at chapter 3. The 1,000 seeds planned for the whole story were
not run (chapter 1 was, see the end). Nothing was played by a person or in Unity.

### Run it

| Command | What | Time here |
|---|---|---|
| `pwsh tools/balance.ps1 -Quick` | 10 seeds, 4 bots | under a minute |
| `pwsh tools/balance.ps1` | 40 seeds, 11 bots | 5 to 10 minutes |
| `pwsh tools/balance.ps1 -Seeds 400 -From 50000 -Bots Sensible,AllIdeas,AllPhone,Stronger,Leaner,Slow` | the table below | about 20 minutes |
| `pwsh tools/balance.ps1 -Worth` | each upgrade and talent alone | seconds |

A run is split into parts in separate processes; the games are the same whatever the number of parts. `-Keep` goes on after a stop.
**Quick numbers are noise for money.** Medians of 10 to 20 seeds moved by 30% for no reason. Tune on 40 or more, then check on other seeds.

### Targets and results

400 seeds a bot (50000 to 50399), medians, unless a line says otherwise. "Own" targets are not in DEPTH.

| Target | Wanted | Measured | |
|---|---|---|---|
| Pip 1 | $65.0-65.6, 5.8-6.0 stars | $65.36, 5.90 | pass |
| Opening with Lithium and one hire (100 seeds) | low $0.35-0.65M in weeks 8-10, over $1.5M by week 32 | $474k in week 9; $2.2M in week 32. All of it at once in 82% of games | pass |
| Sales 2002 / 2006 / 2013 / 2026 | $15-40M / 60-120M / 250-450M / 500M-1B | $33M / 113M / 316M / 606M | pass |
| Workshop / Studio / Tech / Campus | 2000-01 / 2003-04 / 2007-09 / 2014-17 | 2000 / 2003 / 2008 / 2015 | pass |
| Cash at year end after 2006 | at most 1.5 x that year's sales | 1.29 in the worst year. It moves between 1.3 and 1.5 with the seeds | pass |
| Touch shock: worst of 2007-2009 | over 60% of 2006 | 109% | pass |
| Longest wait between two purchases | at most 8 weeks | see the next table | **slow misses** |
| Longest time with nothing affordable, worst of 400 games | under 13 weeks | 4 weeks, slow 7. Counts anything, also an extra nobody would want | pass |
| Breakthroughs bought by 2026 | sensible 75-95%, slow at least 60% | **96%**, slow 91% | **miss** |
| Rival ratings, every chapter and band | 5.5 +/- 0.3 | 5.28 to 5.77 | pass |
| Never-research (100 seeds) | loses money within three years | 86% of games, 2007 to 2010 | pass |
| No best way: best / worst net worth of five characters | at most 1.5 | 1.27 in 2012, 1.30 in 2026, **as we read it** | see above |
| Every shape, every date | a legal board with 8 hours | a test checks it | pass |
| Bankrupt | under 3% (own) | 0 in every bot that plays on purpose | pass |
| Dead years: no phone, or under six things bought | none (own) | none | pass |
| Losses in a row after 2002 | at most 2 years (own) | 2, and about 7 such years in all | pass |
| Save after 27 years | under 4 MB | 1.4 MB | pass |

**The longest wait of a game, in weeks: middle game / nine in ten / worst of all.** A wait passes when nine games in ten stay within 8 weeks; the middle one alone would hide too much.

| Bot | To 2012 | To 2026 | Games over 8 weeks by 2026 |
|---|---|---|---|
| Sensible | 6 / 6 / 7 | 7 / 8 / 24 | 4% |
| All-Ideas | 7 / 7 / 10 | 7 / 8 / 32 | 8% |
| All-Phone | 6 / 7 / 9 | 8 / 8 / 13 | 7% |
| Stronger first | 6 / 6 / 12 | 7 / 8 / 26 | 3% |
| Leaner first | 6 / 6 / 15 | 7 / 8 / 30 | 8% |
| **Slow** | **8 / 9 / 11** | **10 / 12 / 14** | **99%** |
| Start in 2007 (100 seeds) | 8 / 9 / 10 | 9 / 10 / 12 | 68% |
| Start in 2016 (100 seeds) | - | 9 / 10 / 11 | 71% |

- The rare long ones come after 2020: everything small is bought and the bot finds the last breakthroughs too dear for what they bring. Refining now goes on when the next generation is
  out, which cut the sensible bot's games over 8 weeks from 9% to 4%, and All-Ideas from 24% to 8%.
- Slow and later companies wait because fewer people make fewer points while prices follow the calendar. They could always buy *something* within 7 weeks; they were saving for something better.

### Readings to decide, and what the bots changed

- **Stronger and Leaner buy their kind first**, not only. A company that refuses half of all upgrades ends 2026 with 0.28 (only Stronger) or 0.13 (only Leaner) of the
  sensible one's net worth and about 70,000 points unspent (100 seeds). We think that is right, but it is not what DEPTH says.
- **Slow fills 60% of its desks** (it was 50%): six people in 2003 and seven in 2016, near the player DEPTH 4.2 describes.
- **The bots play better, and that moved the results more than the rules did.** They read the upgrade cards as a player does, stick to a goal, do not launch
  a phone whose forecast is bad, and send people to school. The old slow bot launched 56 phones a game that shops dropped; that was the bot, not the game.
- **Bad play:** over 27 years the random bot is bankrupt in 26% of games by 2002 and in all of them by 2026. The careless one, which stops research after 2001, never is: it lives off its savings
  and shrinks to $2M in 2026 (100 seeds).

### A sensible company over time

| Year | Sales | Cash | House | People | Points a year | Stars | Share of the named makers' phones: you, Kobbel, Vantine, Echoline, Corvane, Zhurav |
|---|---|---|---|---|---|---|---|
| 2000 | $33M | $7M | 2 | 7 | 660 | 7.1 | 21 40 7 32 - - |
| 2002 | $33M | $25M | 2-3 | 7 | 1,580 | 7.0 | 42 24 6 28 - - |
| 2006 | $113M | $104M | 3 | 9 | 3,950 | 7.1 | 58 10 5 27 - - |
| 2010 | $177M | $208M | 4 | 11 | 6,310 | 6.4 | 43 17 4 27 8 - |
| 2012 | $333M | $374M | 4 | 11 | 6,430 | 6.9 | 41 20 4 27 7 - |
| 2016 | $382M | $222M | 5 | 13 | 9,530 | 6.6 | 39 15 5 25 7 9 |
| 2020 | $626M | $270M | 5 | 13 | 10,160 | 6.5 | 41 12 4 21 7 15 |
| 2024 | $500M | $637M | 5 | 13 | 9,950 | 6.0 | 28 17 7 26 8 14 |
| 2026 | $606M | $723M | 5 | 13 | 10,080 | 5.9 | 29 12 9 24 11 15 |

The many small makers nobody names are not in the shares.

**Net worth in 2026** (one game in ten is below / median / one in ten above): sensible $0.73B / 1.08B / 1.53B, slow $0.34B / 0.44B / 0.64B. No company of a later start went bankrupt.

### Pace in weeks and in real minutes

Normal speed is 2x: 6 seconds a week. "Played" adds the design's time for decisions (DEPTH 5.4: 25, 20, 18, 17, 15 minutes a year). It is an estimate, not a timing.

| Average time between two weeks with a purchase | 2000-02 | 2003-06 | 2007-12 | 2013-18 | 2019-26 |
|---|---|---|---|---|---|
| Sensible, weeks | 1.8 | 2.1 | 2.9 | 3.0 | 3.6 |
| running / played, minutes | 0.2 / 0.8 | 0.2 / 0.8 | 0.3 / 1.0 | 0.3 / 1.0 | 0.4 / 1.0 |
| Slow, weeks | 2.2 | 3.0 | 4.3 | 5.4 | 5.1 |
| running / played, minutes | 0.2 / 1.0 | 0.3 / 1.2 | 0.4 / 1.5 | 0.5 / 1.8 | 0.5 / 1.5 |

A wait of 8 weeks is 0.8 minutes running and 2.3 to 2.8 played; the slow bot's 12 weeks after 2018 are 1.2 and 3.5.

### Steps hardly anybody would buy

`-Worth` takes the usual phone of each date, with and without one step, lays both out for the best result, and compares weekly profit.

- **Screen and Network steps are worth most** (4 to 19% more profit each), Chip and Body follow. Memory and Storage steps are worth 0.5 to 1%.
- **Refine** is worth 0.1 to 1% for most lines, 1 to 3% for Screen and Software. It got cheaper and stronger, and stays a filler.
- 60 of 357 steps on a middle phone and 92 of 362 on a top phone bring under 0.3%. Most are Refine; the rest are Memory and Storage steps, and Body 2 to 5.
- **A new Screen is a loss on a middle phone** (about -7% at the same price) and the best buy on a top phone (+37%). That is the choice "new and hot, or proven".
- **The last ones come too late to pay back.** The sensible bot buys Screen 12 (2025, $392M) in 19% of games, Storage 9 (2026) in 11%, Network 9 (2025) in 42%.
- **Extras** pay when a cell is free and cost stars when they break the battery's rectangle. Bots fit most of them in 13 to 90% of the phones they could go into. **Face key: 5%.** The
  Finger key already does its job, and it needs the Front camera as well.
- Nobody upgrades the first battery: Lithium comes at once.

### Second look at the rules (after the tables above)

Bugs and holes found by reading, and by random taps on whole companies (`FuzzTests`, `RepairTests`). The numbers above were measured before these changes; 60 seeds of nine bots
afterwards give the same passes and misses. All-Ideas was played again on the same 400 seeds as the table: longest wait to 2026 7 / 8 / 24 weeks, 7% of games over 8.

| Was | Now |
|---|---|
| A Night Owl's week was promised and shown in the talent list, but no phone was ever ready sooner | The week counts |
| Cheap rival phones could carry memory, storage or software four and more generations old (24 MB in 2020) | No part is more than two generations behind what its maker can use. Rival ratings moved by at most 0.06 |
| Investors came again and again, over 100% of the company | They own 60% together at most |
| Their money counted as a deal, so "Sales" on the Money page could read $0 | A line of its own: not a sale and not a profit |
| Planning a launch twice paid for the event twice | Only the difference is paid or given back |
| Stopping a phone called off boxes that a signed bulk order waited for | Those boxes still come |
| Five people waited for a talent, and an event card came, in the first week of a start in 2016 | One waits; no card for eight weeks |
| Companies from old saves that had played past 2007 never met Corvane or Zhurav | They arrive with the first week |
| A cheaper sister of a phone in sell-off could be planned below $0 | $19 at least |

Left as it is: the Supply badge works at the moment an order is placed and is paid by the week, so moving it round before each order saves a few hundred dollars a week. A matched
job offer adds a fifth to the pay each time it comes. Both are far too small to matter.

### Talents that did little

| Talent | Before | Now | Worth now, about |
|---|---|---|---|
| Night Owl | only mattered on one card | also a phone a week sooner | 2.5% profit |
| Long Breath | 1% of one person's points | never has to rest | 3 to 4% of one person's points |
| Finisher | 10% less work | 20% less | about a week off a breakthrough |

**Still weak:** Thermal Whisperer (0.4% profit on average, 3.4% on a hot phone), Packer (0.9 more battery cells, only for boards packed by the button), Ex-Kobbel (news only).
**Strongest:** Steady Hands (4 to 7%) and Perfectionist (2 to 3%). These are estimates by the rules for one company, not from whole games.

### What changed in this round

| Change | Before | Now | Why |
|---|---|---|---|
| Studio, Tech Building, Campus open at | $60M, 300M, 1.5B | $125M, 650M, 2B | They came one to five years early |
| Tech Building and Campus cost | $25M, 250M | $70M, 550M | Money had nothing to go into |
| Points x of the buildings | 1.25, 1.5, 1.75 | 1.2, 1.4, 1.7 | A small team fell too far behind |
| Breakthrough cash from 2015 | - | +6% for each year after 2014 | The same |
| Cash for old news | -30% a year | -40% a year, down to 5% | A poor company must be able to come back |
| Small upgrades, times their DEPTH price | up to 3 from 2010 | 1.5 in 2002, 2.6 in 2005, 2.8 in 2011, 2.3 in 2016, 1.8 from 2021 | The list ran dry in 2005 and waits were long after 2020 |
| Refine | 3% cheaper, 40-70%, closed once the next generation is out | 5% cheaper, 30-45%, always open | Nobody wanted it, and the list ran dry late |
| Stronger adds to a part's cost | 3% | 5% | Closer to Leaner |
| Memory and Storage cost a generation | x1.18, x1.22 | x1.12, x1.14 | A new one was a loss |
| Builders' polish a skill point | 0.25%, at most 5% | 0.08%, at most 2% | Three builders on every phone was the one best way |
| Extras | +5% each | 5 to 12% | Some were never fitted |
| Rivals | - | slower with colour (2003-06), a little less effort in the low and middle bands, no poor phones or copies in the top band before 2003 | Rating gates |
| Small makers nobody names | - | more of them in 2002-03 and 2018-21, fewer in 2023-24 | First-chapter sales; a slump in 2023 |
| Chapter goals 2018 and 2026 | $1.5B, $4B | $750M, $1.3B | Nobody came near |
| Share history | 260 weeks | 416 | Chapters 3 and 5 judge rivals on all their years |
| Bulk orders | did not count | count towards knowing a part | Bug |

Kept from the round before: catch-up in points (-15% a year, down to 40%), Leaner -16% cost, rivals' costs and their new owner instead of going under, the usual phone as a yardstick.

### Weak spots to know about

- **Sales sag in 2023 and 2024** ($626M in 2020, $500M in 2024) and stars slide from 7 to 6 over the story. Not a crisis, but the last chapter does not climb.
- **About seven loss-making years** after 2002, two in a row in the median game. They are years with a new building or several big breakthroughs, paid from savings.
- **The sensible bot outsells every single rival in nearly every year from 2001 on**, with almost 60% of the named makers' phones around 2005. Vantine stays under 10%.
- **People are on Ideas 92% of the time.** A phone or a breakthrough needs somebody for a few weeks only, so the choice of job matters at moments, not all the time.
- **Hardly any rival phone in the top band before 2003** (about one in two games).
- **Points almost never go unspent** by the bots, which buy the best card every week. A person will be slower, so real waits will be longer than these.

### Speed

Timed once, by hand, on this PC: one week takes 0.1 ms in the middle and 107 ms at worst, in late 2002, when the first usual phones are worked out. The spec sheet takes about 1 ms, all cards
together 4 ms. **Please time all three on an iPhone.** The shelf's figures are now worked out once a change instead of at every question; the games stay the same to the last digit.

### The first three years again (1,000 seeds, `BalanceReport`)

Greedy: 6.77 stars, $23M net worth in 2002. Rivals 5.50 / 5.76 / 5.76. The random bot goes bankrupt in 28% of games (limit 30%). The richest bot has 1.39 times the middle one (limit 1.5).
Three old misses stay: T3 (90th percentile), T5 (the careless bot never goes broke) and T12a (offers come every 11 weeks, not 6 to 10).

# The first slice (2000-2002)

## Fair scores: price edges and body size (round 3)

**Two unfair scores are gone.** At $100 against $99 the starter phone gained half a point, and at $250 it lost two. The
largest body scored 7.33 against the starter's 5.90 for free. Both came from the rules, not from the player's design.

| Starter phone | Before | After |
|---|---|---|
| $99 / $100 | 6.62 / 7.14 | 6.93 / 6.90 |
| $149 | 5.90 | 5.88 |
| $249 / $250 | 4.80 / 2.80 | 4.19 / 4.18 |
| Largest move for $1, all designs and shelves tested | 2.00 | **0.07** (limit 0.15) |
| Weekly buyers at $99 / $100 (forecast) | about 4,500 / 7,300 with the scores fixed and the old listing rule | about 5,000 / 4,900 |

| Body at $149, tier 1 | Volume | Before | After |
|---|---|---|---|
| 50 × 115 × 18 (starter) | 104 cm³ | 5.90 | 5.88 |
| 54 × 115 × 18 | 112 cm³ | 6.43 | 6.32 |
| 54 × 140 × 16, the best one | 121 cm³ | – | 6.7 |
| 62 × 140 × 18 | 156 cm³ | 7.33 | **5.75** |
| 62 × 140 × 26, the largest | 226 cm³ | – | **4.71** |

### What changed in the rules

| Change | Where | Why |
|---|---|---|
| **The shelf slides with the price.** Between the reference prices of two bands (log scale), a phone is judged by both: medians, weights, median value, comfort mass, pocket size, loyalty, cooldown, expectation and must-haves | `Market.Between`, `Game.ShelfAt` | One blended set of expectations gives one score index and one set of reasons. Blending two finished ratings, as tried before, cannot be explained in a review. A narrow ±10% blend does not work either: a price cut can still lower the score there |
| Median value compares each phone with the buyers at its own price | `Game.ValueMedian` | The index is now measured at the phone's price, so dividing it by the bare price made cheap Mainstream phones look like bargains. That alone cut the greedy bot's net worth in half |
| A dearer band never expects less than a cheaper one | `Game.Bands` | A few odd launches could otherwise make a price cut look worse |
| The spillover handicap slides too: 0 near a band's reference price, 1.2 by the next one, out of sight beyond | `Market.Handicap` | Raising the price from $99 to $100 sold 60% more phones |
| Stamina levels off above the median, at 1.5 × (was a hard stop at 2 ×) | `Rating.StaminaRatio` | Battery was the whole reason to build huge |
| **Too big for a pocket**: −0.025 per cm³ over 127 / 120 / 110 cm³ (Value / Mainstream / Flagship), at most −1.5, its own line in C | `Rating.BulkPenalty` | The trade-off. The best tier-1 body is about 120 cm³ |
| "No real upgrade" compares both phones on today's shelf and fades in between +10% and +5% | `RatingInputFor` | It compared index values from two different years, and a dollar could flip the whole −0.3 |
| Handset Flagship Med0 44 / 46 / 42 / 40 / 56 → 40 / 42 / 42 / 24 / 48 | Defs | No board of these years reaches the old values (open item 3 below), and they now also touch prices from $160 up |
| Rivals work to an index that includes the pocket mark, and solve their price on the sliding shelf. In Flagship they leave x at 0.95 or more | Game.Rivals | T1 |
| Handset D0 36,000 → 38,000 | Defs | Pays back what the slide took from sales around $150 (T7) and gives weak players air (T5 random) |
| `OverdraftFloorMin` $650k → **$750k**, the design value | Defs | It was $650k only to push the careless bot into its band (below) |

### Gates, 1,000 seeds per bot (100 opening seeds)

"Before" is the table of the next section (floor 1.34). "After" includes the event cards of this round.

| Target | Before | After | Status |
|---|---|---|---|
| T1 rival median | V 5.60, M 5.69, F 5.64 | V 5.43, M 5.67, F 5.46 | pass |
| T2 junk | 2.27 | 2.27 | pass |
| T3 greedy median / p90 | 7.00 / 7.45 | 6.79 / 7.14 | median passes, p90 misses as before |
| T4 starter on fixed medians | 5.90, $65.36 | 5.90, $65.36 (5.88 in the game) | pass |
| T5 greedy / cautious / random bankrupt | 0% / 0% / 23% | 0% / 0% / 27% | pass |
| **T5 careless bankrupt (15–35%)** | 27% | **0%** | **miss, on purpose** (below) |
| T6 | 99% | 99% | pass |
| T7 guided opening | $476k @ wk 9 / wk 21 / $3.66M (59% all ok) | $474k @ wk 9 / wk 22 / $3.63M (59%) | pass |
| §12.2c careless opening | −$435k, 0% bankrupt | −$435k, 0% bankrupt | pass |
| T9 | 0 / 0 / 0 | 0 / 0 / 0 | pass |
| T10 peak week | 16 | 18 | pass |
| T12a weeks per offer | 15.6 | 15.5 | misses as before |
| T12b accept-all minus judge-each | −$3.58M, t −21.0 | −$3.89M, t −18.1 | pass |
| T13 best bot / median | 1.25 × | 1.23 × | pass |

Median net worth: greedy $20.9M, cautious $17.2M, careless $25.6M, focused $22.9M, random $0.6M, accept-all $19.4M, judge-each $23.5M.

### Why the careless bot no longer goes broke

It designs for the highest rating, and the highest rating used to be the giant body. That phone cost $88 to make and had
an inflated forecast, so 2.5 × the forecast was a bet of several million dollars. Its bankruptcies were a side effect of the
exploit. Now it builds a $72 phone with an honest forecast, and 2.5 × that is a risk the sales can carry.

Over-ordering is still punished, only later. Same bot, 200 seeds:

| Orders, × forecast | 2.5 | 3 | 3.5 | 4 |
|---|---|---|---|---|
| Bankrupt | 0% | 0% | 13% | 84% |

An overdraft floor of $500k did not bring it back (0%, 60 seeds, on an earlier variant of these rules). What would is a harsher game for everybody: less demand or a
shorter rescue time. That hurts a new player much more than it teaches one, so the gate gives way. **Proposal:** state T5 for
a bot that orders 3.6 × its forecast, or drop the lower bound. The report prints the row as T5*.

**Still true, and worth watching:** the careless bot is the richest (1.23 × the median, limit 1.5). It rarely runs out of
stock, while the careful bots stand with an empty shelf 40% of the time.

Tests: `FairScoreTests` (price sweeps on six live games at four dates, body sweeps, live appeal against real sales).

## Event cards, 2000–2002 (round 3)

14 new cards, 17 in all. Each story year has its own; the exam card comes every year with a new option and remembers the
last answer. The week's card is drawn by weight × fit × how new it is, from the same random stream, so a seed always tells
the same story. The bills grow with yearly revenue (× 1 at $6M, × 5 at the most). The last option is always free.

- Greedy bot, 60 seeds: a card never seen before in 2000, 2001 and 2002 in 60 of 60 games. 12.5 cards a game (3.3 before).
- The defect story used to fire at the launch itself, when nothing had been sold, so a recall cost $0. It also needed a rate
  above 6%, which only a throttling phone with two or three new tiers reaches. It now comes 5 weeks after the launch, above 5%.

## The lesson's gentle start (round 3)

Lesson games only; the harness bots never see it. Rivals hold their launches until the first phone is out, no cards or price
wars come until 8 weeks after, and the shop next door sells at least about 700 a week for 8 weeks.

- The two first phones rate 5.95 and 5.92. Median cash in week 53: big screen $3.54M, long talk $3.72M.
- Prices of 0.85, 1 and 1.2 × the advice with batches of 0.5, 1 and 1.5 × all end the first year above $0.5M (4 seeds each).

## Rival price floor 1.15 → 1.34 (after v0.1.0)

Rivals keep 75% of the price, so they break even at cost / 0.75 = 1.333 × cost. The old floor of 1.15 × cost let a rival
sell at a loss, and Kobbel went bankrupt in most games. `Defs.RivalPriceFloor` = 1.34 now applies to a rival's launch
price, Kobbel's reaction cut and his price war. Prices already on sale in an old save stay until the next cut.

"After" is 1,000 seeds per bot (seeds 1000–1999, 100 opening seeds). "Before" is the round 2 table below for T1–T13, and
a 1,000-seed `DiagnosticRivalReactions` run on v0.1.0 for the Kobbel rows.

| Target | Before (1.15) | After (1.34) | Status |
|---|---|---|---|
| Kobbel bankrupt by end 2002, greedy / random bot | 75% / 34% | **0% / 0%** | the aim of the change |
| T1 rival launch median | V 5.68, M 5.62, F 5.64 | V 5.60, M 5.69, F 5.64 | pass |
| T2 junk | 2.27 | 2.27 | pass |
| T3 greedy median / p90 | 6.98 / 7.46 | 7.00 / 7.45 | median passes, p90 misses as before |
| T4 Pip 1 | 5.90, $65.36 | 5.90, $65.36 | pass |
| T5 bankrupt: careless / greedy / cautious / random | 23% / 0% / 0% / 25% | 27% / 0% / 0% / 23% | pass (95% CI: careless 24.0–29.4%, random 20.6–25.8%) |
| T6 | 99% | 99% | pass |
| T7 guided opening | $474k @ wk 9 / wk 22 / $3.63M (56% all ok) | $476k @ wk 9 / wk 21 / $3.66M (59%) | pass |
| §12.2c careless opening | −$436k, 0% bankrupt | −$435k, 0% bankrupt | pass |
| T9 | 0 / 0 / 0 | 0 / 0 / 0 | pass |
| T10 peak week | 17 | 16 | pass |
| T12a weeks per offer | 16.9 | 15.6 | misses as before |
| T12b accept-all minus judge-each | −$3.45M, t −19.6 | −$3.58M, t −21.0 | pass |
| T13 best bot / median | 1.28 × | 1.25 × | pass |

Median net worth at the end of 2002: greedy $17.1M, cautious $9.7M, careless $20.1M, focused $21.5M, random $1.3M,
accept-all $15.4M, judge-each $19.0M. The sensible bots end a little lower than before because Kobbel stays in the market.

**Kobbel's price reactions still appear** (1,000 seeds, per game, bankruptcy notices not counted):

| Bot | Cuts before → after | Average cut before → after |
|---|---|---|
| greedy | 0.19 → 0.26 | 12.0% → 12.0% |
| random | 0.20 → 0.22 | 9.8% → 10.7% |

They were rare before and are slightly more common now, because he lives to make them.

**Two small corrections came with it.**

- At the higher floor, a price war could "drop" a phone to the same or a higher price (3 times in 200 random-bot games).
  Kobbel now starts one only when he can really go lower.
- The ticker names the real size of his cut instead of always "12%".

A 200-seed run gave the same Kobbel cuts and bankruptcies with and without these.

Tests: `SuccessorTests.NoRivalPhoneIsEverSoldUnderBreakEven` (20 seeds, 156 weeks) and `KobbelCallsAPriceWarOnlyWhenHeCanCut`.
GAME_DESIGN §7.5 still says 1.15 and needs the owner's edit.

## Round 2 (after the M1 slice build): summary

Before and after, both at **1,000 seeds per bot** (seeds 1000–1999, 100 opening seeds). "Before" is commit 4e015a8.

| # | Target | Before | After | Status |
|---|---|---|---|---|
| T1 | Rival launch median 5.5 ± 0.3 per band | V 5.68, M 5.62, F 5.63 | V 5.68, M 5.62, F 5.64 | pass |
| T2 | Junk < 3 | 2.27 | 2.27 | pass |
| T3 | Greedy median 6.5–7.5; top 10% ≥ 8.5 | 6.98 / p90 7.46 (max 8.7) | 6.98 / p90 7.46 (max 8.7) | **median passes, p90 misses: out of reach under §8.1 at x ≈ 1.1 (evidence below)** |
| T4 | Pip 1 R 5.5–6.5, $60–70 | 5.90, $65.36 | 5.90, $65.36 | pass (BenchTests unchanged) |
| T5 | Bankrupt by end 2002: careless 15–35%, greedy/cautious < 3%, random < 30% | 29% / 0% / 0% / 29% (careless 28.9%, random 28.6%, 95% CI to 31.4%) | **23% / 0% / 0% / 25%** (careless 23.4%, random 24.7%, CI to 27.4%) | pass, now centred |
| T6 | Rating inside the free focus-group range ≥ 90% | 99% | 99% | pass |
| T7 | Guided opening | $474k @ wk 9 / wk 22 / $3.62M (54% all ok) | $474k @ wk 9 / wk 22 / $3.63M (56%) | pass |
| §12.2c | Careless opening survivable inside the floor | −$436k, $64k inside the $500k floor | −$436k, **$214k** inside the $650k floor | pass |
| T9 | Monotonicity | 0 / 0 / 0 | 0 / 0 / 0 | pass |
| T10 | Peak week 12–30 | 17 | 17 | pass |
| T12a | 1 offer per 6–10 weeks | 16.5 | 16.9 | **miss: out of reach with the slice's two offer types (evidence below)** |
| T12b | Accept-all never beats judge-each | −$3.27M, t −18.2 | −$3.45M, t −19.6 | pass |
| T13 | No bot above 1.5 × median | focused 1.29 × | focused 1.28 × | pass |

A 200-seed run is too noisy to judge T5: its standard error is about 3 points. The brief's "careless 33% against 35%"
was a 200-seed reading; at 1,000 seeds it was 28.9%. Random, at 28.6% with a 95% interval up to 31.4%, was the closer call.

### Rule changes in round 2

| Change | Where | Why |
|---|---|---|
| `OverdraftFloorMin` $500k → **$650k** (§11.3 says $750k) | Defs | Careless and random both sat near their caps. The careless bankruptcy rate is steep in the floor (1,000 seeds, careless / random): $500k 28.9% / 28.6%; $550k 27.2% / 27.4%; $600k 25.7% / 26.9%; **$650k 23.4% / 24.7%**; $750k 18.1% / 23.0%. $650k centres careless in its 15–35% band, gives random a margin, and keeps §12.2's careless opening $214k inside the floor. Greedy and cautious stay at 0%. $750k (the design value) also passes, but careless is then 3 points above the band floor |
| Offer frequency scales by relationship: weight × (1 + 0.15 × mean relationship of the type's roster), floor ×0.1 | Game.Offers `RosterFactor` | §10.2 ("frequency by ±15% per point") was not implemented. It rewards delivering bulk orders. It does not move T12a, because relationships start at 0 |

Everything else in round 2 is new rules from the brief. None of it changes the simulation for the bots, because bots
never hire leads, cancel research or take a miniaturise pick. A 200-seed run before and after it matched line for line,
except T6. The focus-group noise is now one draw per design, so the T6 sample changed: 100% → 99%.

### T3: why the top decile cannot reach 8.5 in the slice

**The bound.** R = 5.5 + Q + V + F + M + I + C.

1. At x = 1.1, V = 2 tanh(0.15) = +0.30.
2. In Mainstream, x = 1.1 at the band's top price ($249.99) caps qx at about 1.1 × 250 / 159 ≈ 1.73, so Q ≤ 1.5 log2(1.73) = +1.19. This uses the value median 1/ref; the live median, built from rival launches near qx 1.0–1.1 at about $150, gives the same.
3. F ≤ +0.25.
4. So R ≤ 7.24 + I + C, for any bot and any board.
5. 8.5 therefore needs I + C ≥ 1.26. I is capped at +1.0, and the +0.5 newcomer bonus is on a company's first device only. C's only positive part is loyalty, which starts at 0.
6. The other bands are lower:
   - Value: the $99.99 cap gives qx ≤ about 1.59.
   - Flagship: the medians are out of reach of slice parts (qx 0.97 at tier 2).

A tenth of greedy launches cannot clear 8.5 at x ≈ 1.1 in 2000–2002. §8.2's "very strong 8.7" case is priced at ref (x ≈ 1.5).

**Supporting evidence.**
- `DiagnosticTests.DiagnosticRatingCeiling` (`HARNESS_DIAG=1`) runs a rating-maximising search (600 boards per band) in the greedy bot's game at weeks 30, 60, 90 and 120. It peaks at 8.2 at x = 1.1 and 8.4 at ref. These are not strict ceilings: the bot has just launched, so cooldown is in them.
- Setting `PredecessorId` on the bots' successors, for the +0.25 new-tier term, moved p90 from 7.46 to 7.48. The no-upgrade penalty takes most of it back.

**Recommendation (design owner):** measure T3's top decile at the greedy bot's best of x ≈ 1.1 and ref, or against the Expo hit line (8.0), or over the full Era 1 horizon (2006), when t4–t5 parts exist. Do not tune §8.1 for it: Pip 1, T1 and T2 pin the formula.

### T12a: why the slice cannot reach one offer per 6–10 weeks

`DiagnosticTests.DiagnosticOfferTriggers` (greedy, 60 seeds) counts, for every selling week, why the bulk-order trigger
was false:

- The trigger holds in only **30%** of selling weeks, and 25% of weeks fall inside the 5-week gap after an offer.
- It fails because:
  - the product is past 30 weeks old: 23%;
  - R_eff is under 6: 22%;
  - an accepted order is still awaiting delivery, which blocks a second order on that product: 17%;
  - an offer is already open: 5%;
  - sales are under 1,000 a week: 4%.

With the 5-week gap and the 0.35 cap, the fastest possible rate is about one offer per 8 weeks, and only if a trigger
held every week.

Measured at 200 seeds on the final $650k floor, also letting a second bulk order spawn while an accepted one awaits
delivery (the 17% guard; §10.1 only limits open offers):

| `OfferWeightScale` | Guard as is | Guard lifted | T7 week-53 median (seeds all ok) | T5 random |
|---|---|---|---|---|
| 1.0 | 16.4 (round 1 floor) | 16.7 | $3.63M (56%) | 25% |
| 2.0 | 13.0 (round 1 floor) | 13.2 | $3.53M (44%) | 27% |
| 3.5 | 12.2 (round 1 floor) | 12.5 | $3.53M (44%) | 32% |

Nothing reaches 10.

- From scale 2, T7 thins: more accepted bulk orders blank the guided script's shelf (round 1 open item 6). At 3.5, random's bankruptcies pass 30%.
- The scale stays 1.0 and the guard stays.
- The gap closes only with more Era-1 offer types (corporate fleet from 2001, licensing, press early look: all M2), or by widening §10.1's trigger windows (age 2–30, R_eff ≥ 6).

**Recommendation:** gate T12a at M2, or state a slice target of about 16 weeks.

### Harness additions in round 2

- `CoreFeatureTests.cs` covers:
  - the miniaturise resize (bench designs, shipped boards, copies, and 1,200 random boards);
  - the assembly limits;
  - cancel-and-resume research;
  - awards surviving a save;
  - offer history and close weeks;
  - the hire guard;
  - the focus-group noise and saved level;
  - the six new traits (Showman and Perfectionist were already in and are not covered);
  - share history against `LastShare`;
  - old saves (new fields missing or null) loading and playing 60 weeks.
- `DiagnosticTests.cs` holds print-only diagnostics, skipped unless `HARNESS_DIAG=1`:
  - offer triggers (T12a);
  - rating ceiling (T3);
  - bankruptcy with confidence intervals (T5; honours `HARNESS_SEEDS`);
  - Kobbel's price reactions and rival bankruptcies (added with the price floor; honours `HARNESS_SEEDS`).

---

# Round 1 (the M1 slice build)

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
| `OverdraftFloorMin` $750k → **$500k** (round 2: $650k) | Defs | §12.2 names the overdraft floor as a T5 knob. At $750k, careless went bankrupt in 2–10% of seeds and survived 9 weeks at −$2M. At $500k: careless 29%, greedy and cautious 0%, random 28% (1,000 seeds). At $600k (200 seeds): 30% and 32% |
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
10. ~~**T5 sits near its limits** (careless 29% against 35%, random 28% against 30%). Both bot definitions are loose. The
    $500k floor leaves §12.2's careless opening only $64k inside it.~~ Round 2: the floor is $650k; careless 23%, random 25%.

## Changes needed in files this work does not own

- `Client/Screens/FinanceScreen.cs:119` hard-codes "the larger of $750k". Use `Game.Money(Defs.OverdraftFloorMin)` (now $650k).
- `Client/Screens/OffersScreen.cs` (trigger checklist, about lines 1019–1042) should read the same quantities as the rules:
  - `G.BulkRate(p)` for "a week";
  - `G.OverstockWeeks(p)` for the liquidator's weeks of stock;
  - `Game.LiquidatorMinAge` (4) for the liquidator's age.
- `Tests/DeviceForge.Core.Tests/OpeningTests.cs` and `Client/SmokeRunner.cs`: optional. Read item 1 before changing the
  restock rule.
- `Client/Screens/DilemmaModal.cs`: if the exam-promo card shows a duration, it is now 6 weeks, and the price returns
  afterwards. Core's option text says so.
