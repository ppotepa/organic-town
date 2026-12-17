namespace Town.Sim;

/// <summary>Stage 10.1 (Cfg.MarketDay, Cfg.Calendar): market day. A travelling merchant comes to the Market on Thursdays
/// (weekday 3), 8:00-16:00. While the merchant is there the Market is topped up every hour, its price is 20% lower, and
/// whoever is inside the Market hears the merchant's news once that day (hearsay, Source = −3). With Calendar, an NPC who
/// has bought at the Market on a market day plans to go again on the next one.
/// Hooks needed from the lead (not in this packet's files): TownSim.Step calls MarketTick() when Cfg.MarketDay;
/// TownSim.Shop multiplies the price by MerchantFactor(b) and calls MarketBought(n, b, can) after a purchase.</summary>
public sealed partial class Npc
{
    /// Market days on which this NPC bought at the Market (Calendar: it plans to go again).
    public int MarketDaysSeen;
    /// The day (index) on which this NPC last heard the merchant's news, or −1.
    internal int MerchantDay = -1;
    /// The day (index) of this NPC's last purchase at the Market on a market day, or −1.
    internal int MarketBoughtDay = -1;
}

public sealed partial class TownSim
{
    public const int MarketWeekday = 3, MarketOpenHour = 8, MarketCloseHour = 18;   // until 18:00, so that day-shift workers (8-16) can come after work
    /// The merchant's prices are this much lower at the Market (the price factor is 1 − this).
    public const double MerchantDiscount = 0.2;
    /// Source of merchant news: neither −1 (seen myself) nor an NPC id.
    public const int MerchantSource = -3;

    /// Dev counters: purchases at the Market on market days and on other days; market-day plans; news heard.
    public long MarketDayBuys, MarketOtherBuys, MarketDayPlans, MerchantNews;

    public static bool IsMarketDay(int tick) => TownClock.Weekday(tick) == MarketWeekday;

    /// True while the merchant is at the Market: 8:00 to 16:00 on a market day.
    public bool MerchantHere(int tick)
    {
        int h = TownClock.Hour(tick);
        return Cfg.MarketDay && IsMarketDay(tick) && h >= MarketOpenHour && h < MarketCloseHour;
    }

    /// The market the merchant visits on the market day of `tick`. Big town (14.1): the markets in turn, one per week;
    /// in the small town the Market.
    public int MerchantMarket(int tick)
    {
        if (!Cfg.BigTown) return Market;
        var markets = _markets ??= Map.OfKind(BuildingKind.Market).Select(m => m.Id).ToArray();
        if (markets.Length <= 1) return Market;
        return markets[(tick / TownClock.TicksPerDay / 7) % markets.Length];
    }

    /// Once a day at midnight (Tick is the first minute of the new day). On the midnight before a market day (the
    /// Wednesday-to-Thursday change) an NPC who knows the Market plans to buy there on the market day (Calendar).
    partial void CalendarDay()
    {
        if (!Cfg.MarketDay || !Cfg.Calendar || !Cfg.WorkingMemory || !IsMarketDay(Tick)) return;
        foreach (var n in People)
        {
            if (!n.Alive || n.MarketDaysSeen < 1 || n.Pantry >= 3 || Forgot(n, Goal.Buy)) continue;
            if (n.Agenda.Add(new Intent(Goal.Buy, Market, "market day", IntentCue.AfterWork, Tick), out var pushed))
            {
                MarketDayPlans++; n.Stats.IntentsAdded++;
            }
            if (pushed is Intent p) { n.Stats.IntentsForgotten++; _forgotGoal[(n.Id, p.Goal)] = Tick; }
        }
    }

    /// Every tick while the merchant is at the Market (called from Step when Cfg.MarketDay; a hook is needed).
    /// The Market is topped up at the start of each open hour (8:00 to 15:00); whoever is inside hears the news once a day.
    public void MarketTick()
    {
        if (!MerchantHere(Tick)) return;
        int mk = MerchantMarket(Tick);
        if (Tick % 60 == 0) Stock[mk] = ShopMax(mk);
        if (Cfg.Exchange && Tick % 60 == 0 && TownClock.Hour(Tick) == MarketOpenHour) ExchangeOutsideTrade(1);   // 16.5 (Sim/Exchange.cs)
        int day = Tick / TownClock.TicksPerDay;
        foreach (int id in _inside[mk])
        {
            var n = People[id];
            if (!n.Alive || n.MerchantDay == day) continue;
            n.MerchantDay = day;
            HearMerchant(n);
        }
    }

    /// The merchant's news for one NPC: a Place memo for each food shop it does not know, and the Bakery's stock now.
    void HearMerchant(Npc n)
    {
        foreach (int b in FoodShops)
            if (!n.Mem.KnowsPlace(b))
                n.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = b, Value = 1, ObservedAt = Tick, Source = MerchantSource }, Tick);
        bool has = Stock[Bakery] >= 1;
        // Heard, not seen: one hop, and laid down with hearsay strength.
        n.Mem.Store(new Memo { Kind = MemoKind.Stock, Subject = Bakery, Value = has ? 1 : 0, ObservedAt = Tick, Source = MerchantSource, Hops = 1 }, Tick, 0.5f);
        MerchantNews++;
        n.AddEvent(new NpcEvent(Tick, EventKind.Heard, $"the merchant: {BName(Bakery)} {(has ? "has goods" : "is sold out")}", -1, Market));
    }

    /// The price factor at shop b now (multiply the price by it). 0.8 at the Market while the merchant is there.
    public double MerchantFactor(int b) => b == MerchantMarket(Tick) && MerchantHere(Tick) ? 1 - MerchantDiscount : 1;

    /// Called after a purchase of `units` at shop b (a hook is needed in TownSim.Shop). Counts in every condition, so the
    /// off arm gives the baseline; only MarketDaysSeen is read later, and only with Calendar and MarketDay.
    public void MarketBought(Npc n, int b, int units)
    {
        if (units <= 0 || b != Market && !(Cfg.BigTown && Map.Buildings[b].Kind == BuildingKind.Market)) return;
        if (!IsMarketDay(Tick)) { MarketOtherBuys++; return; }
        MarketDayBuys++;
        int day = Tick / TownClock.TicksPerDay;
        if (n.MarketBoughtDay != day) { n.MarketBoughtDay = day; n.MarketDaysSeen++; }
    }
}
