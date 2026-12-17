namespace Town.Sim.Experiments;

/// <summary>Diagnostics after the stage 2 test (not preregistered): D1 (agenda forgetting) and D4 (who falls ill).</summary>
public sealed class BodyDiag : IExperiment
{
    public string Name => "body-diag";
    public string Description => "After D1/D4: agenda fill and interruptions by capacity; illness, hunger, health and hunts by memory size.";
    public int[] DefaultSeeds => [41, 42, 43, 44, 45];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        var fill = new double[7]; var fillN = new long[7];
        var grp = new (double hungry, double sick, double ill, double lowHealth, double hunts, double inj, double cnt)[2];
        var interrupts = new long[7]; var npcs = new long[7];
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, a.Days, c => { c.UseDrives = c.WorkingMemory = c.Illness = true; }, (s, t) =>
            {
                foreach (var p in s.People)
                {
                    fill[p.Agenda.Capacity] += p.Agenda.Count; fillN[p.Agenda.Capacity]++;
                    if (p.Health < 50) { int g = p.Id < 20 ? 0 : p.Id >= s.People.Count - 20 ? 1 : -1; if (g >= 0) grp[g].lowHealth++; }
                }
            });
            var ppl = sim.People;
            foreach (var (g, list) in new[] { (0, ppl.Take(20)), (1, ppl.TakeLast(20)) })
                foreach (var n in list)
                {
                    grp[g].hungry += n.Stats.HungryTicks / ticks; grp[g].sick += n.Stats.SickTicks / ticks; grp[g].ill += n.Stats.Illnesses;
                    grp[g].hunts += n.Stats.HuntsJoined; grp[g].inj += n.Stats.Injuries; grp[g].cnt++;
                }
            foreach (var n in ppl) npcs[n.Agenda.Capacity]++;
        }
        Console.WriteLine("  agenda capacity: mean intents held (fill = held / capacity)");
        for (int k = 3; k <= 6; k++) if (fillN[k] > 0) Console.WriteLine($"    k={k}: held {fill[k] / fillN[k]:F2}  fill {fill[k] / fillN[k] / k:P0}  ({npcs[k] / a.Seeds.Length} NPCs/seed)");
        double days = a.Days, tk = ticks;
        foreach (var (g, name) in new[] { (0, "smallest 20"), (1, "largest 20") })
        {
            var r = grp[g]; double c = r.cnt;
            Console.WriteLine($"  {name}: hungry {100 * r.hungry / c:F2}%  sick {100 * r.sick / c:F2}%  illnesses/NPC {r.ill / c:F2}  time with health<50 {100 * r.lowHealth / (c * tk):F2}%  hunts joined/NPC/day {r.hunts / c / days:F2}  injuries/NPC/day {r.inj / c / days:F2}");
        }
    }
}
