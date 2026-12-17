using System.Reflection;

namespace Town.Sim.Experiments;

/// <summary>
/// Stage 6.3: do two switches together do something neither does alone (a cascade)?
/// Usage: exp pairs Breeding WarnOnly Seasons [--seeds 1-10] [--days 12]. Conditions: all listed switches off (base),
/// each alone on, each pair on. For each pair: interaction = Δpair − (Δa + Δb) for town hunger, Δ relative to base.
/// |interaction| above 2 pp is flagged CASCADE.
/// A group of switches counts as one: "S9:Theft+Fights+Police" (label, colon, switches joined by '+'; the label is
/// optional). Stage 12.1 uses it to pair whole stages. Seeds run in parallel; the sums keep the seed order.
/// </summary>
public sealed class Pairs : IExperiment
{
    public string Name => "pairs";
    public string Description => "Stage 6.3: pairs of bool switches: interaction in town hunger (CASCADE if |x| > 2 pp).";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    sealed record Outcome(double Hungry, double InjPerDay, double Deaths);

    public void Run(ExpArgs a)
    {
        var names = a.Rest;
        if (names.Length < 2) { Console.WriteLine("  usage: exp pairs <Switch> <Switch> [<Switch> ...]   (bool fields of TownConfig)"); return; }
        var fields = new FieldInfo[names.Length][];
        names = (string[])names.Clone();
        for (int i = 0; i < names.Length; i++)
        {
            string spec = names[i];
            int colon = spec.IndexOf(':');
            if (colon >= 0) { names[i] = spec[..colon]; spec = spec[(colon + 1)..]; }
            var parts = spec.Split('+', StringSplitOptions.RemoveEmptyEntries);
            fields[i] = new FieldInfo[parts.Length];
            for (int k = 0; k < parts.Length; k++)
            {
                var f = typeof(TownConfig).GetField(parts[k]);
                if (f is null || f.FieldType != typeof(bool))
                {
                    Console.WriteLine($"  '{parts[k]}' is not a bool field of TownConfig");
                    return;
                }
                fields[i][k] = f;
            }
            if (colon >= 0) Console.WriteLine($"  {names[i]} = {string.Join(" + ", parts)}");
        }
        int n = names.Length;
        var results = new Dictionary<int, Outcome>();          // key: bit mask of switches on
        Outcome Cond(int mask)
        {
            if (results.TryGetValue(mask, out var done)) return done;
            var r = Measure(a, fields, mask);
            results[mask] = r;
            return r;
        }
        string Label(int mask)
        {
            var on = Enumerable.Range(0, n).Where(i => (mask & (1 << i)) != 0).Select(i => names[i]).ToArray();
            return on.Length == 0 ? "all off (base)" : string.Join(" + ", on);
        }

        var conditions = new List<int> { 0 };
        for (int i = 0; i < n; i++) conditions.Add(1 << i);
        for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) conditions.Add((1 << i) | (1 << j));

        Console.WriteLine($"  {"condition",-36} {"town % hungry",13} {"injuries/day",13} {"deaths/run",11}");
        foreach (int mask in conditions)
        {
            var r = Cond(mask);
            Console.WriteLine($"  {Label(mask),-36} {r.Hungry,13:F2} {r.InjPerDay,13:F2} {r.Deaths,11:F2}");
        }

        var baseline = Cond(0);
        Console.WriteLine();
        Console.WriteLine("  interaction in town hunger (pp), Δ relative to base:");
        int flagged = 0;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                double da = Cond(1 << i).Hungry - baseline.Hungry, db = Cond(1 << j).Hungry - baseline.Hungry;
                double dp = Cond((1 << i) | (1 << j)).Hungry - baseline.Hungry;
                double inter = dp - (da + db);
                bool cascade = Math.Abs(inter) > 2;
                if (cascade) flagged++;
                Console.WriteLine($"  {names[i]} + {names[j],-14} d{names[i]} {da,+7:F2}  d{names[j]} {db,+7:F2}  dpair {dp,+7:F2}  interaction {inter,+7:F2}{(cascade ? "  CASCADE" : "")}");
            }
        Console.WriteLine($"  pairs flagged CASCADE: {flagged} of {n * (n - 1) / 2}");
    }

    static Outcome Measure(ExpArgs a, FieldInfo[][] fields, int mask)
    {
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        int k = a.Seeds.Length;
        var per = new Outcome[k];
        Parallel.For(0, k, s =>
        {
            var sim = Experiments.RunTown(a.Seeds[s], a.Days, c =>
            {
                for (int i = 0; i < fields.Length; i++)
                    foreach (var f in fields[i]) f.SetValue(c, (mask & (1 << i)) != 0);
            });
            per[s] = new Outcome(100 * sim.People.Average(p => p.Stats.HungryTicks / ticks), sim.Injuries / (double)a.Days, sim.Deaths.Count);
        });
        double hungry = 0, inj = 0, deaths = 0;
        foreach (var o in per) { hungry += o.Hungry; inj += o.InjPerDay; deaths += o.Deaths; }   // seed order: same sums as before
        return new Outcome(hungry / k, inj / k, deaths / k);
    }
}
