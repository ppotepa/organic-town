namespace Town.Sim.Experiments;

/// <summary>Diagnostics after the stage 4 test (not preregistered): why trust does not find liars (S1), and why
/// shared pantries help the small memories little (S4).</summary>
public sealed class SocialDiag : IExperiment
{
    public string Name => "social-diag";
    public string Description => "After S1/S4: lies vs all gossip told by liars, check outcomes, pantry gifts by memory size.";
    public int[] DefaultSeeds => [61, 62, 63, 64, 65];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        long lies = 0, toldLiar = 0, toldHonest = 0, checkd = 0, confirmed = 0, giftsToSmall = 0, giftsToLarge = 0, liars = 0;
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, a.Days, c => { c.TalkAnywhere = c.Trust = c.Lies = c.Relations = c.Requests = true; });
            foreach (var n in sim.People)
            {
                lies += n.Stats.LiesTold; checkd += n.Stats.Checked; confirmed += n.Stats.Confirmed;
                if (TownSim.IsLiar(n)) { toldLiar += n.Stats.GossipTold; liars++; } else toldHonest += n.Stats.GossipTold;
                // Gifts are counted on the giver; the receiver is its housemate (i +/- 50).
                if (n.Id >= 50) giftsToSmall += n.Stats.Gifts; else giftsToLarge += n.Stats.Gifts;
            }
        }
        int k = a.Seeds.Length;
        Console.WriteLine($"  liars per town {(double)liars / k:F1}; stock gossip told by liars {toldLiar / k}, of it lies {lies / k} ({(double)lies / Math.Max(1, toldLiar):P1}); by honest {toldHonest / k}");
        Console.WriteLine($"  checks {checkd / k} per run, confirmed {(double)confirmed / Math.Max(1, checkd):P1}  (an honest report is contradicted {1 - (double)confirmed / Math.Max(1, checkd):P1} of the time anyway)");
        Console.WriteLine($"  pantry gifts per run: to the smaller half {giftsToSmall / (double)k:F1}, to the larger half {giftsToLarge / (double)k:F1}");
    }
}
