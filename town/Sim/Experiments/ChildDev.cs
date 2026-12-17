namespace Town.Sim.Experiments;

/// <summary>Stage 7.3 dev check on seeds 1-10 (never the registered seeds): births, adoptions, child meals, parents' tells,
/// and how fast children and newcomers get to know every food shop. (Not the registered test.)</summary>
public sealed class ChildDev : IExperiment
{
    public string Name => "child-dev";
    public string Description => "Dev check of births (Families Births Sexes, 2-day years, cap 200): counters, people, children, median hours to know all food shops (children vs newcomers).";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static double Median(List<double> v)
    {
        if (v.Count == 0) return double.NaN;
        v.Sort();
        return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
    }

    public void Run(ExpArgs a)
    {
        var kidHours = new List<double>(); var newHours = new List<double>();
        int kidsSeen = 0, newSeen = 0;
        double births = 0, adopt = 0, meals = 0, tells = 0, alive = 0, children = 0;
        foreach (int seed in a.Seeds)
        {
            int[] start = new int[256], lastDeath = new int[256];
            bool[] done = new bool[256], seen = new bool[256];
            Array.Fill(start, int.MinValue);
            int deathsRead = 0;
            var sim = Experiments.RunTown(seed, a.Days, c =>
            {
                c.Families = true; c.Births = true; c.Sexes = true; c.LifeYearDays = 2; c.PeopleCap = 200;
            }, (s, t) =>
            {
                if (t % 60 != 0) return;
                for (; deathsRead < s.Deaths.Count; deathsRead++) lastDeath[s.Deaths[deathsRead].Id] = s.Deaths[deathsRead].Tick;
                foreach (var n in s.People)
                {
                    if (!n.Alive || n.Generation == 0) continue;
                    int st = n.BornTick >= 0 ? n.BornTick : lastDeath[n.Id];
                    if (st != start[n.Id]) { start[n.Id] = st; done[n.Id] = false; seen[n.Id] = false; }
                    if (done[n.Id]) continue;
                    if (!s.FoodShops.All(b => n.Mem.KnowsPlace(b))) continue;
                    done[n.Id] = true;
                    ((n.BornTick >= 0) ? kidHours : newHours).Add((t - st) / 60.0);
                }
            });
            foreach (var n in sim.People)
                if (n.Alive && n.Generation > 0) { if (n.BornTick >= 0) kidsSeen++; else newSeen++; }
            births += sim.Births; adopt += sim.Adoptions; meals += sim.ChildMeals; tells += sim.ParentTells;
            alive += sim.People.Count(n => n.Alive);
            children += sim.People.Count(n => n.Alive && n.BornTick >= 0 && n.Age < 16);
        }
        int k = a.Seeds.Length;
        Console.WriteLine($"  births {births / k:F1}  adoptions {adopt / k:F1}  child meals {meals / k:F1}  parent tells {tells / k:F1}  (mean per seed)");
        Console.WriteLine($"  living at end {alive / k:F1}  children alive {children / k:F1}");
        Console.WriteLine($"  hours to know all food shops (median): born children {Median(kidHours):F1} (n={kidHours.Count} of {kidsSeen} alive born)  newcomers {Median(newHours):F1} (n={newHours.Count} of {newSeen} alive)");
    }
}
