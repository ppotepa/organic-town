namespace Town.Sim.Experiments;

/// <summary>Diagnostics after W2 and W3 failed (not preregistered).</summary>
public sealed class WildDiag : IExperiment
{
    public string Name => "wild-diag";
    public string Description => "Injuries with calls and hunting on/off; share of trail tiles touching roads.";
    public int[] DefaultSeeds => [11, 12, 13, 14, 15];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        int days = a.Days;
        foreach (var (label, tw) in new (string, Action<TownConfig>?)[] { ("calls on", null), ("calls off", c => c.Calls = false), ("calls on, no hunting", c => c.Hunting = false), ("calls off, no hunting", c => { c.Calls = false; c.Hunting = false; }) })
        {
            var r = a.Seeds.Select(s => Experiments.RunTown(s, days, tw)).ToList();
            double inj = r.Average(s => s.Injuries / (double)days), hunt = r.Average(s => s.InjuriesHunting / (double)days);
            Console.WriteLine($"{label,-24} injuries/day {inj,5:F1}  while hunting {hunt,5:F1}  otherwise {inj - hunt,5:F1}   hunts {r.Average(s => s.Hunts.Count),4:F0}  people bitten by wolves outside hunts: wolf dmg {r.Average(s => s.WolfDamage),4:F0}");
        }
        var sim = Experiments.RunTown(a.Seeds[0], days);
        int adj = 0, total = 0;
        for (int y = 0; y < sim.Map.Height; y++) for (int x = 0; x < sim.Map.Width; x++)
        {
            if (!sim.Map.IsTrail(x, y)) continue; total++;
            bool near = false; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if (sim.Map[x + dx, y + dy] == Tile.Road) near = true;
            if (near) adj++;
        }
        Console.WriteLine($"trails seed {a.Seeds[0]}: {total} tiles, {100.0 * adj / Math.Max(1, total):F0}% touch a road");
    }
}
