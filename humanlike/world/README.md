# HumanLike world: 100 humanlikes, 100 brain sizes

A small 2D world where 100 humanlikes forage. Each one has a **chemical memory** (the brain from `humanlike/`)
of a different size, log-spaced from 4 to 4 096 memory slots. The game is there to show how they use it
and whether a bigger brain pays off.

```
dotnet run -c Release                    # live window (Raylib), 60 fps
dotnet run -c Release -- headless 30000  # no window: statistics by brain size
dotnet run -c Release -- sweep           # does the best brain size scale with the world? (about 30 s)
```

Controls: see [Window](#window).

## The world

- A 96×64 grid with 300 bushes of 8 species, growing in 14 groves. An eaten bush regrows after 400 ticks.
- Half of the species are nutritious (+22 energy), half poisonous (−18). **Each season (3 000 ticks)
  the roles are reshuffled**, and the humanlikes are not told.
- A humanlike sees 4 cells around itself, moves one cell per tick, and pays 0.035 energy per tick to live.
  At 0 energy it dies and comes back somewhere else **with an empty memory** (the death is counted).

## The brain

Memory is a set of traces (receptor patches). A **taste trace** stores how a species tasted (+1/−1). A
**place trace** stores where a bush is and whether it was ripe.

A **recall** releases N query molecules (N ≈ √slots). Each molecule binds trace j with weight
strength_j·e^{score_j} or stays free (weight 1, the attention sink). That is the softmax from
`humanlike/Chemistry.cs`, read out with N molecules.

- **"Is this species good?"** A matching taste trace binds with 4 kT. The answer is what the molecules
  bound to that species report. A faded trace binds fewer molecules, so the humanlike becomes unsure and
  tastes again.
- **"Where is food?"** (when nothing good is in sight) The score is 3 kT × the belief about the species
  × "probably ripe" − 0.08 kT per cell of distance. The trace with the most molecules becomes the goal.
- **Writing:** everything in sight is stored or refreshed. A full memory overwrites its weakest trace.
  Strength fades with a time constant of 4 000 ticks and grows with use.
- **Cost:** 5·10⁻⁶ energy per slot per tick (brain tissue) plus 1.5·10⁻⁴ per molecule per recall.
  The largest brain spends about half its energy on itself.

## Results

### 1. Too small and too large both kill (300 bushes, seed 1, 30 000 ticks)

| slots | deaths / 10k ticks | food / 1k | poison / 1k | tasted unknown / 1k | brain's share of energy |
|---|---|---|---|---|---|
| 4–8 | 12.8 | 3.24 | 6.69 | 9.61 | 3% |
| 16–30 | 6.5 | 3.22 | 3.51 | 4.92 | 4% |
| **66–124** | **2.0** | 3.74 | 1.17 | 1.43 | 9% |
| 267–501 | 2.6 | 3.37 | 1.31 | 1.53 | 18% |
| 2181–4096 | 6.5 | 4.43 | 2.51 | 3.13 | 49% |

Small brains cannot keep their taste beliefs, so they keep trying unknown species and eat about 6×
more poison. Large brains find more food but pay half their energy for their brain; hungry humanlikes try
unknown species, so they also eat more poison than mid-sized ones.

**Control: free brains** (both costs set to 0, same seed). Poison for the largest group drops from 2.51
to 0.89 per 1k ticks and deaths from 6.5 to 1.5. Above about 130 slots the curve is flat (1.2–1.7).
So the penalty for large brains comes from their cost alone, and beyond about 130 slots extra memory
buys nothing in this world: even a 4 096-slot humanlike holds only about 120 traces, the bushes of its
home range.

### 2. The best brain size grows with the world (`sweep`, deaths per 10k ticks)

Food per tick is the same in every world; only the number of bushes to remember changes.

| world | best brain size (3 seeds) | 33–61 slots | 133–249 slots |
|---|---|---|---|
| 150 bushes | 33–124 | 1.5–2.0 | 2.0–2.3 |
| 300 bushes | 66–249 | 2.6–3.8 | 1.5–2.6 |
| 600 bushes | 133–501 | 4.4–8.3 | 1.6–2.0 |

So the answer to "should the brain scale?" is yes, but with what the world holds, not on its own. Full
output: `sweep-results.txt`.

### 3. 60 fps

A tick takes about 0.1 ms for all 100 humanlikes (8 thinking threads, at most 80% of 16 CPUs), so at 60 fps
up to about 150 ticks fit in one frame. One recall costs about 15 ns per memory slot (measured: 16 µs at
1 024 slots, 60 µs at 4 096). The brains could grow to about 4 000 slots per humanlike on one thread, or
tens of thousands with threads, before the frame budget runs out.

## Window

![humanlike 70 recalling a place](Render/screenshot.png)

On the map: bushes are small squares in their species colour, dim while regrowing. HumanLikes are circles,
larger and yellower for larger brains. For the selected humanlike:
- its place memories are rings (ripe when seen) or hollow circles (eaten);
- its field of view is a frame;
- each recall shows as **lines from the humanlike to the traces its molecules bound to**, thicker for more
  molecules, with the chosen goal in gold.

The side panel shows energy, what the humanlike is doing, its memory fill, its taste beliefs next to the
true values this season (stale beliefs are visible right after a season change), a histogram of the last
recall, and two charts of all 100 humanlikes against brain size (food eaten and deaths).

| Key | Action |
|---|---|
| Space | pause |
| Up / + and Down / − | speed: 1, 5, 15, 60, 240, 1000, 4000 ticks/s |
| Tab / N, P | next / previous humanlike |
| left click | select the nearest humanlike |
| G | show / hide the charts |
| R | new world |
| H | help |

Measured on an RTX 3070 Ti and 16 CPUs: 59.8 fps at 15 ticks/s, and 59.7 fps at the top speed (about
3 780 ticks/s, 63 ticks per frame under an 11 ms simulation budget per frame).
Test switches: `HUMANLIKE_AUTOCLOSE_SECONDS`, `HUMANLIKE_SPEED_INDEX` (0-6), `HUMANLIKE_SCREENSHOT=1`.

## Limits

- Ten humanlikes per brain-size group and three seeds: the trend is consistent, but the exact minimum moves
  by one group between seeds.
- The brain's policy (what to store, when to taste) is fixed by hand; only the memory size differs.
  Evolution, with brain size inherited and mutated, is the natural next experiment.
- Costs are chosen so that the trade-off is visible. Different prices move the optimum.
