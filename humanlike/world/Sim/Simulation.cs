namespace HumanLikeWorld.Sim;

public sealed class Config
{
    public int Width = 96, Height = 64;
    public int HumanLikeCount = 100;
    public int BushCount = 300;
    public int Species = 8;               // half of them nutritious, half poisonous, reshuffled each season
    public int SeasonLength = 3000;       // ticks
    public int RegrowTicks = 400;
    public int Vision = 4;                // cells (Chebyshev radius)
    public double StartEnergy = 60, MaxEnergy = 120;
    public double FoodEnergy = 22, PoisonEnergy = -18;
    public double BaseMetabolism = 0.035;       // energy per tick, every humanlike
    public double CostPerSlot = 0.000005;       // energy per tick per memory slot (brain tissue upkeep)
    public double CostPerMolecule = 0.00015;    // energy per molecule per recall
    public int MinSlots = 4, MaxSlots = 4096;
    public double MemoryDecayTicks = 4000;
    public double TasteBeta = 4;                // binding energy (kT) of a matching taste trace
    public double PlaceBeta = 3, PlaceDistanceKt = 0.08; // place recall: kT for "good & ripe", kT per cell of distance
    public int Seed = 1;
    public int ThinkThreads = 8;                // ≤ 80% of 16 logical CPUs
}

public sealed class Bush
{
    public int X, Y, Species;
    public int RipeAt;                    // ripe when tick ≥ RipeAt
    public bool IsRipe(int tick) => tick >= RipeAt;
}

public enum HumanLikeAction : byte { Wander, Approach, Recall, GoToMemory, Eat, Skip }

public sealed class HumanLikeStats
{
    public long TicksAlive, Deaths, Food, Poison, Unknown, Skipped, Recalls;
    public double EnergyGained, BrainEnergy;
    public long LifeTicks;                // current life
    public long LongestLife;
}

public sealed class HumanLike
{
    public readonly int Id;
    public readonly Brain Brain;
    public readonly Random Rng;
    public readonly HumanLikeStats Stats = new();
    public int X, Y, PrevX, PrevY;
    public double Energy;
    public HumanLikeAction Action;
    public int TargetX = -1, TargetY = -1;   // goal from perception or memory
    public bool TargetFromMemory;
    public int DirX = 1, DirY = 0;           // wandering heading
    internal int WantEat = -1;               // bush index the humanlike decided to eat this tick
    internal int NextX, NextY;

    public HumanLike(int id, Brain brain, int seed) { Id = id; Brain = brain; Rng = new Random(seed); }
}

/// <summary>
/// A small 2D world: bushes of several species, humanlikes with chemical memories of different sizes.
/// Each tick: every humanlike perceives and thinks in parallel (read-only world, own brain, own RNG),
/// then moves and eats in index order. Deterministic for a given seed.
/// </summary>
public sealed class Simulation
{
    public readonly Config Cfg;
    public readonly List<Bush> Bushes = new();
    public readonly List<HumanLike> HumanLikes = new();
    public readonly double[] SpeciesValue;    // +1 nutritious, −1 poisonous (current season)
    public int Tick { get; private set; }
    public int Season => Tick / Cfg.SeasonLength;
    readonly Random _rng;
    readonly int[] _bushAt;                   // cell -> bush index, −1 if none
    readonly ParallelOptions _par;

    public Simulation(Config cfg)
    {
        Cfg = cfg;
        _rng = new Random(cfg.Seed);
        _par = new ParallelOptions { MaxDegreeOfParallelism = cfg.ThinkThreads };
        _bushAt = Enumerable.Repeat(-1, cfg.Width * cfg.Height).ToArray();
        SpeciesValue = new double[cfg.Species];
        Reshuffle();

        // Bushes grow in a few clusters (groves), so remembering places pays off.
        int groves = 14;
        var centers = Enumerable.Range(0, groves).Select(_ => (x: _rng.Next(6, cfg.Width - 6), y: _rng.Next(6, cfg.Height - 6))).ToArray();
        while (Bushes.Count < cfg.BushCount)
        {
            var c = centers[_rng.Next(groves)];
            int x = Math.Clamp(c.x + (int)Math.Round(Gauss() * 3), 0, cfg.Width - 1);
            int y = Math.Clamp(c.y + (int)Math.Round(Gauss() * 3), 0, cfg.Height - 1);
            if (_bushAt[y * cfg.Width + x] >= 0) continue;
            _bushAt[y * cfg.Width + x] = Bushes.Count;
            Bushes.Add(new Bush { X = x, Y = y, Species = _rng.Next(cfg.Species), RipeAt = _rng.Next(cfg.RegrowTicks) });
        }

        // Brain sizes: log-spaced from MinSlots to MaxSlots; molecules per recall ≈ √slots.
        for (int i = 0; i < cfg.HumanLikeCount; i++)
        {
            double f = cfg.HumanLikeCount == 1 ? 0 : (double)i / (cfg.HumanLikeCount - 1);
            int slots = (int)Math.Round(cfg.MinSlots * Math.Pow((double)cfg.MaxSlots / cfg.MinSlots, f));
            int molecules = Math.Max(1, (int)Math.Round(Math.Sqrt(slots)));
            var a = new HumanLike(i, new Brain(slots, molecules, cfg.Species, cfg.MemoryDecayTicks), cfg.Seed * 1000 + i);
            Respawn(a);
            HumanLikes.Add(a);
        }
    }

    double Gauss() => Math.Sqrt(-2 * Math.Log(1 - _rng.NextDouble())) * Math.Cos(2 * Math.PI * _rng.NextDouble());

    void Reshuffle()
    {
        var order = Enumerable.Range(0, Cfg.Species).OrderBy(_ => _rng.Next()).ToArray();
        for (int k = 0; k < Cfg.Species; k++) SpeciesValue[order[k]] = k < Cfg.Species / 2 ? 1 : -1;
    }

    void Respawn(HumanLike a)
    {
        a.X = a.PrevX = _rng.Next(Cfg.Width); a.Y = a.PrevY = _rng.Next(Cfg.Height);
        a.Energy = Cfg.StartEnergy; a.Brain.Clear();
        a.TargetX = a.TargetY = -1; a.Stats.LifeTicks = 0;
    }

    public Bush? BushAt(int x, int y) => (uint)x < Cfg.Width && (uint)y < Cfg.Height && _bushAt[y * Cfg.Width + x] is int b and >= 0 ? Bushes[b] : null;

    public void Step()
    {
        Tick++;
        if (Tick % Cfg.SeasonLength == 0) Reshuffle();
        Parallel.For(0, HumanLikes.Count, _par, i => Think(HumanLikes[i]));
        foreach (var a in HumanLikes) Act(a);
    }

    void Think(HumanLike a)
    {
        var b = a.Brain; int now = Tick;
        a.WantEat = -1;
        double brainCost = b.Capacity * Cfg.CostPerSlot;
        long recalls0 = b.Recalls;
        // Taste beliefs are recalled at most once per species per tick (one molecule batch each).
        Span<double> belief = stackalloc double[Cfg.Species];
        Span<sbyte> asked = stackalloc sbyte[Cfg.Species]; // 0 = not asked, 1 = known, −1 = unknown
        (double, bool) Believe(int s, Span<double> bel, Span<sbyte> ask)
        {
            if (ask[s] == 0) { var (v, k) = b.Taste(s, Cfg.TasteBeta, now, a.Rng); bel[s] = v; ask[s] = (sbyte)(k ? 1 : -1); }
            return (bel[s], ask[s] > 0);
        }

        // 1. Perceive: remember every bush in sight (where it is, which species, ripe or not).
        int bestDist = int.MaxValue, bestX = -1, bestY = -1;
        for (int dy = -Cfg.Vision; dy <= Cfg.Vision; dy++)
            for (int dx = -Cfg.Vision; dx <= Cfg.Vision; dx++)
            {
                var bush = BushAt(a.X + dx, a.Y + dy);
                if (bush is null) continue;
                bool ripe = bush.IsRipe(now);
                b.Store(new Trace { Kind = TraceKind.Place, Species = bush.Species, X = bush.X, Y = bush.Y, Value = ripe ? 1 : 0 }, now);
                if (!ripe) continue;
                int d = Math.Max(Math.Abs(dx), Math.Abs(dy));
                if (d >= bestDist) continue;
                var (bel, known) = Believe(bush.Species, belief, asked);
                bool appealing = known ? bel > 0 : a.Energy < 0.6 * Cfg.MaxEnergy; // unknown: try it when hungry
                if (appealing) { bestDist = d; bestX = bush.X; bestY = bush.Y; }
            }

        // 2. Standing on a ripe bush: eat if it is (believed) good.
        var here = BushAt(a.X, a.Y);
        if (here is not null && here.IsRipe(now) && here.X == bestX && here.Y == bestY)
        {
            a.WantEat = _bushAt[a.Y * Cfg.Width + a.X];
            a.Action = HumanLikeAction.Eat;
            a.NextX = a.X; a.NextY = a.Y;
        }
        else if (bestX >= 0)
        {
            a.TargetX = bestX; a.TargetY = bestY; a.TargetFromMemory = false;
            a.Action = HumanLikeAction.Approach;
        }
        else
        {
            bool arrived = a.TargetX == a.X && a.TargetY == a.Y;
            if (a.TargetX < 0 || arrived || !a.TargetFromMemory)
            {
                // 3. Nothing good in sight: ask memory where good ripe food probably is.
                a.TargetX = -1;
                var beliefs = new double[Cfg.Species];
                for (int s = 0; s < Cfg.Species; s++) beliefs[s] = Believe(s, belief, asked).Item1;
                var rec = b.Recall(TraceKind.Place, i =>
                {
                    ref var t = ref b.Slots[i];
                    if (Math.Max(Math.Abs(t.X - a.X), Math.Abs(t.Y - a.Y)) <= Cfg.Vision) return double.NegativeInfinity; // already in sight
                    // ripe when seen, or eaten long enough ago to have regrown
                    double ripeLikely = t.Value > 0 || now - t.Time > Cfg.RegrowTicks ? 1 : 0;
                    double dist = Math.Max(Math.Abs(t.X - a.X), Math.Abs(t.Y - a.Y));
                    return Cfg.PlaceBeta * beliefs[t.Species] * ripeLikely - Cfg.PlaceDistanceKt * dist;
                }, now, a.Rng);
                int best = -1, bestCount = 0;
                foreach (var (slot, count) in rec.Bound) if (count > bestCount) { best = slot; bestCount = count; }
                rec.Chosen = best;
                if (best >= 0) { a.TargetX = b.Slots[best].X; a.TargetY = b.Slots[best].Y; a.TargetFromMemory = true; a.Action = HumanLikeAction.Recall; }
                else a.Action = HumanLikeAction.Wander;
            }
            else a.Action = HumanLikeAction.GoToMemory;
        }

        // Plan the move (one cell, 8 directions).
        if (a.Action != HumanLikeAction.Eat)
        {
            int mx, my;
            if (a.TargetX >= 0) { mx = Math.Sign(a.TargetX - a.X); my = Math.Sign(a.TargetY - a.Y); }
            else
            {
                if (a.Rng.NextDouble() < 0.1) { a.DirX = a.Rng.Next(-1, 2); a.DirY = a.Rng.Next(-1, 2); }
                if (a.DirX == 0 && a.DirY == 0) a.DirX = 1;
                mx = a.DirX; my = a.DirY;
            }
            a.NextX = Math.Clamp(a.X + mx, 0, Cfg.Width - 1);
            a.NextY = Math.Clamp(a.Y + my, 0, Cfg.Height - 1);
            if (a.TargetX < 0 && (a.NextX == a.X && a.NextY == a.Y)) { a.DirX = -a.DirX; a.DirY = -a.DirY; }
        }

        long recalls = b.Recalls - recalls0;
        brainCost += recalls * b.Molecules * Cfg.CostPerMolecule;
        a.Stats.Recalls += recalls;
        a.Stats.BrainEnergy += brainCost;
        a.Energy -= brainCost;
    }

    void Act(HumanLike a)
    {
        int now = Tick;
        a.PrevX = a.X; a.PrevY = a.Y;
        a.Energy -= Cfg.BaseMetabolism;
        if (a.WantEat >= 0)
        {
            var bush = Bushes[a.WantEat];
            if (bush.IsRipe(now)) // another humanlike may have eaten it first this tick
            {
                double v = SpeciesValue[bush.Species];
                double gain = v > 0 ? Cfg.FoodEnergy : Cfg.PoisonEnergy;
                if (!a.Brain.HasTaste(bush.Species)) a.Stats.Unknown++;
                a.Energy = Math.Min(Cfg.MaxEnergy, a.Energy + gain);
                if (v > 0) { a.Stats.Food++; a.Stats.EnergyGained += gain; } else a.Stats.Poison++;
                bush.RipeAt = now + Cfg.RegrowTicks;
                a.Brain.Store(new Trace { Kind = TraceKind.Taste, Species = bush.Species, Value = (float)v }, now);
                a.Brain.Store(new Trace { Kind = TraceKind.Place, Species = bush.Species, X = bush.X, Y = bush.Y, Value = 0 }, now);
            }
            a.TargetX = -1;
        }
        else { a.X = a.NextX; a.Y = a.NextY; }

        a.Stats.TicksAlive++; a.Stats.LifeTicks++;
        a.Stats.LongestLife = Math.Max(a.Stats.LongestLife, a.Stats.LifeTicks);
        if (a.Energy <= 0) { a.Stats.Deaths++; Respawn(a); }
    }
}
