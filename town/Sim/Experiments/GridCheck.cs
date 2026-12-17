namespace Town.Sim.Experiments;

/// <summary>
/// Stage 6.3 check: the spatial grid (TownSim.PeopleNear) against a brute-force scan over all people.
/// Every 37 ticks, 20 random points with radius 3-10 (own Random(12345)), each for outdoorsOnly true and false.
/// </summary>
public sealed class GridCheck : IExperiment
{
    public string Name => "grid-check";
    public string Description => "Stage 6.3: spatial grid vs brute force (mismatches must be 0), time per query.";
    public int[] DefaultSeeds => [1];
    public int DefaultDays => 2;

    public void Run(ExpArgs a)
    {
        var rng = new Random(12345);
        var fast = new List<int>(128);
        var slow = new List<int>(128);
        long queries = 0, mismatches = 0, neighbours = 0, gridTicks = 0, bruteTicks = 0;
        foreach (int seed in a.Seeds)
        {
            Experiments.RunTown(seed, a.Days, null, (s, t) =>
            {
                if (t % 37 != 0) return;
                for (int k = 0; k < 20; k++)
                {
                    int x = rng.Next(s.Map.Width), y = rng.Next(s.Map.Height), r = rng.Next(3, 11);
                    foreach (bool outdoors in new[] { true, false })
                    {
                        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                        s.PeopleNear(x, y, r, fast, outdoors);
                        long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
                        slow.Clear();
                        foreach (var n in s.People)
                            if ((!outdoors || n.Inside < 0) && Math.Max(Math.Abs(n.X - x), Math.Abs(n.Y - y)) <= r) slow.Add(n.Id);
                        long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
                        gridTicks += t1 - t0; bruteTicks += t2 - t1;
                        queries++;
                        neighbours += fast.Count;
                        if (!fast.SequenceEqual(slow)) mismatches++;
                        if (s.CountNear(x, y, r, outdoors) != slow.Count) mismatches++;
                    }
                }
            });
        }
        double perUs = 1e6 / System.Diagnostics.Stopwatch.Frequency;
        Console.WriteLine($"  queries {queries}, mismatches {mismatches} (must be 0), average neighbours per query {neighbours / (double)queries:F2}");
        Console.WriteLine($"  time per query: grid {gridTicks * perUs / queries:F2} us (includes the lazy rebuild), brute force {bruteTicks * perUs / queries:F2} us");
    }
}
