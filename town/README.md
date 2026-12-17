# Town: NPCs with memories

![Sunday 10:00 in the big town: 82 people at mass in the church, the cemetery to its left](Render/screenshot-bigtown.png)

An NPC town in C# with a live Raylib window: 400 people in three districts by default (`BigTown`), or the
original town of 100 (`BigTown=false`). The NPCs sleep, work, eat, shop and gossip. What they
know about the town lives in their memory: which buildings exist, when shops had goods, and who they met.
The memory is the brain from [`humanlike/`](../humanlike/), reduced to what matters (see "What the brain is" below).

```
dotnet run -c Release                  # live window (Raylib-cs)
dotnet run -c Release -- headless 20   # 20 days without a window, statistics for both brain modes
dotnet run -c Release -- exp           # list the experiments; exp <name> [--seeds 1-5] [--days N] runs one
dotnet run -c Release -- hash 3 1      # digest of the state after 3 days on seed 1 (see BASELINE.md)
dotnet run -c Release -- UseConfidence=false SleepConsolidation=true   # any TownConfig field, also for hash
```

The work plan and its state are in [ROADMAP.md](ROADMAP.md).

Controls: see [Window](#window).

## The town

- **Map:** a 128×80 tile map generated from a seed (`Sim/Map.cs`). A river with three bridges, a road
  grid with a central plaza, 40 houses, a bakery, a market, a tavern, 2 farms with fields and 2
  workshops. Trees, rocks and fences are obstacles.
- **Movement:** NPCs walk along precomputed cost fields (`Sim/Paths.cs`, Dijkstra from every door; road
  costs 1, grass 2, field 3), so they prefer roads and bridges.
- **Time:** one tick is one minute. Bakers work 5-13, farmers 6-14, smiths and vendors 8-16, barkeeps
  16-23. Everyone sleeps at home from 22 to 6.
- **Economy:**
  - Bakers fill the bakery and farmers fill the market. Shops run out, and that is what memory is for.
  - Hungry NPCs eat from their pantry at home. When it is empty, they buy 3 portions for 2 coins each.
  - Work pays a coin per hour; NPCs without a job get 5 coins a day.
- **Tavern:** in the evening NPCs with a high social need go there and gossip. A teller passes on its
  freshest own observation of a shop ("the market had food at 14:20") and the listener remembers it as
  hearsay, weaker than its own experience.

## The memory

Memory has a fixed number of slots, log-spaced from 8 to 1 024 over the 100 NPCs (independent of job and
house). There are three kinds of trace:

- **Place:** a building I know exists. Doors within 5 tiles are noticed while walking. Home and work are
  pinned and never forgotten.
- **Stock episode:** "shop X had goods / was sold out at 14:20 on day 3". Every visit adds one episode,
  and so does every piece of gossip.
- **Person:** who I talked to, and affinity.

A full memory overwrites its weakest unpinned trace. Strength fades over about 3 days and grows with use.

**"Will the shop have goods when I get there?"** This is attention over the stock episodes of that shop:
- query = the time of day of arrival, key = the time of day of each episode, weight = strength ·
  e^{2 − ½(Δt/90 min)²};
- a sink of weight 1 answers with the prior 0.5.

A larger memory holds more episodes, so it has a better picture of when each shop has goods.

**Quality of memory (stage 1, see [PREDICTIONS.md](PREDICTIONS.md)):**
- **Attention at encoding** (on): what is laid down while fleeing, hunting, talking, starving or agitated gets a low
  clarity. It is stored weaker, its time is blurred (up to ±2 h), and below clarity 0.3 it may be stored about the
  other food shop.
- **Confidence** (on): a recall also says how sure it is, from the sink share, how well the bound episodes agree and
  how clear they are ("sure", "I think", "not sure"). NPCs prefer shops they are sure of; one that knows nearly
  nothing goes to the tavern in the evening to ask. Failed shop trips fall by 29%.
- **Source memory** (on): who told me fades in about a day, faster than what I was told; hearsay whose teller is
  forgotten ("someone said") counts half.
- **Sleep** (off): at night, replay of clear traces, pruning and summaries of repeated episodes into rules
  ("the bakery usually has goods 06-08h"). It made the smallest memories hungrier, so it is off by default.

**Body and working memory (stage 2):**
- **Drives** (on): tiredness grows while awake (faster when walking, hunting or fleeing) and falls in sleep; NPCs go to
  bed when tired, not by the clock, and may nap. Fear rises after an injury, an alarm or the sight of a dangerous
  animal and fades with a half-life of 3 h; a frightened NPC stays in and does not hunt. Curiosity grows when memory
  is unsure and makes exploring likelier. With drives, injuries outside hunts fall by a third.
- **Working memory** (on): an agenda of 3 to 6 intentions ("after work: buy food", "this evening: tavern"), carried
  out when their cue comes. Fleeing, a call or an injury can knock one out: "forgot why I was going to the bakery".
- **Illness** (on): NPCs fall ill about once in 20 days (more often when hungry or weak), work at 40% while sick,
  and heal twice as fast at home.

**Decisions by a brain (stage 3, off: `Policy=Brain` to switch on):** instead of the fixed list of checks, an NPC scores
its open options (home, work, buy food, tavern, stroll): a value learned from reward for this time of day and most
pressing need, what memory expects, how hard the needs press, habit and the value of finding out. Tab 7 ("Why") shows
the terms of the last choice. The town eats as well as under the rules, but the innate needs decide and learning
does not help yet (see PREDICTIONS.md).

**People among themselves (stage 4, on):** NPCs talk in the street and at work as well as in the tavern, and pass on
what they heard; each retelling may shift the time or flip "had goods" into "sold out", so a story told three times
is usually changed. Each NPC trusts each other one per topic and checks what it was told against what it then sees.
Selfish NPCs sometimes lie about a shop they want for themselves. The two people of a house share their pantry,
frustrated disagreeable ones quarrel, and a hungry NPC with nothing may ask someone it likes for food. Tab 5 shows
trust, reputation, friends and enemies; the map draws lines to them.

**The world (stage 5):** shops charge more as their stock runs low (on); a year has four 3-day seasons with a big
summer and a lean, cold winter, and rain keeps people from strolling (on); a notice board in the tavern carries
written stock reports that do not change, and the best-liked NPC leads (on); NPCs age, die and are replaced by a
newcomer in the same home and job (on). Animal breeding and warn-only calls exist as switches (`Breeding=true`,
`WarnOnly=true`) but are off: together they let wolves eat the deer and keep the town indoors. Tab 4 shows prices,
the leader, the board and deaths; the season is under the clock.

**A brain that learns delayed outcomes, and more land (stage 6, all off):** with `BrainTraces` a reward also credits
the last few decisions, fading with their age, and each NPC discounts the future by its own patience; with
`BrainImagine` the brain remembers what followed its choices (outcome traces, which compete for slots like anything
else) and recalls them for similar situations before it chooses. `MapScale=2` builds the same compact town in the middle
of four times the land. A pool of people (`PeopleCap`) lets births and newcomers add NPCs; homes and jobs can change.
The registered test (PREDICTIONS.md, L1-L5) found that learning still does not lower hunger: what is learned is small
next to the innate drives, and imagination costs small memories the shop knowledge they need. Rules stay the default.

Stages 7 to 11 added the switches below. All of them are off by default, so the default town and its hash are
unchanged. Each stage has a registered test in PREDICTIONS.md.

**Family and property (stages 7-8):**
- Family: sexes and names (`Sexes`, used only for couples and births), couples (`Families`), children whose memory
  grows with age and who learn from their parents (`Births`), a cemetery with funerals and grief (`Graves`,
  `Mourning`), inheritance and job vacancies (`Inheritance`), evolution of memory size with a brain cost
  (`Evolution`, `BrainCost`), legends (`Legends`).
- Property: a bank with savings and loans (`Bank`, `Loans`), plots and house building (`Plots`, `Construction`), new
  jobs and materials (`NewJobs`), skills (`Skills`), rent, taxes and a treasury (`Rent`, `Taxes`), multi-day projects
  (`Projects`).

**The organic town (stage 8b):** `Organic` grows the map from a centre: a plaza with the shops and the tavern, and
curving lanes out to the farms, the bridge and the edges. Other switches:
- `SlowGrass`: grass takes two minutes a step.
- `RoadBuilding`: busy trails are paved.
- `RoadDecay`: unused roads fade.
- `Growth`: new plots and houses along the roads.

The window starts with the organic town. The organic town is 1.9 pp less hungry than the grid. Paving saves little,
because trails already walk like roads.

**Crime and justice (stage 9):** `Theft`, `Fights`, `Witnesses` (who can name the wrong person when they were not
paying attention), `Police` (guards on patrol, `PoliceVisible`), `Court`, `Bribes`, `Vigilantes`, `Dogs`, `Conscience`,
`TheoryOfMind` (a thief knows who saw it and spreads false accusations). The Law tab shows them. Findings:
- theft follows need, not impatience;
- police raise theft a little: three paid guards buy food the others then lack;
- inattentive witnesses are wrong more often, but not twice as often.

**Institutions (stage 10):**
- `Calendar` and `MarketDay`: a travelling merchant on Thursdays.
- `Church`: Sunday mass with the priest's announcements.
- `ParishBook`.
- `Signposts`.
- `Generalise`: category memos formed in sleep, with prejudice against a household.

Market day and signposts lower hunger. The church costs 2 pp, because there is no day of rest. Small memories lose
the category memos to eviction.

**Health and the outside world (stage 11):** `Contagion`, `Doctor`, `Remedies`, `Alcohol`, `Nightmares`,
`Strangers` (they need `PeopleCap` ≥ People + 6), `Bandits`, `Fires`, `Floods`. Findings:
- an epidemic starves the town when sick bakers and farmers stay home;
- small memories forget false remedies, which large ones keep.

**Animals again and integration (stage 12):**
- `PreyBreeding`: wolves breed only when there are enough deer.
- `WolvesShy`: well-fed wolves avoid houses and roads.

Neither saves the town from `WarnOnly`: without hunts the wolves live, and a town that only warns stays hungrier and
is bitten more.

`exp pairs` takes whole stages as groups (`S9:Theft+Fights+...`). Paired stage against stage, only `Contagion`
cascades: with the organic town (75% infected instead of 44%) and with graves (a sharper peak). Every stage 6-12
switch stays off.

**The window and the big town (stage 13):** `BigTown` (with `People=400`) builds a 256 x 160 map with three
districts: the Old Town around the plaza with the church and the cemetery, Riverside across the river and Fieldside
by the fields. Each district has its own bakery, market and tavern; there are about 160 houses, 6 farms and 6 workshops
(`Sim/Map.Big.cs`). For 400 people:
- jobs are the small town's split times 4, each worker at the nearest workplace of its kind;
- each shop's stock cap follows the people living nearest it, and bakers fill their own bakery while farmers fill
  their district's market;
- an NPC goes to the tavern nearest its home if it knows it (else the nearest one it knows), and each tavern has its
  own board;
- a stroll, the way to find an unknown shop, stays within 50 tiles. Drawn over the whole map, it crossed the town,
  and small memories, which keep forgetting their shops, went hungry.

The window starts with the big town at 12 px a tile with a minimap (G plaza, E cemetery, I church, T tavern, Z the
selected NPC); `BigTown=false` gives the organic town of 100. The cemetery has a wall, headstones and fresh mounds, the
church a tower with a cross and a glow during mass; every kind of building has its roof and sign; labels and bubbles
no longer overlap; nights have lit windows and plaza lamps, winter snow, gardens rails and crop rows; people wear their
job's colour. `exp big-town-check` (B1-B4) is in `PREDICTIONS.md`.

**Choice of shop:** the score is 4 kT × belief − 0.04 kT per tile, plus an "explore" option (1.4 kT)
while the NPC knows only one shop. A fresh "sold out" memory therefore sends it to the other shop or
exploring instead of waiting.

**Two brain modes, the same scores:**
- **Chemical:** N = √slots molecules sample the weights. Beliefs and choices are noisy.
- **Minimal:** the exact weighted average and argmax + Gumbel noise. This is the reduced model.

## Results (seeds 1-3, 15 days, % of time hungry, by memory size)

| food production | mode | 8-20 slots | 21-54 | 57-144 | 151-384 | 404-1024 |
|---|---|---|---|---|---|---|
| ×0.85 (scarce) | chemical | 6.0 / 6.3 / 8.6 | 5.6 / 4.4 / 5.2 | 4.7 / 4.3 / 5.2 | 5.6 / 4.4 / 4.8 | 4.4 / 4.2 / 5.2 |
| ×0.85 (scarce) | minimal | 5.8 / 6.6 / 5.5 | 6.1 / 5.7 / 5.0 | 4.8 / 4.2 / 5.7 | 5.1 / 4.1 / 4.2 | 4.4 / 4.3 / 4.4 |
| ×1 (default) | chemical | 4.5 / 4.6 / 4.4 | 4.8 / 4.4 / 4.3 | 3.9 / 4.2 / 4.0 | 4.7 / 3.9 / 4.2 | 4.0 / 3.7 / 4.1 |
| ×1 (default) | minimal | 4.6 / 4.5 / 4.6 | 4.8 / 4.5 / 3.9 | 4.1 / 4.1 / 4.0 | 4.6 / 3.8 / 4.1 | 3.8 / 4.1 / 4.1 |

1. **Memory size matters a little, and only when food is scarce.** The smallest memories are hungry
   about 1.5 percentage points more often (seeds 1-3 agree). With enough food, nobody's memory matters.
2. **Chemical and minimal brains behave the same** within noise, and the minimal one is about 4× faster
   (0.005 vs 0.019 ms per tick for the whole town). In this town the molecular chemistry is a costume for
   softmax, as predicted by the reduction of the humanlike model.
3. **Why the effect is small:** only one decision depends on memory (bakery or market), and both shops
   are close to the plaza. Most hunger comes from walking and working, not from bad choices.

Two bugs were found by measuring and fixed before these numbers:
- an NPC that knew only a sold-out shop waited inside it forever;
- a hungry baker could not buy bread in its own bakery.

## Window

![day 3, 18:00: Ada 80 remembers that shops are sold out in the evening](Render/screenshot.png)

Raylib-cs 8.1.0. The map is cached in a texture and tinted by daylight. NPCs are dots coloured by
activity; the C key colours them by memory size instead.

For the selected NPC:
- **On the map:** its route to the goal; the buildings it knows (unknown ones are greyed out, which is
  its mental map); its home and work.
- **Shop memory clocks:** for the bakery and the market, every stock episode it holds, placed at its time
  of day. Green = had goods, red = sold out, hollow = heard in the tavern, faint = fading. In the
  screenshot, Ada has learned that both shops are empty in the evening.
- **Last decision:** which shop it chose (or explore), its belief, the sink share, and the episodes that
  decided it, with their attention weights.
- **People known,** by affinity.

Mouse:
- **Top bar:** Play / Pause, +1 minute, +1 hour, and speed buttons 1, 5, 15, 60, 240, 1000, 4000 minutes
  per second (default 15: a day in 96 s).
- **Click an NPC** outdoors or indoors (hovering shows name, job, activity, goal, hunger, coins and brain
  size). Click a building for the list of people inside.
- **Tabs:** Overview, Memory, Interactions, Town.
  - **Memory:** every trace, filterable by Places / Stock / People. Hovering a row highlights the building
    or person on the map.
  - **Interactions:** the event log. Click a conversation to select the partner.
- **Map:** after a conversation, a pink line joins the selected NPC to its partner for 30 minutes.
- **Zoom:** the wheel over the map zooms 1×-6× towards the cursor, and right or middle drag pans. Double-click
  an NPC to centre on it. A minimap appears when zoomed in.
  - From 2× NPCs get figures and activity icons. From 3× they get names, speech bubbles and named rows indoors.
- **Routes:** NPCs remember the way between buildings (Memory tab, Routes filter). Hovering a route draws it on
  the map, and K draws them all, with the one being followed in green.
  - An orange `?` marks an NPC that is wayfinding without a remembered route.
- **Feelings and personality:** each NPC has Big Five traits and a mood (valence and arousal). Overview shows
  the traits, the current feeling with its cause, and 24 hours of valence.
  - Tab 5 is the personality map: all NPCs on two chosen axes, coloured by mood.
  - M tints buildings by how the selected NPC feels about them. C also cycles to colour by mood.
  - Predictions and results: [PREDICTIONS.md](PREDICTIONS.md).
- **Wild animals:** deer, boars and wolves live in the woods. Their brains are built differently from the
  people's: drives (hunger, fear, fatigue) and an 8×8-tile map of food and danger, with a five-axis temperament.
  Click an animal (or tab 6, Wild) to see it, and press B to lay its brain map over the land.
- **Calls and hunts:** people shout (alarm, hunt, position, help) to everyone outdoors within 10 tiles. A shout
  shows as a ring, and as a bubble when zoomed in. Listeners join, flee or pass it on. Hunters get a line to
  their prey.
- **Trails:** grass that is walked on often turns into trail overnight.
- Predictions and results for animals, calls and trails: [PREDICTIONS.md](PREDICTIONS.md).
- **Bridges:** click one on the map, or use the Town tab, to close or reopen it. A remembered route that hits a
  closed bridge is forgotten and the NPC finds another way.

| Key | Action |
|---|---|
| Space | pause |
| Up / Down (+ / −) | speed |
| S or `.` / J | step one minute / skip to the next hour |
| 1-4 | tabs |
| F / Home or 0 | follow the selected NPC / fit the whole map |
| K | all remembered routes of the selected NPC |
| M | the selected NPC's feelings about places |
| B / W | the selected animal's brain map / next animal |
| mouse wheel | scroll lists |
| Tab / N, P | next / previous NPC |
| Esc | close the building popup |
| C | colour by activity / by memory size |
| R | new town |
| H | help |

![animals and a hunt call](Render/screenshot-wild.png)
![a deer's brain map](Render/screenshot-animal.png)
![personality map](Render/screenshot-personality.png)
![feelings](Render/screenshot-feelings.png)
![zoom 3x](Render/screenshot-zoom.png)
![remembered routes](Render/screenshot-routes.png)
![memory tab](Render/screenshot-memory.png)
![interaction log](Render/screenshot-log.png)

Measured: 59.3 fps at 15 min/s and 59.7 fps at 4 000 min/s (about 64 ticks per frame), stages 1-5 defaults on;
the first window run after a build is often slower (warm-up). Headless: 0.079 ms per tick with everything on.
Test switches: `TOWN_AUTOCLOSE_SECONDS`, `TOWN_SPEED_INDEX`, `TOWN_SCREENSHOT=1`.

## Next steps that would make memory matter

- More food stalls with different opening hours and supply rhythms. The time-of-day picture in memory
  then decides who eats.
- Prices that differ between shops and over the day.
- Gossip that can be wrong (stale or invented), and affinity deciding whom to believe.
- Evolution or learning of the policy constants instead of fixing them by hand.
