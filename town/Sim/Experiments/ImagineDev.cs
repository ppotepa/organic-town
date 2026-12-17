namespace Town.Sim.Experiments;

/// <summary>Development check of imagination (stage 6.5) on seeds 1-10 (never the registered seeds 81-90).</summary>
public sealed class ImagineDev : IExperiment
{
    public string Name => "imagine-dev";
    public string Description => "Dev check of BrainImagine off vs on (Policy=Brain): hunger, small-large gap, Outcome share of memory, imagined term.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    static void Row(ExpArgs a, string label, bool imagine)
    {
        int late0 = Math.Min(5, a.Days - 1) * TownClock.TicksPerDay;
        double lateTicks = (double)a.Days * TownClock.TicksPerDay - late0;
        double hungry = 0, small = 0, large = 0, calls = 0, absSum = 0;
        var outc = new double[4]; var used = new double[4]; // by memory-size quarter
        var sw = System.Diagnostics.Stopwatch.StartNew(); // cost measure only; never read by the simulation
        foreach (int seed in a.Seeds)
        {
            long[]? h0 = null;
            var sim = Experiments.RunTown(seed, a.Days, c => { c.Policy = PolicyKind.Brain; c.BrainImagine = imagine; }, (s, t) =>
            {
                if (t == late0) h0 = s.People.Select(p => p.Stats.HungryTicks).ToArray();
            });
            var ppl = sim.People;
            double Late(Npc n) => (n.Stats.HungryTicks - h0![n.Id]) / lateTicks;
            hungry += ppl.Average(Late); small += ppl.Take(20).Average(Late); large += ppl.TakeLast(20).Average(Late);
            calls += sim.ImagineCalls; absSum += sim.ImagineAbsSum;
            for (int i = 0; i < ppl.Count; i++)
            {
                int g = Math.Min(3, i * 4 / ppl.Count);
                var m = ppl[i].Mem;
                used[g] += m.Count;
                for (int s = 0; s < m.Count; s++) if (m.Items[s].Kind == MemoKind.Outcome) outc[g]++;
            }
        }
        int k = a.Seeds.Length;
        string share = string.Join(" ", Enumerable.Range(0, 4).Select(g => $"{100 * outc[g] / Math.Max(1, used[g]):F1}%"));
        Console.WriteLine($"  {label,-14} hungry d{Math.Min(5, a.Days - 1) + 1}-{a.Days}: town {100 * hungry / k:F2}% small20 {100 * small / k:F2}% large20 {100 * large / k:F2}% gap {100 * (small - large) / k:F2} pts");
        Console.WriteLine($"  {"",-14} Outcome share of used memory by size quarter (smallest..largest): {share}   mean |imagined term| {(calls > 0 ? absSum / calls : 0):F3}");
        Console.WriteLine($"  {"",-14} cost {sw.Elapsed.TotalMilliseconds / ((double)a.Days * TownClock.TicksPerDay * k):F4} ms/tick (incl. stats)");
    }

    public void Run(ExpArgs a)
    {
        Row(a, "imagine off", false);
        Row(a, "imagine on", true);
    }
}
