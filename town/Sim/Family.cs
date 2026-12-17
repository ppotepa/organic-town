namespace Town.Sim;

/// <summary>Stage 7.2: courtship and couples. Sex plays no role here; any two adults can become a couple.</summary>
public sealed partial class TownSim
{
    public int CouplesFormed, Separations, MovedIn;
    Random? _familyRng;

    double Aff(Npc x, int y) => x.Mem.PersonSlot(y) is int s and >= 0 ? x.Mem.Items[s].Value : 0;
    double MutualAff(Npc a, Npc b) => Math.Min(Aff(a, b.Id), Aff(b, a.Id));

    partial void FamilyStep(Npc n)
    {
        if (n.Partner < 0) return;
        var p = People[n.Partner];
        if (!p.Alive) { n.Partner = -1; return; }
        if (n.Inside >= 0 && n.Inside == p.Inside && n.Activity != Activity.Sleeping && p.Activity != Activity.Sleeping)
            SetAffinity(n, p, 0.0005);   // each side drifts its own way; the partner's step does the other
    }

    partial void FamilyDay()
    {
        _familyRng ??= new Random(Cfg.Seed * 1299709 + 3);
        var rng = _familyRng;

        // Separation: couples that dislike each other may part (each couple once, from the lower id).
        foreach (var a in People)
        {
            if (!a.Alive || a.Partner < 0) continue;
            var p = People[a.Partner];
            if (!p.Alive) { a.Partner = -1; continue; }
            if (a.Id > p.Id || MutualAff(a, p) >= 0) continue;
            if (rng.NextDouble() >= 0.1) continue;
            a.Partner = -1; p.Partner = -1; Separations++;
        }

        // Courtship.
        foreach (var a in People)
        {
            if (!a.Alive || a.Partner >= 0 || !(a.Age >= 18 || a.Age < 0)) continue;
            Npc? best = null; double bestAff = double.NegativeInfinity;
            foreach (var b in People)
            {
                if (b.Id == a.Id || !b.Alive || b.Partner >= 0 || !(b.Age >= 18 || b.Age < 0)) continue;
                if (a.Mother == b.Id || a.Father == b.Id || b.Mother == a.Id || b.Father == a.Id) continue;
                if (a.Age >= 0 && b.Age >= 0 && Math.Abs(a.Age - b.Age) > 15) continue;
                double m = MutualAff(a, b);
                if (m > bestAff) { bestAff = m; best = b; }
            }
            if (best == null || bestAff < 0.5) continue;
            if (rng.NextDouble() >= 0.15 * bestAff) continue;
            BecomeCouple(a, best);
        }
    }

    void BecomeCouple(Npc a, Npc b)
    {
        a.Partner = b.Id; b.Partner = a.Id; CouplesFormed++;
        a.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"became a couple with {b.Name}", b.Id));
        b.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"became a couple with {a.Name}", a.Id));
        if (a.Home == b.Home) return;
        int ra = People.Count(o => o.Alive && o.Home == a.Home), rb = People.Count(o => o.Alive && o.Home == b.Home);
        var mover = ra > rb || (ra == rb && a.Id > b.Id) ? a : b;
        var stay = mover == a ? b : a;
        int oldHome = mover.Home;
        var kids = People.Where(o => o.Alive && o.Age < 16 && o.Home == oldHome && (o.Mother == mover.Id || o.Father == mover.Id)).ToList();
        MoveHome(mover, stay.Home); MovedIn++;
        foreach (var k in kids) MoveHome(k, stay.Home);
    }
}
