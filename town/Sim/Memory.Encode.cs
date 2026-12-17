namespace Town.Sim;

/// <summary>Stage 1.1, attention at encoding: distracted noticing is weaker, blurrier, sometimes about the wrong shop.</summary>
public sealed partial class Memory
{
    /// Set by TownSim each tick: fleeing, hunting or talking.
    public bool Busy;
    public double ClaritySumBusy, ClaritySumCalm;
    public long EncodedBusy, EncodedCalm;
    public long MixUps;

    int _encMinute = -1, _encCount;

    partial void Encode(ref Memo m, int now, ref float gain)
    {
        if (m.Pinned) return;
        if (now != _encMinute) { _encMinute = now; _encCount = 0; }
        double clarity = Math.Clamp(AttentionBudget / (1 + 0.35 * _encCount), 0.05, 1);
        _encCount++;
        m.Clarity = (float)clarity;
        gain *= (float)(0.4 + 0.6 * clarity);
        if (Busy) { ClaritySumBusy += clarity; EncodedBusy++; } else { ClaritySumCalm += clarity; EncodedCalm++; }

        var rng = EncodeRng;
        if (rng == null) return;
        if (m.Kind == MemoKind.Stock || m.Kind == MemoKind.Animal)
        {
            int blur = (int)Math.Round(120 * (1 - clarity));
            m.BlurMinutes = (short)blur;
            if (blur > 0) m.ObservedAt = Math.Min(now, m.ObservedAt + rng.Next(-blur, blur + 1));
        }
        if (m.Kind == MemoKind.Stock && clarity < 0.3 && Similar != null
            && rng.NextDouble() < 0.3 * (0.3 - clarity) / 0.3
            && (uint)m.Subject < (uint)Similar.Length && Similar[m.Subject] >= 0)
        {
            m.Subject = Similar[m.Subject];
            MixUps++;
        }
    }
}
