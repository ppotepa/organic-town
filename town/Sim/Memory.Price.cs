namespace Town.Sim;

/// <summary>
/// Stage 16.3 (Cfg.PriceMemory): price memos. Kind = Price, Subject = the shop, Value = the price of a portion there,
/// Source = -1 when seen or paid, the teller's id when told. One slot per shop and source kind (seen / told).
/// </summary>
public sealed partial class Memory
{
    static int PriceKey(in Memo m) => m.Subject * 2 + (m.Source < 0 ? 0 : 1);

    /// The price I saw or paid at this shop (the freshest own memo), or 0.
    public double OwnPrice(int shop)
    {
        int s = _priceSlot.GetValueOrDefault(shop * 2, -1);
        return s >= 0 ? Items[s].Value : 0;
    }

    /// The freshest price memo of a shop, own or told (fewer than 5 hops), or -1.
    public int FreshestPrice(int shop)
    {
        int best = -1;
        foreach (int key in new[] { shop * 2, shop * 2 + 1 })
        {
            int s = _priceSlot.GetValueOrDefault(key, -1);
            if (s >= 0 && Items[s].Hops < 5 && (best < 0 || Items[s].ObservedAt > Items[best].ObservedAt)) best = s;
        }
        return best;
    }

    /// What I expect a portion at this shop to cost: the remembered prices weighted by strength and recency (as stock
    /// recall); without a trace, the weighted mean over the other shops I remember prices of; without any, the fallback.
    public double ExpectedPrice(int shop, int now, double fallback)
    {
        double sum = 0, w = 0, osum = 0, ow = 0;
        for (int i = 0; i < Count; i++)
        {
            if (Items[i].Kind != MemoKind.Price) continue;
            double e = Effective(i, now);
            if (SourceMemory) e *= SourceWeight(i, now);
            if (Items[i].Subject == shop) { sum += e * Items[i].Value; w += e; }
            else { osum += e * Items[i].Value; ow += e; }
        }
        if (w > 0) return sum / w;
        return ow > 0 ? osum / ow : fallback;
    }
}

public sealed partial class TownSim
{
    const double PriceKt = 2;

    /// A price seen in the shop or paid: one memo per shop.
    partial void SeePrice(Npc n, int b, double price) =>
        n.Mem.Store(new Memo { Kind = MemoKind.Price, Subject = b, Value = (float)price, ObservedAt = Tick, Source = -1 }, Tick);

    /// A dear shop (against the mean of the shops I know) scores lower.
    partial void PriceTerm(Npc n, int shop, ref double score)
    {
        double sum = 0; int c = 0, now = Tick;
        foreach (int b in FoodShops)
            if (n.Mem.KnowsPlace(b)) { sum += n.Mem.ExpectedPrice(b, now, Cfg.Price); c++; }
        if (c == 0 || sum <= 0) return;
        double mean = sum / c;
        score -= PriceKt * (n.Mem.ExpectedPrice(shop, now, Cfg.Price) - mean) / mean;
    }

    /// Talk: the teller passes on the price it remembers of the shop it just told the stock of; a liar's price is high.
    void TellPrice(Npc teller, Npc listener, int shop, bool lied)
    {
        int s = teller.Mem.FreshestPrice(shop);
        if (s < 0) return;
        var p = teller.Mem.Items[s];
        bool hearsay = p.Source >= 0;
        p.Source = teller.Id;
        if (hearsay) p.Hops = (byte)(p.Hops + 1);
        if (lied) p.Value *= 1.5f;
        listener.Mem.Store(p, Tick, TrustGain(listener, teller, Topic.Stock));
    }
}
