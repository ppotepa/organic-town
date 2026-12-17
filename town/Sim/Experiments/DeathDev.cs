namespace Town.Sim.Experiments;

/// <summary>Development check of graves, funerals and grief on seeds 1-10 (never the registered seeds).</summary>
public sealed class DeathDev : IExperiment
{
    public string Name => "death-dev";
    public string Description => "Dev check of graves and mourning on seeds 1-10: deaths, mourners, funeral attendance, grave visits, mourners' valence around a death, hunger.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    public void Run(ExpArgs a)
    {
        int hours = a.Days * 24;                       // hourly samples at ticks 60, 120, ... (index = tick / 60)
        long deaths = 0, mourners = 0, attendance = 0, visits = 0, offDeaths = 0;
        double hungryOn = 0, hungryOff = 0, shiftSum = 0; int shiftN = 0;

        foreach (int seed in a.Seeds)
        {
            var off = Experiments.RunTown(seed, a.Days, c => { c.Graves = false; c.Mourning = false; });
            offDeaths += off.Deaths.Count;
            hungryOff += 100.0 * off.People.Average(n => (double)n.Stats.HungryTicks) / (a.Days * TownClock.TicksPerDay);

            var V = new double[hours + 1][];
            var G = new int[hours + 1][];
            var on = Experiments.RunTown(seed, a.Days, c => { c.Graves = true; c.Mourning = true; }, (sim, t) =>
            {
                if (t % 60 != 0 || t / 60 > hours) return;
                int k = t / 60;
                V[k] = sim.People.Select(p => p.Emo.V).ToArray();
                G[k] = sim.People.Select(p => p.Generation).ToArray();
            });
            deaths += on.Deaths.Count;
            attendance += on.FuneralAttendance;
            visits += on.GraveVisits;
            hungryOn += 100.0 * on.People.Average(n => (double)n.Stats.HungryTicks) / (a.Days * TownClock.TicksPerDay);

            // Mourners' valence: mean over the 24 h after a death minus the mean over the 48 h before it, per death.
            // A mourner counts only while the same person (generation) still holds its place.
            foreach (var r in on.GraveList)
            {
                mourners += r.Mourners.Length;
                int k0 = r.DiedTick / 60;
                if (k0 - 48 < 1 || k0 + 23 > hours) continue;
                double pre = 0, post = 0; int np = 0, nq = 0;
                foreach (int m in r.Mourners)
                {
                    int gen0 = G[k0 - 1][m];
                    for (int k = k0 - 48; k < k0; k++) if (G[k][m] == gen0) { pre += V[k][m]; np++; }
                    for (int k = k0; k < k0 + 24; k++) if (G[k][m] == gen0) { post += V[k][m]; nq++; }
                }
                if (np > 0 && nq > 0) { shiftSum += post / nq - pre / np; shiftN++; }
            }
        }

        int k2 = a.Seeds.Length;
        Console.WriteLine($"  both on, per run: deaths {(double)deaths / k2:F1}, mourners per death {(deaths > 0 ? (double)mourners / deaths : 0):F2}, funeral attendance {(double)attendance / k2:F1}, grave visits {(double)visits / k2:F1}");
        Console.WriteLine($"  mourners' valence, 24 h after a death minus 48 h before: {(shiftN > 0 ? shiftSum / shiftN : 0):+0.0000;-0.0000} over {shiftN} deaths");
        Console.WriteLine($"  both off, per run: deaths {(double)offDeaths / k2:F1}");
        Console.WriteLine($"  town hungry: both on {hungryOn / k2:F2}%, both off {hungryOff / k2:F2}%");
    }
}
