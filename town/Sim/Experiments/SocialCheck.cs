namespace Town.Sim.Experiments;

/// <summary>
/// The registered test of stage 4 (PREDICTIONS.md, "Predictions for people among themselves", S1-S6).
/// Seeds 61-65, Minimal brain, 10 days.
/// </summary>
public sealed class SocialCheck : IExperiment
{
    public string Name => "social-check";
    public string Description => "Stage 4 predictions S1-S6: talk anywhere, trust, lies, relations, requests.";
    public int[] DefaultSeeds => [61, 62, 63, 64, 65];
    public int DefaultDays => 10;

    sealed class Result
    {
        public double Hungry, Small, Gossip, TrustLiar, TrustHonest, Alt1, Alt3; public long NLiar, NHonest, N1, N3;
    }

    static Result Measure(ExpArgs a, bool talk, bool trust, bool lies, bool rel, bool req)
    {
        var r = new Result();
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        long a1 = 0, a3 = 0;
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, a.Days, c => { c.TalkAnywhere = talk; c.Trust = trust; c.Lies = lies; c.Relations = rel; c.Requests = req; });
            var ppl = sim.People;
            r.Hungry += ppl.Average(n => n.Stats.HungryTicks / ticks);
            r.Small += ppl.Take(20).Average(n => n.Stats.HungryTicks / ticks);
            r.Gossip += ppl.Average(n => n.Stats.GossipHeard / (double)a.Days);
            foreach (var n in ppl)
            {
                if (n.TrustIn is { } t)
                    for (int p = 0; p < ppl.Count; p++)
                    {
                        float v = t[p * 2 + (int)Topic.Stock];
                        if (p == n.Id || v == TownSim.TrustStart) continue;
                        if (TownSim.IsLiar(ppl[p])) { r.TrustLiar += v; r.NLiar++; } else { r.TrustHonest += v; r.NHonest++; }
                    }
                for (int i = 0; i < n.Mem.Count; i++)
                {
                    ref var m = ref n.Mem.Items[i];
                    if (m.Kind != MemoKind.Stock || m.Source < 0) continue;
                    if (m.Hops == 1) { r.N1++; if (m.Altered) a1++; }
                    else if (m.Hops >= 3) { r.N3++; if (m.Altered) a3++; }
                }
            }
        }
        int k = a.Seeds.Length;
        r.Hungry = 100 * r.Hungry / k; r.Small = 100 * r.Small / k; r.Gossip /= k;
        r.TrustLiar = r.NLiar > 0 ? r.TrustLiar / r.NLiar : double.NaN; r.TrustHonest = r.NHonest > 0 ? r.TrustHonest / r.NHonest : double.NaN;
        r.Alt1 = r.N1 > 0 ? (double)a1 / r.N1 : double.NaN; r.Alt3 = r.N3 > 0 ? (double)a3 / r.N3 : double.NaN;
        return r;
    }

    public void Run(ExpArgs a)
    {
        var on = Measure(a, true, true, true, true, true);
        var noLiesTrust = Measure(a, true, true, false, true, true);
        var liesNoTrust = Measure(a, true, false, true, true, true);
        var noLiesNoTrust = Measure(a, true, false, false, true, true);
        var noRel = Measure(a, true, true, true, false, true);
        var noTalk = Measure(a, false, true, true, true, true);
        var off = Measure(a, false, false, false, false, false);
        void Row(string label, Result r) => Console.WriteLine(
            $"  {label,-26} hungry town {r.Hungry,5:F2}%  smallest20 {r.Small,5:F2}%  gossip heard/NPC/day {r.Gossip,5:F2}" +
            $"  trust liars {r.TrustLiar,5:F3} (n={r.NLiar}) honest {r.TrustHonest,5:F3} (n={r.NHonest})  altered: 1 teller {r.Alt1,6:P1} (n={r.N1}) 3+ {r.Alt3,6:P1} (n={r.N3})");
        Row("all on", on); Row("no lies (trust on)", noLiesTrust); Row("lies, no trust", liesNoTrust); Row("no lies, no trust", noLiesNoTrust);
        Row("relations off", noRel); Row("talk anywhere off", noTalk); Row("all off", off);

        double s1 = on.TrustHonest - on.TrustLiar;
        double harmT = on.Hungry - noLiesTrust.Hungry, harmN = liesNoTrust.Hungry - noLiesNoTrust.Hungry, s2 = harmT / harmN;
        double s4 = noRel.Small - on.Small, s5 = on.Gossip / noTalk.Gossip, s6 = on.Hungry - off.Hungry;
        Console.WriteLine();
        Console.WriteLine($"  S1 trust honest - liars: {s1:F3} (needs >= 0.1)  -> {(s1 >= 0.1 ? "holds" : "fails")}");
        Console.WriteLine($"  S2 harm of lies: with trust {harmT:+0.00;-0.00} pp, without {harmN:+0.00;-0.00} pp, ratio {s2:F2} (needs harm without > 0 and ratio <= 0.5)  -> {(harmN > 0 && s2 <= 0.5 ? "holds" : "fails")}");
        Console.WriteLine($"  S3 altered share 3+ tellers {on.Alt3:P1} vs 1 teller {on.Alt1:P1}  -> {(on.Alt3 > on.Alt1 ? "holds" : "fails")}");
        Console.WriteLine($"  S4 smallest20 hunger relations off - on: {s4:+0.00;-0.00} pp (needs >= 1)  -> {(s4 >= 1 ? "holds" : "fails")}");
        Console.WriteLine($"  S5 gossip heard, talk anywhere on / off: {s5:F2} (needs >= 2)  -> {(s5 >= 2 ? "holds" : "fails")}");
        Console.WriteLine($"  S6 town hunger all on - all off: {s6:+0.00;-0.00} pp (needs |x| < 1.5)  -> {(Math.Abs(s6) < 1.5 ? "holds" : "fails")}");
    }
}
