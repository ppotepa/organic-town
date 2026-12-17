namespace Town.Sim.Experiments;

/// <summary>
/// Dev table of stage 11.3 (nightmares). Seeds 1-10, 24 days, wildlife at its defaults. Conditions: nightmares off and on,
/// each without and with Fights. Fear = D.Safety at 7:00 (sampled each day). "Victim-mornings" are the mornings of NPCs
/// hurt within the previous 24 h (any injury: wolf, boar, deer, fight); other mornings are all the rest, pooled over seeds.
/// Hungry = per person hungry ticks / alive ticks, x100, mean over seeds.
/// </summary>
public sealed class NightmareDev : IExperiment
{
    public string Name => "nightmare-dev";
    public string Description => "Stage 11.3 dev table: nightmares per day, fear at 7:00 after an injury, injuries, hunger.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static readonly (string Label, bool Nightmares, bool Fights)[] Conditions =
    [
        ("off", false, false),
        ("on", true, false),
        ("off + fights", false, true),
        ("on + fights", true, true),
    ];

    sealed class Result
    {
        public long Nightmares, Injuries, AliveTicks, HungryTicks;
        public double VictimFear, OtherFear;
        public long VictimN, OtherN;
    }

    static Result Simulate(int seed, int days, bool nightmares, bool fights)
    {
        var r = new Result();
        // Per NPC: the injury count and the tick of the last injury seen so far (counted every tick, nightmares on or off).
        var seen = new Dictionary<Npc, (long Injuries, int Hurt)>();
        var sim = Experiments.RunTown(seed, days, c => { c.Nightmares = nightmares; c.Fights = fights; }, (s, t) =>
        {
            bool morning = t % TownClock.TicksPerDay == 7 * 60;
            foreach (var n in s.People)
            {
                if (!seen.TryGetValue(n, out var v)) v = (0, int.MinValue / 2);
                if (n.Stats.Injuries > v.Injuries) { r.Injuries += n.Stats.Injuries - v.Injuries; v.Hurt = t; }
                v.Injuries = n.Stats.Injuries;
                seen[n] = v;
                if (!n.Alive) continue;
                r.AliveTicks++;
                if (n.Hunger >= s.Cfg.HungryAt) r.HungryTicks++;
                if (!morning) continue;
                if (t - v.Hurt <= TownClock.TicksPerDay) { r.VictimFear += n.D.Safety; r.VictimN++; }
                else { r.OtherFear += n.D.Safety; r.OtherN++; }
            }
        });
        r.Nightmares = sim.NightmaresHad;
        return r;
    }

    public void Run(ExpArgs a)
    {
        int days = a.Days, n = a.Seeds.Length, k = Conditions.Length;
        var res = new Result[k, n];
        Parallel.For(0, k * n, i =>
        {
            int c = i / n, s = i % n;
            res[c, s] = Simulate(a.Seeds[s], days, Conditions[c].Nightmares, Conditions[c].Fights);
        });

        Console.WriteLine($"  {"condition",-14} {"nightmares/day",14} {"fear victims",12} {"fear others",12} {"n vict/oth",14} {"injuries/day",12} {"hungry %",9}");
        for (int c = 0; c < k; c++)
        {
            var row = Enumerable.Range(0, n).Select(s => res[c, s]).ToList();
            double nightmaresPerDay = row.Average(r => (double)r.Nightmares) / days;
            double injuriesPerDay = row.Average(r => (double)r.Injuries) / days;
            double hungry = row.Average(r => r.AliveTicks == 0 ? 0 : 100.0 * r.HungryTicks / r.AliveTicks);
            double vf = row.Sum(r => r.VictimFear) / Math.Max(1, row.Sum(r => r.VictimN));
            double of = row.Sum(r => r.OtherFear) / Math.Max(1, row.Sum(r => r.OtherN));
            Console.WriteLine($"  {Conditions[c].Label,-14} {nightmaresPerDay,14:F2} {vf,12:F2} {of,12:F2} {row.Sum(r => r.VictimN),6}/{row.Sum(r => r.OtherN),-7} {injuriesPerDay,12:F2} {hungry,9:F2}");
        }
        Console.WriteLine("  fear = D.Safety at 7:00 (0-100), pooled over seeds and mornings; hungry = mean over seeds of hungry ticks / alive ticks.");
    }
}
