namespace Town.Sim.Experiments;

/// <summary>Stage 9.2 dev check on seeds 1-10: Fights off vs on, 24 days. (Not the registered test.)</summary>
public sealed class FightDev : IExperiment
{
    public string Name => "fight-dev";
    public string Description => "Dev check of anger and fights (seeds 1-10): fights/day, feud pairs at day 12 and 24, injuries/day, % hungry, mean anger; off vs on.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        Console.WriteLine("  Fights  fights/day  feud12  feud24  injuries/day  %hungry  mean anger  quarrels/day");
        foreach (bool on in new[] { false, true })
        {
            double q = 0, fights = 0, f12 = 0, f24 = 0, inj = 0, hungry = 0, anger = 0;
            foreach (int seed in a.Seeds)
            {
                double hs = 0, asum = 0; long samples = 0; int feud12 = 0;
                var sim = Experiments.RunTown(seed, a.Days, c => { c.Fights = on; }, (s, t) =>
                {
                    if (t % 60 != 0) return;
                    int live = 0, hg = 0; double an = 0;
                    foreach (var n in s.People) if (n.Alive) { live++; if (n.Hunger >= s.Cfg.HungryAt) hg++; an += n.Anger; }
                    if (live > 0) { hs += 100.0 * hg / live; asum += an / live; samples++; }
                    if (t == 12 * TownClock.TicksPerDay) feud12 = s.FeudPairs();
                });
                fights += sim.Fights; q += sim.People.Sum(n => n.Stats.Quarrels); f12 += feud12; f24 += sim.FeudPairs();
                inj += sim.People.Sum(n => n.Stats.Injuries);
                hungry += hs / samples; anger += asum / samples;
            }
            int k = a.Seeds.Length;
            Console.WriteLine($"  {(on ? "on " : "off"),-6}  {fights / k / a.Days,10:F2}  {f12 / k,6:F1}  {f24 / k,6:F1}  {inj / k / a.Days,12:F2}  {hungry / k,7:F1}  {anger / k,10:F2}  {q / k / a.Days,12:F1}");
        }
    }
}
