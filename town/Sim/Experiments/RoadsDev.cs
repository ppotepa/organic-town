namespace Town.Sim.Experiments;

/// <summary>Stage 8b, O.2 development check of roads that pave from busy trails and fade when unused, on the grid map,
/// seeds 1-10 (never the registered seeds).</summary>
public sealed class RoadsDev : IExperiment
{
    public string Name => "roads-dev";
    public string Description => "Dev check of paving and fading roads on seeds 1-10 (grid map): paved and faded tiles, start roads gone, road tiles, hungry, trip minutes on days 13-24.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static void Row(ExpArgs a, string label, Action<TownConfig> set)
    {
        double paved = 0, faded = 0, gone = 0, start = 0, roads = 0, hungry = 0, tripMinutes = 0, trips = 0;
        // Days 13-24 of a 24-day run: trips that end after the first half.
        int halfwayTick = a.Days / 2 * TownClock.TicksPerDay;
        foreach (int seed in a.Seeds)
        {
            int[] tripStart = Array.Empty<int>();   // per NPC: tick the current trip began + 1 (0 = not on a trip)
            double minutes = 0, count = 0;
            var sim = Experiments.RunTown(seed, a.Days, set, (s, t) =>
            {
                if (tripStart.Length < s.People.Count) Array.Resize(ref tripStart, s.People.Count);
                for (int i = 0; i < s.People.Count; i++)
                {
                    var npc = s.People[i];
                    if (!npc.Alive) { tripStart[i] = 0; continue; }
                    if (npc.TripTo >= 0) { if (tripStart[i] == 0) tripStart[i] = t + 1; continue; }
                    if (tripStart[i] == 0) continue;
                    int began = tripStart[i] - 1;
                    tripStart[i] = 0;
                    if (t > halfwayTick) { minutes += t - began; count++; }
                }
            });
            paved += sim.RoadsPaved; faded += sim.RoadsFaded;
            gone += sim.StartRoadsGone(); start += sim.StartRoadsOutsidePlaza;
            roads += sim.RoadTiles();
            hungry += sim.People.Average(n => n.Stats.HungryTicks / (double)(a.Days * TownClock.TicksPerDay));
            tripMinutes += minutes; trips += count;
        }
        int k = a.Seeds.Length;
        Console.WriteLine($"  {label,-30} paved {paved / k,6:F1}  faded {faded / k,6:F1}  start roads gone {(start == 0 ? 0 : 100 * gone / start),5:F1}% ({gone / k:F1} of {start / k:F1})  road tiles {roads / k,6:F1}  hungry {100 * hungry / k:F2}%  trip min days 13-{a.Days} {(trips == 0 ? 0 : tripMinutes / trips),5:F2} ({trips / k:F0} trips a run)");
    }

    public void Run(ExpArgs a)
    {
        Row(a, "SlowGrass", c => { c.SlowGrass = true; });
        Row(a, "SlowGrass RoadBuilding", c => { c.SlowGrass = true; c.RoadBuilding = true; });
        Row(a, "SlowGrass RoadBuilding RoadDecay", c => { c.SlowGrass = true; c.RoadBuilding = true; c.RoadDecay = true; });
    }
}
