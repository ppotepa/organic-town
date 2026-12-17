namespace Town.Sim.Experiments;

/// <summary>Stage 11.1 diagnostic (not preregistered): with Contagion alone, who is hungry, the sick or the healthy,
/// and does the food supply fail (bakery and market stock at noon, sick bakers and farmers)?</summary>
public sealed class ContagionDiag : IExperiment
{
    public string Name => "contagion-diag";
    public string Description => "Stage 11.1 diagnostic: hunger of sick vs healthy, food stock at noon, sick food workers.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        Console.WriteLine("condition    hungry% sick  hungry% exposed  hungry% well  bakery stock@noon  market stock@noon  sick food workers@noon  pantry 0 & sick %  broke & sick %  hungry sick: broke %  hungry sick: at home %  walking %  in shop %  goal Buy %  goal Home %  activity");
        foreach (var (name, doc) in new[] { ("off", -1), ("Contagion", 0), ("+Doctor", 1) })
        {
            double[] hs = new double[3], ts = new double[3];
            double bake = 0, mkt = 0, sickFood = 0, noons = 0, emptySick = 0, sickTicks = 0, broke = 0, hs0 = 0, hsBroke = 0, hsHome = 0, hsWalk = 0, hsShop = 0, hsBuy = 0, hsGoHome = 0; var acts = new SortedDictionary<string, int>();
            foreach (int seed in a.Seeds)
            {
                Experiments.RunTown(seed, a.Days, cfg => { cfg.Contagion = doc >= 0; cfg.Doctor = doc >= 1; }, (sim, t) =>
                {
                    foreach (var p in sim.People)
                    {
                        if (!p.Alive) continue;
                        int g = p.HState == HealthState.Sick ? 0 : p.HState == HealthState.Exposed ? 1 : 2;
                        ts[g]++; if (p.Hunger >= sim.Cfg.HungryAt) hs[g]++;
                        if (g == 0)
                        {
                            sickTicks++; if (p.Pantry == 0) emptySick++; if (p.Money < sim.Cfg.Price) broke++;
                            if (p.Hunger >= sim.Cfg.HungryAt) { hs0++; if (p.Money < sim.Cfg.Price) hsBroke++; if (p.Inside == p.Home) hsHome++;
                                if (p.Inside < 0) hsWalk++; else if (sim.IsFoodShop(p.Inside)) hsShop++;
                                if (p.Goal == Goal.Buy) hsBuy++; else if (p.Goal == Goal.Home) hsGoHome++;
                                string k = p.Activity.ToString(); acts[k] = acts.GetValueOrDefault(k) + 1; }
                        }
                    }
                    if (t % TownClock.TicksPerDay == 12 * 60)
                    {
                        noons++; bake += sim.Stock[sim.Bakery]; mkt += sim.Stock[sim.Market];
                        sickFood += sim.People.Count(p => p.Alive && p.HState == HealthState.Sick && p.Job is Job.Baker or Job.Farmer);
                    }
                });
            }
            Console.WriteLine($"{name,-11}  {100 * hs[0] / Math.Max(1, ts[0]),12:F1}  {100 * hs[1] / Math.Max(1, ts[1]),15:F1}  {100 * hs[2] / Math.Max(1, ts[2]),12:F1}  {bake / noons,17:F1}  {mkt / noons,17:F1}  {sickFood / noons,22:F2}  {100 * emptySick / Math.Max(1, sickTicks),17:F1}  {100 * broke / Math.Max(1, sickTicks),15:F1}  {100 * hsBroke / Math.Max(1, hs0),20:F1}  {100 * hsHome / Math.Max(1, hs0),22:F1}  {100 * hsWalk / Math.Max(1, hs0),9:F1}  {100 * hsShop / Math.Max(1, hs0),9:F1}  {100 * hsBuy / Math.Max(1, hs0),10:F1}  {100 * hsGoHome / Math.Max(1, hs0),10:F1}  {string.Join(" ", acts.Select(kv => $"{kv.Key}:{100.0 * kv.Value / Math.Max(1, hs0):F0}"))}");
        }
    }
}
