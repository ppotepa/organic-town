namespace Town.Sim.Experiments;

/// <summary>Stage 6.2: the pool of people. Five people join on day 2 at 08:00; on day 3 at 12:00 two die and one moves
/// house. Do the new people eat, and do the dead stay where they died?</summary>
public sealed class PoolSmoke : IExperiment
{
    public string Name => "pool-smoke";
    public string Description => "Stage 6.2: people added to a pool (cap 110), two die, one moves house; do the new ones eat, do the dead stay still.";
    public int[] DefaultSeeds => [1];
    public int DefaultDays => 5;

    const int AddAt = TownClock.TicksPerDay + 8 * 60;       // day 2, 08:00
    const int DieAt = 2 * TownClock.TicksPerDay + 12 * 60;  // day 3, 12:00

    public void Run(ExpArgs a)
    {
        foreach (int seed in a.Seeds)
        {
            var traits = new Random(seed * 1009 + 7);          // own stream for the newcomers' personalities
            int[] houses = [];
            var added = new List<Npc>();
            var dead = new List<(Npc N, double X, double Y, double Hunger, long Steps)>();
            long movedAfterDeath = 0;
            Npc? mover = null; int moverFrom = -1;

            var sim = Experiments.RunTown(seed, a.Days, c => c.PeopleCap = 110, (s, t) =>
            {
                if (houses.Length == 0) houses = s.Map.OfKind(BuildingKind.House).Select(b => b.Id).ToArray();
                if (t == AddAt)
                    for (int k = 0; k < 5; k++)
                        added.Add(s.AddPerson(houses[k], -1, Job.None, 64, Personality.Draw(traits), $"Newcomer {k}"));
                if (t == DieAt)
                {
                    foreach (int id in new[] { 10, 20 })
                    {
                        var p = s.People[id];
                        s.Die(p);
                        dead.Add((p, p.X, p.Y, p.Hunger, p.Stats.Steps));
                    }
                    mover = s.People[30];
                    moverFrom = mover.Home;
                    s.MoveHome(mover, houses[(Array.IndexOf(houses, mover.Home) + 1) % houses.Length]);
                }
                foreach (var d in dead)
                    if (d.N.X != d.X || d.N.Y != d.Y || d.N.Inside != -1 || d.N.Hunger != d.Hunger || d.N.Stats.Steps != d.Steps) movedAfterDeath++;
            });

            int alive = sim.People.Count(p => p.Alive);
            Console.WriteLine($"seed {seed}, {a.Days} days: people in the list {sim.People.Count} (cap {sim.Cap}), alive {alive}");
            int ate = added.Count(n => n.Stats.Meals > 0);
            Console.WriteLine($"  new people who ate: {ate}/{added.Count}   meals per newcomer: {string.Join(", ", added.Select(n => n.Stats.Meals))}");
            foreach (var d in dead)
                Console.WriteLine($"  died: {d.N.Name} (id {d.N.Id}), last seen at ({d.X:F0},{d.Y:F0}), now alive {d.N.Alive}, inside {sim.BName(d.N.Inside)}");
            Console.WriteLine($"  dead who changed after death: {movedAfterDeath} NPC-ticks (expect 0)");
            if (mover != null)
                Console.WriteLine($"  moved house: {mover.Name} from {sim.BName(moverFrom)} to {sim.BName(mover.Home)}");
        }
    }
}
