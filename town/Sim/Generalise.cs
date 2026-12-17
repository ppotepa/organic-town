namespace Town.Sim;

public sealed partial class Npc
{
    /// Houses whose residents this NPC already trusts less because of a "this household steals" category (10.4).
    internal List<int>? PrejudiceCut;
}

/// <summary>Stage 10.4: once a night an NPC forms categories in sleep; "this household steals" breeds prejudice (Cfg.Generalise).</summary>
public sealed partial class TownSim
{
    /// Categories created or strengthened, and trust cuts for prejudice (measures; nothing reads them in the simulation).
    public long CategoriesFormed, PrejudiceHits;
    /// Stock recalls that fell back on a category, summed over the people alive now.
    public long CategoryRecalls => People.Sum(p => p.Mem.CategoryRecalls);

    readonly List<int> _prejudiceHouses = new();

    partial void GeneraliseStep(Npc n)
    {
        var mem = n.Mem;
        int hour = TownClock.Hour(Tick), day = Tick / TownClock.TicksPerDay;
        if (n.Activity != Activity.Sleeping || hour < 2 || hour > 5 || mem.LastGeneraliseDay == day) return;
        mem.LastGeneraliseDay = day;
        _prejudiceHouses.Clear();
        CategoriesFormed += mem.FormCategories(Tick, id => People[id].Home, IsFoodShop, _prejudiceHouses);
        if (!Cfg.Trust || _prejudiceHouses.Count == 0) return;
        var ti = TrustOf(n);
        foreach (int h in _prejudiceHouses)   // distinct by construction: at most once per house per night
        {
            // At most once per house for each observer (a category re-formed after eviction does not cut again), and
            // never one's own household.
            if (h == n.Home) continue;
            n.PrejudiceCut ??= new List<int>();
            if (n.PrejudiceCut.Contains(h)) continue;
            n.PrejudiceCut.Add(h);
            bool any = false;
            foreach (var p in People)
            {
                if (!p.Alive || p.Home != h || p.Id == n.Id) continue;
                ti[p.Id * 2] *= 0.9f; ti[p.Id * 2 + 1] *= 0.9f; any = true;
            }
            if (any) PrejudiceHits++;
        }
    }
}
