namespace Town.Sim;

/// <summary>Stage 7.3: births, children, growing memory, parents who feed and teach, orphans. Everything sits behind
/// Cfg.Births; own random stream.</summary>
public sealed partial class TownSim
{
    public int Births, Adoptions, ChildMeals, ParentTells;
    Random? _birthRng;

    static double GaussOf(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

    bool IsChild(Npc n) => n.BornTick >= 0 && n.Age < 16;

    partial void BirthsDay()
    {
        _birthRng ??= new Random(Cfg.Seed * 32452843 + 17);
        var rng = _birthRng;
        double daysPerYear = Cfg.LifeYearDays > 0 ? Cfg.LifeYearDays : 4.0 * Cfg.DaysPerSeason;
        double chance = 0.25 / daysPerYear;

        // Living children per parent.
        var kids = new int[People.Count];
        foreach (var c in People)
        {
            if (!c.Alive) continue;
            if (c.Mother >= 0) kids[c.Mother]++;
            if (c.Father >= 0) kids[c.Father]++;
        }

        // Orphans: adopted by the living couple with the fewest children (ties: lowest woman id).
        int count = People.Count;
        for (int i = 0; i < count; i++)
        {
            var c = People[i];
            if (!c.Alive || c.Age >= 16 || c.BornTick < 0 || c.Mother >= 0 || c.Father >= 0) continue;
            Npc? bw = null, bm = null; int best = int.MaxValue;
            foreach (var w in People)
            {
                if (!w.Alive || w.Partner < 0 || w.Id == c.Id || w.Partner < w.Id) continue;
                var m = People[w.Partner];
                if (!m.Alive || m.Id == c.Id || w.Age < 20 || m.Age < 20) continue;
                int k = kids[w.Id] + kids[m.Id];
                if (k < best) { best = k; bw = w; bm = m; }
            }
            if (bw == null || bm == null) continue;
            MoveHome(c, bw.Home);
            c.Mother = bw.Id; c.Father = bm.Id; kids[bw.Id]++; kids[bm.Id]++;
            Adoptions++;
            c.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"adopted by {bw.Name} and {bm.Name}", bw.Id, bw.Home));
            bw.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"adopted a child, {c.Name}", c.Id));
            bm.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"adopted a child, {c.Name}", c.Id));
            SetParentTrust(c, bw); SetParentTrust(c, bm);
        }

        // Births, couples in the id order of the woman.
        for (int i = 0; i < count; i++)
        {
            var w = People[i];
            if (!w.Alive || w.Sex != Sex.F || w.Partner < 0) continue;
            var m = People[w.Partner];
            if (!m.Alive || m.Sex != Sex.M) continue;
            if (w.Age < 20 || w.Age > 45 || m.Age < 20 || m.Age > 45 || w.Home != m.Home) continue;
            if (KidsOf(w, m) >= 3) continue;
            if (rng.NextDouble() >= chance) continue;
            if (People.Count >= Cap) continue;
            Born(w, m, rng);
        }

        // Memory grows; at 16 a child takes up the parent's work.
        foreach (var c in People)
        {
            if (!c.Alive) continue;
            var mem = c.Mem;
            if (c.BornTick < 0 || c.Age >= 16) mem.ActiveCapacity = mem.Capacity;
            else mem.ActiveCapacity = Math.Min(mem.Capacity, Math.Max(8, (int)Math.Round(mem.Capacity * Math.Min(1, 0.1 + 0.9 * Math.Max(0, c.Age) / 16))));
            if (c.BornTick >= 0 && c.Age >= 16 && c.Job == Job.None && c.Work < 0)
            {
                Npc? src = null;
                if (c.Mother >= 0 && People[c.Mother].Alive && People[c.Mother].Work >= 0) src = People[c.Mother];
                else if (c.Father >= 0 && People[c.Father].Alive && People[c.Father].Work >= 0) src = People[c.Father];
                if (src != null) SetJob(c, src.Job, src.Work);
            }
        }
    }

    int KidsOf(Npc w, Npc m)
    {
        int k = 0;
        foreach (var c in People)
            if (c.Alive && (c.Mother == w.Id && c.Father == m.Id || c.Mother == w.Id && c.Father < 0 || c.Father == m.Id && c.Mother < 0)) k++;
        return k;
    }

    void Born(Npc w, Npc m, Random rng)
    {
        int slots = ChildSlots(w, m);
        float T(float a, float b) => (float)Math.Clamp((a + b) / 2 + 0.1 * GaussOf(rng), 0, 1);
        var p = new Personality(T(w.P.O, m.P.O), T(w.P.C, m.P.C), T(w.P.E, m.P.E), T(w.P.A, m.P.A), T(w.P.N, m.P.N));
        var sex = DrawSex();
        int id = People.Count;
        var c = AddPerson(w.Home, -1, Job.None, slots, p, $"{(Cfg.Sexes ? NameFor(sex, id) : LifeNames[id % LifeNames.Length])} {id}");
        c.Sex = sex; c.Age = 0; c.BornTick = Tick; c.Mother = w.Id; c.Father = m.Id;
        c.Generation = Math.Max(w.Generation, m.Generation) + 1;
        if (Cfg.ClosedMoney) Exported += c.Money;   // stage 16.1: AddPerson counted its 10 as imported; a newborn has none
        c.Money = 0; c.Pantry = 0;
        c.Mem.ActiveCapacity = Math.Min(c.Mem.Capacity, Math.Max(8, (int)Math.Round(c.Mem.Capacity * 0.1)));
        SetParentTrust(c, w); SetParentTrust(c, m);
        Births++;
        w.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"had a child, {c.Name}", c.Id, w.Home));
        m.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"had a child, {c.Name}", c.Id, w.Home));
    }

    /// A child trusts its parents (0.9, on both topics), when per-NPC trust is on.
    void SetParentTrust(Npc c, Npc parent)
    {
        if (!Cfg.Trust) return;
        var ti = TrustOf(c);
        ti[parent.Id * 2 + (int)Topic.Stock] = 0.9f;
        ti[parent.Id * 2 + (int)Topic.Animal] = 0.9f;
    }

    Npc? ParentIn(Npc c, int building, bool awake)
    {
        foreach (int id in (ReadOnlySpan<int>)[c.Mother, c.Father])
        {
            if (id < 0) continue;
            var p = People[id];
            if (p.Alive && p.Inside == building && (!awake || p.Activity != Activity.Sleeping)) return p;
        }
        return null;
    }

    partial void ChildCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (!IsChild(n) || n.Activity == Activity.Sleeping) return;
        if (n.Hunger >= Cfg.HungryAt)
        {
            // A hungry child has no money of its own: home, where a parent's pantry feeds it.
            if (n.Inside == n.Home || n.Pantry > 0 || n.Money >= Cfg.Price) return;
            Set(n, Goal.Home, n.Home);
            handled = true;
            return;
        }
        if (n.Age >= 10) return;
        foreach (int id in (ReadOnlySpan<int>)[n.Mother, n.Father])
        {
            if (id < 0) continue;
            var p = People[id];
            if (!p.Alive || p.Inside < 0 || p.Activity == Activity.Sleeping || p.Inside == n.Inside) continue;
            Set(n, Goal.Home, p.Inside);
            handled = true;
            return;
        }
    }

    partial void ChildStep(Npc n)
    {
        if (!IsChild(n)) return;
        // Feeding: a hungry child at home, a parent inside with food.
        if (n.Hunger >= Cfg.HungryAt && n.Inside >= 0 && n.Inside == n.Home)
        {
            Npc? feeder = null;
            foreach (int id in (ReadOnlySpan<int>)[n.Mother, n.Father])
            {
                if (id < 0) continue;
                var p = People[id];
                if (!p.Alive || p.Inside != n.Home || p.Pantry < 1) continue;
                feeder = p; break;
            }
            if (feeder == null)
                foreach (var p in People)
                    if (p.Alive && p.Age >= 16 && p.Id != n.Id && p.Inside == n.Home && p.Pantry >= 1) { feeder = p; break; }
            if (feeder != null)
            {
                var p = feeder;
                p.Pantry--;
                n.Emo.Feel(0.05 + 0.35 * n.Hunger / 100, -0.1, "ate", Tick);
                n.Hunger = Math.Max(0, n.Hunger - Cfg.MealRelief); n.Stats.Meals++;
                n.AddEvent(new NpcEvent(Tick, EventKind.Ate, $"ate at home, fed by {p.Name}", p.Id, n.Home));
                n.Activity = Activity.Eating; n.NextPlan = Tick;
                ChildMeals++;
            }
        }
        // Teaching: once an hour, a parent awake in the same building tells the child one thing.
        if (Tick % 60 == 0 && n.Inside >= 0 && n.Activity != Activity.Sleeping)
        {
            var p = ParentIn(n, n.Inside, true);
            if (p != null) { Tell(p, n); ParentTells++; }
        }
    }
}
