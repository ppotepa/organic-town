namespace Town.Sim.Experiments;

/// <summary>
/// The registered test of stage 1 (PREDICTIONS.md, "Predictions for the quality of memory", M1-M5).
/// Seeds 21-25, Minimal brain, 10 days. "All on" = EncodingAttention, UseConfidence, SourceMemory, SleepConsolidation.
/// </summary>
public sealed class MemoryQuality : IExperiment
{
    public string Name => "memory-quality";
    public string Description => "Stage 1 predictions M1-M5: attention at encoding, confidence, source memory, sleep.";
    public int[] DefaultSeeds => [21, 22, 23, 24, 25];
    public int DefaultDays => 10;

    sealed record Result(double HungryAll, double HungrySmall, double FailedPerDay, double ClarityBusy, double ClarityCalm, double HearsayShare);

    static Result Measure(ExpArgs a, bool enc, bool conf, bool src, bool sleep, bool scarce)
    {
        double hAll = 0, hSmall = 0, failed = 0, cbSum = 0, ccSum = 0, rw = 0, hw = 0; long cbN = 0, ccN = 0;
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        foreach (int seed in a.Seeds)
        {
            var sim = Experiments.RunTown(seed, a.Days, c =>
            {
                c.EncodingAttention = enc; c.UseConfidence = conf; c.SourceMemory = src; c.SleepConsolidation = sleep;
                if (scarce) { c.BreadPerBakerTick *= 0.85; c.ProducePerFarmerTick *= 0.85; }
            });
            var p = sim.People;
            hAll += p.Average(n => n.Stats.HungryTicks / ticks);
            hSmall += p.Take(20).Average(n => n.Stats.HungryTicks / ticks);
            failed += p.Average(n => n.Stats.FailedTrips / (double)a.Days);
            foreach (var n in p)
            {
                cbSum += n.Mem.ClaritySumBusy; cbN += n.Mem.EncodedBusy;
                ccSum += n.Mem.ClaritySumCalm; ccN += n.Mem.EncodedCalm;
                rw += n.Mem.RecallWeight; hw += n.Mem.HearsayWeight;
            }
        }
        int k = a.Seeds.Length;
        return new Result(100 * hAll / k, 100 * hSmall / k, failed / k,
            cbN > 0 ? cbSum / cbN : double.NaN, ccN > 0 ? ccSum / ccN : double.NaN, rw > 0 ? hw / rw : double.NaN);
    }

    public void Run(ExpArgs a)
    {
        var allOn = Measure(a, true, true, true, true, false);
        var confOff = Measure(a, true, false, true, true, false);
        var srcOff = Measure(a, true, true, false, true, false);
        var allOff = Measure(a, false, false, false, false, false);
        var scarceOn = Measure(a, true, true, true, true, true);
        var scarceSleepOff = Measure(a, true, true, true, false, true);

        void Row(string label, Result r) => Console.WriteLine(
            $"  {label,-28} hungry town {r.HungryAll,5:F2}%  smallest20 {r.HungrySmall,5:F2}%  failed trips/NPC/day {r.FailedPerDay,5:F3}  clarity busy {r.ClarityBusy,5:F3} calm {r.ClarityCalm,5:F3}  hearsay share {r.HearsayShare,5:F3}");
        Row("all on, normal", allOn);
        Row("confidence off, normal", confOff);
        Row("source memory off, normal", srcOff);
        Row("all off, normal", allOff);
        Row("all on, scarce", scarceOn);
        Row("sleep off, scarce", scarceSleepOff);

        double d1 = allOn.ClarityCalm - allOn.ClarityBusy;
        double d2 = 1 - allOn.FailedPerDay / confOff.FailedPerDay;
        double d3 = scarceSleepOff.HungrySmall - scarceOn.HungrySmall;
        double d4 = 1 - allOn.HearsayShare / srcOff.HearsayShare;
        double d5 = Math.Abs(allOn.HungryAll - allOff.HungryAll);
        Console.WriteLine();
        Console.WriteLine($"  M1 clarity calm - busy = {d1:F3} (holds if >= 0.3): {(d1 >= 0.3 ? "holds" : "FAILS")}");
        Console.WriteLine($"  M2 failed trips reduction by confidence = {100 * d2:F1}% (holds if >= 10%): {(d2 >= 0.10 ? "holds" : "FAILS")}");
        Console.WriteLine($"  M3 smallest-20 hunger lower with sleep, scarce = {d3:F2} pp (holds if >= 1): {(d3 >= 1 ? "holds" : "FAILS")}");
        Console.WriteLine($"  M4 hearsay share reduction by source memory = {100 * d4:F1}% (holds if >= 20%): {(d4 >= 0.20 ? "holds" : "FAILS")}");
        Console.WriteLine($"  M5 |town hunger all on - all off| = {d5:F2} pp (holds if < 1): {(d5 < 1 ? "holds" : "FAILS")}");
    }
}
