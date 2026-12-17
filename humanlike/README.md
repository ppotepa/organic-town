# HumanLike brain prototype

A brain without neurons: **attention computed by chemistry** and **learning by relaxing**.
The arithmetic version is the small transformer in [`../neurons/`](../neurons/); this project reuses it
unchanged and swaps out only the physics.

```
dotnet run -c Release            # all experiments (about 30 s), full log in results.txt
dotnet run -c Release -- chem    # A-C: binding = softmax, kinetics, molecular noise
dotnet run -c Release -- gpt     # D: trained transformer with chemical attention
dotnet run -c Release -- relax   # F: equilibrium propagation learns XOR
dotnet run -c Release -- budget  # E: physical budget
dotnet run -c Release -- check   # automatic checks against the textbook math
```

## The idea in three lines

1. **Attention = competitive binding.** The query is a ligand, each key is a receptor, and the binding
   energy is −kT·(q·k/√d). At equilibrium the occupancy is the Boltzmann distribution, which is softmax.
2. **Memory = an energy landscape, recall = relaxation.** One attention step is one retrieval step of a
   modern Hopfield network (Ramsauer et al. 2020).
3. **Learning = relax twice and compare.** Equilibrium propagation (Scellier & Bengio 2017) with
   symmetric nudging: each connection updates itself from its two endpoints only. No error wiring,
   no backward pass.

## Files

| File | What |
|---|---|
| `Chemistry.cs` | Analytic equilibrium of competitive binding; Gillespie kinetics of individual molecules; equilibrium sampling with N molecules |
| `ChemistryDemo.cs` | Experiments A-D, plus the hook that puts chemical attention into the `neurons/` transformer |
| `EqProp.cs` | Energy-based layered network, relaxation dynamics, equilibrium propagation, gradient check |
| `Budget.cs` | Landauer limit, diffusion times, element count, binding speeds, energy per decision |
| `Checks.cs` | Four checks (all pass) |
| `results.txt` | Full output of `dotnet run -c Release` (seeded, reproducible) |

## Results

**A. Binding at equilibrium is exactly softmax.** Among bound ligands the distribution equals softmax
for any receptor excess c (max difference 5.6e-16 over 1000 random rows). The free ligands act as an
extra "sink" key; c = 1 gives e^s/(1 + Σe^s), the "softmax plus one".

**B. Kinetics: the chemistry pays for confidence in time.** Starting from all-free ligands, the time to
reach the softmax (total variation < 0.02) is **proportional to c**, and within 0.4-2.2× of the
residence time of the strongest binder, c·e^{s_max}. Lowering c makes the brain faster (c = 1 is 100×
faster than c = 100) at the price of a stronger attention sink.

**C. Molecular noise falls as 1/√N** (TV·√N ≈ 0.5 from N = 10 to 100 000).

**D. A trained transformer keeps working with chemical attention.**

| attention | accuracy (200 unseen sequences) |
|---|---|
| arithmetic softmax | 100% |
| exact chemical equilibrium, c = 1000 | 100% |
| exact equilibrium, c = 1 (strong sink) | 100% |
| 1 molecule per attention row | 79% |
| 2 molecules | 97% |
| **3 molecules** | **100%** |
| temperature τ = 2 (exact) | 100% |
| τ = 3 | 82% |
| τ = 5 | 11% |

The scores the model uses reach |s| = 10, so binding energies up to 10 kT, well inside what real
molecules do (antibodies reach about 25 kT). Three molecules per decision are enough for this task, and
the fast regime c = 1 costs no accuracy.

**F. Learning by relaxing works.** A 2-12-1 energy network trained with equilibrium propagation
solves XOR in 80 epochs (38 of 40 seeds). The relaxation settles in about 46 steps. The gradient check
gives a cosine of 1.000000 with the true gradient (max relative error 9e-8).

**E. Budget.** A 0.12 L brain of 100 nm elements holds 6·10¹⁶ of them. Running them all at 1 MHz would
need 0.028× the Landauer limit per operation, which is impossible. On 5 W the humanlike can afford
1.7·10²¹ irreversible ops/s at the Landauer limit (2.8% of elements active) or 5.6·10¹⁹ at 30× the
limit (0.09% active). Either way that is 10⁴-10⁶× human synaptic throughput, but the brain must be
sparse or mostly reversible. Binding is fast only with tethered, high effective concentrations: at
10 mM one attention decision takes about 32 µs (c = 1), versus 190 ms by free diffusion in a
nanoscale box.

## Assumptions (in `Budget.cs`)

Human: 20 W, 1.2 L, 10¹⁵ synaptic events/s (upper estimate). HumanLike: 0.12 L, 5 W, 100 nm elements,
half the volume filled, 1 MHz. Ion diffusion D = 10⁻⁹ m²/s. Diffusion-limited binding 10⁸ /M/s.
Reading and resetting one ligand costs 10 kT. These are orders of magnitude, not measurements.

## Limits

- The chemistry is simulated as ideal, independent molecules with equal on-rates. Real receptors
  saturate, crowd and interfere.
- Chemical attention is inference-only here: the transformer was trained with backprop, then its
  softmax was replaced. Training through noisy chemistry is the next step.
- Equilibrium propagation is shown on XOR only.
