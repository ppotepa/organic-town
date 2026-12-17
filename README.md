# Organic Town

![Sunday 10:00 in the big town: 82 people at mass in the church, the cemetery to its left](town/Render/screenshot-bigtown.png)

An NPC town simulation in C# where every inhabitant has a **memory of a limited size**. The people sleep, work, shop,
eat, gossip and go to church; with more switches on they also pair up and have children, borrow from a bank, steal,
fight, get sick and meet strangers. What each of them knows about the town (which shops exist, when they had bread,
who can be trusted) lives in that memory, and small memories forget.

The town is **organic**: roads are paved where people walk and fade back to grass where nobody does, the original
town grows from a centre along its roads, and the default map is a town of 400 people in three districts (an old town
with a plaza, church and cemetery; a district across the river; a village by the fields).

The point of the project is a question: **when does a bigger memory make a better life?** Every mechanism has a
switch, every switch has a predicted effect written down before the test, and the results, failures included, are in
[`town/PREDICTIONS.md`](town/PREDICTIONS.md).

## Where it is going

The target project for this work is **UnKnow**. The NPC brains, their memory and the town's mechanisms are built
and tested here, so that they can be used there.

## What is here

| Folder | What it is |
|---|---|
| [`town/`](town/) | The town: simulation (`Sim/`), live Raylib window (`Render/`), experiments (`Sim/Experiments/`). Start with [`town/README.md`](town/README.md). |
| [`humanlike/`](humanlike/) | The brain the town's memory comes from: attention computed by chemistry (binding equilibria instead of softmax) and learning by relaxation. `humanlike/world/` is its first small world. |
| [`neurons/`](neurons/) | A small, readable transformer with its own autograd (`Tensor.cs`), used by `humanlike/` unchanged. |

## Run

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download). The window uses [Raylib-cs](https://github.com/ChrisDill/Raylib-cs)
(restored from NuGet).

```
cd town
dotnet run -c Release                        # the window: the big town, 400 people
dotnet run -c Release -- BigTown=false       # the original organic town of 100
dotnet run -c Release -- headless 20         # 20 days without a window
dotnet run -c Release -- exp                 # list the experiments
dotnet run -c Release -- hash 3 1            # state digest after 3 days on seed 1 (determinism check)
```

In the window: click a person to follow their memory, goals and decisions; G jumps to the plaza, E to the cemetery,
I to the church, T to a tavern; H shows all keys.

```
cd humanlike
dotnet run -c Release                        # the brain experiments (about 30 s)
```

## How it is built

- **Deterministic:** a seed and a set of switches give the same town every time (`hash` checks it).
- **Switches:** every mechanism (families, bank, theft, police, church, contagion, strangers, the big town, ...) is
  a field of `TownConfig`, settable from the command line as `Name=value`.
- **Predictions first:** each stage writes its predictions before the test, runs it on seeds reserved for it, and
  keeps the result whatever it is. The work plan and its history are in [`town/ROADMAP.md`](town/ROADMAP.md).
