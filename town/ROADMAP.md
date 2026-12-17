# Roadmap: brains, body, people and world for the town

Started 2026-12-16. The aim: the NPCs' behaviour comes from their brains (memory, drives, learning), not from a
hand-written list of rules, with every mechanism behind a switch in `TownConfig` so it can be compared with
the old behaviour. Predictions for each stage are written in [PREDICTIONS.md](PREDICTIONS.md) before it runs.
No player for now (owner's decision, 2026-12-16).

Work is split into packets done by worker agents (Sonnet for mechanisms, Haiku for moves, switches and readouts)
in their own git worktrees; the lead writes interfaces, reviews, merges, measures and documents.

Checks for every packet: `dotnet run -c Release -- hash 3 1` (unchanged when the new switch is off),
`-- headless 20`, the stage's experiments (`-- exp <name>`), fps in the window.

## Stages and packets

| Stage | Packet | What | Status |
|---|---|---|---|
| 0 | 0.0 | `hash` command: digest of the state after N days | done (`d0a3691`) |
| 0 | 0.1 | Split `TownSim.cs` and `Memory.cs` into partial files | done |
| 0 | 0.2 | Experiment harness `-- exp`, old sketches ported, `prediction-baseline` | done |
| 0 | 0.3 | Animals find a way round fences; a failed chase is given up for a while | done: longest chase 608 → 86 min (`wolf-fence`) |
| 0 | 0.4 | "Last belief" panel for both shops | not needed: already done by `Render/Snapshots.cs` |
| 1 | 1.1 | Attention at encoding: clarity and blur of a memory | done, on (M1 holds) |
| 1 | 1.2 | Confidence of a recall; check or ask when unsure | done, on (M2 holds: −29% failed trips) |
| 1 | 1.3 | Source memory: who told me fades before what | done, on (M4 fails: −11%, not −20%) |
| 1 | 1.4 | Sleep consolidation: replay, prune, episodes into rules | done, off (M3 fails: hurts small memories) |
| 1 | 1.5 | Viewer: clarity, blur, source, rules, confidence | done |
| 2 | 2.1 | Drives: fatigue, safety, curiosity | done, on (D2 fails, D3 holds) |
| 2 | 2.2 | Working memory: agenda, intentions for later, forgetting why | done, on (D1 fails: agendas almost empty) |
| 2 | 2.3 | Health: healing, illness | done, on (D4 fails: effect below noise) |
| 2 | 2.4 | Viewer: drives and agenda | done |
| 3 | 3.0 | Policy switch; `RulesDecide` = the old plan | done (hash unchanged) |
| 3 | 3.1 | `BrainPolicy`: learned values, memory, drives | done, off (B1, B4 hold; B2, B5 fail) |
| 3 | 3.2 | Habits and curiosity | done (B3 holds on tiny shares) |
| 3 | 3.3 | Viewer: why this choice | done (tab 7) |
| 4 | 4.1 | Talk anywhere about anything; retelling changes memory | done, on |
| 4 | 4.2 | Trust per person and topic; lies | done, on |
| 4 | 4.3 | Households, friends, enemies, quarrels, reputation | done, on |
| 4 | 4.4 | Requests and help | done, on |
| 4 | 4.5 | Viewer: trust, relations, topics | done, on |
| 5 | 5.1 | More stalls, opening hours, prices | done |
| 5 | 5.2 | Seasons and weather | done |
| 5 | 5.3 | Notice board, leader, shared work | done |
| 5 | 5.4 | Animals: shared danger maps, breeding, warning calls, desire paths | done |
| 5 | 5.5 | Life cycle: ageing, death, birth | done |
| 5 | 5.6 | Viewer: weather, board, stalls | done |
| 6 | 6.0 | Lead hooks: switches, `FoodShops`, extra buildings on the map, Outcome traces, brain hooks, patience | done |
| 6 | 6.1 | Food shops as a list instead of two fixed shops (no change in behaviour) | done (hashes equal) |
| 6 | 6.2 | A pool of people (births, newcomers) and ownership; home, work and job can change | done (hashes equal; review fixes: viewer, grid, animals, Die) |
| 6 | 6.3 | Spatial grid ("who is near"); `exp noise` (between-seed spread) and `exp pairs` (cascades) | done (grid: 0 mismatches, 7x faster than a scan) |
| 6 | 6.4 | Brain: eligibility traces (delayed credit) and patience | done, off (dev: \|Q\| doubles, hunger unchanged) |
| 6 | 6.5 | Brain: imagination (recall what followed similar choices) | done, off |
| 6 | 6.6 | Bigger map (`MapScale=2`, 256x160): the same compact town in the middle of four times the land | done, off |
| 6 | 6.7 | Viewer: imagined values, patience | done |
| 6 | 6.8 | `learn-check` (registered, seeds 81-90) | open |
| 7 | 7.1-7.8 | Family and generations: sex (only for couples and births), courtship, births and children whose memory grows, parents teach, cemetery, funerals, grief, inheritance, evolution of brain size with an energy cost, legends; `family-check`, `evolution` | open |
| 8 | 8.1-8.8 | Property and economy: bank and loans, plots and building houses, new jobs and materials, skills, rent and taxes, multi-day projects in the agenda; `economy-check` | open |
| 8b | O.0-O.6 | Organic town (user's request, 2026-12-17): the map starts as a centre (plaza, shops, tavern, a few homes) in open land; roads grow from use (a trail walked often is paved by builders with stone, paid from the treasury; roads left unused fade); new plots appear along roads at the edge of the built area, priced by distance to the centre; workshops and farms are placed where they are needed. Buildings come from a pre-allocated pool (like people), so nothing is resized at runtime. Changing roads make remembered routes go stale | done: O1 holds; O2, O3, O4 fail (see PREDICTIONS.md); switches off in TownConfig, the window starts organic |
| 9 | 9.1-9.7 | Crime and justice: theft, guilt, anger and fights, revenge, witnesses who can be wrong, theory of mind, guards, court, jail, bribes, dogs, vigilantes; tab 8 Law; `crime-check` | done: C5, C6 hold (C6 empty); C1, C2, C3, C4, C7 fail (see PREDICTIONS.md); switches off by default |
| 10 | 10.1-10.6 | Faith, rituals, institutions: calendar and market day, church and Sunday mass, parish book, signposts, generalisation (semantic memory); `institutions-check` | done: R5 holds; R1-R4 fail (see PREDICTIONS.md); switches off by default |
| 11 | 11.1-11.7 | Health and the outside world: contagion, doctor, false remedies, alcohol, nightmares, strangers and traders, bandits, fires, floods; `health-check` | done: Z1-Z6 fail (Z2 the other way: forgetting protects); switches off by default |
| 12 | 12.1-12.3 | Integration: pairs of all switches, defaults, long evolution run, animals again | done: A1-A4 fail; whole-stage pairs: Contagion cascades with the organic town and with graves; defaults unchanged |
| 13 | 13.0-13.13 | The window and the big town: a recognisable cemetery and church, a look for every kind of building, readable labels; `BigTown` (256 x 160, three districts, 400 people), camera at 12 px a tile; night, seasons, gardens, people by job; `big-town-check` | done: B2, B4 hold; B1 (+3.51 pp hunger) and B3 fail; the window starts with the big town |
| 14 | 14.0-14.4 | Everything that exists turned on (`Preset=Full`) in the big town, the town kept healthy, indicators in the window; plan in [PLAN-14-20.md](PLAN-14-20.md) | planned |
| 15 | 15.0-15.7 | Goods from work: inventories, one-step recipes, granary, orchards, gatherers, transport, spoilage, everyone works | planned |
| 16 | 16.0-16.8 | Money in a closed loop, prices from supply and demand, price memory, labour market, exchange and speculation, barter world | planned |
| 17 | 17.0-17.7 | Nature and transport: a forest that grows and is cut, living animal populations, livestock, horses and carts | planned |
| 18 | 18.0-18.9 | Crafts: smithy, weaver, tailor, tanner, shoemaker, potter, brewery, mine; wear of clothes, shoes, tools; weapons as numbers | planned |
| 19 | 19.0-19.4 | Festivals, rest days, weddings | planned |
| 20 | — | Later: weather, multi-level chains (mill, sawmill, smelter), trade with other towns | planned |

## Decisions and notes

- 2026-12-16: no player character for now; all stages run without stopping unless something serious breaks.
- 2026-12-16: the known gap "last belief shows only the last recall" in README was already fixed by
  `Render/Snapshots.cs` (both shops via `Memory.BeliefFor`); packet 0.4 dropped.
- 2026-12-16: `exp p4-memory` reproduces the direction of the "Why P4 failed" figures but not the values (e.g. stock
  episodes 0.4 vs 3.0 instead of 1.0 vs 4.4). Those figures were measured before wildlife, calls and trails were added.
- 2026-12-16: stage 1 results are in PREDICTIONS.md. Defaults now: attention at encoding, confidence and source memory
  on; sleep off. The registered M3 run was not blind: a development check on the same seeds had shown its sign.
- 2026-12-16: the Memory tab would have crashed on rule traces (arrays sized for five kinds); fixed by the lead.
- 2026-12-16: 2.1 fatigue grew too fast (0.075/min sent the town to bed at 18-20 h, seen on a screenshot); now 0.055.
- 2026-12-16: review of 2.1: two fear rules (only nearby alarms frighten; afraid NPCs always go home) raised injuries
  outside hunts on dev seeds and were dropped; the specified rules stay. Afraid NPCs go home at night.
- 2026-12-16: stage 2 results in PREDICTIONS.md (D3, D5 hold; D1, D2, D4 fail). Drives, working memory and illness on.
- 2026-12-17: Bfs reuses arrays (no Dictionary per search); hashes equal, run time unchanged within noise.
- 2026-12-17: experiments take `Name=value` settings (`exp brain-dev BrainRewardScale=30`).
- 2026-12-17: stage 3 results in PREDICTIONS.md. The brain works (no hungrier town) but is driven by innate weights;
  learning does not help yet. Rules stay the default; next for the brain: delayed credit, weaker inertia.
- 2026-12-17: from now on workers are Sonnet agents at low effort, at most three at a time (user's choice).
- 2026-12-17: stage 4 results in PREDICTIONS.md (S2, S3, S5, S6 hold; S1, S4 fail). All five social switches on.
  Requests almost never fire with the default economy (hungry, empty pantry and no coins at once is rare).
- 2026-12-17: stage 5 narrowed: no new stalls (too many places assume exactly two food shops); prices by stock instead.
  Packets: prices, seasons and rain, notice board and leader, animal breeding and warn-only calls, life cycle, viewer.
- 2026-12-17: stage 5 results in PREDICTIONS.md (T2, T5 hold; T1, T3, T4, T6 fail). Breeding together with warn-only
  calls collapses the deer and starves the town; both stay off. Prices, seasons, board and life cycle are on.
- 2026-12-17: stages 6-12 planned from [IDEAS.md](IDEAS.md) (five passes over what the town still lacks) as a dependency
  graph of packets. Workers from now on: two Sonnet agents at medium effort (brain, memory, new behaviour, crime, economy)
  and two Haiku agents at high effort (refactors, placement, viewer, experiments), at most four at once with reviewers.
  Registered seeds: stage 6 81-90, 7 91-100, 8 101-110, 9 111-120, 10 121-130, 11 131-140, evolution 141-150; dev
  seeds 1-10. Predictions size their thresholds from `exp noise` (the lesson of D4 and S1).
- 2026-12-17: sex is used only for couples and births: no difference in behaviour or jobs is written in.
- 2026-12-17: `exp noise` on dev seeds 1-10 (12 days). MDE = 3 SD sqrt(2/10): town hunger 0.52 pp (rules) and 1.22 pp
  (brain); gap small - large 2.22 pp (rules) and 4.63 pp (brain); injuries 5.3 a day; know all shops 5.3 pp. These are
  the thresholds of L1 and L3.
- 2026-12-17: imagination on dev seeds: with outcome traces laid down at gain 1 + min(2, |r|) they took 36% of the
  smallest memories and pushed out what those NPCs knew about the shops (small brains 11.9% -> 16.9% hungry). Encoding
  by surprise (refresh an expected outcome instead of storing it) did not change that (36%); dropped. Gain 1, like any
  own experience: 7% of small memories, small brains 13.1% hungry. Kept, before the registered run.
- 2026-12-17: review of 6.4/6.5 (fresh Sonnet, read-only), fixed before the registered run: (1) with traces, a reflex
  credited the pending choice at every replan (Q pulled towards the small reflex rewards, updates counted many times);
  now the next decision credits the whole gap once. (2) Repeats of a choice in the trace ring added up (effective rate
  ~0.3 instead of 0.1); now replacing traces, each cell once. (3) Chemical recall of outcomes rescanned memory per
  molecule; now one pass and binary search. Hashes equal.
- 2026-12-17: dev seeds, brain with traces after the fixes: town 8.20% hungry vs 7.82% without learning. Larger rewards
  make it worse (scale 10: 8.36%, 30: 10.47%). Shaping the reward with the pantry (`BrainShaping`: food held counts as
  relief to come) did not help (8.23%); kept off for the record. Inertia 2 instead of 4 helps every brain (7.36-7.52%).
  The diagnosis of B5 stands: what is learned is small and noisy next to the innate drive terms.
- 2026-12-17: 6.6 first spread the same town over four times the land (houses anywhere, workshops and farms scaled out):
  work minutes per worker fell by 43%, failed trips rose from 0.14 to 3.35 per NPC per day and town hunger to 28-32%.
  6.6b keeps the town in a 128x80 box around the plaza; the rest is countryside (woods and gardens by area): hunger
  7.2% vs 5.9% at scale 1, work -2%. Path searches per building now run in parallel (~70 -> ~9 ms per rebuild).
- 2026-12-17: stage 7/8 hooks before the waves (`Sim/Hooks.cs`, `Sim/Family.Fields.cs`); a dead NPC's slot is still
  reused by a newcomer, so kin links to the dead are cut on death; with `Inheritance` an heir means no newcomer.
- 2026-12-17: 7.4 funerals: mourners could not reach the cemetery (~80 steps) within the funeral hour (attendance 0.9
  per run); they now set out 1.5 h before (4.5 per run).
- 2026-12-17: stage 6 closed (fps pending): `pairs BrainTraces BrainImagine` under the brain, seeds 1-5: interaction
  -0.13 pp, no cascade. Defaults unchanged (Rules; the stage 6 switches off; scale 1), so the default hash stays.
- 2026-12-17: 7.5 dev (evo-dev, 120 days, a year every 2 days): with Inheritance a dead worker with an heir left no one
  in the job; bakers and farmers died out and the hard world was 86% hungry by day 120. Jobs are now vacancies filled
  by a jobless adult or a newcomer (`Sim/Vacancies.cs`): 20%. Mean memory size drifts down in both worlds (log2 6.5 ->
  6.0-6.2); births (about 4 per 30 days) do not keep up with deaths (about 30), so the town shrinks to 75-81.
- 2026-12-17: 8.2 dev: at 20-60 coins and 3+ residents almost nobody bought a plot (0 houses in 24 days). Now 10-30
  coins, buyers who share a home and keep a food reserve, materials 10 coins (0.4-0.6 houses per run before projects).
- 2026-12-17: "Construction costs 1.7 pp of hunger" (pairs, seeds 1-4) was mostly noise: on seeds 1-10 it is +0.86 +-
  0.44 pp (seed 3 alone +4.0); the map, plot purchases and strolls cost nothing measurable; the Yard about +0.5 (one
  run). `exp extras-diag`. Lesson again: judge perturbations on 10 seeds, not 3-4.
- 2026-12-17: review of stage 8: BankDay now runs with Loans alone; tax on money above the floor; plot and site money
  to the treasury, dead owners' sites dropped, sites without builders closed, no loans to children, defaulted debt
  stops growing (with 8.6).
- 2026-12-17: stage 7 registered (F3, F5 hold; F1, F2, F4, F6 fail) and stage 8 registered (E3, E4, E6 hold; E1, E2, E5
  fail); see PREDICTIONS.md. All stage 7 and 8 switches stay off by default; the default hash is unchanged.
- 2026-12-17: fps on a quiet machine: 59.7 at 15 and 4000 min/s with defaults, with the full brain, at `MapScale=2` and
  with every stage 7-8 switch on. The 48-55 fps seen earlier at scale 2 came from agents building in the background.
- 2026-12-17: the brain never tries `Save` or `Build` (no drive term, Q starts at 0); stage 9 adds a general
  `OptionDrive` hook so new options can carry a small drive.
- 2026-12-17: stage 8b packets (predictions O1-O4 written first, registered seeds 151-160):
  - O.0 lead: switches `Organic SlowGrass RoadBuilding RoadDecay Growth`; `Map` partial with an organic generator
    hook; a pool of reserved building slots (`BuildingKind.Lot`, no door until used; Paths skip them); road-use counts;
    `Map.SetTile`; slow steps in Walk.
  - O.1 organic generator (centre, curving lanes by least-cost growth, houses along lanes); O.2 paving and decay;
    O.3 growth from the lot pool (plots for buyers, houses when full, a farm or workshop where needed); O.4 viewer
    (road age, lots, centre); O.5 `organic-check`.
- 2026-12-17: stage 8b done (O.0 lead; O.1 generator + O.1b curved lanes, O.2 paving and decay, O.3 growth, O.4
  viewer, O.5 check; review by a fresh Sonnet, fixes by the lead). Registered `organic-check` (seeds 151-160): O1 holds
  (organic town −1.9 pp hunger), O2 fails (paving saves no time: trails already walk like roads), O3 fails (decay
  +1.5 pp hunger), O4 fails the other way (routes over grass wear into trails). Next for the organic town: make
  paving matter (roads faster than trails, or trails slower than roads), plots and houses from growth in the economy
  town, farms where food runs short.

- 2026-12-17: stage 9 packets merged so far: 9.1 theft (the brain never steals: Steal drive about 3 against Work about
  13; registered C tests use the rules policy), 9.2 anger and fights (retuned on dev seeds to quarrel +40, threshold
  50, half-life 12 h: 0.02 fights a day), 9.4 guards, court, jail, bribes (no bribes: guards are the most
  conscientious adults, by spec), 9.5 dogs and vigilantes, 9.6 Law tab. 9.3 witnesses and 9.7 `crime-check` running.
- 2026-12-17: stage 10 packets merged: 10.1 calendar and market day (lead wired the merchant's price and
  `MarketTick`; dev: hunger gap 2.87 -> 1.82 pp), 10.2 church (dev: set-out moved from 9:15 to 8:30 and announcements
  to 10:45, as the funeral fix; about 17 at mass), 10.3 parish book and signposts (the priest reads the book at
  mass), 10.4 generalisation (category memos; small memories lose them to eviction, so they recall them less), 10.5
  viewer, 10.6 `institutions-check` (R3 needs 9.3: no convictions without witnesses, so stage 10's registered run waits
  for 9.3).
- 2026-12-17: stage 11 packets merged so far: 11.0 hooks part 2, 11.1 contagion, doctor and remedies (beta 0.00021 per
  tick; contagion alone: half the town infected and 25% hungry, the doctor halves it), 11.2 alcohol, 11.3 nightmares,
  11.5 fires and floods. Lead fix in 11.1: a sick shopper re-chose a shop every replan (its cue ran before Plan's
  keep-walking guard); `contagion-diag` (not preregistered): the sick are hungry on shop trips, not broke or at home,
  and the supply drops with sick bakers and farmers. 11.4 strangers and bandits and 11.6 viewer running.
- 2026-12-17: stage 9 and 10 pairs (dev seeds, 12 days): no cascade (0 of 21 and 0 of 15); Church alone +0.40 pp.
- 2026-12-17: review of stage 11 (a fresh Sonnet). Fixed by the lead before the registered run:
  - the doctor was never paid;
  - the sick shopped only once hungry, and saw the doctor before buying food;
  - a sleeping sick NPC fell through to the rules;
  - newcomers inherited the dead person's illness and record;
  - a raid could hang behind a flooded bridge;
  - the hungry fought fires and raids;
  - strangers counted as townsfolk (housemates, relief, mass);
  - one random stream was shared by several switches.

  On dev seeds the sick went from 53% to 20% hungry. 11.6b viewer merged: strangers' rings, the bandit marker, the
  Outside block and the Law line.
- 2026-12-17: stage 11 registered (seeds 131-140): Z1-Z6 fail; see PREDICTIONS.md. Pairs of the stage 11 switches: 0 of
  36 cascade. Switches stay off.
- 2026-12-17: stage 12.3 registered (seeds 161-170): A1-A4 fail; see PREDICTIONS.md. `PreyBreeding` and `WolvesShy`
  barely move hunger; `WarnOnly` is the cost, as in stage 5. All four stay off.
- 2026-12-17: 12.1. `exp pairs` now takes groups (`S9:Theft+Fights+...`) and runs the seeds in parallel; the sums are
  unchanged. On dev seeds 1-10 at 12 days, seven stage groups (5a animals, 7, 8, 8b, 9, 10, 11) were paired: 2 of 21
  pairs cascade, both with stage 11.
  - Split up, all of it is `Contagion`:
    - with `Organic`, +4.86 pp: the compact centre brings people within a tile of each other, and infections rise
      from 44% to 75% of the town;
    - with `Graves + Mourning`, +3.90 pp: the same number infected, but a higher and earlier peak (more bakers and
      farmers sick at once).
  - The stage 11 health cue came after the funeral, church, project and bank cues, so the sick went to mass and
    funerals. It now comes after the agenda and before those cues. Placed before the agenda, `Contagion` alone cost
    twice the hunger: the agenda is how the sick keep shopping. The graves cascade stayed (+3.90 pp), so it is the
    peak, not attendance.
  - Next for contagion: infection per contact (a visit to a building), not per minute spent near someone, and β
    checked on the organic town before `Organic` and `Contagion` are combined.
- 2026-12-17: 12.2 defaults unchanged. Every switch of stages 6-12 stays off: most registered predictions failed, and
  contagion cascades. The default hash stays `6d3007622c1a215a`. The long evolution run is F4 of stage 7 (600 days,
  seeds 141-150): no difference between the worlds.
- 2026-12-17: fps on a quiet machine: 59.9 at 15 min/s, 59.9 at 4000 min/s with defaults, and 59.7 at 4000 min/s with
  18 stage 5-12 switches on (contagion, crime, church, market day, strangers, bandits, fires, floods, the four animal
  switches).
- 2026-12-17: stage 13 planned, at the user's request ("the cemetery was not visible; the church must be marked; town and
  land four times larger, so everything is easier to see"), variant A of three (a 400-person town of three districts;
  the others: 100 people over the big map, or only a larger drawing). The cemetery was not visible because the window
  ran without `Graves` and `Church`; with them on, both looked like any house. Workers from now on: Sonnet agents at
  medium effort, at most four at once (the user's choice). Packets:
  - Part A (the window only, hashes equal): 13.0 lead hooks (the window turns on Graves, Mourning, Church; one draw file
    per look; screenshot day, hour, folder and focus), 13.1 cemetery, 13.2 church, 13.3 a look for every kind and a
    lighter "unknown place" mark, 13.4 readable labels, bubbles, legend and a scrolling panel.
  - Part B (`BigTown`, off): 13.5 lead hooks (switch, generator hook, `Taverns` and `FoodShops` from the map;
    predictions B1-B4, registered seeds 171-180), 13.6 every use of the single tavern through `Taverns`, 13.7 the
    generator, 13.8 400 people (jobs by district, speed), 13.9 camera at a fixed 12 px a tile with jumps, 13.10
    `big-town-dev` and `big-town-check`.
  - Part C: 13.11 night lights, seasons, gardens and water; 13.12 people by job; 13.13 docs.
  - Waves: (13.1, 13.3, 13.6, 13.7), (13.2, 13.8, 13.9, review of 13.7), (13.4, 13.10, review of 13.8), (13.11, 13.12).
- 2026-12-17: stage 13 done.
  - The packets ran as planned. 13.10 turned into a speed packet: the sim went from 0.31 to about 0.18 ms per tick for
    the big town, by giving door sightings a door grid, StreetTalk a people grid, and beliefs an array.
  - 13.14 sped up the drawing: the mental-map layer is cached, and circles use fewer segments. The sim's budget per
    frame is at most 10 ms.
  - Reviews found:
    - an NPC needing its own tavern while it knew only another district's, so it now uses the nearest tavern it knows;
    - one board shared by every tavern, so each tavern now has its own;
    - StreetTalk sharing the grid of `PeopleNear`, which changed contagion results; it now has its own copy.
  - Before the registered run, the big town on dev seeds was 12.5% hungry against 4.9% for the small town. Three
    lead fixes, found on dev seeds 1-10:
    - each shop's cap follows the people living nearest it; a fixed cap left the Old Town's shops empty by evening;
    - farmers fill their own district's market; by nearest farm, Fieldside got 45 of 80 farmers for 79 people;
    - a stroll stays within 50 tiles (`exp big-town-diag`). A stroll drawn over the whole map left the smallest
      memories, which keep forgetting their shops, 31% hungry by day 12.

    After these fixes the dev seeds gave 5.7% against 4.9%.
  - The window now starts with the big town; `BigTown=false` gives the organic town.
  - User's rule from now on: work on master only, no worktrees or branches. There is no remote to push to.
