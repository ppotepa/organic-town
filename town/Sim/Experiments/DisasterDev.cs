namespace Town.Sim.Experiments;

/// <summary>Stage 11.5 dev check on seeds 1-10 (never the registered seeds), 24 days: house fires and floods, each off and
/// on. Fires started, out and burnt; the most helpers at one door; floods and bridge-closed hours; the share of hungry
/// minutes in the town; and for Fires, the hunger of the residents of burnt houses in the 2 days after the burn against
/// everyone over the same minutes.</summary>
public sealed class DisasterDev : IExperiment
{
    public string Name => "disaster-dev";
    public string Description => "Dev check of house fires and floods (off, Fires, Floods, both): fires started, out, burnt; max helpers; floods and bridge-closed hours; town % hungry; hunger of burnt houses' residents for 2 days after vs everyone; seeds 1-10.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        int k = a.Seeds.Length;
        int total = a.Days * TownClock.TicksPerDay, after = 2 * TownClock.TicksPerDay;
        Console.WriteLine("  Disasters  fires  out  burnt  max helpers  floods  bridge-closed h  % hungry  residents after burn: hunger  %hungry   everyone, same minutes: hunger  %hungry");
        foreach (var (label, fires, floods) in new[] { ("off", false, false), ("Fires", true, false), ("Floods", false, true), ("both", true, true) })
        {
            double started = 0, outs = 0, burnt = 0, maxHelpers = 0, floodCount = 0, closedHours = 0, hungry = 0;
            double resSum = 0, resHungry = 0, resN = 0, allSum = 0, allHungry = 0, allN = 0;
            foreach (int seed in a.Seeds)
            {
                double rS = 0, rH = 0, rN = 0, aS = 0, aH = 0, aN = 0;
                var sim = Experiments.RunTown(seed, a.Days, c => { c.Fires = fires; c.Floods = floods; }, (s, t) =>
                {
                    // Residents of each house that burnt, in the 2 days after the burn; everyone in those same minutes.
                    bool inWindow = false;
                    foreach (var (tick, _, residents) in s.BurntLog)
                    {
                        if (t <= tick || t > tick + after) continue;
                        inWindow = true;
                        foreach (int id in residents)
                        {
                            var n = s.People[id];
                            if (!n.Alive) continue;
                            rN++; rS += n.Hunger; if (n.Hunger >= s.Cfg.HungryAt) rH++;
                        }
                    }
                    if (!inWindow) return;
                    foreach (var n in s.People)
                    {
                        if (!n.Alive) continue;
                        aN++; aS += n.Hunger; if (n.Hunger >= s.Cfg.HungryAt) aH++;
                    }
                });
                started += sim.FiresStarted;
                outs += sim.FiresOut;
                burnt += sim.HousesBurnt;
                maxHelpers += sim.MaxHelpers;
                floodCount += sim.Floods;
                closedHours += sim.BridgeClosedMinutes / 60.0;
                hungry += 100.0 * sim.People.Average(n => (double)n.Stats.HungryTicks) / total;
                resSum += rS; resHungry += rH; resN += rN;
                allSum += aS; allHungry += aH; allN += aN;
            }
            string res = resN == 0 ? $"{"-",16}  {"-",6}" : $"{resSum / resN,16:F2}  {100 * resHungry / resN,5:F1}%";
            string all = allN == 0 ? $"{"-",21}  {"-",6}" : $"{allSum / allN,21:F2}  {100 * allHungry / allN,5:F1}%";
            Console.WriteLine($"  {label,-9}  {started / k,5:F1}  {outs / k,3:F1}  {burnt / k,5:F1}  {maxHelpers / k,11:F1}  {floodCount / k,6:F2}  {closedHours / k,15:F2}  {hungry / k,7:F2}%  {res}   {all}");
        }
        Console.WriteLine("  Hunger: 0-100 mean; %hungry: share of minutes at or above HungryAt. Residents: living residents of houses that burnt, in the 2 days after the burn.");
    }
}
