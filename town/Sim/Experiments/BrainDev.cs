namespace Town.Sim.Experiments;

/// <summary>Development check of the brain policy on seeds 1-5 (never the registered seeds 51-55).</summary>
public sealed class BrainDev : IExperiment
{
    public string Name => "brain-dev";
    public string Description => "Dev check of the brain policy on seeds 1-5: hunger, work, option shares, reward.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5];
    public int DefaultDays => 10;

    static void Row(ExpArgs a, string label, PolicyKind pol, bool learn)
    {
        int late0 = Math.Min(5, a.Days - 1) * TownClock.TicksPerDay;
        double lateTicks = (double)a.Days * TownClock.TicksPerDay - late0;
        double hungry = 0, small = 0, large = 0, work = 0, reward = 0, qAbs = 0, habit = 0, habitN = 0; long upd = 0, qN = 0, dec = 0, hdec = 0, npcs = 0;
        var pat = new List<double>(); var rpd = new List<double>();   // per NPC: patience, reward per decision
        var share = new long[BrainState.Options];
        foreach (int seed in a.Seeds)
        {
            long[]? h0 = null;
            var sim = Experiments.RunTown(seed, a.Days, c => { c.Policy = pol; c.BrainLearning = learn; }, (s, t) =>
            {
                if (t == late0) h0 = s.People.Select(p => p.Stats.HungryTicks).ToArray();
            });
            var ppl = sim.People;
            double Late(Npc n) => (n.Stats.HungryTicks - h0![n.Id]) / lateTicks;
            hungry += ppl.Average(Late); small += ppl.Take(20).Average(Late); large += ppl.TakeLast(20).Average(Late);
            work += ppl.Where(n => n.Job != Job.None).Average(n => (double)n.Stats.WorkTicks);
            foreach (var n in ppl) if (n.Brain is { } b)
            {
                reward += b.RewardSum; upd += b.Updates; npcs++;
                if (b.Decisions > 0) { pat.Add(n.Patience); rpd.Add(b.RewardSum / b.Decisions); } dec += b.Decisions; hdec += b.HabitDecisions;
                foreach (double q in b.Q) if (q != 0) { qAbs += Math.Abs(q); qN++; }
                if (n.LastWhy is { } w) foreach (var tm in w.Terms) { habit += Math.Abs(tm.Habit); habitN++; }
            }
            foreach (var n in ppl) if (n.Brain is { } b) for (int o = 0; o < share.Length; o++) share[o] += CountChoice(b, o);
        }
        int k = a.Seeds.Length;
        string sh = pol == PolicyKind.Brain ? string.Join(" ", Enumerable.Range(0, share.Length).Select(o => $"{(Option)o} {100.0 * share[o] / Math.Max(1, share.Sum()):F0}%")) : "-";
        Console.WriteLine($"  {label,-20} hungry d6-10: town {100 * hungry / k:F2}% small20 {100 * small / k:F2}% large20 {100 * large / k:F2}%  work min/worker {work / k:F0}  mean reward {(upd > 0 ? reward / upd : 0):F4}");
        Console.WriteLine($"  {"",-20} options chosen: {sh}   mean |Q| {(qN > 0 ? qAbs / qN : 0):F3}  mean |habit term| {(habitN > 0 ? habit / habitN : 0):F2}  from habit {(dec > 0 ? (double)hdec / dec : 0):P1}");
        if (pol == PolicyKind.Brain)
            Console.WriteLine($"  {"",-20} updates/NPC {(npcs > 0 ? (double)upd / npcs : 0):F0}  reward/decision {(dec > 0 ? reward / dec : 0):F4}  corr(patience, reward/decision) {Pearson(pat, rpd):F3}");
    }

    static double Pearson(List<double> x, List<double> y)
    {
        int n = x.Count; if (n < 2) return 0;
        double mx = x.Average(), my = y.Average(), sxy = 0, sxx = 0, syy = 0;
        for (int i = 0; i < n; i++) { sxy += (x[i] - mx) * (y[i] - my); sxx += (x[i] - mx) * (x[i] - mx); syy += (y[i] - my) * (y[i] - my); }
        return sxx > 0 && syy > 0 ? sxy / Math.Sqrt(sxx * syy) : 0;
    }

    static long CountChoice(BrainState b, int o) => b.Chosen[o];

    public void Run(ExpArgs a)
    {
        Row(a, "rules", PolicyKind.Rules, true);
        Row(a, "brain", PolicyKind.Brain, true);
        Row(a, "brain, no learning", PolicyKind.Brain, false);
    }
}
