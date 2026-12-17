namespace Town.Sim;

/// Stage 12.3: the predator-follows-prey rules (PreyBreeding) and the shy wolves (WolvesShy). Both are off by default.
public sealed partial class TownSim
{
    /// A wolf that has not killed for this long dies of hunger (8 days: 3 starved the wolves in all runs, tuned on dev seeds).
    internal const int WolfStarveTicks = 8 * TownClock.TicksPerDay;
    /// Deer breed faster when few: chance x (1 + DeerBoost x (1 - alive / start)).
    internal const double DeerBoost = 4;
    /// A wolf that has fed within this long is "not starving" and stays out of the built area (2 days).
    internal const int WolfFedTicks = 2 * TownClock.TicksPerDay;
    /// A shy wolf keeps this far (tiles) from any house door.
    internal const int ShyRadius = 6;
    /// A shy wolf runs from this many people outdoors within its vision.
    internal const int ShyPeople = 3;
    internal const int ShyVision = 10;

    /// A wolf may breed only when the living deer number at least (wolves + 1) x (starting deer / starting wolves).
    bool WolfMayBreed(int deerAlive, int wolvesAlive)
    {
        double deerPerWolf = (double)(Cfg.DeerHerds * Cfg.DeerPerHerd) / Math.Max(1, Cfg.WolfPacks * Cfg.WolvesPerPack);
        return deerAlive >= (wolvesAlive + 1) * deerPerWolf;
    }

    /// Below this share of the starting deer the wolves stop starting hunts, so the prey recover (worker, tuned on dev seeds:
    /// without it wolves and deer collapsed together).
    const double Refuge = 0.6;

    /// True when the living deer are below the refuge share of the starting deer.
    bool PreyTooFew()
    {
        int deer = 0;
        foreach (var d in Animals) if (d.Species == Species.Deer && !d.Dead) deer++;
        return deer < Refuge * Cfg.DeerHerds * Cfg.DeerPerHerd;
    }

    bool WolfStarving(Animal a) => Tick - a.LastFed >= WolfFedTicks;

    /// Three or more people outdoors within sight: flee from their centre, away from the built area.
    bool ShyWolfFlees(Animal a)
    {
        int n = 0, sx = 0, sy = 0;
        foreach (int id in _outdoor)
        {
            var p = People[id];
            if (Dist(p.X, p.Y, a.X, a.Y) > ShyVision) continue;
            n++; sx += p.X; sy += p.Y;
        }
        if (n < ShyPeople) return false;
        a.State = AnimalState.Fleeing;
        a.ThreatX = sx / n; a.ThreatY = sy / n;
        return true;
    }

    /// Cost of stepping onto (x, y) for a shy wolf: a road, or a tile within ShyRadius of a house door (higher the closer),
    /// so inside the area the best move is the one that leads out.
    double BuiltPenalty(int x, int y)
    {
        double pen = Map[x, y] == Tile.Road ? 10 : 0;
        int best = int.MaxValue;
        foreach (var b in Map.Buildings)
            if (b.Placed && b.Kind == BuildingKind.House) best = Math.Min(best, Dist(x, y, b.DoorX, b.DoorY));
        if (best <= ShyRadius) pen += 10 + 3 * (ShyRadius - best);
        return pen;
    }
}
