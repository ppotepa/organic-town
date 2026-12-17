namespace Town.Sim.Experiments;

/// <summary>Stage 1.1: does distraction make traces less clear, blurred and sometimes mixed up?</summary>
public sealed class EncodingCheck : IExperiment
{
    public string Name => "encoding-check";
    public string Description => "Clarity busy vs calm, blur, mix-ups and hunger with encoding attention on and off.";
    public int[] DefaultSeeds => [21, 22, 23, 24, 25];
    public int DefaultDays => 10;

    public void Run(ExpArgs a)
    {
        double cb = 0, cc = 0, blur = 0, hungOn = 0, hungOff = 0, ticks = (double)a.Days * TownClock.TicksPerDay;
        long nb = 0, nc = 0, mix = 0, nStock = 0;
        foreach (int seed in a.Seeds)
        {
            var on = Experiments.RunTown(seed, a.Days, c => c.EncodingAttention = true);
            foreach (var n in on.People)
            {
                var m = n.Mem;
                cb += m.ClaritySumBusy; cc += m.ClaritySumCalm; nb += m.EncodedBusy; nc += m.EncodedCalm; mix += m.MixUps;
                for (int i = 0; i < m.Count; i++)
                    if (m.Items[i].Kind == MemoKind.Stock) { blur += Math.Abs(m.Items[i].BlurMinutes); nStock++; }
            }
            hungOn += on.People.Average(n => n.Stats.HungryTicks / ticks);
            var off = Experiments.RunTown(seed, a.Days);
            hungOff += off.People.Average(n => n.Stats.HungryTicks / ticks);
        }
        int k = a.Seeds.Length;
        Console.WriteLine($"clarity busy {cb / Math.Max(1, nb):F3} (n={nb})  calm {cc / Math.Max(1, nc):F3} (n={nc})");
        Console.WriteLine($"stock traces in memory at end {nStock}  mean |blur| {blur / Math.Max(1, nStock):F1} min  mixed-up stock traces {mix}");
        Console.WriteLine($"hungry% switch on {100 * hungOn / k:F1}  off {100 * hungOff / k:F1}");
    }
}
