namespace Town.Sim;

public sealed partial class Memory
{
    static int TodDistance(int a, int b)
    {
        int d = Math.Abs(a - b);
        return Math.Min(d, TownClock.TicksPerDay - d);
    }

    /// "Will this shop have goods when I get there?" Attention over the stock episodes of the shop:
    /// query = the time of day of arrival, key = the time of day of each episode. Sink = prior.
    /// false: the encoding gain only decides what is kept, not how loudly it speaks in recall.
    public bool GainInRecall = true;

    /// Sums over all stock recalls (measures only; nothing reads them in the simulation).
    public double RecallWeight, HearsayWeight, SourcelessWeight;

    public double StockBelief(int shop, int arrivalTick, int now, double prior, Random rng)
    {
        Recalls++;
        if ((uint)shop >= (uint)_beliefs.Length) Array.Resize(ref _beliefs, Math.Max(shop + 1, _beliefs.Length * 2));
        var rec = _beliefs[shop];
        if (rec is null) _beliefs[shop] = rec = new Recall();
        rec.What = $"stock? building {shop}"; rec.Tick = now; rec.Used.Clear();
        int tod = arrivalTick % TownClock.TicksPerDay;
        double total = 1; // sink
        for (int i = 0; i < Count; i++)
        {
            if ((Items[i].Kind != MemoKind.Stock && !(SleepConsolidation && Items[i].Kind == MemoKind.Rule)) || Items[i].Subject != shop) { _w[i] = 0; continue; }
            double z = TodDistance(tod, Items[i].TimeOfDay) / TodSigma;
            double eff = Effective(i, now);
            if (!GainInRecall && Items[i].Gain > 0) eff /= Items[i].Gain; // gain only protects from forgetting
            _w[i] = eff * Math.Exp(2 - 0.5 * z * z); // e^2: a matching episode outweighs the sink
            if (SourceMemory) _w[i] *= SourceWeight(i, now);
            total += _w[i];
        }
        if (Generalising && total - 1 < 0.5)
        {
            // Generalisation (10.4): little is remembered about this shop; the category "food shops at this time of day" speaks too.
            int cs = CategorySlot(CatFoodBin, Math.Min(RuleBins - 1, tod / RuleBinTicks));
            if (cs >= 0) { _w[cs] = 0.5 * Effective(cs, now); total += _w[cs]; CategoryRecalls++; }
        }

        double belief;
        if (Mode == BrainMode.Minimal)
        {
            belief = prior / total;
            for (int i = 0; i < Count; i++)
                if (_w[i] > 0) { belief += _w[i] / total * Items[i].Value; rec.Used.Add((i, _w[i] / total)); }
            rec.SinkShare = 1 / total;
        }
        else
        {
            // N molecules: each binds a trace with probability w/total, or stays free and reports the prior.
            double sum = 0; int free = 0;
            for (int m = 0; m < Molecules; m++)
            {
                double r = rng.NextDouble() * total;
                int hit = -1;
                for (int i = 0; i < Count && hit < 0; i++) { r -= _w[i]; if (r < 0 && _w[i] > 0) hit = i; }
                if (hit < 0) { free++; sum += prior; continue; }
                sum += Items[hit].Value;
                _hits[hit]++;
            }
            belief = sum / Molecules;
            for (int i = 0; i < Count; i++)
                if (_hits[i] > 0) { rec.Used.Add((i, (double)_hits[i] / Molecules)); _hits[i] = 0; }
            rec.SinkShare = (double)free / Molecules;
        }
        rec.Result = belief;
        // For the stage 1 measures: how much of the recall (sink excluded) rests on hearsay, and on hearsay whose source is forgotten.
        foreach (var (slot, w) in rec.Used)
        {
            RecallWeight += w;
            if (Items[slot].Source >= 0) { HearsayWeight += w; if (SourceMemory && !SourceRemembered(slot, now)) SourcelessWeight += w; }
        }
        if (UseConfidence)
        {
            double used = 0, mean = 0, clar = 0;
            foreach (var (slot, w) in rec.Used) { used += w; mean += w * Items[slot].Value; }
            double a = 0;
            if (used > 0)
            {
                mean /= used; double v = 0;
                foreach (var (slot, w) in rec.Used) { double d = Items[slot].Value - mean; v += w * d * d; clar += w * Items[slot].Clarity; }
                v /= used; clar /= used;
                a = 1 - 2 * Math.Sqrt(v);
            }
            rec.Confidence = Math.Clamp((1 - rec.SinkShare) * a * (0.5 + 0.5 * clar), 0, 1);
        }
        LastBelief.Confidence = rec.Confidence;
        LastBelief.What = rec.What; LastBelief.Tick = rec.Tick; LastBelief.SinkShare = rec.SinkShare; LastBelief.Result = rec.Result;
        LastBelief.Used.Clear(); LastBelief.Used.AddRange(rec.Used);
        return belief;
    }

    /// Words for a confidence value.
    public static string Sureness(double c) => c >= 0.6 ? "sure" : c >= 0.3 ? "I think" : "not sure";

    /// Pick one option by its score (in kT). Chemical: N molecules, the most-bound option wins.
    /// Minimal: argmax(score + Gumbel noise), i.e. one molecule's worth of randomness.
    public int Choose(ReadOnlySpan<double> scores, Random rng)
    {
        if (scores.Length == 0) return -1;
        if (Mode == BrainMode.Minimal)
        {
            int best = 0; double bestV = double.NegativeInfinity;
            for (int i = 0; i < scores.Length; i++)
            {
                double g = scores[i] - Math.Log(-Math.Log(1 - rng.NextDouble()));
                if (g > bestV) { bestV = g; best = i; }
            }
            return best;
        }
        double max = double.NegativeInfinity;
        foreach (var s in scores) max = Math.Max(max, s);
        Span<double> w = stackalloc double[scores.Length];
        Span<int> votes = stackalloc int[scores.Length];
        double total = 0;
        for (int i = 0; i < scores.Length; i++) { w[i] = Math.Exp(scores[i] - max); total += w[i]; }
        for (int m = 0; m < Molecules; m++)
        {
            double r = rng.NextDouble() * total;
            int i = 0;
            while (i < scores.Length - 1 && r >= w[i]) { r -= w[i]; i++; }
            votes[i]++;
        }
        int win = 0;
        for (int i = 1; i < scores.Length; i++) if (votes[i] > votes[win]) win = i;
        return win;
    }

    /// The freshest stock episode I saw myself (to tell others), or −1.
    public int FreshestOwnStock(int now)
    {
        int best = -1;
        for (int i = 0; i < Count; i++)
            if (Items[i].Kind == MemoKind.Stock && Items[i].Source == -1 && (best < 0 || Items[i].ObservedAt > Items[best].ObservedAt))   // seen myself (not the merchant's news, -3)
                best = i;
        return best >= 0 && now - Items[best].ObservedAt < TownClock.TicksPerDay ? best : -1;
    }
}
