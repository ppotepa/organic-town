namespace Town.Sim.Experiments;

/// <summary>Stage 11.2 dev check on seeds 1-10 (never the registered seeds), 24 days: Alcohol off vs on. Fights per day
/// are measured with Fights=true in both arms.</summary>
public sealed class AlcoholDev : IExperiment
{
    public string Name => "alcohol-dev";
    public string Description => "Dev check of drink (seeds 1-10): % hungry, encoding clarity, money at the end, intoxication and share above 0.3 at 22:00, fights/day with Fights on; off vs on.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        int k = a.Seeds.Length;
        Console.WriteLine("  Alcohol  %hungry  clarity busy  clarity calm  clarity pooled  money end  intox@22  >0.3@22  drink-min/day");
        foreach (bool on in new[] { false, true })
        {
            double hungry = 0, money = 0, intox = 0, share = 0, drinks = 0;
            double clarBusy = 0, clarCalm = 0;
            long encBusy = 0, encCalm = 0;
            foreach (int seed in a.Seeds)
            {
                double hs = 0, shareSum = 0; long samples = 0; int days22 = 0;
                var sim = Experiments.RunTown(seed, a.Days, c => c.Alcohol = on, (s, t) =>
                {
                    if (t % 60 == 0)
                    {
                        int live = 0, hg = 0;
                        foreach (var n in s.People) if (n.Alive) { live++; if (n.Hunger >= s.Cfg.HungryAt) hg++; }
                        if (live > 0) { hs += 100.0 * hg / live; samples++; }
                    }
                    if (t % TownClock.TicksPerDay == 22 * 60)
                    {
                        int live = 0, drunk = 0;
                        foreach (var n in s.People) if (n.Alive) { live++; if (n.Intox > 0.3) drunk++; }
                        if (live > 0) { shareSum += (double)drunk / live; days22++; }
                    }
                });
                hungry += hs / samples;
                foreach (var n in sim.People)
                {
                    clarBusy += n.Mem.ClaritySumBusy; clarCalm += n.Mem.ClaritySumCalm;
                    encBusy += n.Mem.EncodedBusy; encCalm += n.Mem.EncodedCalm;
                }
                var alive = sim.People.Where(n => n.Alive).ToList();
                money += alive.Count == 0 ? 0 : alive.Average(n => n.Money);
                intox += sim.MeanIntoxAt22();
                share += days22 == 0 ? 0 : shareSum / days22;
                drinks += (double)sim.DrinksMinutes / a.Days;
            }
            double cb = encBusy == 0 ? 0 : clarBusy / encBusy, cc = encCalm == 0 ? 0 : clarCalm / encCalm;
            double cp = encBusy + encCalm == 0 ? 0 : (clarBusy + clarCalm) / (encBusy + encCalm);
            Console.WriteLine($"  {(on ? "on " : "off"),-7}  {hungry / k,7:F2}  {cb,12:F3}  {cc,12:F3}  {cp,14:F3}  {money / k,9:F2}  {intox / k,8:F3}  {100 * share / k,6:F2}%  {drinks / k,12:F1}");
        }

        Console.WriteLine("  Fights on (Fights=true):");
        foreach (bool on in new[] { false, true })
        {
            double fights = 0;
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, c => { c.Fights = true; c.Alcohol = on; });
                fights += sim.Fights;
            }
            Console.WriteLine($"  {(on ? "on " : "off"),-7}  fights/day {fights / k / a.Days,6:F3}");
        }
    }
}
