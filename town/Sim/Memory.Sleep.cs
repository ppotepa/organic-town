namespace Town.Sim;

/// <summary>Stage 1.4, sleep consolidation: replay what was clear or surprising, summarise similar stock
/// episodes into a rule ("usually empty in the evening"), prune what faded.</summary>
public sealed partial class Memory
{
    public long RulesMade, Merged, Pruned, Nights;
    /// When the NPC fell asleep (tick) or −1; the night it last consolidated (day number) or −1.
    public int AsleepSince = -1, LastNight = -1;

    /// Replay: strength added per night (× sleep quality), and whether a high encoding gain (arousal, trust) earns replay.
    public double ReplayBoost = 0.3; public bool ReplayByGain = true, Summarise = true;

    public const int RuleBins = 12, RuleBinTicks = TownClock.TicksPerDay / RuleBins;

    public void Consolidate(int now, double quality)
    {
        Nights++;
        // Summarise: group stock episodes by (shop, bin), in slot order.
        var groups = new SortedDictionary<int, List<int>>();
        for (int i = 0; i < Count; i++)
        {
            if (Items[i].Kind != MemoKind.Stock) continue;
            int key = Items[i].Subject * 16 + Items[i].TimeOfDay / RuleBinTicks;
            if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<int>();
            l.Add(i);
        }
        var drop = new List<int>();
        foreach (var (key, list) in groups)
        {
            int shop = key / 16, bin = key % 16;
            int rs = RuleSlot(shop, bin);
            if (!Summarise || list.Count < 3 && !(list.Count >= 2 && rs >= 0)) continue;
            int newest = list[0];
            foreach (int i in list) if (Items[i].ObservedAt > Items[newest].ObservedAt) newest = i;
            // Keep the newest episode; the oldest merged one's slot may become the rule.
            var merge = list.Where(i => i != newest).ToList();
            double sum = 0, clar = 0; int newestObs = Items[newest].ObservedAt;
            foreach (int i in merge) { sum += Items[i].Value; clar += Items[i].Clarity; }
            int k = merge.Count;
            if (rs < 0)
            {
                rs = merge[0]; merge.RemoveAt(0);
                var m = new Memo { Kind = MemoKind.Rule, Subject = shop, From = bin, Gain = 1, Source = -1, Count = 0, Value = 0, Clarity = 1, SourceStrength = 1 };
                Unindex(rs);
                Items[rs] = m;
                _ruleSlot[shop * 16 + bin] = rs;
                RulesMade++;
                // The seed memo now carries nothing; the sums above cover every merged episode.
                // (its own value was included in sum)
            }
            ref var r = ref Items[rs];
            double c = r.Count;
            r.Value = (float)((r.Value * c + sum) / (c + k));
            r.Clarity = (float)((r.Clarity * c + clar) / (c + k));
            r.Count += k;
            r.Strength = (float)Math.Min(5, 1 + 0.3 * r.Count);
            r.Time = now;
            r.ObservedAt = now / TownClock.TicksPerDay * TownClock.TicksPerDay + bin * RuleBinTicks + RuleBinTicks / 2;
            Merged += k;
            drop.AddRange(merge);
        }
        drop.Sort();
        for (int j = drop.Count - 1; j >= 0; j--) Remove(drop[j]);

        // Replay.
        for (int i = 0; i < Count; i++)
        {
            ref var m = ref Items[i];
            if (m.Pinned) continue;
            if (ReplayBoost > 0 && (m.Clarity >= 0.7f || ReplayByGain && m.Gain >= 1.2f)) m.Strength = (float)Math.Min(5, m.Strength + ReplayBoost * quality);
        }
        // Prune.
        for (int i = Count - 1; i >= 0; i--)
            if (!Items[i].Pinned && Effective(i, now) < 0.05) { Remove(i); Pruned++; }
    }
}
