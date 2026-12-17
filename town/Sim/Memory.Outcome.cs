namespace Town.Sim;

public sealed partial class Memory
{
    double[]? _outCum; float[]? _outVal;      // Chemical recall of outcomes: cumulative weights and values (reused)

    /// How much an Outcome trace's context says about the current one (Context.Index = TimeBin * 5 + Need):
    /// same bin and need 1; same need, neighbouring bin (the 6 bins wrap) 0.5; same bin, other need 0.3; else 0.
    static double ContextSimilarity(int a, int b)
    {
        int binA = a / Context.Needs, binB = b / Context.Needs, needA = a % Context.Needs, needB = b % Context.Needs;
        if (needA == needB)
        {
            if (binA == binB) return 1;
            int d = Math.Abs(binA - binB);
            return Math.Min(d, Context.TimeBins - d) == 1 ? 0.5 : 0;
        }
        return binA == binB ? 0.3 : 0;
    }

    /// What followed this option in similar situations: attention over the Outcome traces of the option,
    /// weight = effective strength x context similarity, plus a sink of weight 1 that answers 0. Allocation-free.
    /// Chemical: N molecules each bind one trace (or the sink); Minimal: the exact weighted average.
    /// Chemical draws come from the caller's stream, so Minimal never touches it.
    public double RecallOutcome(int option, int ctx, int now, Random? rng = null)
    {
        double total = 1, sum = 0;
        for (int i = 0; i < Count; i++)
        {
            if (Items[i].Kind != MemoKind.Outcome || Items[i].Subject != option) continue;
            double s = ContextSimilarity(Items[i].From, ctx);
            if (s == 0) continue;
            double w = Effective(i, now) * s;
            total += w; sum += w * Items[i].Value;
        }
        if (Mode == BrainMode.Minimal || rng is null || total <= 1) return sum / total;
        // Chemical: each molecule binds the sink or one trace with probability ∝ its weight. The weights are summed once
        // into a buffer and each draw is found by binary search (review of 6.5: rescanning per molecule cost ~160k exp()
        // per decision of a 1024-slot brain).
        var cum = _outCum ??= new double[Capacity]; var val = _outVal ??= new float[Capacity];
        int k = 0; double acc = 1;
        for (int i = 0; i < Count; i++)
        {
            if (Items[i].Kind != MemoKind.Outcome || Items[i].Subject != option) continue;
            double s = ContextSimilarity(Items[i].From, ctx);
            if (s == 0) continue;
            acc += Effective(i, now) * s;
            cum[k] = acc; val[k] = Items[i].Value; k++;
        }
        double got = 0;
        for (int m = 0; m < Molecules; m++)
        {
            double r = rng.NextDouble() * acc;
            if (r < 1) continue; // the sink answers 0
            int lo = 0, hi = k - 1;
            while (lo < hi) { int mid = (lo + hi) >> 1; if (r < cum[mid]) hi = mid; else lo = mid + 1; }
            got += val[lo];
        }
        return got / Molecules;
    }
}
