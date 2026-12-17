namespace Town.Sim.Experiments;

/// <summary>Stage 1.2: does knowing how sure a recall is (and asking when unsure) help?</summary>
public sealed class ConfidenceCheck : IExperiment
{
    public string Name => "confidence-check";
    public string Description => "UseConfidence off and on: failed trips, hunger, mean confidence, how often NPCs ask in the tavern.";
    public int[] DefaultSeeds => [21, 22, 23, 24, 25];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        foreach (bool on in new[] { false, true })
        {
            double failed = 0, hungAll = 0, hungSmall = 0, conf = 0, ask = 0, askOk = 0;
            double ticks = (double)a.Days * TownClock.TicksPerDay;
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, c => { c.UseConfidence = on; c.EncodingAttention = true; c.SourceMemory = true; });
                var p = sim.People;
                failed += p.Average(n => n.Stats.FailedTrips / (double)a.Days);
                hungAll += p.Average(n => n.Stats.HungryTicks / ticks);
                hungSmall += p.Take(20).Average(n => n.Stats.HungryTicks / ticks);
                var cs = p.Where(n => n.Mem.LastBelief.Confidence >= 0).ToList();
                conf += cs.Count > 0 ? cs.Average(n => n.Mem.LastBelief.Confidence) : 0;
                ask += sim.AskChosen; askOk += sim.AskSucceeded;
            }
            int k = a.Seeds.Length;
            Console.WriteLine($"{(on ? "confidence on" : "confidence off"),-14} failed trips/NPC/day {failed / k,5:F2}  hungry% all {100 * hungAll / k,5:F1}  smallest20 {100 * hungSmall / k,5:F1}  mean confidence {(on ? (conf / k).ToString("F2") : "n/a"),4}  ask chosen {ask / k,6:F0}  succeeded {askOk / k,6:F0}");
        }
    }
}
