# Solderline 0.3.0: people, points, specs and modern phones

Build spec for the depth release. It settles every open point from the two drafts. Read `docs/BUILDING.md` first.
`docs/VISUAL.md` still rules looks, words and touch, `docs/LAYOUT.md` sizes, `docs/TESTING.md` what must pass (it arrives on this branch with the next merge from `main`).
Where this file and `research/GAME_DESIGN.md` differ, **this file wins** (list in §12).

**The owner's questions, answered on screen in the first five minutes**

| Question | Answer |
|---|---|
| Where are the developers? | At their desks in the Lab, with faces and names. You pick one to lead your first breakthrough (0:40) and hire one (about 5:00) |
| Where are the research points? | The largest number in the top bar. Drops fly from heads into it |
| Where are the specification upgrades? | A spec sheet of nine lines and Extras. Two taps: tap a line, tap `Stronger` |

**One loop:** people make points, points raise specs, specs make a better phone, its makers sign it, sales pay for people.

**How sure is a number?** *[sim]* = from a small spending model of this exact price table. It assumes cash is always there and
people never rest, so it is optimistic. *[calc]* = arithmetic with the board formulas. *[kept]* = already in the game.
Everything else is a design value to be tuned by the bots (§11). **No rating, sales, cash or rival result after 2002 has been
simulated with these rules.** Core comes before screens for that reason.

---

## 1. People

### 1.1 What a person is

Face, name, three skills from 1 to 10, energy 0 to 100, one talent (a second at skill 8), a history. The founder is person 0.

| Skill | Colour | Lines it serves |
|---|---|---|
| **Circuit** | amber `#FFB02E` | Chip, Memory, Battery, Network |
| **Craft** | teal `#2EC4B6` | Screen, Camera, Body |
| **Code** | lime `#9BD94C` | Storage, Software, Extras |

**The team on day one:** You 4/4/4 (no talent yet: at your first skill 5, about half a year in, you pick one of two). **Nell** 4/2/1, *Teacher*. **Otto** 2/4/1, *Long Breath*.
All three start at 56 of the 80 weeks to their next point, so the first level-ups come around week 24. Nell starts at 80 energy, the others at 100.

### 1.2 Five jobs

| Job | What it gives | Energy a week |
|---|---|---|
| **Ideas** (default) | `0.55 x best skill x energy factor` points a week, then x morale x (1 + 5% per lab level) x building | -1 |
| **Breakthrough** (1 to 3 people) | Work = the matching skill x energy factor, each week. No points meanwhile | -2 |
| **Phone** (1 to 3 people) | §1.3. No points meanwhile | -2 |
| **Rest** | +25 energy a week until 100, then back to Ideas | |
| **Course** | 4 weeks away, +1 in a skill you choose | 0 |

- Three people with best skill 4 make **6.6 points a week**, today's figure [kept].
- **Everybody returns to Ideas by themselves** when a phone, breakthrough, rest or course ends. Nobody is ever idle and nothing waits for a re-assignment.
- One tap changes a job and takes effect next week. A breakthrough's team can change at any time; its weeks are shown again. **People on a phone stay until it is ready**, because its polish is fixed at the start (`SetJob` refuses and says how many weeks are left).
- The question the player keeps meeting: *points now, a breakthrough sooner, or a better phone?*

### 1.3 The Phone job

`Build it` asks "Who builds it?" with up to three faces, prefilled with the last team. The effect is fixed at the start, so it can be shown before the tap:

- **Speed:** best skills added up: 8 or more saves 1 build week, 16 or more saves 2 (never under 2 weeks).
- **Polish:** each line gets `+0.08% x (sum of the team's skill that serves it)`, at most +2%. Stored on the design as `Team[3]`.
- **Care:** defects x0.9 per person.
- They **sign the inside of the shell**. Signatures show in the x-ray view, launch show, product page and shelf.

Nobody assigned: today's build time, no polish, and the whole team of that week signs. That is the lesson's first phone, so **Pip 1 keeps its $65.4 and 5.9**.

### 1.4 Energy: never a chore

- Output is full above 40. Below, it falls evenly to half at 0. Nobody falls ill, gets angry or quits from it.
- The first time anyone reaches 30 the game asks once: `[[Rest]]` or `[Push on]`. From then on **rest at 30 is automatic** for people on Ideas (a switch per person, on). At most a quarter of the team, and at least one person, rests at once.
- People on a phone or breakthrough finish it first. The one hand-made decision is a good one: send Nell to rest now, or keep her for the launch?

### 1.5 Growing

- **Practice:** a skill in use rises one point after `20 x its value` weeks (4 to 5 in 80 weeks; a starter reaches 10 about 2015 without courses). On Ideas the best skill practises; on a line's work the matching one does. Equal skills: Circuit, then Craft, then Code.
- **Course:** `$8,000 x value^2 x 1.08^(years since 2000)`, once a calendar year each.
- **Ceremony:** desk lamp, bar stamp, one line ("Nell: Circuit 5"). At skill 8 the player picks a second talent from two (seeded per person). A card, never a menu to find.

### 1.6 Pay, hiring, leaving

- **Pay a week:** `$900 x 1.2^(best skill - 4) x 1.03^(years since 2000)`; founder $600 [kept]. Day one: $2,400 a week [kept]. A Chief or Supply badge adds 50%.
- **The door:** every 13 weeks three people knock (the first knock is in the lesson). At least one is best at the skill the team is weakest in. Everything is visible. Fee = 4 weeks' pay. They wait 13 weeks.
- **They come back.** Candidates are drawn from one cast of 30 (§1.9). A face already used by somebody from an old save does not knock. Someone you did not hire can knock again years later, better than before: best skill +1 for every 4 years waited, up to 8.
- **Goodbye** costs 4 weeks' pay and is a card with their history. They return to the cast.
- **Poaching** only through the existing job-offer card, at most once a year, naming the person: match (+20% pay), a course, or wish them well (they leave; loyalty +0.02). No random losses.

### 1.7 How many, by building

| Building | Beside you | Breakthroughs at once | Phones being built at once | Points x | Price | Opens at lifetime revenue |
|---|---|---|---|---|---|---|
| Garage | 4 | 1 | 1 | 1.0 | - | start |
| Workshop | 6 | 2 | 2 | 1.1 | $250k | $1M [kept] |
| Studio | 8 | 3 | 2 | 1.2 | $2.5M | $125M |
| Tech Building | 10 | 3 | 3 | 1.4 | $70M | $650M |
| Campus | 12 | 4 | 3 | 1.7 | $550M | $2B |

- "Points x" is the support crowd drawn in the room picture. It is paid by the building's upkeep and never managed. **Never more than 12 faces beside you.**
- The old locks ("3 phones rated 7", yearly revenue) go. `CanUpgradeFacility` must stop refusing buildings 3 to 5.
- Lab levels stay: +5% points each, at most `2 x building + 2`.
- Contract factories grow with you: free weekly capacity 15k / 30k / 75k / 180k / 450k units by building (today always 15k, so big orders take months).

### 1.8 Leads are merged into people

The two lead seats become **badges** on any developer, moved with a tap: **Chief** (breakthroughs need 10% less work) and **Supply** (deliveries 1 week sooner, defects -10% [kept]).
The Chief's old bonus on every axis goes, because the Phone job now does that. Old leads become people with their name, face, skill and talent.

**Talents.** All work while the person is on the team, whatever the job, unless stated. Two of a kind do not add up. Frugal's family is fixed: Rosa Screen, Ravi Chip.

| Talent | Effect | Talent | Effect |
|---|---|---|---|
| Night Owl | A phone they build is ready 1 week sooner. Crunch hurts half as much [kept] | Battery Heart | Battery research -15% points |
| Thermal Whisperer | Cooling +8% [kept] | Pixel Eye | Screen and Camera research -15% points |
| Packer | Auto-arrange finds 1-2 more cells [kept] | Tidy Coder | Software research -15% points |
| Frugal | One part family 4% cheaper [kept] | Long Breath | This person never has to rest |
| Perfectionist | Defects -20% [kept] | Spark | Every sixth week on Ideas counts double |
| Showman | Launch reach +2 points [kept] | Teacher | Others on the same job practise 25% faster |
| Steady Hands | New parts add half the defects [kept] | Finisher | A breakthrough they work on needs 20% less work |
| Ex-Kobbel | Kobbel's launches known 4 weeks early [kept] | | |

### 1.9 The cast: 30 people besides the founder

Skills are Circuit/Craft/Code in the year they first can knock. 14 portraits exist, 16 are new (§9).

| # | Name | Picture | C/C/C | Talent | From | Their line |
|---|---|---|---|---|---|---|
| 1 | Nell Baptiste | `engineer_1` | 4/2/1 | Teacher | start | "I'll show you how." |
| 2 | Otto Lind | `engineer_2` | 2/4/1 | Long Breath | start | "Slow is smooth." |
| 3 | Ines Okoro | `lead_01` | 5/2/2 | Steady Hands | 2000 | "Measure it twice." |
| 4 | Karim Vale | `lead_02` | 2/5/2 | Packer | 2000 | "There is always room." |
| 5 | Suki Marsh | `lead_03` | 1/3/4 | Spark | 2000 | "What if it sang?" |
| 6 | Bertil Frost | `lead_04` | 5/1/2 | Battery Heart | 2000 | "Batteries have moods." |
| 7 | Klara Vinter | `lead_05` | 2/4/3 | Showman | 2000 | "Let them see it!" |
| 8 | Jude Mensah | `lead_06` | 3/2/4 | Tidy Coder | 2000 | "Fewer lines, please." |
| 9 | Rosa Ferrani | `lead_07` | 4/3/2 | Frugal | 2000 | "What does it cost?" |
| 10 | Leila Noor | `lead_08` | 2/3/5 | Finisher | 2001 | "Nearly done is not done." |
| 11 | Teo Castell | `lead_09` | 3/1/5 | Night Owl | 2001 | "Morning already?" |
| 12 | Asha Pillai | `lead_10` | 5/3/1 | Thermal Whisperer | 2001 | "Listen, it is too warm." |
| 13 | Victor Salas | `lead_11` | 3/4/2 | Ex-Kobbel | 2002 | "I know how he thinks." |
| 14 | Dot Penhale | `lead_12` | 2/5/1 | Perfectionist | 2002 | "Once more, from the top." |
| 15 | Ama Darko | `dev_01` | 2/3/5 | Tidy Coder | 2002 | "Names matter." |
| 16 | Finn Hollis | `dev_02` | 5/2/3 | Spark | 2003 | "I dreamed a circuit." |
| 17 | Mirela Danu | `dev_03` | 2/5/3 | Pixel Eye | 2003 | "One dot is wrong." |
| 18 | Hassan Tariq | `dev_04` | 5/3/2 | Battery Heart | 2004 | "Give it an hour more." |
| 19 | Yun Seo | `dev_05` | 1/4/5 | Finisher | 2005 | "Friday. I promise." |
| 20 | Pablo Reyes | `dev_06` | 4/4/2 | Steady Hands | 2005 | "Hold this. Gently." |
| 21 | Greta Holm | `dev_07` | 3/6/1 | Perfectionist | 2006 | "The edge is too sharp." |
| 22 | Malik Joseph | `dev_08` | 3/2/6 | Long Breath | 2007 | "Coffee, then code." |
| 23 | Noor Aziz | `dev_09` | 2/6/3 | Pixel Eye | 2007 | "Light first." |
| 24 | Ewan Pike | `dev_10` | 6/2/3 | Thermal Whisperer | 2008 | "Cool heads, cool chips." |
| 25 | Tala Whitewater | `dev_11` | 4/2/6 | Teacher | 2009 | "Ask me anything." |
| 26 | Ravi Menon | `dev_12` | 6/3/3 | Frugal | 2010 | "Same thing, half the parts." |
| 27 | Celeste Morin | `dev_13` | 2/6/4 | Showman | 2011 | "Curtain up!" |
| 28 | Dao Linh | `dev_14` | 6/2/4 | Finisher | 2012 | "I like the last mile." |
| 29 | Bruno Achterberg | `dev_15` | 3/6/3 | Packer | 2013 | "Turn it. It fits." |
| 30 | Zuri Kamau | `dev_16` | 4/3/7 | Spark | 2014 | "It could learn that." |

Core may show a person's line on hiring, at a level-up and at goodbye; nothing else is written for them.

---

## 2. Research points

### 2.1 The change

| | 0.2.0 | 0.3.0 |
|---|---|---|
| What the player sees | A rate, "6.6" | **A total they own**, with the rate small under it |
| Where points go | Into a running project; lost when there is none | Into the **bank**. Never lost, no limit |
| Formula | `4 x heads^0.55 x (0.5 + 0.1 skill)` | The sum of what each person on Ideas makes (§1.2) |
| Paying | Drip by drip, cash up front | All at once, when you buy |
| "Too much of one" surcharge, sales gates | Raise or block prices | Gone |

### 2.2 Who earns, who spends

**In:** people on Ideas; a launch (`10 + 1.5 x years since 2000`); some cards; a cancelled breakthrough (all its points back, half its cash).
**Out:** small upgrades and Extras cost **points only**. Breakthroughs cost **points and cash** and need people. The game starts with **40 points**, exactly Lithium's price.

### 2.3 How they show: impossible to miss

- **Top bar tile `rp-tile`:** drop picture 32 u, the total in Chakra Petch 22 on a dark well, `+6.6` at 12 u under it. As large as the cash, and the only violet thing in the bar. It never folds away: at the 640 u floor the news strip and the skip button go first.
- **At the desks:** each week a violet drop with its number ("+2.2") rises from every head on Ideas and flies into the tile (350 ms), which ticks up with a soft note, one step higher per person. At 3x speed the drops of four weeks merge. With Reduce motion the tile just counts up.
- **On other screens** the tile bumps once a week.
- **A ring round the drop** fills towards the next goal: the pinned one, or the cheapest. Full: the tile glows and carries an amber count of what can be bought now.
- **Tap:** goes to that upgrade.
- **Spending** is as visible as earning: the price flies out of the tile into the line, the number rolls down, the spec number jumps.

---

## 3. The spec sheet

### 3.1 Nine lines and Extras

| Line | Skill | Number the player sees | On the board | Feeds | A stronger one costs |
|---|---|---|---|---|---|
| **Chip** | Circuit | MHz, GHz | 2x2 (2x1 when shrunk) | speed | heat x1.12, power x1.08, cost x1.10 a generation; clock slider stays |
| **Memory** | Circuit | MB, GB | inside the chip; **a second chip is a 1x1 part** (from generation 2) | speed | cost x1.12 |
| **Storage** | Code | MB, GB | inside the chip; **a second chip is a 1x1 part** (from generation 2) | features | cost x1.14 |
| **Screen** | Craft | inches and brightness | no cells; needs body width | screen | power and heat by area, cost x1.10 |
| **Camera** | Craft | MP and lenses | keypad board: 2x2 a lens, top 3 rows. Touch board: 1x1 a lens, top 2 rows, lenses side by side | features | the battery's best place, 0.02 W a lens |
| **Battery** | Circuit | **hours of this phone**, always worked out from the board | all the cells left over | stamina | cells, weight |
| **Network** | Circuit | kb/s to Gb/s | 2x2 (1x2 when shrunk), top or bottom edge | speed 30%, features 70% | heat x1.10, power x1.07, cost x1.10 |
| **Software** | Code | things to do, then apps | none | features; a generation also gives +2% on every axis and 2% less power [kept] | from generation 5: +0.03 W a generation. Wants memory (§3.5) |
| **Body** | Craft | mm thin, and its shape | sets the grid | build | cooling, room for the battery |
| **Extras** | Code | how many | mostly 1 cell each | features | a cell and $1 to $6 each |

There are **no new score axes**: the five we have stay, so reviews stay explainable.

### 3.2 Generations and small upgrades

- Every line has **generations** (8 to 12). A new one is a **breakthrough** (§4).
- Every generation has **four small upgrades, two of each kind, bought in any order**. The question is always the same: **Stronger or Leaner?**

| Line | Stronger (each of 2) | Leaner (each of 2) |
|---|---|---|
| Chip | +10% MHz and speed | heat -10%, cost -16% |
| Memory | +25% MB shown, +10% points | cost -16% |
| Storage | +25% MB shown, +10% points | cost -16% |
| Screen | +10% brightness and screen points | power -12%, cost -16% |
| Camera | +10% MP and points | cost -16%, heat -10% |
| Battery | +5% energy in the same cells | cost -16%, weight -8% |
| Network | +10% speed and points | heat -12%, cost -16% |
| Software | +10% things or apps, and points | the whole phone draws 2% less, so the hours rise |
| Body | 0.3 mm thinner possible, +6% build | weight -6%, cooling +5%, cost -16% |

- Stronger also adds +5% to that part's cost. **Every small upgrade changes a number on the sheet**: the line's own number for Stronger (checked by script for all 89 generations), dollars, watts, hours or grams for Leaner. Costs under $5 are shown with cents.
- The first bought in a generation costs 20% of the next breakthrough's points, then 25, 30, 35%. In January 2000 that is 8, 10, 12, 14. Later it is more, by the year of that next breakthrough: x1.5 in 2002, x2.6 in 2005, x2.8 in 2011, x2.3 in 2016, x1.8 from 2021.
- **Refine:** with all four bought, up to four more open, also when the next generation is already out: that part 5% cheaper each, at 30, 35, 40, 45%. Software has no part cost, so its Refine makes the whole phone draw 1% less. They keep late years alive and are not counted in any total below. For a line's last generation the price is that of a breakthrough dated 2027.
- **A breakthrough starts a fresh, empty generation.** It is x1.40 (Battery x1.18, Body by table). From two Stronger the jump is +16%, from none +40%. So waiting is a strategy, not a mistake; the drawer says "replaces 2 small ones" before you pay.

### 3.3 Old levels stay choosable

Every owned generation of a line can go into any new design, **with the small upgrades it had**. An older one is cheaper (its price falls 14% a year, down to 35% [kept]) and cooler. New and hot, or proven and cool? That is the real trade-off, beside heat, cells, width and price.
New designs open with the generations of the phone they follow. Every line that could be newer carries a lime arrow, and `[Newest]` raises all.

**A phone on sale never changes.** `StartPrototype` copies the small upgrades into the design (`Strong`, `Lean`, `Refine`); `Bench.Evaluate` reads only the design. Unlocked designs are kept fresh by `Game.Refresh`.

### 3.4 Two taps to upgrade a spec

1. Tap a line (Research sheet, bench Specs tab, review tip or rival comparison). Its **drawer** opens: picture 96 u, the number large, three cards.
2. Tap `Stronger`, `Leaner` or `Breakthrough`. Points fly, the number rolls from before to after. No confirm for points; a breakthrough opens "Who leads?" with faces prefilled, then `[[Start]]`.

**Which number?** `Lines.Number` returns the line's own number of §4.3 (nits, Wh/cm3, MHz); it is used in the map and the reveal. `SpecRow.Now` and `Upgrade.Before/After` show what the *phone* gets: hours for Battery, inches and brightness for Screen, mm of this body for Body, the line's own number for the rest. The Research screen works on the newest unlocked design; with none, on a preview of the successor of the newest phone (`PreviewSuccessor`), without creating it.

Before and after are always worked out **on the player's own open design** with the bench function, never typed in. Each card shows its own number and up to three chips (cost, heat, hours). **Stars are not promised on a small upgrade**: one is worth about 0.04 stars; both Stronger on all nine lines about +0.7 [calc]. Rivals climb too.

### 3.5 Rules that make the lines pull on each other

- **Second memory or storage chip:** +60% of the line's points, its cost again, one cell.
- **Software wants memory:** software generation 4, 5, 6, 7, 8, 9, 10 wants memory 2, 3, 4, 5, 6, 7, 7. Below that it works but feels slow: speed -10%, named on the bench.
- **Touch** needs Screen 6 and Body 6. With software under generation 5: features -15%, "made for keys".
- **Heat** as today: over 100% of cooling it slows down, over 140% it cannot ship.
- **Splash seal** cuts cooling by 15%.

### 3.6 Extras

| # | Name | From | Points | Cells | Cost | Rule |
|---|---|---|---|---|---|---|
| - | Speaker, Buzz, Light port | start | - | 2, 1, 1 | $2, 1, 2 | [kept]; the light port is not offered on touch bodies |
| 1 | Torch | Jun 2001 | 21 | 1, edge | $1 | |
| 2 | Music player | May 2002 | 29 | 1 | $3 | needs Storage 2 |
| 3 | Loudspeaker | Sep 2003 | 38 | 1, edge | $2 | |
| 4 | Card slot | Feb 2004 | 48 | 1, edge | $2 | |
| 5 | Flash | Jun 2006 | 72 | 0 | $1 | joins the camera |
| 6 | Way finder | Feb 2008 | 100 | 1 | $4 | 0.03 W |
| 7 | Front camera | Oct 2010 | 133 | 1, top row | $4 | touch only |
| 8 | Finger key | Nov 2013 | 191 | 1, edge | $5 | |
| 9 | Tap to pay | Dec 2014 | 212 | 1 | $2 | |
| 10 | Splash seal | Oct 2016 | 258 | 0 | $3 | cooling -15% |
| 11 | Air charging | Oct 2017 | 283 | 2 (2x1) | $4 | |
| 12 | Face key | Jun 2019 | 336 | 1, top row | $6 | needs Front camera |
| 13 | Big sound | Oct 2021 | 393 | 1, edge | $3 | |
| 14 | Sky text | Oct 2022 | 424 | 1, edge | $6 | |
| 15 | Magnet back | Jun 2026 | 556 | 1 | $3 | |

Each new extra adds **+5% to the features** of the phone, so none goes stale (more where the cell is dear: Way finder, Front camera and Sky text 8%, Air charging 9%, Face key 12%, Big sound and Magnet back 7%). The three first ones give the larger of their old points (4, 3, 6) and 4%, 3%, 5%. The price in points is `0.35 x` the year's base price.

---

## 4. Research

### 4.1 One price rule

- **Points of a breakthrough** dated `t` years after 2000: `(40 + 18t + 1.6t^2) x line weight`. Weight: Memory and Storage 0.6, Body 0.8, others 1.
- **Cash:** `K x points^1.5 x 1.02^t`, rounded to $1k [kept formula], and from 2015 6% more for each year after 2014. Lithium is still 40 points and $304k.
- **Work:** `24 + 4t` skill-weeks; weeks = work / the team's matching skill, at least 3. Lithium with Nell alone: 6 weeks, as today.
- **Catching up:** each full year after its date a breakthrough costs 15% fewer points (down to 40%) and 40% less cash (down to 5%). Falling behind can always be repaired.
- **Several at once:** by building (§1.7). One line can have one project.
- **Cancel:** all points, half the cash.
- **Shrink one part** (chip, radio or speaker, the player picks) comes with Body 2, 4 and 7.
- Before its date an item shows its month and picture outline, never a "?".

### 4.2 How many

| | Count |
|---|---|
| Breakthroughs | **81** |
| Small upgrades (89 generations x 4) | **356** |
| Extras | **15** |
| **Total, without Refine** | **452** (55 today) |

**Pace [sim]**, 27 years, an early model; what the bots really do is in `research/TUNING.md`:

| Kind of player | Breakthroughs | Small | Average wait between two purchases | Longest wait |
|---|---|---|---|---|
| Hires early, 70% on Ideas | 79 of 81 | 314 | 3.0 weeks | 5 weeks |
| Same team, only 45% on Ideas | 74 | 233 | 4.2 weeks | 7 weeks |
| Slow: 4 people in 2003, 8 in 2016 | 68 | 237 | 4.4 weeks | 7 weeks |

At normal speed (2x) a week is 6 seconds, and with decisions a 13-week quarter is about 5 minutes. So 7 weeks is **about 2 and a half minutes**: the target is met in the model. **Gate for the bots: no sensible bot waits more than 8 weeks.** The model follows the practice rule of §1.5 and never ran out of things to buy, 2025 and 2026 included. The first player buys nearly everything; if the real bots do too, raise the prices of small upgrades after 2010, not the breakthroughs.

### 4.3 Every generation

"With 2 Stronger" is the number after both. Points and cash are the first price, before the catch-up discount.
Pictures: `soc_`, `display_`, `cells_`, `radio_`, `memory_`, `storage_`, `camera_`, `software_`, `body_` in `parts/`; `assembly_` in `research/`.

**Chip** (12 generations, price x1, cash K 1500)

| | Name | From | RP | Cash | Number shown | With 2 Stronger | New | Picture |
|---|---|---|---|---|---|---|---|---|
| 1 | Mote | start | - | - | 26 MHz | 31.5 MHz | - | `soc_t1` |
| 2 | Mote II | Jan 2000 | 40 | $379k | 52 MHz | 62.9 MHz | - | `soc_t2` |
| 3 | Quill | Jan 2001 | 60 | $711k | 78 MHz | 94.4 MHz | - | `soc_t3` |
| 4 | Quill II | Jan 2002 | 82 | $1.2M | 104 MHz | 126 MHz | - | `soc_t4` |
| 5 | Arc | Jan 2004 | 138 | $2.6M | 160 MHz | 194 MHz | - | `soc_t5` |
| 6 | Arc II | Feb 2006 | 206 | $5.0M | 260 MHz | 315 MHz | - | `soc_t6` |
| 7 | Tern | Jan 2009 | 332 | $10.8M | 600 MHz | 726 MHz | first chip made for apps | `soc_t7` |
| 8 | Tern Duo | Jan 2012 | 486 | $20.4M | 1.2 GHz | 1.45 GHz | two cores | `soc_t8` |
| 9 | Kestrel | Jan 2015 | 670 | $37.1M | 1.6 GHz | 1.94 GHz | four cores | `soc_t9` |
| 10 | Kestrel Max | May 2018 | 882 | $69.6M | 2.1 GHz | 2.54 GHz | eight cores | `soc_t10` |
| 11 | Merlin | Jan 2021 | 1124 | $121.7M | 2.7 GHz | 3.27 GHz | thinks about pictures | `soc_t11` |
| 12 | Merlin Max | Feb 2024 | 1394 | $200.9M | 3.5 GHz | 4.24 GHz | runs the Helper by itself | `soc_t12` |

**Memory** (8 generations, price x0.6, cash K 1500)

| | Name | From | RP | Cash | Number shown | With 2 Stronger | New | Picture |
|---|---|---|---|---|---|---|---|---|
| 1 | Slip | start | - | - | 2 MB | 3 MB | - | `memory_t1` |
| 2 | Slip 8 | Jun 2002 | 49 | $535k | 8 MB | 12 MB | second chip can go on the board | `memory_t1` |
| 3 | Slip 32 | Mar 2005 | 102 | $1.7M | 32 MB | 48 MB | - | `memory_t2` |
| 4 | Sheaf | Aug 2007 | 147 | $3.1M | 128 MB | 192 MB | - | `memory_t2` |
| 5 | Sheaf 512 | Feb 2010 | 228 | $6.3M | 512 MB | 768 MB | - | `memory_t3` |
| 6 | Ream | Jun 2013 | 327 | $11.5M | 2 GB | 3 GB | - | `memory_t3` |
| 7 | Ream 6 | Sep 2018 | 529 | $32.3M | 6 GB | 9 GB | - | `memory_t4` |
| 8 | Ream 12 | Mar 2023 | 780 | $79.4M | 12 GB | 18 GB | - | `memory_t4` |

**Storage** (9 generations, price x0.6, cash K 1500)

| | Name | From | RP | Cash | Number shown | With 2 Stronger | New | Picture |
|---|---|---|---|---|---|---|---|---|
| 1 | Drawer | start | - | - | 1 MB | 1.5 MB | - | `storage_t1` |
| 2 | Drawer 16 | Apr 2002 | 49 | $535k | 16 MB | 24 MB | holds songs; second chip can go on the board | `storage_t1` |
| 3 | Drawer 128 | Aug 2004 | 83 | $1.2M | 128 MB | 192 MB | - | `storage_t2` |
| 4 | Cabinet | Sep 2006 | 123 | $2.3M | 1 GB | 1.5 GB | - | `storage_t2` |
| 5 | Cabinet 8 | Sep 2010 | 228 | $6.3M | 8 GB | 12 GB | - | `storage_t3` |
| 6 | Attic | Apr 2014 | 363 | $13.7M | 32 GB | 48 GB | - | `storage_t3` |
| 7 | Attic 128 | Jan 2018 | 529 | $32.3M | 128 GB | 192 GB | - | `storage_t4` |
| 8 | Loft | Apr 2022 | 726 | $67.1M | 512 GB | 768 GB | - | `storage_t4` |
| 9 | Loft Wide | Mar 2026 | 954 | $127.2M | 2 TB | 3 TB | - | `storage_t4` |

**Screen** (12 generations, price x1, cash K 2500)

| | Name | From | RP | Cash | Number shown | With 2 Stronger | New | Picture |
|---|---|---|---|---|---|---|---|---|
| 1 | Mono | start | - | - | 30 nits | 36.3 nits | - | `display_t1` |
| 2 | 4-Grey | Jan 2000 | 40 | $632k | 40 nits | 48.4 nits | four greys | `display_t2` |
| 3 | Colour Passive | Jan 2001 | 60 | $1.2M | 60 nits | 72.6 nits | first colour | `display_t3` |
| 4 | Colour Active | Jan 2003 | 108 | $3.0M | 90 nits | 109 nits | no smear | `display_t4` |
| 5 | Fine Active | Jun 2005 | 170 | $6.1M | 130 nits | 157 nits | fine dots | `display_t5` |
| 6 | Touch Glass | Jan 2007 | 244 | $10.9M | 200 nits | 242 nits | a finger works it | `display_t6` |
| 7 | Sharp Touch | May 2010 | 380 | $22.6M | 300 nits | 363 nits | dots too small to see | `display_t7` |
| 8 | Deep Black | Jan 2013 | 544 | $41.0M | 420 nits | 508 nits | black is truly black | `display_t8` |
| 9 | Tall Glass | Mar 2016 | 738 | $77.1M | 600 nits | 726 nits | tall, thin edges | `display_t9` |
| 10 | Smooth Glass | Feb 2018 | 882 | $116.0M | 850 nits | 1,029 nits | moves twice as smoothly | `display_t10` |
| 11 | Sun Glass | Jan 2022 | 1210 | $240.8M | 1300 nits | 1,573 nits | readable in full sun | `display_t11` |
| 12 | Living Glass | Feb 2025 | 1490 | $391.6M | 2000 nits | 2,420 nits | slows down to save power | `display_t12` |

**Camera** (10 generations, price x1, cash K 2500)

| | Name | From | RP | Cash | Number shown | With 2 Stronger | New | Picture |
|---|---|---|---|---|---|---|---|---|
| 1 | Peep | Sep 2002 | 82 | $1.9M | 0.3 MP | 0.36 MP | first camera | `camera_t1` |
| 2 | Peep 1 | Apr 2004 | 138 | $4.4M | 1.3 MP | 1.6 MP | - | `camera_t2` |
| 3 | Iris | May 2006 | 206 | $8.3M | 3 MP | 3.6 MP | sharp focus | `camera_t3` |
| 4 | Iris 5 | Jun 2009 | 332 | $18.1M | 5 MP | 6.1 MP | films | `camera_t4` |
| 5 | Iris 8 | May 2011 | 432 | $27.9M | 8 MP | 9.7 MP | - | `camera_t5` |
| 6 | Steady | Sep 2013 | 544 | $41.0M | 12 MP | 15 MP | no shaky pictures | `camera_t6` |
| 7 | Twin | May 2015 | 670 | $61.9M | 16 MP | 19 MP | two lenses: soft backgrounds | `camera_t7` |
| 8 | Night | Oct 2018 | 882 | $116.0M | 24 MP | 29 MP | sees in the dark | `camera_t8` |
| 9 | Trio | Mar 2020 | 1040 | $169.4M | 48 MP | 58 MP | three lenses: far zoom | `camera_t9` |
| 10 | Trio Pro | Sep 2023 | 1300 | $284.6M | 100 MP | 121 MP | - | `camera_t10` |

**Battery** (10 generations, price x1, cash K 1200)

| | Name | From | RP | Cash | Number shown | With 2 Stronger | New | Picture |
|---|---|---|---|---|---|---|---|---|
| 1 | Nickel | start | - | - | 0.15 Wh/cm3 | 0.17 Wh/cm3 | - | `cells_t1` |
| 2 | Lithium | Jan 2000 | 40 | $304k | 0.25 Wh/cm3 | 0.28 Wh/cm3 | much lighter | `cells_t2` |
| 3 | Lithium II | Jan 2002 | 82 | $927k | 0.30 Wh/cm3 | 0.33 Wh/cm3 | - | `cells_t3` |
| 4 | Slim lithium | Nov 2004 | 138 | $2.1M | 0.35 Wh/cm3 | 0.39 Wh/cm3 | flat pouch | `cells_t4` |
| 5 | Slim II | May 2007 | 244 | $5.3M | 0.41 Wh/cm3 | 0.45 Wh/cm3 | - | `cells_t5` |
| 6 | Dense | Aug 2011 | 432 | $13.4M | 0.48 Wh/cm3 | 0.53 Wh/cm3 | - | `cells_t5` |
| 7 | Dense II | Sep 2014 | 606 | $23.6M | 0.57 Wh/cm3 | 0.63 Wh/cm3 | - | `cells_t6` |
| 8 | Layered | May 2017 | 808 | $45.5M | 0.67 Wh/cm3 | 0.74 Wh/cm3 | - | `cells_t6` |
| 9 | Layered II | Oct 2020 | 1040 | $81.3M | 0.80 Wh/cm3 | 0.88 Wh/cm3 | - | `cells_t7` |
| 10 | Silicon | Sep 2024 | 1394 | $160.7M | 0.94 Wh/cm3 | 1.04 Wh/cm3 | - | `cells_t8` |

**Network** (9 generations, price x1, cash K 1500)

| | Name | From | RP | Cash | Number shown | With 2 Stronger | New | Picture |
|---|---|---|---|---|---|---|---|---|
| 1 | Link-1 | start | - | - | 10 kb/s | 12.1 kb/s | voice | `radio_t1` |
| 2 | Link-2 | Jan 2000 | 40 | $379k | 40 kb/s | 48.4 kb/s | text | `radio_t2` |
| 3 | Link-3 | Jan 2002 | 82 | $1.2M | 120 kb/s | 145 kb/s | small web | `radio_t3` |
| 4 | Link-4 | Jun 2004 | 138 | $2.6M | 400 kb/s | 484 kb/s | mail | `radio_t4` |
| 5 | Link-5 | Nov 2006 | 206 | $5.0M | 2 Mb/s | 2.42 Mb/s | video calls | `radio_t5` |
| 6 | Link-6 | Feb 2011 | 432 | $16.7M | 20 Mb/s | 24.2 Mb/s | maps and video anywhere | `radio_t6` |
| 7 | Link-7 | Sep 2015 | 670 | $37.1M | 150 Mb/s | 182 Mb/s | - | `radio_t7` |
| 8 | Link-8 | Feb 2019 | 960 | $84.5M | 1 Gb/s | 1.21 Gb/s | - | `radio_t8` |
| 9 | Link-9 | Sep 2025 | 1490 | $235.0M | 4 Gb/s | 4.84 Gb/s | no dead corners | `radio_t9` |

**Software** (10 generations, price x1, cash K 1500)

| | Name | From | RP | Cash | Number shown | With 2 Stronger | New | Picture |
|---|---|---|---|---|---|---|---|---|
| 1 | Menu | start | - | - | 4 things to do | 6 things to do | names, clock | `software_t1` |
| 2 | Menu Plus | Aug 2001 | 60 | $711k | 8 things to do | 10 things to do | games and tunes | `software_t2` |
| 3 | Colour Menu | Jun 2003 | 108 | $1.8M | 14 things to do | 17 things to do | pictures, themes | `software_t3` |
| 4 | Pocket Mail | Sep 2005 | 170 | $3.7M | 22 things to do | 27 things to do | mail and web | `software_t4` |
| 5 | Touch One | Jan 2007 | 244 | $6.6M | 36 things to do | 44 things to do | made for fingers | `software_t5` |
| 6 | App Shop | Jun 2008 | 286 | $8.5M | 2,000 apps | 2,400 apps | other people write programs for it | `software_t6` |
| 7 | Cloud Keep | Jul 2012 | 486 | $20.4M | 50,000 apps | 60,500 apps | nothing gets lost | `software_t7` |
| 8 | Voice | Aug 2016 | 738 | $46.2M | 400,000 apps | 484,000 apps | it answers | `software_t8` |
| 9 | Private Mode | Sep 2019 | 960 | $84.5M | 1 million apps | 1.21 million apps | keeps secrets | `software_t9` |
| 10 | Helper | May 2024 | 1394 | $200.9M | 2 million apps | 2.42 million apps | does errands for you | `software_t10` |

**Body** (9 generations, price x0.8, cash K 1200)

| | Name | From | RP | Cash | Number shown | With 2 Stronger | New | Picture |
|---|---|---|---|---|---|---|---|---|
| 1 | Hand line | start | - | - | 16.0 mm | 15.4 mm | - | `assembly_t1` |
| 2 | Fine pitch | Jan 2000 | 32 | $217k | 14.5 mm | 13.9 mm | shrink one part | `assembly_t2` |
| 3 | Compact keys | Jan 2001 | 48 | $407k | 13.0 mm | 12.4 mm | short keypad | `assembly_t3` |
| 4 | Tight build | Jan 2002 | 66 | $669k | 11.5 mm | 10.9 mm | shrink one part | `assembly_t4` |
| 5 | Slider | Sep 2004 | 110 | $1.5M | 10.0 mm | 9.4 mm | keys slide away | `assembly_t5` |
| 6 | Glass slab | Jan 2007 | 196 | $3.8M | 9.0 mm | 8.4 mm | no keys at all | `body_t6` |
| 7 | Metal frame | Oct 2011 | 345 | $9.6M | 8.2 mm | 7.6 mm | cools better; shrink one part | `body_t7` |
| 8 | Edge to edge | Mar 2016 | 590 | $26.4M | 7.4 mm | 6.8 mm | big screens | `body_t8` |
| 9 | Fold | Jun 2021 | 899 | $69.6M | 6.7 mm | 6.1 mm | folds in half | `body_t9` |

**Effects of a generation** (generation g, first = 1). Points: Chip 16 x clock, Memory 3.6, Storage 2.4, Network 20, Camera 14, Software 4, each x1.40^(g-1). Screen `(5.4 + 1.32 x area) x 1.40^(g-1)` [kept].
Memory + Storage + Chip at generation 1 are exactly today's chip: $1.80 + $1.20 + $8.00, 3.6 + 16 speed, 2.4 features. **They count as one part for assembly cost.**
Camera cost by generation: $8, 9, 10, 11, 12, 13, 18, 20, 27, 30. Software costs nothing a phone.
Largest screen by Screen generation: 2.0, 2.2, 2.4, 2.6, 2.8 inches [kept], then 3.5, 4.0, 4.8, 5.5, 6.3, 6.7, 7.0.
Breakthrough cash if you buy everything: $12M, $51M, $211M, $828M and $2.6B by chapter, before the discount for old news [calc].

---

## 5. The phone itself, 2000 to 2026

### 5.1 Shapes

| Shape (`InputKind`) | Needs | Grid | Front |
|---|---|---|---|
| 0 Full keypad, 1 Compact, 2 Slider | Body 1, 3, 5 | 8 mm cells, keypad zone 40, 28, 20 mm [kept] | 3:4 screen, up to 2.8" |
| **3 Touch** | Body 6 and Screen 6 (2007) | **14 mm cells, no keypad zone** | glass; 2:3, then 9:16 from Body 7, 9:19.5 from Body 8 |
| **4 Fold** | Body 9 and Screen 9 (2021) | 14 mm cells, **one hinge row across the middle that nothing may cross** | as Touch, 9:19.5 |

- **Why 14 mm:** a real slab at 8 mm would be about 140 tiny cells. At 14 mm a touch board is 4 columns by 7 to 10 rows, 28 to 40 cells: as many as today's 5 x 8, and a finger can still hit them. Footprints in cells stay the same. The width stops at 75 mm on purpose: always 4 columns.
- **When touch arrives the keypad leaves the phone** in one animation, and its cells light up as yours. This is the moment of the release.
- **Big screen phones** are Touch with Body 8: 6 inches and more.
- **Fold:** the battery fills the largest free rectangle in **each** half. Cost +$70 (falling 14% a year), screen points x1.15, defects x1.4, pocket size x1.35 allowed. It is a slab that folds in half, on one board.

| Body | Thinnest (keypad) | Thinnest (touch) | Width, height (touch) | Build x | Cooling factor |
|---|---|---|---|---|---|
| 1-5 | 16, 14.5, 13, 11.5, 10 [kept] | - | keypad caps [kept], fixed after 5 | 1, 1.04, 1.08, 1.12, 1.18 | 0.8 [kept] |
| 6 | 10 | 9.0 | 62-75, 108-124 | 1.9 | 0.9 |
| 7 | 10 | 8.2 | 62-75, 108-144 | 2.6 | 1.2 |
| 8 | 10 | 7.4 | 62-75, 108-163 | 3.6 | 1.2 |
| 9 | 10 | 6.7 (fold 7.5 open) | 62-75, 108-163; fold from 145 tall | 4.6 | 1.2 |

Touch screens draw 0.012 W and warm 0.0055 W per cm2 (keypad phones 0.008 and 0.006 [kept]); the battery is T - 3.5 mm thick (keypad T - 5 [kept]).

**Checked by hand** [calc, about 25 cells of battery, 1 Stronger where there]: 2007 first touch 15.7 h, $131; 2013 metal 4.8" 12.8 h, $205; 2019 6.3" 12.2 h, $232, heat 2.40 of 2.84 W, but **too hot without Leaner steps at full clock**; 2022 fold 8.5 h, $311; 2026 top phone 15.4 h, $242; 2026 cheap phone 19 h, $94. Middle prices are $183, $329, $371 and $426 in 2007, 2013, 2019, 2026 [kept]. So it is still a puzzle.

### 5.2 What shops expect

Missing one costs 0.6 stars, at most 1.8 [kept]. Each is announced a year ahead on the bench, in the market and in the year report.

| From | Who | What | Its breakthrough |
|---|---|---|---|
| 2003 | Middle, Top | Colour screen [kept] | Screen 3, 2001 |
| 2004 / 2005 | Top / Middle | A camera [kept] | Camera 1, 2002 |
| 2006 | All | 8 hours [kept] | - |
| **2009 / 2011** | Middle and Top / Low | **Touch** | Screen 6, Body 6, 2007 |
| 2011 | Low | Colour screen [kept] | - |
| 2011 | Middle, Top | Apps (Software 6) | 2008 |
| 2013 | Middle, Top | Fast network (Network 6) | 2011 |
| 2015 / 2016 | Top / Middle | Finger key or Face key | 2013 |
| 2017 | Top | Two lenses (Camera 7) | 2015 |
| 2018 / 2019 | Top / Middle | Splash seal | 2016 |
| 2020 | Top | Smooth screen (Screen 10) | 2018 |
| 2021 / 2022 | Top / Middle | Next network (Network 8) | 2019 |
| 2023 | Middle, Top | Night photos (Camera 8) | 2018 |
| 2026 | Top | Helper (Software 10) | 2024 |

### 5.3 Five chapters

| Chapter | Years | Your hands learn | Ends with |
|---|---|---|---|
| 1 **Garage** | 2000-2002 | fit, heat, battery | today's ending page, now "chapter 1 of 5" |
| 2 **Colour** | 2003-2006 | a camera wants the battery's place; second memory chips | the page, first colour phone beside the last |
| 3 **Touch** | 2007-2012 | the keypad goes; new grid; apps want memory | the page; how you came through 2009 |
| 4 **Pocket cameras** | 2013-2018 | lenses, seal against heat | the page; four test photos side by side |
| 5 **Today** | 2019-2026 | everything is good, so choose a character; the fold | the last page: 27 team photos, garage to campus |

- **An ending is a chapter's end, not a stop.** The amber button is `[[Next chapter]]`, the other `[Close the book]`. After 2026: `[[Keep playing]]` and `[New company]`. Free play goes on; Refine still opens.
- The verdict uses today's marks and formula with the chapter's own years. The net-worth goal is $35M, $120M, $500M, $750M, $1.3B. Each verdict is kept (`EraResults`).
- **A chapter opens** with one full picture, one rule in at most 12 words, and which of your phones will miss something and when.
- **Year end** keeps its four pages and adds a **team photo** (the faces of that year in the room of that year, drawn from portraits) and "next year" as pictures of what opens and what shops will expect.
- **Rivals:** the three stay. **Corvane** opens chapter 3 with a glass phone in January 2007. **Zhurav** arrives in January 2016. No other rival in 0.3.0.
- **The test photo:** every phone with a camera takes the same picture at power-on: Pip and the people who built it, composed from their portraits over `scene_testphoto`. Camera 1 is 48 pixels wide and pale; 2 and 3 small and soft; 4 to 6 sharper; 7 blurs the background; 8 works with the light off; 9 and 10 add a second, far shot. It explains megapixels without words and hangs beside the phone on the shelf.

### 5.4 Real minutes

| | Minutes a year | Chapter |
|---|---|---|
| Chapter 1 | 25 | 75 |
| Chapter 2 | 20 | 80 |
| Chapter 3 | 18 | 110 |
| Chapter 4 | 17 | 100 |
| Chapter 5 | 15 | 120 |

About 8 hours. A quarter is one phone session. Design estimates, to be timed.

### 5.5 Start in 2007 or 2016

After the first lesson is finished or skipped, "New company" offers three doors: **2000 Garage, 2007 Touch, 2016 Pocket cameras**. Otherwise nobody sees a touchscreen in the first two hours.

| Start | Building | Team beside you | Cash | Lines | Points |
|---|---|---|---|---|---|
| 2007 | Studio, lab 3 | 6 people, best skill 6 | $12M | what shops had in January 2006, 1 Stronger each | 260 |
| 2016 | Tech Building, lab 7 | 9 people, best skill 8 | $120M | what shops had in January 2015, 1 Stronger each | 600 |

One phone is already on sale (the typical middle phone of the year, §6.1), brand 0.25 in the middle band, 0.10 elsewhere. Chapters before the start are skipped in endings and totals.
These starts are also how testers reach every era quickly.

---

## 6. Market and rivals: fixes the new years need

A run of today's rules to 2025 (12 seeds, one bot) showed sales peaking near $42M in 2003 and falling, every company stuck in the Workshop, and a bot that stopped research in 2001 still ending with $100M. Four rules answer that.

1. **Fair expectations.** From 2003, when fewer than three phones launched in a band, the missing ones are filled by the **typical phone**: what the rival designer builds for that band with technology one year old, found once every January and July from a fixed seed. The growth curve (`FallbackMedian`) is used only up to 2002, so the shelf of chapter 1 is judged as today (its technology did change, §12). Live medians are held between 0.8 and 1.25 times the typical phone.
2. **Shops drop dead phones.** Appeal under 3.0 brings a notice; 8 weeks later the phone goes to sell-off by itself.
3. **Several phones at once** (§1.7), and `[Cheaper sister]` on a product copies its board with older generations.
4. **Nobody better may score worse.** A phone at least as good as every rival's on each axis, and no dearer, never rates below the best of them.

**Rivals use the same ladder.** Their generation follows the date and their lag [kept]; they have one small upgrade for each half year since it opened to them, Stronger and Leaner in turn. They build Touch when their technology allows: Top from the start, Middle and Low with a chance that reaches 100% when shops expect it. Vantine folds in 2022.

| New rival | Enters | Bands low/middle/top | Ambition | Markup | Weeks between phones | Lag | Reaction |
|---|---|---|---|---|---|---|---|
| Corvane | Jan 2007 | 0.2 / 0.4 / 0.4 | 1.05 | 1.6 | 44 | 0 for Screen, else 0.5 | doubles its ads for 8 weeks when it loses share |
| Zhurav | Jan 2016 | 0.5 / 0.4 / 0.1 | 0.95 | 1.35 | 16 | 0.8 | two launches within 8 weeks |

**First ever** (+0.5 stars [kept]) counts for Chip, Screen, Camera, Battery and Network only.

---

## 7. Screens

Compact, 900 x 410 u: rail 64, top bar 48, content **836 x 362**. No new rail button. Word limits of VISUAL §1.4 hold.
`(x)` picture, `[[x]]` the amber button, `[x]` button, `{x}` dark well. Names in `code` are element names for the lesson and the touch tests.

**Top bar** (every screen). The drop with its ring, the total, the rate under it, an amber count of what can be bought.

```
| (home) (cal) Jan 2000 [>][2x][>>]  (news strip)      {(drop) 46 +6.6 (3)}   {(coin) $1.50M}  (news) = |
                                                          rp-tile
```

### 7.1 Lab: the team at work

The room picture stays. In front of it stands **one row of desks along the bottom** (two staggered rows from the seventh person on). A desk is a desk picture by best skill with the person's portrait behind it, 84 u wide (62 in two rows), so they look seated. Under each head a thin energy bar; over it the job badge or the rising drop. This replaces the standing crew figures. The founder's desk is first; an empty place is `desk_empty` with a plus.

```
|▒▒▒▒▒▒▒▒▒▒▒▒▒▒ room_garage ▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒|+----------------------+|
|▒ (whiteboard)      shelf with 3D phones          (telephone) ▒|| (goal) Sell 1,000    ||
|▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒ (door: 3) ▒▒|| {#######----} 640    ||
|     o+2.2          (cells_t2)         o+2.2                     |+----------------------+|
|   ( You )          ( Nell )          ( Otto )      ( + )  ( + ) ||  (3D phone)  4.3k/wk ||
|   |desk |          |desk |           |desk |       |   |  |   | ||   Pip 1      $149    ||
|   =======          ====---           =======                    ||  [Restock]  [Price]  ||
     desk-0            desk-1             desk-2       desk-empty
```

**Tap a person:** a card rises over the row (no new screen). Four job buttons, the current one lit; each shows its effect *before* the tap. `[Course]` and the talent, history, badges and goodbye are behind `[...]`.

```
|  +---------+   Nell                        (Teacher)                         [...]  [x]   |
|  |         |   (Circuit) ########-- 4   next in 24 weeks                                 |
|  | (Nell)  |   (Craft)   ####------ 2        {energy ########-- 80}                       |
|  |  110 u  |   (Code)    ##-------- 1                                                    |
|  +---------+   +-----------+ +-----------+ +-----------+ +-----------+                    |
|  2 phones      |(ideas)+2.2| |(big) 6 wk | |(phone)-1wk| |(rest) 1 wk|                    |
|  Best: 5.9     +-----------+ +-----------+ +-----------+ +-----------+                    |
     person-card   job-ideas     job-big       job-phone     job-rest      job-course, person-more
```

### 7.2 Research: the spec sheet

One screen. A strip of breakthroughs being worked on (56 u), then **ten tiles in two rows** (160 x 142 each): picture 56 u, name, the number now, four pips (filled = bought, lime Stronger, blue Leaner), the cheapest price. Can be bought now: bright with an amber price. A breakthrough is open: a star corner. Expected by shops and missing: a red dot. The old track map is behind `[Map]`: every generation of every line with its month.

```
| (Lithium)(Nell) {######----} 4 wk      [ + free place ]                          [ Map ]   |
| +-----------+ +-----------+ +-----------+ +-----------+ +-----------+                      |
| |(chip)   * | |(memory)   | |(storage)  | |(screen) * | |(camera)   |                      |
| | Chip      | | Memory    | | Storage   | | Screen    | | Camera    |                      |
| | 26 MHz    | | 2 MB      | | 1 MB      | | 1.9" grey | | Sep 2002  |                      |
| | oooo  (d)8| | oooo (d)10| | oooo (d)10| | oooo  (d)8| |  (lock)   |                      |
| +-----------+ +-----------+ +-----------+ +-----------+ +-----------+                      |
| +-----------+ +-----------+ +-----------+ +-----------+ +-----------+                      |
| |(battery)  | |(network)* | |(software) | |(body)   * | |(extras)   |                      |
| | 8.6 h     | | 10 kb/s   | | 4 things  | | 16 mm     | | 3 of 3    |                      |
| | oooo  (d)8| | oooo  (d)8| | oooo (d)12| | oooo  (d)6| | Jun 2001  |                      |
     spec-Chip ... spec-Body, spec-Extras, project-0, research-map
```

**Drawer** (a sheet over the tiles; also opens from the bench and the review). On top the player's phone line as one big number; then the three things that can be bought. A gated breakthrough shows its month and picture.

```
| [x]  Battery          (cells_t1) 96 u      8.6 h                   {(drop) 46}     [pin]    |
|  +----------------------+  +----------------------+  +----------------------------------+   |
|  | (up)  Stronger   o o |  | (leaf) Leaner    o o |  | (cells_t2)  Lithium        NEW   |   |
|  |  8.6 -> 9.0 h        |  |  $3.4 -> $3.2        |  |   8.6 -> 14.4 h                  |   |
|  |  {(coin)+}           |  |  {(weight)-}         |  |   replaces 2 small ones          |   |
|  |  [ (drop) 8 ]        |  |  [ (drop) 8 ]        |  |  [[ (drop) 40  (coin) $304k ]]   |   |
|  +----------------------+  +----------------------+  +----------------------------------+   |
     drawer-Battery  step-strong        step-lean              big-start
```

**Who leads?** (after `big-start`): faces 72 u, best first, weeks under the group; `[[Start]]`.

```
| [x]  Who leads Lithium?          (Nell) x      (You)        (Otto)             6 weeks      |
|                                   Circuit 4    Circuit 4    Circuit 2                       |
|                                     lead-1       lead-0       lead-2      [[ Start ]] res-start
```

### 7.3 Bench

Tabs: Parts, Body, **Specs** (replaces Screen), Check, Models. The screen size stepper moves to the Screen line's drawer; keypad type and shape to Body (`shape-0..4`, pictures). Specs is one column of ten rows, two abreast, 44 u high, each *picture, before, after, arrow*. "Before" is the phone this one follows; for a first phone, the typical phone in the shops. A violet drop with a price means it can be better **right now**: tap the row, tap `Stronger`, without leaving the bench.

```
| Pip 4 v  (star) 6-7                     [ Before | Now ]                  [[ Build it ]]    |
| {$71} {(heat)###--} {(batt) 14 h} {(space) 21} {(ok)}                                       |
|+----------------------------------+ +-----------------------------------------------------+|
|| (a)[ CHIP ][mem][c][c][c][c]|keys | | (Parts)(Body)(Specs)(Check)(Models)                 ||
|| (n)[      ][sto][c][c][c][c]|keys | | (chip) 78 -> 104 MHz  ^    | (camera) - -> 0.3 MP ^ ||
|| (t)[CAMERA][ ir][c][c][c][c]|keys | | (mem)  2 -> 8 MB      ^    | (batt) 8.6 -> 14 h   ^ ||
|| (.)[      ][buz][c][c][c][c]|keys | | (sto)  1 -> 16 MB     ^    | (link) 40 kb/s       = ||
|| (.)[ RADIO ][spk][c][c][c][c]|key | | (scrn) grey -> colour ^    | (soft) 4 things  (d)12||
||                                  | | (body) 18 -> 16 mm    ^    | (extras) 3 -> 4      ^ ||
|+----------------------------------+ +-----------------------------------------------------+|
     bench-board, part-<name>            specs-Chip ... specs-Extras, bench-tab-specs
```

**A touch board with more parts** (4 columns by 10 rows, lying on its side; cells 40 u):

```
|| top  [CAM][CAM][CHIP     ][ c ][ c ][ c ][ c ][ c ][RADIO]  bottom   parts shelf, scrolls sideways:
||      [frt][mem][         ][ c ][ c ][ c ][ c ][ c ][     ]           (chip)(radio)(camera)(speaker)
||      [fc ][sto][ c ][ c ][ c ][ c ][ c ][ c ][ c ][ spk ]           (memory)(storage)(buzz)(finger)
||      [torch][gps][pay][ c ][ c ][ c ][ c ][ c ][ c ][ spk ]         owned parts first, then "next"
```

- The parts shelf shows only parts the company owns and the shape allows, needed ones first. Extras are dragged on like any part.
- Parts snap from half a cell away; the hit area of a one-cell part is at least 44 u.
- Fold: the hinge row is a striped bar `board_hinge`; a part held over it turns red.

**Build it** (after the lesson): cost, weeks, then "Who builds it?": three faces prefilled, and the lines they polish with their before and after.

```
| [x]  Pip 4                 (Nell) x  (Otto) x  (Suki)  (Karim)          (time) 5 -> 4 weeks |
|   (3D phone)               (chip) +3%   (screen) +3%   (software) +1%   (coin) $35k         |
|                                                                        [[ Build it ]]       |
     build-face-0..                                                       build-commit
```

### 7.4 Hiring and Company

**The door** (sheet from the Lab door, Company or the lesson): three people at 110 u.

```
| [x]  Three people at the door                                                   10 weeks    |
|  +---------------------+   +---------------------+   +---------------------+                |
|  | (Ines)   Ines       |   | (Karim)  Karim      |   | (Suki)   Suki       |                |
|  | (Cir)5 (Cra)2 (Cod)2|   | (Cir)2 (Cra)5 (Cod)2|   | (Cir)1 (Cra)3 (Cod)4|                |
|  | (hand) Steady Hands |   | (box) Packer        |   | (star) Spark        |                |
|  | [ $1.1k / wk ]      |   | [ $1.1k / wk ]      |   | [ $0.9k / wk ]      |                |
|  +---------------------+   +---------------------+   +---------------------+                |
     hire-0                     hire-1                    hire-2
```

**Company** tabs: Team (all cards with bars, energy, job; `Chief` and `Supply` badges), Door, Building (now and next, what it adds as pictures).

### 7.5 What a new player sees, and when

| When | Appears | Hidden until then |
|---|---|---|
| 0:00 | bench, missing radio | everything else (kept) |
| 0:35 | point tile with 40, spec sheet with only Battery lit, Nell as leader | the other lines, dimmed |
| 0:50 | team row, drops flying, tile counting up | person card opens after the lesson's review |
| 2:45 | drawers of all lines, Stronger and Leaner | second memory and storage chips until 2002 |
| about 5:00 | door, hiring | Company tabs |
| 5:30 | bench Specs tab with before and after | |
| free play | five jobs, "Who builds it?", pin, map | |
| first tired head | the rest question | auto-rest switch |
| Workshop | second breakthrough and second phone | |
| Jun 2001 | Extras tile opens | until then "Jun 2001" |
| Sep 2002 | Camera tile opens | until then its month |

### 7.6 The lesson: 22 steps

The 20 steps stay in order. Changed and new ones:

| Step | Change | Targets | Pip says |
|---|---|---|---|
| 5 `pick_research` | Battery tile, `big-start`, tap **Nell**, `res-start`. 40 rolls to 0 | `spec-Battery`, `big-start`, `lead-1`, `res-start` | "Points buy ideas. Nell will build this one!" |
| wait 1 | Team row; drops fly; the tile climbs from 0 | shows `rp-tile`, `desk-0`, `desk-2` | "They think. You get points!" |
| **12b `spend_points`** (new, after the review) | The review's weakest line opens. Buy Stronger or Leaner. About 75 points are banked [calc], so 5 or 6 more are affordable; the player may go on or leave | `rp-tile`, `spec-<line>`, `step-strong\|step-lean` | "Full of ideas! Make something stronger." |
| **16b `first_hire`** (new, after the deal) | The door opens by itself. One tap hires; `[Later]` is allowed | `hire-0`, `hire-1`, `hire-2` | "Somebody wants to work with us. Pick one!" |
| 18 `improve_it` | Opens the Specs tab: battery 8.6 to about 14 h beside what was bought in 12b | `specs-Battery`, `gen-next` | "Put in your new battery. See it jump." |

- The first phone is built by nobody in particular and signed by all three.
- Estimated first sale: 105 s, slow reader 215 s, limit 240 s. To be timed by touch.
- A game started in 2007 or 2016 has no lesson; three first-time cards explain the board, the team and the sheet.
- New first-time cards (VISUAL §4.5 form): `i_person`, `i_rest`, `i_lean`, `i_camera`, `i_touch`, `i_fold`. `i_map` changes to "Every line, every year. Tap to look ahead."
- New goals: "Hire someone", "Buy 5 upgrades", "Someone reaches 5", "Put a camera in", "First touch phone".

---

## 8. Core: types, signatures, saves

### 8.1 Rules for the code

- Additive only. Saved numbers are **appended, never renumbered**: `PartKind` continues at 5, `InputKind` at 3, `DilemmaType` at 17, `EventKind` at its end, `TutorialStep.SpendPoints = 11`, `FirstHire = 12`. `Done` stays 10; the order of the lesson is a new list `Game.TutorialOrder`, and `Index`/`Count` come from it (bit 20 stays the lesson deal).
- Saves hold public fields and lists only: no dictionaries, no nulls, no properties. C# 9.
- All dice from the game's `Rng`; the typical phone uses its own fixed seed so it never shifts the stream.

### 8.2 People side

```csharp
// ---- State.People.cs
public enum Skill { Circuit = 0, Craft = 1, Code = 2 }
public enum Job { Ideas = 0, Breakthrough = 1, Phone = 2, Rest = 3, Course = 4 }
public enum RpSource { Desk = 0, Spark = 1, Launch = 2, Card = 3, Refund = 4 }

[Serializable] public sealed class Person
{
    public int Id;                                  // 0 = the founder; unique, never reused
    public int Cast = -1;                           // row of Defs.Cast; -1: founder or imported from an old save
    public string Name = "", Face = "";             // Face is a picture key: "people/dev_07"
    public int[] Skill = new int[3];                // 1..10, indexed by Skill
    public double[] Practice = new double[3];       // weeks of use towards the next point
    public double Energy = 100;                     // 0..100
    public int Talent = -1, Talent2 = -1;           // index into Defs.Talents
    public bool Here;                               // on the team
    public int Job;                                 // Job
    public int Target = -1;                         // project id or product id
    public int Until = -1;                          // first week after a rest or course
    public int CourseSkill = -1, LastCourseYear;
    public bool AutoRest = true;
    public int HiredWeek = -1;
    public int Badge = -1;                          // 0 Chief, 1 Supply (the old lead seats)
    public double PayFactor = 1;                    // 1.2 after a matched job offer
    public double IdeasMade;
    public int PhonesMade, Breakthroughs, BestProductId = -1;
}

[Serializable] public sealed class PeopleState
{
    public List<Person> All = new List<Person>();   // the founder first; people who left or wait outside stay in the list
    public List<int> Door = new List<int>();        // person ids knocking now
    public int NextDoor = 13;
    public double Rp, RpEarned, RpSpent;
    public string Pin = "";                         // key of the pinned goal, "" = the cheapest
    public bool RestAsked;
}

// ---- Defs.People.cs
public sealed class CastDef { public string Name, Face, Line; public int Circuit, Craft, Code, FromYear; public string Talent; }
public sealed class TalentDef { public string Name, Icon, Effect; }
// FacilityDef also gets: public int People, Projects, Phones, FreeCapacity; public double PointsX, OpensAt;

// ---- Game.People.cs
public struct RpDrop { public int Person; public double Amount; public RpSource Source; }

public sealed class JobPreview { public double RpBefore, RpAfter; public int WeeksBefore, WeeksAfter; public string Line; }

public sealed partial class Game
{
    public Person Founder { get; }
    public List<Person> Team();
    public Person PersonById(int id);
    public int TeamCap { get; }
    public readonly List<RpDrop> Drops = new List<RpDrop>();

    public double IdeasPerWeek(Person p);
    public double WeeklyPay(Person p);
    public double HireFee(Person p);
    public double CourseCost(Person p, Skill s);
    public double EnergyFactor(Person p);
    public bool HasTalent(string name);

    public List<Person> AtTheDoor();
    public bool Hire(int personId, out string error);
    public bool LetGo(int personId, out string error);
    public bool SetJob(int personId, Job job, int target, out string error);
    public JobPreview PreviewJob(int personId, Job job, int target);
    public bool SendToCourse(int personId, Skill skill, out string error);
    public void SetAutoRest(int personId, bool on);
    public void AnswerFirstRest(bool rest);
    public int[] TalentChoices(int personId);
    public bool PickTalent(int personId, int talent);
    public void SetBadge(int personId, int badge);

    // the bank: the only way in and out for research points
    public double Rp { get; }
    public void GainRp(double amount, RpSource source, int personId = -1);
    public bool SpendRp(double amount);
    public double WeeksUntilRp(double amount);

    // used by the technology side
    public List<int> SuggestTeam(LineId line, int count);
    public double WorkPerWeek(List<int> people, LineId line);
    public double[] TeamPoints(List<int> people);
    internal void Occupy(List<int> people, Job job, int target);
    internal void Release(Job job, int target);

    // chapters
    public int Chapter { get; }
    public bool LastChapter { get; }
    public static readonly int[] ChapterEnds = { 2002, 2006, 2012, 2018, 2026 };
}
```

### 8.3 Technology side

```csharp
// ---- State.Tech.cs
public enum LineId { Chip = 0, Memory = 1, Storage = 2, Screen = 3, Camera = 4, Battery = 5, Network = 6, Software = 7, Body = 8 }
public enum StepKind { Stronger = 0, Leaner = 1, Refine = 2 }

[Serializable] public sealed class Project
{
    public int Id, Line, Gen, StartWeek;
    public double Work, Done, RpPaid, CashPaid;
    public List<int> People = new List<int>();
}

[Serializable] public sealed class TechState
{
    public int[] Gen = { 1, 1, 1, 1, 0, 1, 1, 1, 1 };       // best generation owned, by LineId; camera 0 = none
    public int[] Strong = new int[9 * 16], Lean = new int[9 * 16], Refine = new int[9 * 16];   // [line * 16 + gen]
    public List<int> Extras = new List<int>();               // ExtraDef ids owned
    public List<Project> Projects = new List<Project>();
    public long[] Units = new long[9 * 16];                  // phones shipped, [line * 16 + gen]
    public List<int> Shipped = new List<int>();              // line * 16 + gen that anybody has sold
}

// ---- Defs.Lines.cs
public sealed class LineDef { public LineId Id; public string Name, Icon; public Skill Skill; public double Weight, CashK; public int Gens; public string StrongerText, LeanerText; }
public sealed class GenDef { public LineId Line; public int Gen, Year, Month; public string Name, Number, News, Picture; public double Value; public int Week { get { return (Year - Defs.StartYear) * 52 + (Month - 1) * 52 / 12; } } }
public sealed class ExtraDef { public int Id; public PartKind Kind; public string Name, Picture, Effect; public int Year, Month; public double Cost, Draw, FeatureShare; public int Cells; public EdgeRule Edge; public bool TouchOnly; }

public static class Lines
{
    public static LineDef Line(LineId line);
    public static GenDef Gen(LineId line, int gen);
    public static ExtraDef Extra(int id);
    public static int Frontier(LineId line, int week);         // newest generation the calendar allows
    public static double BigRp(LineId line, int gen, int week);   // with the catch-up discount
    public static double BigCash(LineId line, int gen, int week);
    public static double BigWork(LineId line, int gen);
    public static double SmallRp(LineId line, int gen, int bought, int week);
    public static double ExtraRp(int id);
    public static string Number(LineId line, int gen, int strong);   // "57 MHz"
    public static Skill SkillOf(LineId line);
}

// ---- Specs.cs: every number the player sees about a line
public sealed class SpecRow
{
    public LineId Line; public string Name, Picture, Icon;
    public int Gen, BestGen;                 // in this design, and owned
    public string Before, Now, Next;         // "8.6 h", "14 h", "14.7 h"; "" when there is none
    public int Change;                       // -1 worse, 0 same, +1 better than Before
    public double Cost, Heat, Draw;          // of this line in this design
    public Upgrade Best;                     // the step to suggest, or null
    public bool Expected, Missing;           // a must-have hangs on it
}

/// <summary>One thing research points can buy, with its price and its effect on a design.</summary>
public sealed class Upgrade
{
    public string Key;                       // "step:Battery:0", "big:Battery", "extra:7"
    public LineId Line; public int Extra = -1; public bool Big; public StepKind Kind;
    public string Title, Picture, Before, After;
    public double Rp, Cash;
    public bool Owned, CanBuy; public string Why = "";
    public int OpensWeek = -1;               // date gate still ahead
    public double WeeksAway;                 // at today's ideas a week; 0 = now
    public double DCost, DHeat, DHours, DStars;   // on the design passed in
    public double Work; public int Replaces; // big: skill-weeks, and small upgrades it swallows
}

// ---- Game.Research.cs
public sealed partial class Game
{
    public int BestGen(LineId line);
    public List<Upgrade> Upgrades(LineId line, Design on);
    public Upgrade Small(LineId line, StepKind kind, Design on);
    public Upgrade Big(LineId line, Design on);
    public List<Upgrade> ExtraOffers(Design on);
    public Upgrade NextGoal();
    public void PinGoal(string key);
    public int CanBuyCount();

    public bool BuyStep(LineId line, StepKind kind, out string error);
    public bool BuyExtra(int extraId, out string error);
    public bool StartBreakthrough(LineId line, List<int> people, out string error);
    public bool CancelBreakthrough(int projectId);
    public bool SetProjectTeam(int projectId, List<int> people, out string error);
    public int WeeksLeft(Project p);
    public int WeeksFor(LineId line, List<int> people);
    public int ProjectCap { get; }
    public int PhoneCap { get; }

    // ---- Game.Specs.cs
    public List<SpecRow> SpecSheet(Design d, Design before);
    public Design BeforeOf(Design d);
    public bool SetGen(Design d, LineId line, int gen, out string error);
    public bool SetShape(Design d, InputKind shape, out string error);
    public void Refresh(Design d);
    public bool FitExtra(Design d, int extraId, bool on, out string error);   // Flash and Seal; the others are placed on the board
    public Product StartPrototype(int designId, List<int> team, out string error);
    public JobPreview PreviewBuild(Design d, List<int> team);

    // ---- Game.Market.cs
    public Design TypicalPhone(Band b);
    public Design CheaperSister(int productId);
    public static List<GenDef> Dawning(int year);
}

// ---- added to Bench (Bench.cs)
public static class Bench
{
    public static double CellMm(int input);          // 8 for keypads, 14 for touch and fold
    public static double ZoneMm(int input);
    public static int HingeRow(Design d);            // -1 none
    public static void Footprint(PartKind k, Design d, List<int> miniPicks, out int w, out int h);
}
```

### 8.4 Added to types that exist

```csharp
// Design   (0 or an empty array in an old file: Repair fills it)
public int MemoryTier = 1, StorageTier = 1, CameraTier = 0, SoftwareTier = 1, BodyTier = 1;
public int[] Strong = new int[9], Lean = new int[9], Refine = new int[9];   // by LineId, for the generations used here
public double[] Team = new double[3];          // sum of the makers' skills, by Skill
public List<int> Signed = new List<int>();     // person ids
public bool Flash, Seal;                       // extras without a cell
public int  Gen(LineId line);                  // reads the matching tier field
public void Repair();                          // pads arrays; BodyTier at least what Input needs. Call after loading a save or the shelf
// GameState
public PeopleState People = new PeopleState();
public TechState Tech = new TechState();
public int ChaptersEnded, StartYear = 2000;
public List<EraRecord> EraResults = new List<EraRecord>();
// NewGameOptions
public int StartYear = 2000;                   // 2000, 2007 or 2016
// enums
PartKind  { ..., Memory = 5, Storage = 6, Camera = 7, Torch = 8, Music = 9, LoudSpeaker = 10, CardSlot = 11, WayFinder = 12,
            FrontCamera = 13, FingerKey = 14, TapPay = 15, AirCharge = 16, FaceKey = 17, BigSound = 18, SkyText = 19, MagnetBack = 20 }
InputKind { ..., Touch = 3, Fold = 4 }
EventKind { ..., PersonTired, PersonLevelUp, TalentDue, DoorKnock, PersonLeft, ChapterOpens, MustHaveSoon, RivalEnters, PhoneDropped }
```

Two extra memory or storage chips are never allowed: at most one placement of `Memory` and one of `Storage`. Up to 3 `Camera` placements are not used either: **one `Camera` placement whose footprint grows** to 1, 2 or 3 lenses (`Bench.Footprint` from the design).

### 8.5 What the old names mean in 0.3.0

They stay until the screens that read them are rewritten, then the UI owner removes the calls and the Core owners the members.

| Old | Now |
|---|---|
| `TrackId`, `S.Tiers` | `S.Tiers` is a copy of `Tech.Gen`, refreshed after every change: Silicon = Chip, Radio = Network, Display = Screen, Cells = Battery, Assembly = Body, Process = 1. Read only |
| `Design.SocTier`, `RadioTier`, `DisplayTier`, `CellsTier` | unchanged fields; they are the generations of Chip, Network, Screen, Battery |
| `StartResearch(TrackId, out)` | `StartBreakthrough` with the suggested team. Process: false |
| `S.Bays`, `InProgress(TrackId)` | `Bays` always idle; `InProgress` reads `Projects` |
| `Surcharge` | always 1 |
| `RpPerWeek()` | the sum of `IdeasPerWeek` |
| `S.Engineers`, `S.Skill` | team size without the founder; average best skill. Read only |
| `SetEngineers`, `HireLead` | return false |
| `S.Leads`, `LeadIn(seat)` | empty; `LeadIn` makes a `Lead` from the person with that badge |
| `HasTrait(name)` | `HasTalent(name)` |
| `StartPrototype(id, out)` | the same with no team |
| `Summary(endYear)`, `FirstEraEnd`, `EraEndDue`, `AnswerEraEnd` | work for the chapter that is due; `AnswerEraEnd(true)` moves on, sets `EraEnd` back to `NotYet`, and raises `ChapterOpens` |
| `Defs.CellMm`, `InputZoneMm`, `DisplayAspectW/H` | keypad values; everything that draws a board uses `Bench.CellMm(input)`, `ZoneMm`, `ScreenWidthMm(d)`, `ScreenHeightMm(d)` |

### 8.6 Saves: version 4 to 5

Order in `Game.Migrate`: old steps, then `MigrateTech()`, then `MigratePeople()`, then `SaveVersion = 5`. The old fields are read, never written again.

| Old | New |
|---|---|
| Silicon tier n | Chip n |
| - | Memory and Storage: the newest generation whose date has passed, at most n; both Stronger if n is higher |
| Each Process tier above 1 | one Leaner on the current Chip generation (at most 2), and its points into the bank |
| Radio, Display, Cells, Assembly | Network, Screen, Battery, Body, same number, at most the last one. Never lowered because of a new date |
| - | Software: the newest generation dated at least one year ago |
| Designs | get the same mapping for their own `SocTier`; `Repair()`; phones on sale keep their frozen `Axis` and `Review` |
| `TierUnits`, `WorldShipped` | copied to the new line numbers |
| A running project | a `Project` with the same share done, its points and cash counted as paid, led by the best person. A running Process project: cash back, points to the bank |
| `RpBank`, `ShelvedRp`, `RpPool` | the bank |
| Engineers | Nell and Otto first, then people from the cast, best skill = the old pool skill, rounded up. **Nobody is dismissed over the new limit**; hiring waits until there is room |
| Leads and candidates | people with the same name, talent and badge. Skills from the old single skill s: Chief Circuit s, others s - 2; Supply Craft s, others s - 2 (never under 1). Face: `ArtKeys.Lead(name, taken)` moves into Core word for word (first name to picture 1-12, hired leads first, a clash takes the next free one of the same group), so nobody changes face. An old Frugal keeps `FrugalFamily` |
| `EraEnd`, `EraResult` | `ChaptersEnded` = chapters already past; the 2002 verdict becomes `EraResults[0]` |

Tests: a save of 0.1.1 and 0.2.0 at weeks 0, 5, 30, 100, 157, 300 loads, ticks 52 weeks, saves and loads again; the weekly points are never lower than before; a phone on sale keeps rating and price, and its restock cost stays within 5%. The shelf file (`CompanyShelf`) goes through `Design.Repair()` and still draws.

### 8.7 Who owns what

Two Core engineers. **P** = people, company, story. **T** = technology, phone, market. Nobody edits the other's files; ask instead.

**Step 0, P alone, one commit ("contract"), before T starts:** the types of §8.2 to §8.4, both new state files, empty methods, `State.cs` and enum additions; moves methods, unchanged, so that each lands in its owner's file (list below); adds the calls below to `Game.Tick.cs` and `Game.cs`. After it everything builds and all old tests pass. Unity makes the `.meta` files of new sources when it is next opened, at integration.

| P owns | T owns |
|---|---|
| `State.cs`, `State.People.cs`, `Game.cs`, `Game.Tick.cs` (order, `Migrate`) | `State.Tech.cs`, `Defs.Lines.cs`, `Defs.cs` (parts, bench, research, market, rivals, venues) |
| `Defs.People.cs` (cast, talents, pay, buildings, chapters) | `Bench.cs`, `Rating.cs`, `Market.cs`, `Specs.cs` |
| `Game.People.cs`, `Game.Company.cs` (buildings, lab, loans, restructuring), `Game.MigratePeople.cs` | `Game.Research.cs`, `Game.Specs.cs`, `Game.Market.cs` (typical phone, shops drop), `Game.MigrateTech.cs` |
| `Game.Cards.cs`, `Cards.cs`, `Game.Offers.cs` | `Game.Verbs.cs` (designs, prototype, production, launch, price), `Game.Sales.cs`, `Game.Rivals.cs`, `Game.Successor.cs` |
| `Game.Tutorial.cs`, `Game.FirstPhone.cs`, `Game.Ending.cs`, `Shelf.cs`, `Game.Starts.cs` | |
| Tests: `PeopleTests`, `SaveTests`, `ChapterTests`, `LessonTests`, `StoryTests`, `OpeningTests`, `CoreFeatureTests` | Tests: `SpecTests`, `ResearchTests`, `MarketTests`, `BenchTests`, `FairScoreTests`, `SuccessorTests`, `HarnessTests`, `DiagnosticTests`; the harness (`Bots`, `Designer`, `Runner`, `Report`, `Calibration`) |

**Moves in step 0:**

| From | Methods | To |
|---|---|---|
| `Game.Verbs.cs` | research verbs, shrink picks | `Game.Research.cs` (T) |
| `Game.Verbs.cs` | staff, buildings, lab, loans, Expo stand, restructuring, `NetWorth` | `Game.Company.cs` (P) |
| `Game.cs` | `Tech`, `RivalTech`, `Frontier`, `Evaluate`, `TiersUsed`, `UnitsWithTier`, `MasteryLevel` | `Game.Specs.cs` (T) |
| `Game.cs` | `Counted`, `Medians`, `ValueMedian`, `ShelfAt`, `Bands`, `RatingInputFor`, `Missing`, `LiveAppeal`, `Appeal`, `RateNow` | `Game.Market.cs` (T) |
| `Game.Tick.cs` | `Research`, `CompleteResearch` | `Game.Research.cs` (T) |
| `Game.Tick.cs` | `Prototypes`, `Deliveries`, `GoOnSale` | `Game.Verbs.cs` (T) |
| `Game.Tick.cs` | `WeeklyCosts`, `RpPerWeek`, `CrunchRpMorale`, candidates | `Game.People.cs`, `Game.Company.cs` (P) |
| `Game.Sales.cs` | `HasTrait` | `Game.People.cs` (P) |

`Facilities`, lead and pay constants move from `Defs.cs` to `Defs.People.cs` in step 0 (`Defs` becomes `partial`).

**The seam.** Tick order: `WeeklyCosts` (P), `PeopleWeek` (P: energy, practice, ideas into the bank, `Drops`), `ResearchWeek` (T: projects), `Prototypes` (T), then as today. T calls P only through `Rp`, `SpendRp`, `GainRp`, `WorkPerWeek`, `TeamPoints`, `SuggestTeam`, `Occupy`, `Release`, `HasTalent`, `Facility`. P calls T only through `Lines`, `TypicalPhone`, `StartBreakthrough`, `Refresh` and `SpecSheet`. `ProjectCap` and `PhoneCap` read P's building table. `Setup` (P) gives a new game its 40 points. Until the other side is real, each works against the step-0 stubs: P returns fixed skills 4, T fixed prices.

**Client files** (UI builders, after Core passes its gates): Lab and top bar (`LabRoom`, `HomeCards*`, `Shell`, new `Kit.People.cs`, `TeamRow.cs`, `PersonCard.cs`); Research (`Research*.cs`, new `SpecDrawer.cs`); Bench (`Bench*.cs`, `BenchScreen.cs`); Company (`Company*.cs`, new `DoorSheet.cs`); lesson and set pieces (`Tutorial/*`, `Ending`, `YearEnd`, `PowerOn`, new `ChapterOpen.cs`, `TestPhoto.cs`); 3D phone (`Device/*`, `DevicePreview`, `DeviceMesh`). `ArtKeys.cs` and `Words.cs` belong to the Research builder.

**Order of work.** Step 0; T and P in parallel; **bots to 2026 pass §11 before any screen or picture is final**; screens and art; lesson; full touch test. Fixes made to v0.2.x meanwhile are merged from `main` before the screens start.

---
## 9. Pictures: 149 new

Style, sizes and tests as VISUAL §1.1 and §2. Existing pictures are reused: `soc_t1-6`, `radio_t1-5`, `display_t1-5`, `cells_t1-4`, `assembly_t1-5`, `engineer_1-2`, `lead_01-12`, `founder`, all rooms. Estimated 8 MB of PNG; hard limit for the whole build growth 25 MB.

**`people/` 22, 320 px**

| File | Picture |
|---|---|
| `dev_01` | Woman, 30s, very deep skin, high puff of hair, mustard dungarees |
| `dev_02` | Man, 20s, pale skin, freckles, ginger mop, green hoodie |
| `dev_03` | Woman, 50s, light skin, silver bob, magenta polo neck, thin glasses |
| `dev_04` | Man, 60s, brown skin, short white beard, navy work coat |
| `dev_05` | Person, 20s, light skin, half-shaved black hair, lilac shirt, headphones round the neck |
| `dev_06` | Man, 40s, tan skin, shoulder-length dark hair, red apron with pencils |
| `dev_07` | Woman, 70s, pale skin, white plaits round the head, teal smock, magnifier on a cord |
| `dev_08` | Man, 30s, deep skin, short locks, orange jumper |
| `dev_09` | Woman, 40s, olive skin, plum headscarf, amber jacket |
| `dev_10` | Man, 50s, light skin, bald, big ginger moustache, checked shirt |
| `dev_11` | Woman, 60s, tan skin, long grey hair, turquoise waistcoat |
| `dev_12` | Man, 30s, brown skin, round belly, neat side parting, yellow tie |
| `dev_13` | Woman, 30s, light brown skin, huge dark curls, stage-red blazer |
| `dev_14` | Woman, 20s, light skin, long straight black hair, mint work shirt |
| `dev_15` | Man, 60s, ruddy skin, white crew cut, thick-framed glasses, brown leather apron |
| `dev_16` | Woman, 20s, deep skin, braids tied up with a yellow band, violet jacket |
| `boss_corvane`, `boss_corvane_angry` | Man, 50s, light brown skin, slick dark hair, deep blue roll-neck; angry: jaw set, hand on brow |
| `boss_zhurav`, `boss_zhurav_angry` | Woman, 40s, pale skin, short platinum hair, bright green suit; angry: pointing |
| `emblem_corvane`, `emblem_zhurav` | Blue bird shape of two curved blades; three green rising steps |

**`parts/` 73, 256 px**

| Files | Picture |
|---|---|
| `soc_t7` to `soc_t12` (6) | Black board with copper lid; two glowing squares; four; eight in a ring; one large violet core; core with a floating light ring |
| `memory_t1` to `t4` (4) | Slim black chip on green; two stacked; four stacked with gold edge; white glowing stack |
| `storage_t1` to `t4` (4) | Small drawer-like chip; chip with three drawers; cabinet of tiny drawers; glowing library cube |
| `display_t6` to `t12` (7) | Glass sheet with a fingertip ripple; the same, crisp; pure black with one bright flower; tall panel; tall with motion streaks; panel under a sun; panel with a calm wave |
| `camera_t1` to `t10` (10) | Pin eye in a grey cube; bigger; silver ring; ring with film strip; blue glass; lens on springs; two lenses; lens with a moon; three lenses; three in a bright island |
| `cells_t5` to `t8` (4) | Long flat pouch; dark dense block; layered block in three blues; silver-white slab with a cyan core |
| `radio_t6` to `t9` (4) | Flat tile with wide waves; two tiles; tile with a dome of dots; glowing globe on a tile |
| `software_t1` to `t10` (10) | A small screen each: dots menu; dice; colour tiles; envelope; finger on tiles; shop awning; cloud; speech wave; keyhole; friendly star. No letters |
| `body_t6` to `t9` (4) | Glass slab; metal ring frame; edge-to-edge front; half-folded phone |
| `extra_torch`, `_music`, `_loud`, `_card`, `_flash`, `_way`, `_front`, `_finger`, `_pay`, `_seal`, `_air`, `_face`, `_big`, `_sky`, `_magnet` (15) | One object each, readable at 40 u: torch cone, note, horn, card, spark, pin, small lens, ridged pad, coin and wave, drop on a shield, coil, face outline, two horns, dish and star, ring magnet |
| `input_touch`, `input_fold` (2) | A finger on glass; two halves on a hinge |
| `board_hinge` (1) | Striped metal hinge strip, 512 x 64 |
| `phone_corvane`, `phone_zhurav` (2) | Dark blue glass slab with one round key; bright green big phone |

**`icons/` 34, 192 px:** `line_memory`, `line_storage`, `line_camera`, `line_software`, `line_extras` (the other four lines use `track_*`); `skill_circuit`, `skill_craft`, `skill_code`; `job_ideas`, `job_big`, `job_phone`, `job_rest`, `job_course`; `energy`; `step_strong`, `step_lean`, `step_refine`; `pin`; `sign` (pen); and the 15 talents `tal_owl`, `tal_cool`, `tal_packer`, `tal_frugal`, `tal_perfect`, `tal_show`, `tal_steady`, `tal_kobbel`, `tal_battery`, `tal_pixel`, `tal_code`, `tal_breath`, `tal_spark`, `tal_teacher`, `tal_finish`.

**`scenes/` 20:** `desk_circuit`, `desk_craft`, `desk_code`, `desk_empty` (256 x 192, front view, no person); `chapter_colour`, `chapter_touch`, `chapter_camera`, `chapter_today` (1280 x 576); `scene_testphoto` (640 x 480: a lab corner with a lamp, places for four faces); `hire_door` (960 x 432); `book_photos` (last ending, 960 x 432); `ev_dropped` (960 x 432); eight event cards (960 x 540): `card_picturecraze`, `card_quiettrain`, `card_appkid`, `card_flatbattery`, `card_bentphone`, `card_oldslow`, `card_homeyear`, `card_repairday`.

**Count:** 22 + 73 + 34 + 20 = **149**. Tired, resting and in-training are badges, not new faces.

**Event cards** (P writes them in the form of the 2000 to 2002 cards; effects use existing `EffectKind`s; one a year at most):

| `DilemmaType` | Year | Situation | Choices |
|---|---|---|---|
| 17 PictureCraze | 2004 | Everybody sends pictures; a phone network offers a joint advert | pay and be known / small discount / skip |
| 18 QuietTrain | 2006 | Travellers complain about loud phones | quiet button campaign / funny poster / skip |
| 19 AppKid | 2010 | A schoolgirl's app is a hit on your phone | hire her for the summer (points) / feature it / skip |
| 20 FlatBattery | 2012 | Everyone queues for sockets at a festival | free charging tent / sell spare chargers / skip |
| 21 BentPhone | 2015 | A video shows your thin phone bending | swap them / show the test lab / deny |
| 22 OldSlow | 2017 | "Do they slow my old phone?" | promise updates / battery swap / skip |
| 23 HomeYear | 2020 | Everybody works from home | send desks home (morale) / help schools / carry on |
| 24 RepairDay | 2023 | A repair club asks for spare parts | give parts / sell a kit / skip |

---

## 10. What the 3D phone must draw

`DeviceLayout`, `DeviceRig`, `DeviceMesh`, `DeviceScreen`, `DevicePreview`. Everything from code, as today; body height up to 163 mm, width up to 75.

| Thing | What |
|---|---|
| **Touch** | No keys. A glass front over the whole face with a black edge that shrinks: Body 6 large top and bottom borders and one round key; 7 smaller borders, metal side band; 8 and 9 almost no border, rounded screen corners |
| **Screen aspect** | 3:4, 2:3, 9:16, 9:19.5 from `Bench.ScreenWidthMm/HeightMm(d)`. The pixel canvas scales with it; at most 270 x 585 |
| **Screen look** | 1-2 grey, 3-5 colours by depth as today, 6 icon grid, 8 true black, 10 smooth scrolling, 12 a slow always-on clock |
| **Shell** | Plastic to Body 6; brushed metal frame at 7; glass back at 8 and 9 (existing clear-coat values, no new shader) |
| **Cameras on the back** | 0 to 3 lens discs where the camera sits on the board (mirrored). An island plate from Camera 7. Flash dot. Bump 0.5 to 2 mm |
| **Front extras** | Front camera dot, face bar, finger key under the glass or on the back, card slot and speaker slits |
| **Fold** | The slab with a hinge line; angle 0 (open) to 150 degrees. Hero view 110. Two rigid halves, the screen texture split in two |
| **Keypad leaves** | One 1.2 s move from a slider or keypad phone to a touch phone: keys sink, glass grows down |
| **X-ray** | Parts at `Bench.CellMm`, memory, storage, camera and extras as blocks in their line colour; **makers' signatures** as small portraits on the inside of the back |
| **Rivals** | Corvane: dark blue slab; Zhurav: large bright green; Vantine folds in brass from 2022 |

Keep one camera, one light rig and today's texture budget; a phone thumbnail still renders once and is cached.

---

## 11. Gates: what the bots and tests must show

Bots hire, assign, rest, buy steps and start breakthroughs through public verbs only. Give them these characters: sensible, all-Ideas, all-Phone, all-Stronger, all-Leaner, never-research, slow. 200 seeds while tuning, 1,000 to pass. `Bots.cs` stops designing at week 150 today: remove that.

| Gate | Target |
|---|---|
| Pip 1 | $65.0-65.6, 5.8-6.0 stars, unchanged [kept tests] |
| Opening | cash low $0.35-0.65M in weeks 8-10, above $1.5M by week 32, with 40 points spent on Lithium and one hire |
| Longest wait between two things to buy | at most 8 weeks for sensible, all-Phone and slow bots; never 0 affordable for 13 weeks |
| Breakthroughs bought by 2026 | sensible 75-95%, slow at least 60% |
| Yearly sales, sensible bot (median) | 2002 $15-40M; 2006 $60-120M; 2013 $250-450M; 2026 $500M-1B |
| Buildings, sensible bot (median) | Workshop 2000-01, Studio 2003-04, Tech Building 2007-09, Campus 2014-17 |
| Cash at year end after 2006 | never above 1.5 times that year's sales |
| Rival ratings | median 5.5 +/- 0.3 in every band and chapter |
| Doing nothing | never-research loses money within three years of stopping |
| No best way | net worth in 2012 and 2026 of the sensible, all-Ideas, all-Phone, Stronger and Leaner bots within 1.5 times of each other |
| Touch shock | a sensible bot loses under 40% of sales in 2007 to 2009; no phone line dies without a year's warning |
| Boards | every shape, at every date, has a legal board with 8 hours or more; auto-arrange finds one |
| Save | 27 full years under 4 MB, load under 1 s on a phone; same seed and moves give the same state |
| Touch | `docs/TESTING.md` in full, plus: hire, all five jobs, buy each step kind, start and cancel a breakthrough, a touch and a fold board, all chapter endings, both extra starts |

Tuning order if a gate fails: (1) `CashK` and batch capacity for money, (2) small-upgrade prices for pace, (3) rival lag and ambition for ratings. Never the opening.

**If time runs short**, cut in this order: extra start 2016, second talent, `[Cheaper sister]`, event cards after 2015, Zhurav, the fold's animation. If the years after 2012 cannot pass the gates, ship with chapter 3's ending as the last page and say so, rather than ship thin years.
**Never cut:** drops flying into the big number, two-tap upgrades with before and after, names signed inside, the day the keypad leaves.

---

**Measured:** `research/TUNING.md` has the results, what misses and why. `pwsh tools/balance.ps1 -Quick` plays the bots in about a minute.
**Proposed readings, for the owner to accept or not:** *Stronger* and *Leaner* bots buy their kind **first**, not only. Read as written above (only that kind) "No
best way" misses by far, because such a company refuses half of all upgrades. *Slow* fills 60% of its desks. A wait counts when nine games in ten stay within 8 weeks.

## 12. Decisions that change GAME_DESIGN

| Section | Was | Now |
|---|---|---|
| §3.2 | Campaign to 2032 | Story to 2026 in five chapters, then free play; starts in 2000, 2007, 2016 |
| §4.2 | Must-haves to 2028 | The table of §5.2 |
| §4.3 | Era charters | Not built |
| §5.9 | Foldable on two boards | One board with a hinge row |
| §6.1, §19 | 14+ tracks, no small steps, memory inside Silicon | Nine lines, 81 breakthroughs, 356 visible small upgrades, 15 extras |
| §6.2, §6.4 | Points flow into bays and are lost | A bank |
| §6.5 | Sales gates, surcharge, forks | Dropped. Unit mastery stays (cost and defects) |
| §7.5 | Ostrel, Zhurav 2021, others | Corvane 2007 and Zhurav 2016 only |
| Chapter 1 balance | Process cut chip heat by 20% a tier; chip heat x1.25 a tier; camera impossible | Process is gone and chip heat is x1.12; memory and storage are bought apart; Software 2, Torch, Music player and Camera 1 arrive before 2003. All dates of 0.2.0 generations stay in January except Screen 5, Battery 4 and 5, Network 4 and 5, Body 5, Chip 6. The starter phone does not move, but **the 2000-2002 bot targets (rival median, first-year cash, the ending's grades) must be run again** |
| §11.1 | Engineer headcount, six lead seats | At most 12 people beside the founder, two badges |
| §11.2 | Staff 4 to 150, rating and revenue locks | §1.7 |

## 13. Not in 0.3.0

- Tablets, watches, earbuds, glasses, consoles; a second screen size per phone.
- Own factory, chip selling, shares, buying rivals, regions, shops, licensing software.
- Moods, quarrels, illness, ageing, random quitting, hidden talents, paid candidate searches, shifts, holidays.
- More than 12 people beside you; a fourth skill; new score axes.
- Separate lines for refresh rate, zoom or stabilising: they live inside Screen and Camera generations.
- Starting research before its date for double price; software updates for phones already sold; opening rivals' phones; research forks; era charters.
- Clamshell keypad phones: Slider is the moving keypad shape.
- Income while away, daily rewards, real-time timers, anything paid, any network call.
