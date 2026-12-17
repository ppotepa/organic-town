# Predictions for emotions and personality

These predictions were written on 2026-12-16, before the emotion and personality code ran. They are kept
unchanged; results are added below them.

## Model

- **Personality:** Big Five traits O, C, E, A and N, each in [0, 1]. They are drawn from a separate random
  stream, so they do not depend on brain size or job.
- **Emotion:** valence V in [−1, 1] and arousal in [0, 1] (Russell's circumplex). Each NPC's resting point is
  set by its personality, and both values decay back towards it. Events are appraised as prediction errors:
  - A shop with goods when the NPC expected none feels good, and the reverse feels bad.
  - Meals, talks, discoveries and learned routes are good; blocked routes are bad.
- **Emotional memory:** an episode stored while aroused starts stronger (factor 1 + 1.5 × arousal), so the
  eviction of the weakest trace keeps it longer.
- **Place feelings (somatic marker):** each building carries a feeling that moves with the events there and
  adds AffectKt × feeling to that shop's choice score.

## Predictions (seed 1, Minimal brain, 10 days, normal and scarce food)

| # | Prediction | Fails if |
|---|---|---|
| P1 | Open NPCs (O in the top third) know more places on day 10 than closed ones (bottom third) | difference ≤ 0 |
| P2 | Extraverts (E in the top third) hear more gossip than introverts | difference ≤ 0 |
| P3 | High-N NPCs spend more of their waking time at V < −0.25 than low-N NPCs | difference ≤ 0 |
| P4 | Under scarcity, emotional memory lowers the hunger of the smallest brains (8–20 slots) by at least 1 percentage point against the same run without it | below 1 pp |
| P5 | Under normal food, emotional memory changes the town's average hunger by less than 1 percentage point | ≥ 1 pp |

## Results

Runs on 2026-12-16: seed 1 is the registered run, seeds 2 and 3 are extra. Minimal brain, 10 days.
"Scarce" means food production × 0.85.

| # | Seed 1 | Seeds 2, 3 | Verdict |
|---|---|---|---|
| P1 places known, open vs closed | 20.7 vs 18.3 | 26.8 vs 19.8; 21.8 vs 21.3 | holds (weak on seed 3) |
| P2 gossip heard, extraverts vs introverts | 59.6 vs 37.8 | 49.0 vs 33.9; 37.9 vs 25.1 | holds |
| P3 awake time at V < −0.25, high vs low N | 2.1% vs 1.4% | 1.7% vs 0.4%; 2.6% vs 0.9% | holds, but negative moods are rare (mean V 0.18) |
| P4 scarce, smallest brains hungry, emotional memory on vs off | 10.70% vs 8.83% | 14.70% vs 9.48%; 16.65% vs 8.12% | **fails: opposite sign** |
| P5 normal food, town hungry, on vs off | 5.77% vs 5.44% (+0.33 pp) | +0.15 pp; +0.57 pp | holds |

### Why P4 failed (diagnostics, not preregistered)

- **Dose response** (seeds 1–5, scarce, % of ticks hungry for the smallest 20 / whole town):

  | Condition | Smallest 20 | Town |
  |---|---|---|
  | off | 8.95 | 6.37 |
  | gain 0.5 | 11.07 | 6.83 |
  | gain 1.5 | 13.33 | 7.56 |
  | gain 3 | 14.34 | 7.86 |

- **Retention only:** letting the gain protect a trace from forgetting, without amplifying it in recall, hurts
  about as much (11.89 / 13.67 / 11.78).
- **What the smallest memories hold** (sampled every 2 h on days 5–10, seeds 1–5), off vs on:
  - stock episodes 1.0 vs 4.4
  - places 8.7 vs 6.6
  - food shops known 0.83/2 vs 0.56/2
  - mean stock episode age 7.4 h vs 27.5 h
  - forgets per NPC 274 vs 921

Conclusion: in a memory of 8–20 slots, aroused stock episodes outlive and outnumber everything else. They push out
the knowledge of where the shops are, and what remains is about a day old. Emotional tagging is a bet that
surprising events matter more; with too few slots, it costs the plain map. Larger memories are not affected.
Open question: does a tag relative to what is already stored (only the first surprise about a shop, or a cap per
kind) keep the benefit without the crowding? That would be a new, preregistered test.


---

# Predictions for wild animals, calls, hunts and trails

These predictions were written on 2026-12-16, after tuning on seed 1 and before any run on seeds 11–15.

## Model

- **Animals:** deer (herds), boars (alone) and wolves (packs) live in woods grown on open land.
  - Their brains differ from the people's: no episodes and no attention. They have drives (hunger, fear,
    fatigue) and an 8×8-tile map of the food and danger they met.
  - Their temperament has five axes: boldness, exploration, activity, sociability and aggressiveness
    (Réale et al. 2007).
- **Calls:** a shout is heard by everyone outdoors within 10 tiles.
  - Kinds: alarm, hunt, position and help.
  - A listener joins a hunt, flees or passes the call on, depending on courage (from personality and health),
    affinity to the caller, and how many people are around.
- **Hunts:** hunters go to where the animal was last seen or called out, and strike when next to it. Dangerous
  animals hit back. A deer kill gives meat to each hunter present.
- **Trails:** impatient (low-C) people cut corners. Footsteps wear grass, worn grass becomes trail overnight,
  and the trail then walks like road.

## Pilot (seed 1, used for tuning: seen before writing)

Deer hunts with 1 hunter killed in 2 of 25 hunts; with 3 or more, in 11 of 14.

## Predictions (seeds 11–15, Minimal brain)

| # | Prediction | Fails if |
|---|---|---|
| W1 | Over 10 days, deer hunts with ≥ 3 hunters succeed at least 3× as often as hunts with 1 hunter (pooled over seeds) | ratio < 3 |
| W2 | Calls on vs off: people suffer at least 25% fewer injuries per day with calls (10 days, mean over seeds) | reduction < 25% |
| W3 | Trails on vs off: on days 8–10, the mean steps per completed trip is at least 3% lower with trails | reduction < 3% |
| W4 | Over 20 days, animals with boldness above their species median die at a higher rate (deaths / animal-days) than those below | bold rate ≤ shy rate |
| W5 | Wildlife on vs off changes the town's hunger by less than 1 percentage point (10 days) | ≥ 1 pp |

## Results

Runs on 2026-12-16: seeds 11–15, Minimal brain. "Off" changes only the named switch.

| # | Result | Verdict |
|---|---|---|
| W1 | deer hunts: 1 hunter 14/108 = 13.0%, 3 or more 41/61 = 67.2%, ratio 5.19 | holds |
| W2 | injuries per day: calls on 20.5, off 16.2 (26% **more** with calls) | **fails: opposite sign** |
| W3 | steps per trip on days 8–10: trails on 74.96, off 74.77 (−0.2%); 496 trail tiles on day 10 | **fails** |
| W4 | deaths per animal-day over 20 days: bold 0.254 (207/816), shy 0.197 (203/1029) | holds |
| W5 | town hungry: wildlife on 6.19%, off 5.75% (+0.44 pp) | holds |

### Why W2 and W3 failed (diagnostics, not preregistered)

- **W2: calls mobilise more than they protect.** About 90% of injuries happen while hunting, and calls recruit
  hunters (72 hunts vs 58 without calls).

  | Condition | Injuries per day | While hunting | Otherwise |
  |---|---|---|---|
  | calls on | 20.5 | 18.4 | 2.0 |
  | calls off | 16.2 | 14.7 | 1.6 |
  | calls on, no deer hunting | 22.9 | 17.9 | 5.0 |
  | calls off, no deer hunting | 14.3 | 11.9 | 2.4 |

  Even outside hunts, calls do not reduce injuries. That is an open question: a relayed alarm may send people
  home past the animal.
- **W3: the trails are not shortcuts.** On seed 11, 89% of the 453 trail tiles touch a road: they are the wear
  of people wobbling beside the road, not new ways across the grass. The pull towards the door (Beeline 0.35)
  is too weak against grass costing twice as much as road, so no shortcut gets walked often enough to wear in.
  A desire-path model closer to Helbing et al. (1997), where walkers are drawn to existing trails as well as to
  their goal, would be the next test.


---

# Predictions for the quality of memory (stage 1)

These predictions were written on 2026-12-16, after the interfaces and before any of the four mechanisms existed
or ran. They are kept unchanged; results are added below them.

## Model

- **Attention at encoding** (`EncodingAttention`): each minute an NPC has an attention budget in [0, 1], lower when
  it flees, hunts or talks, when it is very hungry or very aroused. What it lays down that minute shares the budget:
  the trace's clarity. A trace laid down with low clarity starts weaker, its time of day is blurred, and below a
  clarity of 0.3 it may be stored about the similar building (the other food shop).
- **Confidence** (`UseConfidence`): a recall returns how sure it is, from the share that fell into the sink, how
  much the bound traces agree, and their clarity and age. An unsure NPC can check a shop on the way or ask in the
  tavern instead of trusting the answer.
- **Source memory** (`SourceMemory`): the memory of who told me fades faster than what I was told. Hearsay whose
  source is forgotten counts less in recall.
- **Sleep consolidation** (`SleepConsolidation`): at night, sleep replays clear and surprising traces, removes very
  weak ones and summarises repeated stock episodes of one shop at one time of day into one rule trace.

## Predictions (seeds 21–25, Minimal brain, 10 days)

"All on" means the four switches above on; "off" changes only the named switch. Measured by the experiment
`memory-quality`.

| # | Prediction | Fails if |
|---|---|---|
| M1 | With attention at encoding, traces laid down while busy (fleeing, hunting or talking) have a mean clarity at least 0.3 lower than traces laid down otherwise | difference < 0.3 |
| M2 | All on, normal food: failed shop trips per NPC per day are at least 10% lower with confidence than without it | reduction < 10% |
| M3 | All on, scarce food (× 0.85), emotional memory on: the smallest 20 memories are hungry at least 1 percentage point less with sleep consolidation than without it | below 1 pp |
| M4 | All on, normal food: the share of stock recall weight resting on hearsay is at least 20% lower with source memory than without it | reduction < 20% |
| M5 | Normal food: all on against all off changes the town's % of ticks hungry by less than 1 percentage point | ≥ 1 pp |

Reference without any of them (experiment `prediction-baseline`, the same seeds): hungry 5.8% (town) and 6.7%
(smallest 20) with normal food, 7.3% and 12.4% with scarce food; failed trips 0.23 and 0.90 per NPC per day.

## Results

Run on 2026-12-16, `dotnet run -c Release -- exp memory-quality` (seeds 21–25, Minimal brain, 10 days).

Disclosure: before this run, a worker's development check (`sleep-check`) had already been run on the same seeds
with the same scarce-food condition, so the sign of M3 was known (sleep made the smallest memories hungrier).
Nothing was tuned after that; the registered run used the mechanism as built.

| Condition | Town hungry | Smallest 20 hungry | Failed trips / NPC / day | Clarity busy / calm | Hearsay share of recall |
|---|---|---|---|---|---|
| all on, normal | 5.89% | 7.49% | 0.245 | 0.230 / 0.806 | 0.176 |
| confidence off, normal | 6.07% | 7.81% | 0.348 | 0.233 / 0.797 | 0.141 |
| source memory off, normal | 5.90% | 7.43% | 0.250 | 0.233 / 0.803 | 0.197 |
| all off, normal | 5.85% | 7.29% | 0.271 | – | 0.374 |
| all on, scarce | 8.19% | 14.53% | 1.080 | 0.218 / 0.739 | 0.094 |
| sleep off, scarce | 7.45% | 12.63% | 0.893 | 0.221 / 0.758 | 0.188 |

| # | Result | Verdict |
|---|---|---|
| M1 | clarity calm − busy = 0.576 | holds |
| M2 | failed trips 0.348 → 0.245 with confidence (−29.5%) | holds |
| M3 | smallest 20 under scarcity: 12.63% without sleep, 14.53% with it (+1.90 pp) | **fails: opposite sign** |
| M4 | hearsay share 0.197 → 0.176 with source memory (−11.1%) | **fails** (below 20%) |
| M5 | town hunger all on vs all off: +0.04 pp | holds |

### Why M3 failed (diagnostics, not preregistered)

`dotnet run -c Release -- exp sleep-diag`, seeds 21–25 and 31–35, scarce food, the other three switches on:

| Condition | Smallest 20 hungry | Food shops known (of 2) | Stock episodes held | Rules held |
|---|---|---|---|---|
| sleep off | 11.15% | 0.43 | 1.85 | 0 |
| sleep on, as registered | 13.01% | 0.40 | 2.01 | 0.08 |
| replay by clarity only (not by gain) | 11.85% | 0.41 | 2.00 | 0.08 |
| no replay | 11.87% | 0.43 | 1.89 | 0.03 |
| no summary | 12.40% | 0.41 | 2.18 | 0 |
| sleep on, emotional memory off | 11.62% | 0.55 | 0.36 | 0.02 |
| sleep off, emotional memory off | 10.69% | 0.52 | 0.32 | 0 |

- Most of the harm comes from replaying traces with a high encoding gain. Those are the aroused stock episodes and
  the hearsay of trusting listeners: the P4 mechanism again, made stronger at night.
- The summary into rules cannot help the smallest memories: they almost never hold three episodes of one shop at
  one time of day, so rules are hardly ever made (0.03–0.08 per NPC).
- Pruning removed nothing: with a full memory, weak traces are overwritten before they fall below the threshold.
- Even the best variant is about 0.7 pp worse than no sleep for the smallest memories.

Decision (2026-12-16): sleep stays off by default. When switched on, it replays only clear traces
(`SleepReplayByGain = false`).

### Why M4 failed (not checked)

Halving the weight of hearsay whose teller is forgotten lowered the hearsay share by 11%, not 20%. A likely reason,
not yet measured: the teller is forgotten only after about 1.2 days, while most hearsay that is recalled is younger,
because gossip passes on episodes less than a day old.

Decision (2026-12-16): attention at encoding, confidence and source memory are on by default from now on; with
them on, town hunger is unchanged (M5) and failed trips fall by 29%.


---

# Predictions for the body, drives and working memory (stage 2)

These predictions were written on 2026-12-16, after the interfaces and before the mechanisms existed or ran.
They are kept unchanged; results are added below them. Stage 1 defaults are on (attention at encoding,
confidence, source memory).

## Model

- **Drives** (`UseDrives`): fatigue rises while awake, faster with exertion (hunting, fleeing, long walks), and falls
  while asleep; a tired NPC goes home to sleep, whatever the clock says, and wakes when rested. Safety is fear: it
  rises after an injury, an alarm or the sight of a dangerous animal and fades over hours; a frightened NPC stays
  in, avoids the place of the danger and does not join hunts. Curiosity rises when memory is unsure about what
  matters and pushes towards checking and exploring.
- **Working memory** (`WorkingMemory`): an agenda of 3 (smallest memories) to 6 (largest) intentions with a reason
  and an optional cue ("after work: buy bread"). An interruption (fleeing, a talk, a call) can push an intention out,
  more likely when the agenda is full: the NPC "forgets why it came".
- **Illness** (`Illness`): NPCs fall ill now and then, more often when hungry; a sick NPC works less and heals faster
  at home.

## Predictions (seeds 41–45, Minimal brain, 10 days)

Measured by the experiment `body-check`. "Off" changes only the named switch.

| # | Prediction | Fails if |
|---|---|---|
| D1 | With working memory, NPCs with an agenda of 3 forget a larger share of their intentions than NPCs with an agenda of 6: ratio of (forgotten / added) at least 1.5 | ratio < 1.5 |
| D2 | With drives, on days an NPC hunted or fled it falls asleep at least 30 minutes earlier than on its other days (mean over NPCs with both kinds of day) | difference < 30 min |
| D3 | Drives on vs off: injuries outside hunts per day fall by at least 15% | reduction < 15% |
| D4 | With illness, the 20 smallest memories (hungrier, stage 1) spend a larger share of their time sick than the 20 largest | share smallest ≤ share largest |
| D5 | All three on vs all three off: the town's % of ticks hungry changes by less than 1.5 percentage points | ≥ 1.5 pp |

## Results

Run on 2026-12-16, `dotnet run -c Release -- exp body-check` (seeds 41–45, Minimal brain, 10 days).

Disclosure: before this run, development checks on seeds 1–10 (never 41–45) had shown that the share of forgotten
intentions hardly depends on the agenda size (D1) and that injuries outside hunts barely moved with drives (D3).
After the review of 2.1, two fear rules were tried there and dropped because they raised injuries outside hunts
(1.5 → 3.0 a day); the rules as specified before this run were kept. One change was kept: a frightened NPC goes home
at night instead of staying in a shop or the tavern.

| Condition | Town hungry | Injuries outside hunts / day | Sick: smallest 20 / largest 20 | Forgotten / added, agenda 3 | agenda 6 | Bedtime after a hunt or flight vs other days |
|---|---|---|---|---|---|---|
| all on | 5.64% | 2.18 | 4.93% / 5.80% | 46 / 1410 | 74 / 2046 | −18.5 min (386 NPCs) |
| drives off | 5.80% | 3.30 | 5.02% / 6.14% | 51 / 1535 | 85 / 2257 | +9.8 min |
| all off | 5.98% | 5.72 | – | – | – | +4.8 min |

| # | Result | Verdict |
|---|---|---|
| D1 | forgotten share 3.3% (agenda of 3) vs 3.6% (agenda of 6): ratio 0.90 | **fails** |
| D2 | bedtime 18.5 min earlier after a hunt or flight | **fails** (right direction, below 30 min) |
| D3 | injuries outside hunts 3.30 → 2.18 a day with drives (−33.9%) | holds |
| D4 | sick 4.93% of the time (smallest 20) vs 5.80% (largest 20) | **fails** (opposite sign) |
| D5 | town hunger all on vs all off: −0.34 pp | holds |

### Why D1, D2 and D4 failed (diagnostics, not preregistered)

`dotnet run -c Release -- exp body-diag`, same seeds, all three switches on:

- D1: agendas are almost empty. NPCs hold 0.32 (agenda of 3) to 0.49 (agenda of 5) intentions on average, 8–11%
  of their capacity, so the capacity limit almost never matters and nothing is pushed out. The prediction assumed
  full agendas; an agenda only fills if NPCs plan several things ahead, which the plan rules hardly do.
- D2: tiredness grows 2.5 times faster while hunting or fleeing, but these spells last minutes, not hours, so they
  add only a few points of fatigue.
- D4: illness is 3 times likelier while hungry, but the smallest memories are hungry only a little more often
  (7.15% vs 4.94% of the time), so the expected difference is a few percent; the measured one (0.49 vs 0.62
  illnesses per NPC, about 49 vs 62 cases) is within the noise. The prediction was too weak to be tested with 5 seeds.
- Not predicted: injuries outside hunts also fall from 5.72 to 3.30 a day when working memory and illness are
  switched on without drives. Not analysed yet; a likely reason is that a lost intention sends the NPC home.

Decision (2026-12-16): drives, working memory and illness are on by default from now on. None of them made the town
hungrier (D5), drives lowered injuries outside hunts (D3), and they are needed by stage 3.


---

# Predictions for decisions by a brain instead of rules (stage 3)

These predictions were written on 2026-12-16, after the interface (`Sim/Policy.cs`) and before the brain policy
existed or ran. They are kept unchanged; results are added below them. Stage 1 and 2 defaults are on.

## Model

With `Policy = Brain`, the list of "if" checks in `Plan` is replaced by a choice among the options open now (home,
work, buy food, tavern, stroll). Reflexes stay as they are (running home, fear, remembered intentions, keep walking
to the chosen shop). Each option gets a score:
- a learned value for this situation (time of day in 4-hour bins × the most pressing need), learned from reward:
  needs going down (fed, rested, less lonely, less afraid) is good, an injury or an empty shop is bad, money earned
  is a little good;
- what memory expects (will a shop have goods, weighted by how sure the recall is);
- how hard the needs press (hunger pushes to food, tiredness home, loneliness to the tavern, curiosity to wander);
- habit: what I usually do in this situation, counted more under stress;
- the value of finding out (going where memory is unsure);
- noise from the brain mode (molecules or Gumbel), as for the shop choice.
The highest total wins.

## Predictions (seeds 51–55, Minimal brain, 10 days)

Measured by the experiment `brain-check`. "Rules" = `Policy = Rules`, everything else equal.

| # | Prediction | Fails if |
|---|---|---|
| B1 | Over days 6–10 (after 5 days of learning), the town's % of ticks hungry under Brain is within 1.5 percentage points of Rules | difference ≥ 1.5 pp |
| B2 | Under Brain, the hunger gap between the 20 smallest and the 20 largest memories (% of ticks hungry, days 6–10) is at least twice the gap under Rules | ratio < 2 |
| B3 | Under Brain, the share of decisions made from habit over days 8–10 is at least 1.5 times the share over days 1–3 | ratio < 1.5 |
| B4 | Under Brain, NPCs with a job spend at least 80% as many minutes at work as under Rules | < 80% |
| B5 | Brain with learning off (`BrainLearning = false`) has a town hunger (days 6–10) at least 0.5 pp higher than Brain with learning | difference < 0.5 pp |

## Results

Run on 2026-12-17, `dotnet run -c Release -- exp brain-check` (seeds 51–55, Minimal brain, 10 days).

Disclosure: the brain was tuned on seeds 1–5 before this run (never 51–55). Untuned, it left the town hungry 84% of
the time: the noise of the choice swamped terms of about 1 kT. The worker multiplied the drive terms by 3, added a
bonus of +4 for the option already being carried out ("inertia"), raised work and hunger and lowered strolling.
After the review, the lead fixed one bug (a reflex such as fleeing or fear no longer hands its effects to the pending
choice) and set the reward scale to 3, the same factor as the drive terms. This was decided before looking at its
effect. On seeds 1–5, learning then still raised hunger slightly (5.74% → 5.86%), so B5 was expected to fail. Nothing
was changed after that.

| Condition | Town hungry, days 6–10 | Smallest 20 | Largest 20 | Habit share days 1–3 / 8–10 | Work minutes per worker |
|---|---|---|---|---|---|
| rules | 6.60% | 9.48% | 5.55% | – | 2928 |
| brain | 6.23% | 11.67% | 4.45% | 0.7% / 1.2% | 3044 |
| brain, no learning | 5.91% | 9.97% | 4.73% | 0.7% / 1.2% | 3096 |

| # | Result | Verdict |
|---|---|---|
| B1 | town hunger brain − rules: −0.37 pp | holds |
| B2 | gap smallest − largest: 3.93 pp (rules) vs 7.23 pp (brain), ratio 1.84 | **fails** (below 2) |
| B3 | habit share 0.7% → 1.2%, ratio 1.70 | holds, but on tiny shares |
| B4 | work minutes brain / rules: 103.9% | holds |
| B5 | hunger without learning − with: −0.32 pp (learning makes it slightly worse) | **fails** |

### What the results say (not preregistered)

- The brain is still mostly rules in another form. In `brain-dev` the learned values average |Q| ≈ 0.09 kT and the
  habit term 0.3 kT, while the drive terms reach 5–15 kT and inertia adds 4. The "Why" tab shows this for every
  NPC: the drive bar decides. B1 and B4 hold because the innate weights were tuned to behave like the rules.
- Memory does matter more under the brain: the gap between small and large memories almost doubles (1.84×), but
  does not reach the predicted 2×.
- Reward learning does not help yet, for three reasons found in review: rewards come late (the hunger drop after a
  purchase shows up when eating at home and is credited to "home"); inertia makes the agent repeat the current
  option, so the learned values rarely get to choose; and one 15-minute decision's change in needs is small.
- B3's habit measure is fragile: it counts decisions where habit changed the winner, and inertia usually picks the
  same option anyway.

Decision (2026-12-17): `Policy = Rules` stays the default. `Policy = Brain` is kept as a switch. Before it can carry
the town, it needs credit for delayed results (eligibility traces or a model of "buying leads to eating") and an
inertia that learning can overrule.


---

# Predictions for people among themselves (stage 4)

These predictions were written on 2026-12-17, after the interfaces (`Sim/Talk.cs`, `Trust.cs`, `Relations.cs`,
`Requests.cs`) and before the mechanisms existed or ran. They are kept unchanged; results are added below them.
Defaults of stages 1–3 are on (rules decide).

## Model

- **Talk anywhere** (`TalkAnywhere`): NPCs who meet in the street or work at the same place talk now and then, not
  only in the tavern. A teller passes on hearsay as well as what it saw, and each retelling may change it a little:
  the time drifts, and sometimes "had goods" becomes "sold out" or back (more for an unclear memory).
- **Trust** (`Trust`): each NPC holds a trust in every other per topic, starting at 0.5. When it sees for itself what a
  shop has, it checks the hearsay it holds about that shop: a match raises trust in the teller, a contradiction
  lowers it. Hearsay is stored with a strength that grows with trust.
- **Lies** (`Lies`): NPCs with agreeableness + conscientiousness below 0.8 (`IsLiar`) sometimes say a shop was sold out
  when it had goods, when they need food themselves.
- **Relations** (`Relations`): the two NPCs of one house (always one small and one large memory, `i` and `i + 50`)
  share their pantry; affinity makes friends and enemies; a frustrated, disagreeable NPC may quarrel.
- **Requests** (`Requests`): a hungry NPC with no food and no coins asks someone it likes for food.

## Predictions (seeds 61–65, Minimal brain, 10 days)

Measured by the experiment `social-check`. "All on" = the five switches on; each row below changes only what it names.

| # | Prediction | Fails if |
|---|---|---|
| S1 | All on: mean trust in liars (over trust entries that were changed at least once) is at least 0.1 lower than in honest NPCs | difference < 0.1 |
| S2 | Trust halves the harm of lies: (town hunger with lies − without), measured with trust on, is at most half of the same difference with trust off | ratio > 0.5, or lies do no harm with trust off |
| S3 | All on: among stock hearsay held at the end, the share changed in a retelling is larger for hearsay that passed 3 or more tellers than for hearsay that passed 1 | share(≥3) ≤ share(1) |
| S4 | Relations on vs off (rest all on): the 20 smallest memories are hungry at least 1 pp less often | reduction < 1 pp |
| S5 | Talk anywhere on vs off (rest all on): gossip heard per NPC per day at least doubles | ratio < 2 |
| S6 | All on vs all off: the town's % of ticks hungry changes by less than 1.5 pp | ≥ 1.5 pp |

## Results

Run on 2026-12-17, `dotnet run -c Release -- exp social-check` (seeds 61–65, Minimal brain, 10 days).

Disclosure: before this run, development checks on seeds 1–5 (never 61–65) showed that trust in liars and in honest
NPCs barely differed. One change was made after the first development check, to make the mechanism work at all:
`Verify` first only checked hearsay about the last ±2 hours and found almost nothing to check (46 trust entries
changed in five runs); it now checks hearsay about this time of day (±2 h) from the last two days. After that, nothing
was changed.

| Condition | Town hungry | Smallest 20 | Gossip heard / NPC / day | Trust in liars / honest | Altered: 1 teller / 3+ |
|---|---|---|---|---|---|
| all on | 5.38% | 7.31% | 9.04 | 0.508 / 0.510 | 13.6% / 90.0% |
| no lies (trust on) | 5.45% | 6.93% | 8.69 | 0.514 / 0.518 | 11.3% / 90.2% |
| lies, no trust | 5.49% | 7.42% | 8.92 | – | 13.2% / 90.8% |
| no lies, no trust | 5.32% | 6.35% | 8.69 | – | 9.8% / 90.8% |
| relations off | 5.66% | 7.74% | 8.69 | 0.515 / 0.513 | 12.8% / 90.4% |
| talk anywhere off | 5.69% | 7.00% | 3.47 | 0.532 / 0.527 | – |
| all off | 5.98% | 7.81% | 3.57 | – | – |

| # | Result | Verdict |
|---|---|---|
| S1 | trust honest − liars: 0.001 | **fails** |
| S2 | harm of lies: +0.18 pp without trust, −0.07 pp with it | holds, but the harm without trust is itself within noise |
| S3 | altered after 3+ tellers 90.0% vs after 1 teller 13.6% | holds (a check that the mechanism works) |
| S4 | smallest 20 hunger, relations off − on: +0.43 pp | **fails** (below 1 pp) |
| S5 | gossip heard, talk anywhere on / off: 2.60× | holds |
| S6 | town hunger all on − all off: −0.60 pp | holds |

### Why S1 and S4 failed (diagnostics, not preregistered)

`dotnet run -c Release -- exp social-diag`, same seeds, all on:

- S1: liars lie rarely. Of the 2002 stock reports liars passed on per run, 89 were lies (4.5%), because a lie needs
  the liar to be short of food and the report to say "had goods". Meanwhile an honest report is contradicted 35% of
  the time anyway, because stock changes within hours. A signal of a few percent cannot be told from that noise by
  a check that moves trust a little at a time.
- S4: food changes hands in a house only about 5 times per run in the whole town (2.2 to the smaller, 3.2 to the
  larger half): the plan rules restock early, so an NPC is rarely hungry at home with an empty pantry while its
  housemate has food.
- S2 "holds" only formally: without trust, lies raise town hunger by 0.18 pp, which is less than the differences
  between other rows.

Decision (2026-12-17): all five stage 4 switches are on by default. Town hunger is 0.60 pp lower with them (S6), and
gossip passes 2.6 times as often. For trust to find liars, liars would have to lie more often, or trust would have
to judge reports against what is usual for that time of day rather than against a single visit.


---

# Predictions for the world (stage 5)

These predictions were written on 2026-12-17, after the hooks (`Sim/Economy.cs`, `Weather.cs`, `Civic.cs`, `Life.cs`,
switches in `TownConfig`) and before the mechanisms existed or ran. They are kept unchanged; results are added below
them. Defaults of stages 1–4 are on.

## Model

- **Prices** (`DynamicPrices`): a shop's price rises as its stock runs low (up to about double when nearly empty).
- **Seasons and rain** (`Seasons`): a year is four seasons of 3 days. The harvest follows the season (most in summer,
  least in winter); cold makes people hungrier; rain comes and goes and keeps people from strolling.
- **Board and leader** (`Board`): NPCs entering the tavern read the notices (stock reports and the shops they name)
  and pin up their own freshest report; a notice does not change when read, and is taken down after a day. Each day
  the NPC with the best reputation becomes the leader.
- **Animals** (`Breeding`, `WarnOnly`): animals breed when their kind is below its starting number instead of
  respawning; with `WarnOnly`, a call about a dangerous animal only warns (people flee or keep away), it no longer
  recruits hunters. This retests W2, which failed because calls mobilised more than they protected.
- **Life cycle** (`LifeCycle`): NPCs start aged 18–80 and age one year per 12 days; the old and the very ill die,
  and a newcomer (aged 18–30) moves into the same home, job and memory size with a fresh memory and personality.

## Predictions (seeds 71–75, Minimal brain, 12 days)

Measured by the experiment `world-check`. "All on" = the six switches on; each row changes only what it names.

| # | Prediction | Fails if |
|---|---|---|
| T1 | Prices on vs off (rest all on): the hunger gap between NPCs without a job and those with one grows by at least 0.5 pp | growth < 0.5 pp |
| T2 | All on: the town is hungry at least 1 pp more often on winter days than on summer days | difference < 1 pp |
| T3 | Board on vs off: the share of NPCs who know both food shops at the end is at least 5 pp higher | < 5 pp |
| T4 | (a) With breeding, every run ends with between half and twice the starting number of deer; (b) WarnOnly on vs off: people suffer at least 15% fewer injuries per day | (a) any run outside; (b) reduction < 15% |
| T5 | All on: at least one death per run on average, and town hunger within 1.5 pp of LifeCycle off | < 1 death, or ≥ 1.5 pp |
| T6 | All on vs all off: the town's % of ticks hungry changes by less than 2 pp | ≥ 2 pp |

## Results

Run on 2026-12-17, `dotnet run -c Release -- exp world-check` (seeds 71–75, Minimal brain, 12 days).

Disclosure: the workers' development checks ran on seeds 1–3 (never 71–75); they showed deer dying out with breeding
and warn-only calls together. Nothing was tuned after them.

| Condition | Town hungry | Jobless / employed | Winter / summer | Know both shops | Injuries / day | Deaths / run | Deer end/start by seed |
|---|---|---|---|---|---|---|---|
| all on | 8.94% | 5.52% / 10.87% | 17.22% / 6.26% | 64.6% | 3.93 | 2.0 | 0.07 0.00 0.00 0.00 1.00 |
| prices off | 14.03% | 10.49% / 16.03% | 24.28% / 8.94% | 65.6% | 3.20 | 2.0 | 1.00 0.00 0.07 0.13 0.80 |
| board off | 14.88% | 10.82% / 17.16% | 28.07% / 8.88% | 61.4% | 9.77 | 2.0 | 0.60 0.00 0.07 0.00 1.00 |
| warn-only off | 6.28% | 4.10% / 7.51% | 8.93% / 5.21% | 63.8% | 7.70 | 2.0 | 1.00 1.00 0.60 1.00 1.00 |
| life cycle off | 8.30% | 5.25% / 10.02% | 14.92% / 6.26% | 64.2% | 2.97 | 0.0 | 0.07 0.00 0.00 0.07 1.00 |
| all off | 5.53% | 4.30% / 6.22% | 5.39% / 5.81% | 61.6% | 19.80 | 0.0 | 0.93 0.80 1.00 0.87 0.73 |

| # | Result | Verdict |
|---|---|---|
| T1 | jobless − employed gap grows with prices by +0.19 pp | **fails** |
| T2 | winter − summer hunger: +10.96 pp | holds |
| T3 | know both shops, board on − off: +3.2 pp | **fails** (below 5 pp) |
| T4 | (a) deer within 0.5–2× in 1 of 5 runs; (b) injuries 7.70 → 3.93 a day (−48.9%) | **fails** on (a); (b) holds |
| T5 | 2.0 deaths per run; hunger life cycle on − off +0.64 pp | holds |
| T6 | town hunger all on − all off: +3.41 pp | **fails** |

### What went wrong (diagnostics, not preregistered)

`dotnet run -c Release -- exp world-diag`, same seeds, each switch alone against all off:

| Switch alone | Town hungry | Injuries / day | Hunts joined / day | Deer / wolves at the end |
|---|---|---|---|---|
| all off | 5.53% | 19.80 | 26.1 | 13.0 / 2.4 |
| prices | 5.75% | 23.85 | 27.3 | 11.0 / 2.4 |
| seasons | 5.74% | 20.35 | 25.0 | 12.6 / 3.2 |
| board | 5.47% | 21.95 | 22.7 | 11.4 / 4.0 |
| breeding | 5.33% | 7.58 | 10.6 | 15.0 / 0.2 |
| warn-only | 5.96% | 9.83 | 18.0 | 10.6 / 6.0 |
| breeding + warn-only | 13.92% | 5.73 | 7.0 | 5.8 / 6.0 |
| life cycle | 5.51% | 19.98 | 26.6 | 13.4 / 1.8 |
| prices + seasons + board + life cycle | 6.14% | 20.37 | 25.9 | 11.6 / 2.8 |

- Each switch alone changes town hunger by at most 0.43 pp. The failure of T6 comes from one combination:
  breeding with warn-only calls. Nobody hunts wolves any more, so they stay at their full number (6); with
  breeding, wolves never die out and the deer fall to about 6; and the wolves around town keep frightened people
  in (stage 2 fear), so the town goes hungry (13.9%). Without warn-only, people hunt the wolves out (breeding needs
  a partner within 4 tiles, so the last wolves never breed back), which is why deer survive when warn-only is off.
- The large differences between the rows of the registered table are mostly this cascade, not the switch named in
  the row; T1 and T3 are measured on top of it and are not reliable.
- T4(b) holds strongly: warn-only calls halve injuries. W2's diagnosis (calls mobilise more than they protect) is
  confirmed.

Decision (2026-12-17): prices, seasons, the board and the life cycle are on by default (together +0.6 pp town hunger).
Breeding and warn-only stay off: together they collapse the deer and starve the town; breeding alone wipes out
wolves. Animals need a better population model (wolves avoiding the town, prey-dependent breeding) before either
can be on.

---

# Predictions for the brain that learns delayed outcomes, and a bigger town (stage 6)

These predictions were written on 2026-12-17, after the hooks of 6.0 (`TownConfig.BrainTraces`, `BrainImagine`,
`MapScale`; `BrainPolicy.ImagineTerm` / `OnReward`; `Npc.Patience`) and before the mechanisms existed or ran. They are
kept unchanged; results are added below them. Defaults of stages 1–5 are on; the brain conditions set `Policy=Brain`.

## Model

- **Eligibility traces** (`BrainTraces`): a reward credits not only the last decision but also the few before it, less
  the longer ago they were (a decaying trace). How much the future counts (the discount) depends on the NPC's
  patience, a new trait drawn for everyone: impatient NPCs value what comes soon.
- **Imagination** (`BrainImagine`): after each reward, a trace "after this choice in this situation came this reward"
  (an Outcome trace) is laid down in the ordinary memory, where it competes for slots with everything else. Before a
  choice the NPC recalls, by attention, what followed similar choices in similar situations and adds that to the score.
  A small memory holds few outcomes, so imagination should help large brains more.
- **Bigger map** (`MapScale=2`): 256 × 160 tiles with a second district, the same 100 people.

## How big an effect has to be

D4 and S1 failed partly because the effect was smaller than the spread between seeds. From this stage on, the
threshold for "an effect" is the **minimum detectable effect (MDE)**: 3 × SD × √(2/10), where SD is the spread of the
measure between the development seeds 1–10 under the comparison condition, measured by `exp noise` (12 days) before
the registered run and without the new mechanisms. The MDE values are recorded with the results.

## Predictions (seeds 81–90, Minimal brain, 12 days)

Measured by `learn-check`. "Full brain" = `Policy=Brain BrainTraces=true BrainImagine=true`; "no learning" =
`Policy=Brain BrainLearning=false`; "gap" = % of ticks hungry of the 20 smallest memories minus the 20 largest.

| # | Prediction | Fails if |
|---|---|---|
| L1 | Full brain vs no learning: town hunger (% of ticks hungry) is lower by at least the MDE of town hunger (retest of B5) | difference < MDE |
| L2 | The gap under the full brain is at least 1.5 times the gap under Rules (retest of B2) | ratio < 1.5 |
| L3 | Full brain: the gap at `MapScale=2` is larger than at `MapScale=1` by at least the MDE of the gap | difference < MDE |
| L4 | Full brain: across NPCs (all seeds pooled), patience correlates with reward per decision, r > 0.2 | r ≤ 0.2 |
| L5 | Defaults with everything of stage 6 on (scale 1): headless ≤ 0.12 ms per tick; window ≥ 58 fps at 15 and 4000 min/s | either missed |

## Results

`exp learn-check`, seeds 81–90, 12 days, run on 2026-12-17 on a build of master c9c9d12 (after the 6.2 fixes and
6.6b). Means over the 10 seeds:

| Condition | Town hungry | Gap small − large | Reward per decision | Mean \|Q\| |
|---|---|---|---|---|
| Rules | 5.85% | 1.64 pp | – | – |
| Brain, no learning | 7.52% | 4.17 pp | – | – |
| Brain | 7.46% | 4.44 pp | −0.0057 | 0.103 |
| Brain + traces | 7.29% | 3.80 pp | −0.0117 | 0.124 |
| Full brain (traces + imagination) | 8.15% | 5.50 pp | −0.0153 | 0.131 |
| Full brain, `MapScale=2` | 8.94% | 5.81 pp | −0.0170 | 0.128 |

| # | Result | Verdict |
|---|---|---|
| L1 | No learning − full brain = −0.64 pp (the full brain is hungrier; needs ≥ +1.22) | **fails** |
| L2 | Gap full brain / gap Rules = 5.50 / 1.64 = 3.36 (needs ≥ 1.5) | **holds** |
| L3 | Gap at scale 2 − scale 1 = +0.31 pp (needs ≥ 4.63) | **fails** |
| L4 | r(patience, reward per decision) = −0.044 over 997 NPCs (needs > 0.2) | **fails** |
| L5 | Headless 0.035 ms per tick for the full brain (needs ≤ 0.12); window fps measured separately, see below | headless part holds |

Disclosures:
- Changed after the predictions were written and before this run, all on dev seeds 1–10: the review fixes of traces
  (credit once per decision, replacing traces) and of outcome recall; imagination's encoding gain cut from up to 3 to
  1 (it crowded out what small brains knew of the shops); the bigger map rebuilt as a compact town in more land (6.6b),
  because the first version starved the town (28–32% hungry). Each change is in ROADMAP with its dev numbers.
- Not blind: on dev seeds the brain with traces had already been hungrier than the brain without learning (8.20% vs
  7.82%), so the failure of L1 was expected before this run.
- The run shared the machine with three worker agents building code, so its ms per tick are rough (the "no learning"
  row read 0.119 ms on the second condition, the others 0.032–0.047). The fps part of L5 is measured on a quiet machine
  and added here when done.
- L5, window on a quiet machine (no agents), build of master c291462: 59.7 fps at 15 and at 4000 min/s with the defaults,
  59.9 and 59.7 with the full brain; also 59.7 at `MapScale=2` and with every stage 7-8 switch on. **L5 holds.**

What it shows (not preregistered):
- Learning still does not help (B5 again). Traces alone are 0.23 pp better than no learning, inside the noise (MDE
  1.22). Imagination makes it worse: +0.86 pp town hunger over traces alone, and it widens the gap (3.80 → 5.50 pp)
  because outcome traces compete with shop knowledge for the slots of small memories.
- Rewards per decision are negative under every learner: most decisions are followed by rising needs, and what
  relieves them (a meal at home) is credited to Home, not to the trip that bought the food. Shaping the reward with the
  pantry did not change that on dev seeds.
- The compact town on four times the land is barely harder to remember (gap +0.31 pp): what NPCs need to know (shops,
  work, home) is in the same 128x80 box. A larger town (more shops and houses), not more land, is what would test L3.
- Patience sets the discount of a choice's future value, but with values this small it does not change choices, so it
  cannot show in rewards.

---

# Predictions for family and generations (stage 7)

Written on 2026-12-17, after the lead hooks of 7.0 (`Sim/Hooks.cs`, `Sim/Family.Fields.cs`, switches in `TownConfig`) and
before any of the mechanisms existed or ran. Kept unchanged; results are added below.

## Model

Sex is only used for couples and births; no difference in behaviour or jobs is written in. NPCs who like each other
and spend time together become couples and move in together; couples of a woman and a man aged 20-45 have children;
a child's memory starts small and grows with age, the child follows a parent and does not work until 16, and parents
tell it what they know (trusted). A death leads to a funeral at a new cemetery the next day; those close to the dead
grieve and visit the grave. Home and money pass to the partner and children; a newcomer from outside takes a place
only without an heir. With `Evolution`, a child's memory size is its parents' mean with a small random change; with
`BrainCost`, a bigger memory makes its owner hungrier. Notable events (deaths, big hunts) become stories that are
retold and drift.

## Predictions (seeds 91-100, Minimal brain)

"Family town" = defaults plus all stage 7 switches on, `LifeYearDays=2` (a year of age every 2 days), 24 days, room for
200 people. Measured by `family-check`; F4 by `evolution`.

| # | Prediction | Fails if |
|---|---|---|
| F1 | Children born in the town know every food shop sooner after birth than newcomers do after moving in (median time) | children's median ≥ newcomers' median, or fewer than 5 of either in all runs together |
| F2 | In at least 7 of 10 runs a story is still known by someone alive after all who saw the event themselves have died | fewer than 7 runs (a run where no story outlived its witnesses counts as a failure) |
| F3 | Those close to the dead (partner, children, parents, housemates) feel worse after a death: mean valence over the first day after is at least 0.05 below their mean over the 2 days before, and over the second day still below it | either part missed (averaged over all deaths) |
| F4 | Evolution (seeds 141-150, 600 days, `Evolution` and `BrainCost` on): in a hard world (bread and produce × 0.8) the mean log2 memory size at the end is at least 0.3 higher than in an easy world (× 1.25) | difference < 0.3 |
| F5 | The family town keeps between 70 and 160 people alive at the end of every run | any run outside |
| F6 | Town hunger (% of ticks hungry) of the family town is within 2 pp of the same town with the stage 7 switches off | ≥ 2 pp |

## Results

`exp family-check` (seeds 91-100, 24 days) and `exp evolution` (seeds 141-150, 600 days), run on 2026-12-17 on a
build of master 7f475d3.

| # | Result | Verdict |
|---|---|---|
| F1 | Median hours to know every food shop: children born in town 18.0 (n = 39, 3 never), newcomers 15.0 (n = 211, 15 never) | **fails** |
| F2 | Runs with a story still known after all its witnesses died: 2 of 10 (needs ≥ 7) | **fails** |
| F3 | Mourners' valence, first day after a death minus the 2 days before: −0.128 (needs ≤ −0.05); second day −0.086 (needs < 0); 229 deaths | **holds** |
| F4 | Mean log2 memory size at day 600: hard 6.150 − easy 6.153 = −0.003 (needs ≥ 0.3) | **fails** |
| F5 | Living at the end: 95-103 in every run (needs 70-160) | **holds** |
| F6 | Town hunger, family town 11.36% vs base 7.61%: +3.75 pp (needs < 2) | **fails** |

Disclosures:
- Changed after the predictions were written and before these runs, on dev seeds: refilling the jobs of the dead who
  leave an heir (without it the hard world starved, 86% hungry by day 120); the review fixes (a parent who moves in with
  a partner takes the children, any adult in the home feeds a child, any couple may adopt); mourners set out 1.5 h
  before a funeral; the evolution run's room for people raised from 300 to 1200 (dead NPCs keep their places; no run
  hit the cap or left a job open).
- Not blind: on dev seeds 1-2, F6 (+4.8, +6.1 pp) and F4 (−0.03 at 40 days) had already failed, and F1 had failed once
  (54 h vs 14 h) and then come out even (14.5 vs 14.0 h) after the fixes.

What it shows (not preregistered):
- F6: on dev seeds the extra hunger came mostly from `BrainCost` (+2.0 pp alone, +3.6 pp with `Families`, pairs on
  seeds 1-3): bigger memories eat more, and the town has many of them. Hunger also varies more between runs (7.2-18.8%).
- F1: children learn the shops a little later than newcomers. A newcomer arrives as an adult and goes shopping at once;
  a child under 10 follows a parent and is fed at home, so it needs the shops later and learns them later. Being told by
  parents does not beat going there.
- F2: stories rarely outlive their witnesses within 24 days: witnesses are mostly the young housemates and friends of
  the dead, and few of them die in that time.
- F4: no selection on memory size in 600 days. Births are rare (about 4 per 30 days against about 30 deaths, most of
  them replaced by newcomers whose memory is drawn from the original range), and death does not depend on hunger, so
  neither world favours either size. A test of evolution needs a death or birth rate that depends on how well an NPC
  feeds itself.

---

# Predictions for property and economy (stage 8)

Written on 2026-12-17, after the lead hooks of 8.0 (`Sim/Hooks.cs`; `Option.Save`, `Option.Build`; `MemoKind.Promise`;
new jobs) and before any of the mechanisms existed or ran. Kept unchanged; results are added below.

## Model

A bank keeps savings with daily interest and lends with a due date; a default costs reputation and leaves a promise
trace. Plots can be bought; a house is built from wood and stone (cut by new woodcutters and quarriers) and builders'
hours; the owner moves in. Skills grow with practice and raise output. Tenants of an owned house pay rent; a daily tax
fills the town's treasury. Multi-day goals ("save 300", "build a house") live in the agenda; the brain can choose to
save or to build.

## Predictions (seeds 101-110, Minimal brain, 24 days)

"Economy town" = defaults plus all stage 8 switches on. Wealth = money + savings − debt (+ the price paid for owned plots
and houses). Measured by `economy-check`.

| # | Prediction | Fails if |
|---|---|---|
| E1 | The agenda holds at least one item on average over the run (retest of D1, where agendas were almost empty) | mean < 1 |
| E2 | Across NPCs (all runs pooled) patience correlates with wealth at the end, r > 0.2 | r ≤ 0.2 |
| E3 | Inequality grows: the Gini coefficient of wealth on day 24 is at least 0.05 above day 1 | growth < 0.05 |
| E4 | The bank changes inequality: Gini on day 24 with `Bank` on vs off differs by at least 0.03 (either direction) | \|difference\| < 0.03 |
| E5 | Houses get built: at least one finished in at least 8 of 10 runs | fewer than 8 runs |
| E6 | Town hunger of the economy town is within 2 pp of the same town with the stage 8 switches off | ≥ 2 pp |

## Results

`exp economy-check`, seeds 101-110, 24 days, run on 2026-12-17 on a build of master c291462.

| # | Result | Verdict |
|---|---|---|
| E1 | Mean agenda items per living adult 0.795 (needs ≥ 1) | **fails** |
| E2 | r(patience, wealth at the end) = −0.002 over 1000 adults (needs > 0.2) | **fails** |
| E3 | Gini of wealth rises from 0.28 (day 1) to 0.57 (day 24): +0.287 (needs ≥ 0.05) | **holds** |
| E4 | Gini with the bank minus without: +0.045 (needs \|d\| ≥ 0.03) | **holds** |
| E5 | Runs with a finished house: 2 of 10 (needs ≥ 8) | **fails** |
| E6 | Town hunger, economy town minus base: −1.42 pp (needs \|d\| < 2) | **holds** |

Disclosures:
- Changed after the predictions were written and before this run, on dev seeds: plots cheaper (10-30 coins instead of
  20-60), buyers who share a home and keep a food reserve, materials 10 coins; the review fixes of stage 8 (loans work
  without the bank, tax on money above the floor, money for plots and sites goes to the treasury, dead owners' sites
  dropped, no loans to children, defaulted debt stops growing); jobs of the dead refilled (stage 7).
- Not blind: the dev run of `economy-check` (seeds 1-2) had already shown E1, E2 and E5 failing.

What it shows (not preregistered):
- E5: with rent and taxes on, almost nobody saves enough for a plot (projects-dev without them: 1.3 houses per run). A
  house costs a plot, materials and a food reserve, about 40-60 coins, and rent and taxes take most of what is left
  after food.
- E2: patience sets how much is deposited, but deposits are small and everyone's money goes on food and rent, so it
  does not show in wealth after 24 days.
- E4: the bank widens inequality: the interest goes to those who already have savings.
- E6: the economy town is a little less hungry; the poor relief paid from taxes feeds those with nothing (seed 110:
  base 16.2%, economy town 7.7%).

---

# Predictions for crime and justice (stage 9)

Written on 2026-12-17, before the hooks of 9.0 and before any of the mechanisms existed or ran. Kept unchanged;
results are added below.

## Model

A hungry NPC with no money and no food may steal: from a pantry in a house nobody is in, from a shop while the seller
is busy, or from a pocket in a crowd. Whether it does depends on hunger, impatience, the risk it remembers (arrests it
has seen or heard of) and guilt, which is strong in conscientious NPCs. Harm, quarrels and (later) drink raise anger;
anger leads to fights (both hurt, as numbers only), grudges and revenge, which can spread to housemates. People nearby
may witness a crime; how clearly depends on their attention at that moment, and an unclear witness may name someone who
looks similar. Guards patrol where crimes were reported; a court (the leader judges) weighs testimonies by confidence
and trust and jails the convicted; a guard with low conscientiousness may take a bribe. The simulation knows who really
did it, so wrongful convictions can be counted. Dogs guard pantries and keep wolves from houses; without guards, a crowd
may punish a suspect. With `PoliceVisible=false` guards patrol unseen, so they deter only through what people remember
of arrests.

## Predictions (seeds 111-120, Minimal brain, 24 days)

"Crime town" = defaults plus `Theft Fights Witnesses Police Court Conscience TheoryOfMind` on (`Bribes`, `Vigilantes`,
`Dogs` off unless named). Measured by `crime-check`. MDEs from `exp noise` (rules, dev seeds): town hunger 0.52 pp,
injuries 5.3 a day.

| # | Prediction | Fails if |
|---|---|---|
| C1 | Across NPCs (all runs pooled), thefts per NPC correlate with impatience (1 − patience), r > 0.15, and with the share of time hungry, r > 0.15 | either r ≤ 0.15 |
| C2 | Deterrence (thefts without police minus thefts with police) with `PoliceVisible=false` is at most half of that with visible police; and visible police deter at all (deterrence > 0) | visible deterrence ≤ 0, or invisible > 0.5 × visible |
| C3 | Witnesses whose encoding clarity was < 0.3 name an innocent at least twice as often (per testimony) as witnesses with clarity ≥ 0.3; at least 20 testimonies in each group over all runs | ratio < 2, or fewer than 20 in a group |
| C4 | On day 24 the mean trust of others in NPCs who stole at least once is at least 0.05 lower than in NPCs who never stole (retest of S1) | difference < 0.05 |
| C5 | Town hunger of the crime town is within 2 pp of the same town with the stage 9 switches off | ≥ 2 pp |
| C6 | Feuds do not grow without end: the number of pairs with mutual affinity < −0.5 on day 24 is at most 1.5 times that on day 12 | more than 1.5 times |
| C7 | Dogs: crime town + `Dogs` has fewer injuries per day than the crime town, by at least the MDE of injuries (5.3 a day) | difference < 5.3 |

## Results

`exp crime-check`, seeds 111-120, 24 days, run on 2026-12-17 on a build of master 0ccc816.

| # | Result | Verdict |
|---|---|---|
| C1 | Over 1000 NPCs, thefts per NPC vs impatience r = 0.109, vs share of time hungry r = 0.550 (both need > 0.15) | **fails** |
| C2 | Thefts per run: crime town 26.1, without police 20.2, invisible police 22.9. Visible deterrence −5.9 (police do not deter; needs > 0) | **fails** |
| C3 | Naming an innocent: clarity < 0.3: 72 of 138 (52.2%), clarity ≥ 0.3: 81 of 262 (30.9%); ratio 1.69 (needs ≥ 2) | **fails** |
| C4 | Trust of others on day 24: in those who stole 0.477 (115), in the rest 0.501 (885); difference 0.024 (needs ≥ 0.05) | **fails** |
| C5 | Town hunger, crime town minus base: +0.15 pp (needs \|d\| < 2) | **holds** |
| C6 | Feud pairs (mutual affinity < −0.5): 0 on day 12, 0 on day 24 | **holds** (empty: there are almost no fights) |
| C7 | Injuries per day: crime town 20.38, with dogs 21.84; difference −1.46 (needs ≥ 5.3) | **fails** |

Disclosures:
- Changed on dev seeds after the predictions were written and before this run:
  - 9.2: anger retuned (a quarrel +40, threshold 50, half-life 12 h), because fights never happened. They still almost
    never happen: 0.00-0.02 a day.
  - 9.4: tested on dev seeds with injected incidents.
  - Lead fixes:
    - guards on shift patrolled hungry and unpaid and turned to theft; now a hungry guard eats first and patrolling
      is paid;
    - the stage 9 review fixes by a fresh Sonnet reviewer: a victim is a witness only if present, at its real
      distance; jail rations keep up with hunger; planting false accusations has its own random stream; no second
      arrest of someone already jailed; patrol pay only for time not already paid inside the guardhouse.
  - 9.3: a hearsay accusation takes effect when the teller's stated confidence is ≥ 0.5, because starting trust 0.5
    halves the stored value.
- Not blind: dev runs of `crime-check` (seeds 1-3) had shown C1, C2, C4 and C7 failing and C3 near the threshold.
- C6 holds only because there are no feuds at all.
- The injuries of C7 are animal injuries (`TownSim.Injuries`), the measure the MDE came from. Fights add few injuries.

What it shows (not preregistered):
- C1: theft is driven by need. A thief must be hungry, with an empty pantry and no money, and hunger decides who is in
  that state. Impatience enters the chance of stealing, but most thefts come from people who are desperate anyway.
- C2: police do not lower theft here; they raise it. `police-diag` (dev seeds 1-10): 19.0 thefts a run with police
  and 14.9 without. The extra thefts come from ordinary NPCs, not guards (0) or former prisoners (1.0). Three jobless
  adults become paid guards and buy food, so others find the shops emptier.
  - Without police, the court convicts more (4.4 a run against 1.1), because an arrest in the act closes the report
    and the court never tries it.
  - Invisible police deter as little as visible police: a thief rarely decides near a guard.
- C3: inattentive witnesses are wrong more often (52% against 31%), but not twice as often. This follows from the
  rule itself. A witness names the wrong person with probability 0.6 × (1 − clarity): about 0.5 below 0.3, and about
  0.3 at the typical clarity of the clear group (around 0.5). A ratio of 2 would need the clear witnesses to be close
  to perfectly attentive.
- C4: trust falls only in those who hear a named accusation. Most thefts go unseen (empty houses), so most thieves
  are never named.
- `crime-diag` (dev seeds 1-10): no bribes (guards are the most conscientious adults, by spec); no vigilante acts.

---

# Predictions for the organic town (stage 8b)

Written on 2026-12-17, before the hooks of O.0 and before any of the mechanisms existed or ran. Kept unchanged;
results are added below.

## Model

`Organic` replaces the grid map with a town grown from a centre: a plaza with the shops and the tavern, lanes that
curve out from it to the farms, the river crossing and the edges, and houses along the lanes, denser near the centre.
The town has the same buildings as the grid town (40 houses, 2 farms, 2 workshops, bakery, market, tavern and the
extras), so the two can be compared. `SlowGrass` makes a step onto grass or a field take two minutes (road, trail,
bridge and door: one), so roads matter. `RoadBuilding`: a trail that stays busy is paved into a road, which does not
grow back. `RoadDecay`: a road nobody walks on for days turns back into grass (the plaza and bridges excepted).
`Growth`: when the town needs room (no free plot, or every house full), a new plot or house appears along a road at the
edge of the built area, taken from a pool reserved at the start. Remembered routes (route memos) keep the tiles they
were learned on, so when roads change a remembered route can lead over grass.

## Predictions (seeds 151-160, Minimal brain, 24 days)

"Organic town" = defaults plus `Organic SlowGrass RoadBuilding RoadDecay Growth`. Measured by `organic-check`. MDE of
town hunger (rules): 0.52 pp. For trip time the check prints its own MDE, 3·SD·√(2/10), from the per-seed means of the
condition `Organic SlowGrass` on dev seeds 1-10, run before the registered seeds.

| # | Prediction | Fails if |
|---|---|---|
| O1 | Town hunger with `Organic` alone is within 2 pp of the grid town (both otherwise defaults) | ≥ 2 pp |
| O2 | With `Organic SlowGrass`, adding `RoadBuilding` lowers the mean minutes per trip on days 13-24 by at least 3% and by at least the trip-time MDE | less than 3%, or less than the MDE |
| O3 | In the organic town at least 10% of the starting road tiles outside the plaza have turned to grass by day 24, while town hunger is less than 1 pp above `Organic SlowGrass RoadBuilding` | under 10%, or hunger +1 pp or more |
| O4 | Stale routes: in the organic town, the share of steps taken on a remembered route that land on grass or field is at least 5 points higher on days 19-24 than on days 1-6 | less than 5 points |

## Results

`exp organic-check`, seeds 151-160, 24 days, run on 2026-12-17 on a build of master 79af3a7. Trip-time MDE from dev
seeds 1-10 (condition `Organic SlowGrass`): SD 5.09 min, MDE 6.83 min.

| # | Result | Verdict |
|---|---|---|
| O1 | Town hunger: grid 8.19%, organic 6.27%: −1.92 pp (needs \|d\| < 2) | **holds** |
| O2 | Minutes per trip, days 13-24: 50.65 without paving, 50.96 with: −0.6% (needs a drop ≥ 3% and ≥ 6.83 min) | **fails** |
| O3 | 532 of 3899 starting road tiles turned to grass (13.6%, needs ≥ 10%), but hunger +1.54 pp over the town without decay (needs < 1) | **fails** |
| O4 | Remembered-route steps on grass: 13.1% on days 1-6, 4.3% on days 19-24: −8.8 points (needs +5) | **fails** |

Disclosures:
- Changed after the predictions were written and before this run, on dev seeds:
  - the generator draws lanes in 8 directions with a turn penalty (O.1b), so they curve and run diagonally;
  - when an extra building finds no room, the organic town grows more lanes;
  - the review fixes: the slow minute is paid once per tile and also slows hunters, and road use is counted without `Trails`;
  - `Growth` builds workshops only with `NewJobs`.
- `Growth` placed no lot in any run: without `Construction` no plot is wanted, and no house was ever full (at most 2.6 residents per house). So the "organic town" was in effect `Organic SlowGrass RoadBuilding RoadDecay`.
- Not blind: the dev smoke run of `organic-check` (seeds 1-3, 6 days) had shown O2 at 0.0%, and `roads-dev` on the grid had shown no shorter trips with paving.

What it shows (not preregistered):
- O1: the organic town is a little less hungry than the grid: it is more compact (house to Bakery 46 steps against 55).
- O2: paving turns a trail into a road, but a trail already walks like a road, so it saves no time. Paving only keeps
  a busy trail from growing back, and a busy trail does not grow back anyway.
- O3: decay works as built (13.6% of the old roads gone), but costs 1.5 pp of hunger, mostly from one run (seed 158:
  22.7% against 11.9%).
- O4: the opposite of staleness. Early on, many remembered routes are learned across open grass; walking them wears
  the grass into trails, so the town adapts to the remembered routes instead of the routes going out of date.
- Slow grass is costly on the grid (+11.3 pp of hunger), much less in the compact organic town (+2.9 pp).

Decision: all stage 8b switches stay off in `TownConfig`, so every earlier result and hash keeps its meaning. The
window (`Town.exe` with no command) now starts with `Organic RoadBuilding RoadDecay` on, because the user wants the
town to look organic with roads that change; `Organic=false` brings back the grid.

---

# Predictions for faith, rituals and institutions (stage 10)

Written on 2026-12-17, before the hooks of 10.0 and before any of the mechanisms existed or ran. Kept unchanged;
results are added below.

## Model

A week has days; sleep can learn rules keyed by the day ("the market has goods on market day"). Once a week a
travelling merchant brings goods and news. On Sunday morning people go to church; mass is a gathering where people
talk, and the priest announces deaths, marriages, crimes and warnings, a source people trust highly. The parish book
records births, deaths and marriages and does not fade; it is read in church. Signposts at crossings put a place memo
into the memory of whoever passes. Sleep also forms categories ("shops have goods in the morning", "wolves are
dangerous", "house X steals"); recall falls back to a category when no specific memo is there. A category about a
household can turn into prejudice.

## Predictions (seeds 121-130, Minimal brain, 24 days)

"Institutions town" = defaults plus `Church Calendar MarketDay ParishBook Signposts Generalise`. Measured by
`institutions-check`. MDEs (rules, dev seeds): town hunger 0.52 pp; hunger gap (20 smallest minus 20 largest memories)
2.22 pp.

| # | Prediction | Fails if |
|---|---|---|
| R1 | The hunger gap between the 20 smallest and the 20 largest memories is at least 30% smaller in the institutions town than with its switches off, and the reduction is at least the gap MDE | less than 30%, or less than 2.22 pp |
| R2 | `Generalise` alone lowers the hunger of the 20 smallest memories more than that of the 20 largest: (drop of the smallest) minus (drop of the largest) ≥ the gap MDE | < 2.22 pp |
| R3 | With `Generalise` and the crime town of stage 9 (`Theft Witnesses Police Court`), on day 24 the mean trust of others in the housemates of a convicted NPC (never convicted themselves) is at least 0.05 lower than in everyone else | difference < 0.05, or no conviction in 5 or more runs |
| R4 | Among NPCs who attended mass, the share who know both food shops is at least 5 points higher on Monday than on the Saturday before (mean over the Sundays of all runs) | < 5 points |
| R5 | Town hunger of the institutions town is within 2 pp of the same town with the stage 10 switches off | ≥ 2 pp |

## Results

`exp institutions-check`, seeds 121-130, 24 days, run on 2026-12-17 on a build of master 0808fa5.

| # | Result | Verdict |
|---|---|---|
| R1 | Hunger gap: base 3.09 pp, institutions town 2.88 pp; reduction 0.21 pp = 7% (needs ≥ 30% and ≥ 2.22 pp) | **fails** |
| R2 | `Generalise` alone: the 20 smallest −0.07 pp, the 20 largest +0.37 pp; difference −0.44 pp (needs ≥ 2.22) | **fails** |
| R3 | Others' trust in housemates of the convicted is lower by 0.015 (6 runs with a conviction; 4 without) (needs ≥ 0.05) | **fails** |
| R4 | Mass attendees knowing both food shops: 80.2% before, 82.2% after; +2.0 points over 30 Sundays (needs ≥ 5) | **fails** |
| R5 | Town hunger, institutions town minus base: −0.29 pp (needs \|d\| < 2) | **holds** |

Disclosures:
- Changed on dev seeds after the predictions were written and before this run:
  - 10.2: people set out for mass at 8:30 instead of 9:15, and the announcements are at 10:45 instead of 10:30.
    Before, most people arrived after the announcements.
  - Lead wiring: the merchant's price and top-up (10.1); the priest reads the parish book at mass (10.3).
- The stage 10 review fixes (a fresh Sonnet reviewer):
  - workers may attend mass (before, the shift check kept almost everyone with a job away on Sunday), and the hungry
    eat first;
  - a mass is held and recorded at the first Plan call of anyone after 10:45, with its day, and only when there is a
    priest (before, a Sunday could go unrecorded and shift R4's pairing);
  - the priest announces only stock news from the last 3 hours;
  - the merchant stays until 18:00, so plans made for after work can find him;
  - the merchant's news is hearsay (one hop, half strength) and is not retold as seen;
  - prejudice cuts trust at most once per house for each observer, and never in its own household;
  - R1 requires a positive base gap.
- R3 runs on the crime town of stage 9, which had its own review fixes (see stage 9).
- `Calendar` alone does nothing. The sleep rules keyed by weekday were not built, so `Calendar` acts only with
  `MarketDay`, through plans for the market day.
- R4's snapshots are taken on Sunday at 0:00 ("Saturday") and on Monday at 12:00.
- Not blind: dev runs (seeds 1-3) had shown R1, R2 and R4 failing.

What it shows (not preregistered):
- Each switch alone: `Church` costs +2.2 pp of hunger and widens the gap by 1.8 pp. There is no day of rest, so the
  bakers and farmers who go to mass on Sunday morning bake and grow nothing then. Market day lowers hunger by 0.6 pp and
  signposts by 0.3 pp (gap −0.7 pp), which more than cancels the church in the institutions town.
- R2: category memos compete for slots like any memo, so small memories lose them. In generalise-dev small memories
  recalled categories less often than large ones (1.0 against 1.8 per NPC). Generalisation helps those who can keep
  it.
- R3: a household category needs Incident memos naming two of its residents, or two incidents of one. Few NPCs gather
  that many, so prejudice is rare and weak.
- R4: about 80% of attendees already know both shops before mass, so there is little left to learn.

---

# Predictions for health and the outside world (stage 11)

Written on 2026-12-17, before the hooks of 11.0 and before any of the mechanisms existed or ran. Kept unchanged;
results are added below.

## Model

An illness spreads through contact (people near each other): infected without symptoms, then sick, then recovered. A
doctor treats the sick. Beliefs about remedies, true and false, travel in talk and drift when retold. Drink in the
tavern lowers attention (so memories are weaker and witnesses less reliable), makes anger come easier and tires. Sleep
can replay frightening memories (an attack, a fight), so fear is higher in the morning. Strangers and merchants enter
from the map edge with news; trust in them is learned like any trust. Bandits raid and are fought off like a hunt.
Fires spread between houses and are fought with a bucket chain; a flood closes the bridge until it is repaired together.

## Predictions (seeds 131-140, Minimal brain, 24 days)

"Health town" = defaults plus `Contagion Doctor Remedies Alcohol Nightmares Strangers`. (`Bandits Fires Floods`
off unless named.) Measured by `health-check`. MDE of town hunger (rules): 0.52 pp.

| # | Prediction | Fails if |
|---|---|---|
| Z1 | Across NPCs (all runs pooled), being infected at least once correlates with extraversion, r > 0.15 | r ≤ 0.15 |
| Z2 | On day 24 the share holding a false remedy belief is at least 10 points higher among the 20 smallest memories than among the 20 largest (pooled) | < 10 points |
| Z3 | With the crime town of stage 9 added, witnesses who were drunk (intoxication > 0.3) when they saw the crime name an innocent at least 1.5 times as often as sober witnesses; at least 20 testimonies in each group | ratio < 1.5, or fewer than 20 in a group |
| Z4 | The morning after being hurt (by an animal or a fight), victims' fear at 7:00 is higher with `Nightmares` than without, by at least 5 points (pooled over victim-mornings) | < 5 points |
| Z5 | Trust in a stranger is higher at their third visit than at their first, by at least 0.05 (pooled) | < 0.05, or fewer than 20 strangers with three visits |
| Z6 | Town hunger of the health town is within 2 pp of the same town with the stage 11 switches off | ≥ 2 pp |

## Results

`exp health-check`, seeds 131-140, 24 days, run on 2026-12-17 on a build of master 40e9620. `PeopleCap = 110` in
every condition, because strangers need room in the people pool.

| # | Result | Verdict |
|---|---|---|
| Z1 | r(extraversion, ever infected) = −0.015 over 1000 NPCs (587 infected) (needs > 0.15) | **fails** |
| Z2 | False remedy belief on day 24: 20 smallest memories 0.0%, 20 largest 89.0%; −89 points (needs ≥ +10) | **fails** (the other way) |
| Z3 | Naming an innocent: drunk witnesses 1 of 10, sober 941 of 2373 (needs ≥ 1.5× and ≥ 20 in each group) | **fails** (10 drunk testimonies) |
| Z4 | Fear at 7:00 on victim-mornings: with nightmares 17.69, without 14.36; +3.33 (needs ≥ 5) | **fails** |
| Z5 | Trust in strangers at the third visit 0.500, at the first 0.500, over 60 strangers (needs +0.05) | **fails** |
| Z6 | Town hunger: health town 22.78%, base 8.16%; +14.62 pp (needs \|d\| < 2) | **fails** |

Disclosures:
- Changed on dev seeds after the predictions were written and before this run:
  - 11.1: the infection chance β was tuned to 0.00021 a tick, for a wave of 30-70% that ends within 24 days with a
    doctor.
  - Lead fix: a sick shopper re-chose its shop on every plan.
  - The stage 11 review fixes (a fresh Sonnet reviewer):
    - the doctor earns a wage;
    - the sick restock in the day before getting hungry, and food comes before the doctor;
    - a sleeping sick NPC stays home;
    - treatment needs the doctor in;
    - a newcomer does not inherit the previous occupant's illness, drink, anger or record;
    - a raid gives up after 10 hours;
    - the hungry eat before helping with fires, floods or raids;
    - separate random streams for remedies, raids, strangers' news and floods;
    - strangers are not housemates, get no relief and do not attend mass.

    On dev seeds these fixes took the sick from 53% to 20% of their time hungry.
- Not blind: dev runs of `health-check` (seeds 1-3) had shown every prediction failing.
- Z4 counts any injury in the 24 hours before 7:00. Without fights (off in the health town), that means animal
  injuries.

What it shows (not preregistered):
- Z6: the epidemic dominates. `Contagion` alone infects 70 of 100 and makes the town 28.8% hungry (base 8.2%); the
  doctor and the rest bring it to 22.8%. The sick stay home and the bakers and farmers among them do not work, so
  food runs short for everyone. The other switches alone each move hunger by less than 0.7 pp.
- Z2 turns the prediction around: forgetting protects. Small memories lose the false remedy beliefs (0%), large ones
  keep them (89%). False beliefs travel in talk, and only a memory with room keeps them.
- Z1: infection spreads through shared buildings and shops, which everyone visits, so being sociable adds nothing.
- Z3: drinking happens in the tavern in the evening and few crimes are seen by someone drunk: 10 testimonies in 10
  runs.
- Z5: trust in strangers hardly moves from its starting value (dev seeds: 0.500 to 0.501). The measure averages over the
  whole town, but only a few people hear a stranger's news. Trust changes only in `Verify`, and only when a listener
  later finds the same shop at about the same time of day within two days. So the few changes vanish in the mean. The
  measure and the mechanism fail, not the people.
- Health town + crime town: 2383 testimonies against 400 in the crime town of stage 9. Hunger drives theft.

---

# Predictions for the animals, again (stage 12.3)

Written on 2026-12-17, before the switches of 12.3 existed or ran. Kept unchanged; results are added below.

## Model

Stage 5 left `Breeding` and `WarnOnly` off. Together they let the wolves stay at full number near the town (nobody
hunts them, they breed back), the deer collapse and frightened people stay in, so the town starved (T4a, T6 failed).
Two new switches try to fix the population model, not the people:
- `PreyBreeding`: a wolf breeds only when deer are plentiful (at least its share of the starting deer is alive), and
  deer breed faster when they are few (food for them is plenty), so predators follow prey.
- `WolvesShy`: wolves keep out of the built area (around houses and roads) unless starving, and leave it when seen
  by several people. Fear of wolves then rarely keeps people in.

## Predictions (seeds 161-170, Minimal brain, 24 days)

"Animal town" = defaults plus `Breeding WarnOnly PreyBreeding WolvesShy`. Measured by `animals-check`. MDEs (rules,
dev seeds): town hunger 0.52 pp, injuries 5.3 a day.

| # | Prediction | Fails if |
|---|---|---|
| A1 | In the animal town every run ends with between half and twice the starting number of deer, and wolves are still alive at the end in at least 8 of 10 runs (retest of T4a) | any run outside 0.5-2x deer, or wolves extinct in 3 or more runs |
| A2 | Town hunger of the animal town is within 2 pp of the town with all four switches off (retest of T6) | ≥ 2 pp |
| A3 | In the animal town, `WarnOnly` still lowers animal injuries per day by at least 15% (animal town against the same with `WarnOnly` off) (retest of T4b) | reduction < 15% |
| A4 | `WolvesShy` is what protects the town: the animal town without `WolvesShy` is hungrier than the animal town by at least the hunger MDE (0.52 pp) | difference < 0.52 pp |

## Results

`exp animals-check`, seeds 161-170, 24 days, run on 2026-12-17 on a build of master 30ff41e.

| # | Result | Verdict |
|---|---|---|
| A1 | Deer at the end: 3 of 10 runs below half (0.40, 0.33, 0.07). Wolves alive in 7 of 10 runs (needs no run outside 0.5-2x and wolves in at least 8) | **fails** |
| A2 | Town hunger: animal town 12.18%, all four off 7.99%; +4.19 pp (needs \|d\| < 2) | **fails** |
| A3 | Animal injuries a day: animal town 6.55, the same with `WarnOnly` off 5.76; `WarnOnly` raises injuries by 13.7% (needs a 15% fall) | **fails** (the other way) |
| A4 | Town hunger without `WolvesShy` 11.75%, with it 12.18%; −0.43 pp (needs ≥ +0.52) | **fails** |

Disclosures:
- The worker tuned the constants on dev seeds 1-10 before this run:
  - a wolf starves after 8 days without a kill (the specification said 3; at 3 every wolf starved once the deer
    collapsed);
  - the deer boost factor is 4 (the specification said 2);
  - added beyond the specification: under `PreyBreeding`, wolves start no hunts while the living deer are below 0.6
    of the start.
- Not blind: on dev seeds the worker's tuning already showed wolves alive in only 5 of 10 runs, and some runs with
  deer outside the band.

What it shows (not preregistered; `exp pairs Breeding WarnOnly PreyBreeding WolvesShy`, dev seeds 1-10, 12 days):
- The hunger comes from `WarnOnly`, as in stage 5. `WarnOnly` alone costs +0.93 pp, and with `Breeding` +1.93 pp.
  `PreyBreeding` (+0.09) and `WolvesShy` (+0.14) change almost nothing, alone or paired. No pair cascades: the largest
  interaction is Breeding + WarnOnly, +0.88 pp.
- A3 turned around because the wolves now survive. Without calls to hunt them, wolves live in 7 of 10 runs, against 2
  of 10 when the town hunts them. Living wolves bite: `WarnOnly` saves the injuries of the hunts but adds those of the
  wolves.
- A1: three runs ended with few deer. The refuge (no wolf hunts below 0.6 of the start) does not stop the decline,
  because the town's own deer hunts go on.
- The population model is not what keeps the town indoors. A fix would have to change the people: who answers a
  warning, and how long fear lasts.

# Predictions for the big town (stage 13)

Written on 2026-12-17, before the big town existed (the switch `BigTown` and its generator hook only). Kept unchanged;
results are added below.

## Model

The user asked for a town and land four times as large, so that more is visible when the window shows a part of it at
a readable scale. Variant A: a 256 x 160 map filled by a town of three districts (an old town with the plaza, the
church and the cemetery; a district across the river; a village by the fields). Each district has its own bakery,
market and tavern. About 160 houses and 400 people, with jobs scaled to the people.

Stage 6.6 spread 100 people over four times the land, and the town went hungry (28-32%): long walks, failed trips. The
districts are meant to keep the walks short. A bigger town also holds more places to know, which might let memory
matter more (L3 was the same question for a larger map with the town kept small).

## Predictions (seeds 171-180, rules, Minimal brain, 24 days)

"Small town" = defaults + `Organic` (the window's town, 100 people). "Big town" = defaults + `BigTown`, `People=400`.
Measured by `big-town-check`. MDEs (rules, dev seeds, `exp noise`): town hunger 0.52 pp, gap small-large 2.22 pp.

| # | Prediction | Fails if |
|---|---|---|
| B1 | Town hunger of the big town is within 2 pp of the small town | ≥ 2 pp |
| B2 | Steps walked per NPC per day in the big town are at most 30% above the small town (the districts keep walks short) | > 30% |
| B3 | Memory matters more in the big town: the hunger gap between the 20% smallest and the 20% largest memories is larger than in the small town by at least the gap MDE (2.22 pp) | difference < 2.22 pp |
| B4 | Speed: the big town takes at most 0.3 ms per tick headless (defaults, one thread), and the window keeps at least 58 fps at 15 min/s | either is missed |

## Results (registered, seeds 171-180, 24 days, build a04d56b)

`exp big-town-check --seeds 171-180 --days 24`:

| # | Small town | Big town | Result |
|---|---|---|---|
| B1 | 6.37% hungry | 9.89% | **fails**: +3.51 pp (needs < 2) |
| B2 | 484 steps a day | 495 | **holds**: +2.5% (needs ≤ 30%) |
| B3 | gap 2.69 pp | 3.11 pp | **fails**: +0.42 pp (needs ≥ 2.22) |
| B4 | | 0.241 ms per tick (seed 171, one thread); window 59.9 fps at 15 min/s (measured by hand, big town, same build) | **holds** |

Per seed the big town ranges from 6.7% to 18.0% hungry (seed 173), against 4.9% to 10.7% in the small town.

**Disclosures.**
- The big town was developed on dev seeds 1-10 over 12 days, after the predictions were written. Three fixes before
  the registered run took the big town's hunger on dev seeds from 12.5% to 5.7% (small town 4.9%):
  - shop caps by district population;
  - farmers fill their own district's market;
  - strolls kept within 50 tiles.

  These were found by diagnosing the hunger, not by trying settings against B1. Nothing was changed after the
  registered run.
- B4's fps half was measured at 15 min/s as registered. At 4000 min/s the window gave 57.8-58.0 fps, after the sim's
  budget per frame was lowered to 10 ms.

**Diagnostics (not registered, dev seeds 1-10).**
- `big-town-dev --days 24` gives 9.14% against 5.97%: the excess grows in the second half of the run (5.68% against
  4.89% at 12 days). The dev runs were too short to show this.
- By memory fifth at 24 days, every fifth of the big town is hungrier: 11.6, 10.8, 6.1, 9.1 and 8.0%, against 7.0,
  7.3, 4.7, 6.5 and 4.4%. Failed trips grow with memory (0.31 to 0.99 a day against 0.26 to 0.49).
- So the big town costs everyone something, not mainly the small memories (B3).
- The likely causes, from `big-town-diag`:
  - six shops, so beliefs go stale about shops one does not visit;
  - far shops chosen on old good news;
  - shop knowledge that is not refreshed by visits.

  These are open questions for a later stage.
