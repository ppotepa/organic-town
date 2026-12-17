namespace Town.Sim.Experiments;

/// <summary>Stage 2.2 dev check: working memory off and on; hunger, failed trips, and intents by agenda capacity. (Not the registered test.)</summary>
public sealed class AgendaCheck : IExperiment
{
    public string Name => "agenda-check";
    public string Description => "Working memory off and on: hungry % (town, smallest 20), failed trips/day, intents added/done/forgotten per NPC per day by agenda capacity.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        double[] added = new double[7], done = new double[7], forgot = new double[7], npcs = new double[7];
        foreach (bool on in new[] { false, true })
        {
            double hungAll = 0, hungSmall = 0, failed = 0;
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, c => c.WorkingMemory = on);
                double ticks = (double)a.Days * TownClock.TicksPerDay;
                hungAll += sim.People.Average(n => n.Stats.HungryTicks / ticks);
                hungSmall += sim.People.Take(20).Average(n => n.Stats.HungryTicks / ticks);
                failed += sim.People.Average(n => n.Stats.FailedTrips / (double)a.Days);
                if (on)
                    foreach (var n in sim.People)
                    {
                        int c = n.Agenda.Capacity;
                        added[c] += n.Stats.IntentsAdded; done[c] += n.Stats.IntentsDone; forgot[c] += n.Stats.IntentsForgotten; npcs[c]++;
                    }
            }
            int k = a.Seeds.Length;
            Console.WriteLine($"working memory {(on ? "on " : "off")}: hungry% town {100 * hungAll / k,5:F2} smallest20 {100 * hungSmall / k,5:F2} | failed trips/NPC/day {failed / k:F2}");
        }
        for (int c = 3; c <= 6; c++)
            if (npcs[c] > 0)
            {
                double d = npcs[c] * a.Days;
                Console.WriteLine($"  capacity {c} ({npcs[c] / a.Seeds.Length:F0} NPCs/seed): added {added[c] / d:F2}  done {done[c] / d:F2}  forgotten {forgot[c] / d:F2}  per NPC per day");
            }
    }
}
