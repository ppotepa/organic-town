namespace Town.Sim;

/// <summary>
/// Stage 10.4, generalisation: once a night sleep forms categories, summaries across many specific memos
/// (MemoKind.Category: Subject = category kind, From = key, Value = what it says, Count = memos summarised).
///   kind 0: "food shops at this time of day"  (key = time bin; mean of Stock memos of food shops in that bin)
///   kind 1: "this household steals"           (key = house id; mean confidence of Incident memos naming its residents)
///   kind 2: "animals are dangerous"           (key = 0; mean of Animal memos; stored only, nothing reads it yet)
/// Categories go through the normal Store path, so they compete for slots: a small memory may lose them.
/// </summary>
public sealed partial class Memory
{
    public const int CatFoodBin = 0, CatHouseSteals = 1, CatAnimals = 2;

    /// The night (day number) this memory last formed categories, or −1.
    public int LastGeneraliseDay = -1;
    /// Stock recalls that fell back on a category (measure only).
    public long CategoryRecalls;

    /// Slot of the Category memo (kind, key), or −1.
    public int CategorySlot(int kind, int key)
    {
        for (int i = 0; i < Count; i++)
            if (Items[i].Kind == MemoKind.Category && Items[i].Subject == kind && Items[i].From == key) return i;
        return -1;
    }

    /// Store or update one category. Returns 0 = nothing stored (no slot), 1 = updated and not stronger, 2 = new or summarising more.
    int PutCategory(int kind, int key, double value, int count, int now)
    {
        int slot = CategorySlot(kind, key);
        bool grew;
        if (slot >= 0)
        {
            grew = count > Items[slot].Count;
            ref var c = ref Items[slot];
            c.Value = (float)value; c.Count = count; c.Time = now; c.ObservedAt = now;
        }
        else
        {
            Store(new Memo { Kind = MemoKind.Category, Subject = kind, From = key, Value = (float)value, Count = count, ObservedAt = now, Source = -1 }, now);
            slot = CategorySlot(kind, key);
            if (slot < 0) return 0;
            grew = true;
        }
        Items[slot].Strength = (float)Math.Min(5, 1 + 0.3 * count);
        return grew ? 2 : 1;
    }

    /// Form tonight's categories. homeOf: person id -> house id (Memory does not know homes); isFoodShop: building id -> bool.
    /// houses (optional) receives the houses whose "this household steals" category is new or summarises more memos tonight.
    /// Returns how many categories were created or strengthened.
    public int FormCategories(int now, Func<int, int> homeOf, Func<int, bool> isFoodShop, List<int>? houses = null)
    {
        int formed = 0;
        // Kind 0: per time bin, the Effective-weighted mean of food-shop Stock memos (at least 2 memos).
        var sum = new double[RuleBins]; var wsum = new double[RuleBins]; var cnt = new int[RuleBins];
        double asum = 0; int acnt = 0;
        var byHouse = new SortedDictionary<int, SortedDictionary<int, int>>();   // house -> resident -> incident memos
        var houseSum = new SortedDictionary<int, double>();
        for (int i = 0; i < Count; i++)
        {
            ref var m = ref Items[i];
            switch (m.Kind)
            {
                case MemoKind.Stock:
                    if (!isFoodShop(m.Subject)) break;
                    int bin = Math.Min(RuleBins - 1, m.TimeOfDay / RuleBinTicks);
                    double w = Effective(i, now);
                    sum[bin] += w * m.Value; wsum[bin] += w; cnt[bin]++;
                    break;
                case MemoKind.Animal: asum += m.Value; acnt++; break;
                case MemoKind.Incident:
                    if (m.From < 0) break;
                    int h = homeOf(m.From);
                    if (h < 0) break;
                    if (!byHouse.TryGetValue(h, out var res)) { byHouse[h] = res = new SortedDictionary<int, int>(); houseSum[h] = 0; }
                    res[m.From] = res.GetValueOrDefault(m.From) + 1;
                    houseSum[h] += m.Value;
                    break;
            }
        }
        for (int b = 0; b < RuleBins; b++)
            if (cnt[b] >= 2 && wsum[b] > 0 && PutCategory(CatFoodBin, b, sum[b] / wsum[b], cnt[b], now) > 0) formed++;
        foreach (var (h, res) in byHouse)
        {
            int n = 0, most = 0;
            foreach (var c in res.Values) { n += c; most = Math.Max(most, c); }
            if (res.Count < 2 && most < 2) continue;
            int r = PutCategory(CatHouseSteals, h, houseSum[h] / n, n, now);
            if (r > 0) formed++;
            if (r == 2) houses?.Add(h);
        }
        if (acnt >= 2 && PutCategory(CatAnimals, 0, asum / acnt, acnt, now) > 0) formed++;
        return formed;
    }
}
