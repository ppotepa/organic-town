namespace Town.Sim.Experiments;

/// <summary>Stage 2.1 dev check: what do drives do to sleep, hunger, injuries and hunts? (Not the registered test.)</summary>
public sealed class DrivesCheck : IExperiment
{
    public string Name => "drives-check";
    public string Description => "Drives off and on: hunger %, bedtime and wake time, fatigue at 22:00, injuries/day (all, outside hunts), hunts/day.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        foreach (bool on in new[] { false, true })
        {
            double hungAll = 0, hungSmall = 0, inj = 0, injOut = 0, hunts = 0, fat22 = 0;
            double bedSum = 0, bedN = 0, wakeSum = 0, wakeN = 0, fatN = 0;
            double ticks = (double)a.Days * TownClock.TicksPerDay;
            foreach (int seed in a.Seeds)
            {
                bool[]? asleep = null;
                var sim = Experiments.RunTown(seed, a.Days, c => c.UseDrives = on, (s, t) =>
                {
                    asleep ??= new bool[s.People.Count];
                    int m = t % TownClock.TicksPerDay;
                    for (int i = 0; i < asleep.Length; i++)
                    {
                        bool z = s.People[i].Activity == Activity.Sleeping;
                        if (z != asleep[i])
                        {
                            // bedtimes counted on the clock from noon so that 23:00 and 01:00 average sensibly
                            if (z) { bedSum += (m - 720 + 1440) % 1440; bedN++; }
                            else { wakeSum += (m - 720 + 1440) % 1440; wakeN++; }
                            asleep[i] = z;
                        }
                    }
                    if (m == 22 * 60) { foreach (var p in s.People) fat22 += p.D.Fatigue; fatN += s.People.Count; }
                });
                hungAll += sim.People.Average(n => n.Stats.HungryTicks / ticks);
                hungSmall += sim.People.Take(20).Average(n => n.Stats.HungryTicks / ticks);
                inj += sim.Injuries / (double)a.Days;
                injOut += sim.People.Sum(n => n.Stats.InjuriesOutsideHunt) / (double)a.Days;
                hunts += sim.Hunts.Count / (double)a.Days;
            }
            int k = a.Seeds.Length;
            string Hm(double x) { int v = (int)Math.Round(x + 720) % 1440; return $"{v / 60:00}:{v % 60:00}"; }
            Console.WriteLine($"{(on ? "drives on" : "drives off"),-10} hungry% town {100 * hungAll / k,5:F2} smallest20 {100 * hungSmall / k,5:F2} | bedtime {Hm(bedSum / Math.Max(1, bedN))} wake {Hm(wakeSum / Math.Max(1, wakeN))} (sleeps/NPC/day {bedN / k / 100 / a.Days:F2}) | fatigue at 22:00 {fat22 / Math.Max(1, fatN):F1} | injuries/day {inj / k:F2} outside hunts {injOut / k:F2} | hunts/day {hunts / k:F2}");
        }
    }
}
