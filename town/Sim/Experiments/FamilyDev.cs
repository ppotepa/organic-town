namespace Town.Sim.Experiments;

/// <summary>Development check of courtship and couples on seeds 1-10 (never the registered seeds 91-100).</summary>
public sealed class FamilyDev : IExperiment
{
    public string Name => "family-dev";
    public string Description => "Dev check of couples on seeds 1-10: couples, separations, moves, same-sex share, hunger.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    static void Row(ExpArgs a, string label, bool on)
    {
        double couples = 0, formed = 0, seps = 0, moves = 0, hungry = 0, gap = 0; int pairs = 0, same = 0;
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, a.Days, c => c.Families = on);
            double total = (double)a.Days * TownClock.TicksPerDay;
            double H(IEnumerable<Npc> g) => g.Average(n => n.Stats.HungryTicks / total);
            hungry += H(sim.People); gap += H(sim.People.Take(20)) - H(sim.People.TakeLast(20));
            formed += sim.CouplesFormed; seps += sim.Separations; moves += sim.MovedIn;
            foreach (var n in sim.People)
                if (n.Alive && n.Partner > n.Id) { couples++; pairs++; if (sim.People[n.Partner].Sex == n.Sex) same++; }
        }
        int k = a.Seeds.Length;
        Console.WriteLine($"  {label,-12} couples {couples / k:F1}  formed {formed / k:F1}  separations {seps / k:F1}  moves {moves / k:F1}  same-sex {(pairs > 0 ? 100.0 * same / pairs : 0):F0}%  hungry {100 * hungry / k:F2}%  gap small20-large20 {100 * gap / k:F2} pts");
    }

    public void Run(ExpArgs a)
    {
        Row(a, "families off", false);
        Row(a, "families on", true);
    }
}
