namespace Town.Sim.Experiments;

/// <summary>Reference numbers that later prediction packets compare against.</summary>
public sealed class PredictionBaseline : IExperiment
{
    public string Name => "prediction-baseline";
    public string Description => "Hunger, failed trips, meals, gossip and injuries for normal and scarce food.";
    public int[] DefaultSeeds => [21, 22, 23, 24, 25];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        foreach (bool scarce in new[] { false, true })
        {
            Action<TownConfig>? tw = scarce ? c => { c.BreadPerBakerTick *= 0.85; c.ProducePerFarmerTick *= 0.85; } : null;
            double hungAll = 0, hungSmall = 0, failed = 0, meals = 0, gossip = 0, inj = 0;
            double ticks = (double)a.Days * TownClock.TicksPerDay;
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, tw);
                var p = sim.People;
                hungAll += p.Average(n => n.Stats.HungryTicks / ticks);
                hungSmall += p.Take(20).Average(n => n.Stats.HungryTicks / ticks);
                failed += p.Average(n => n.Stats.FailedTrips / (double)a.Days);
                meals += p.Average(n => n.Stats.Meals / (double)a.Days);
                gossip += p.Average(n => n.Stats.GossipHeard / (double)a.Days);
                inj += sim.Injuries / (double)a.Days;
            }
            int k = a.Seeds.Length;
            Console.WriteLine($"{(scarce ? "scarce food" : "normal food"),-12} hungry% all {100 * hungAll / k,5:F1}  smallest20 {100 * hungSmall / k,5:F1}  failed trips/NPC/day {failed / k,5:F2}  meals/NPC/day {meals / k,5:F2}  gossip heard/NPC/day {gossip / k,6:F2}  injuries/day {inj / k,5:F1}");
        }
    }
}
