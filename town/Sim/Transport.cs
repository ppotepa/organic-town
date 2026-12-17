namespace Town.Sim;

/// <summary>
/// Stage 15.2 (lead): goods are carried by people (Cfg.Goods). Producers (farmers, orchardists, gatherers) carry one load a
/// day, in the last hour of their shift, from their workplace: grain to the nearest granary (a bakery when there is none),
/// food to their district's market (the market nearest their home in the big town), herbs to the market. A baker whose
/// bakery has less than a sack of grain (CarryMax) fetches grain during the shift from the granary with grain above its winter reserve
/// (nearest to the bakery), or else from the nearest grain farm's barn; at most two of its bakers at a time. A load is
/// Goal.Deliver to CarryTo; a fetch is Goal.Fetch to CarryFrom, then Deliver. Starving people eat first and carry on later.
/// A load not delivered after 8 hours goes back where it came from; a carrier who dies loses it (GoodsLost).
/// </summary>
public sealed partial class TownSim
{
    const double MinLoad = 5, BakeryLowGrain = 10;
    const int MaxFetchers = 2;
    const int StaleLoadTicks = 8 * 60;

    public long Deliveries, Fetches, FetchesFailed;

    partial void GoodsCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (n.IsStranger) return;
        // A load in hand: deliver it (unless starving: eat first, the load waits).
        if (n.CarryAmount > 0 && n.CarryTo >= 0)
        {
            if (Tick - n.CarrySince > StaleLoadTicks) { ReturnLoad(n); return; }
            if (n.Hunger >= Cfg.StarvingAt) return;
            Set(n, Goal.Deliver, n.CarryTo); handled = true; return;
        }
        // On the way to fetch.
        if (n.FetchWant > 0 && n.CarryFrom >= 0)
        {
            if (Tick - n.CarrySince > StaleLoadTicks || !AtWorkHours(n)) { EndFetch(n); return; }
            if (n.Hunger >= Cfg.StarvingAt) return;
            Set(n, Goal.Fetch, n.CarryFrom); handled = true; return;
        }
        if (Cfg.Horses && n.Job == Job.Carter) { CarterCues(n, ref handled); return; }   // 17.4 (Sim/Transport.Carts.cs)
        if (n.Work < 0 || !AtWorkHours(n)) return;
        var (_, end) = Shift(n.Job);

        if (n.Job == Job.Baker)
        {
            if (hour >= end - 1 || Map.Buildings[n.Work].Kind != BuildingKind.Bakery) return;
            StartFetch(n, Good.Grain, ref handled);
            return;
        }
        // Stage 18: a craft worker fetches the inputs of its recipe (Sim/Crafts.cs).
        if (Cfg.Crafts && hour < end - 1) { CraftFetch(n, ref handled); if (handled) return; }
        // Producers: one load a day in the last hour of the shift, from the workplace to where the good is used or sold.
        if (hour == end - 1 && n.Inside == n.Work && n.CarryDay != Tick / TownClock.TicksPerDay && Produces(n.Job))
            StartDelivery(n, ref handled);
    }

    /// Jobs that carry what their workplace makes to somewhere else (stage 15: field, orchard, woods; 17: herds; 18: crafts).
    static bool Produces(Job j) => j is Job.Farmer or Job.Orchardist or Job.Gatherer or Job.Herder or Job.Miner
        or Job.Weaver or Job.Tanner or Job.Brewer;

    /// The good this producer's workplace holds most of, if it is a load's worth, goes out.
    void StartDelivery(Npc n, ref bool handled)
    {
        int w = n.Work;
        Good best = Good.Grain; double amt = 0;
        if (n.Job == Job.Farmer && InvAt(w, CropFor(n)) >= MinLoad) { best = CropFor(n); amt = InvAt(w, best); }   // a farmer carries its own crop first
        else
            for (int gi = 0; gi < GoodCount; gi++)
            {
                double v = InvAt(w, (Good)gi);
                if (v > amt && DestinationFor(n, (Good)gi) is int d && d >= 0 && d != w) { amt = v; best = (Good)gi; }
            }
        if (amt < MinLoad) return;
        int to = DestinationFor(n, best);
        if (to < 0 || to == w) return;
        double take = TakeInv(w, best, Math.Min(LoadMax(n), amt));
        n.CarryGood = best; n.CarryAmount = take; n.CarryFrom = w; n.CarryTo = to; n.CarrySince = Tick;
        n.CarryDay = Tick / TownClock.TicksPerDay;
        n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"carrying {take:F0} {best.ToString().ToLowerInvariant()} to {BName(to)}", -1, to));
        Set(n, Goal.Deliver, to); handled = true;
    }

    /// Where a good from n's workplace goes; -1 when it stays there (sold there, or no one uses it).
    int DestinationFor(Npc n, Good g)
    {
        int w = n.Work;
        if (IsFoodShop(w) && Edible(g)) return -1;   // a shop's own wares stay in the shop
        switch (g)
        {
            case Good.Grain:
                int gr = NearestOfKind(w, BuildingKind.Granary);
                return gr >= 0 ? gr : NearestOfKind(w, BuildingKind.Bakery);
            case Good.Vegetables or Good.Fruit or Good.Berries or Good.Mushrooms or Good.Herbs or Good.Milk or Good.Eggs or Good.Meat:
                return Cfg.BigTown ? MarketForFarmer(n) : NearestOfKind(w, BuildingKind.Market);
            case Good.Barley: return NearestOfKind(w, BuildingKind.Brewery);
            case Good.Hay: return NearestOfKind(w, BuildingKind.Stable);
            case Good.Beer: return NearestOfKind(w, BuildingKind.Tavern);
            case Good.Wool: return OrExchange(NearestCraft(w, Craft.Weaver), w);
            case Good.Hide: return OrExchange(NearestCraft(w, Craft.Tannery), w);
            case Good.Leather: return NearestCraft(w, Craft.Shoemaker);
            case Good.Cloth: return NearestCraft(w, Craft.Tailor);
            case Good.Ore: return OrExchange(NearestCraft(w, Craft.Smithy), w);
            default: return -1;   // bread, clothes, shoes, tools, weapons, pots: sold where made; wood, stone, clay, silver: kept
        }
    }

    int OrExchange(int b, int from) => b >= 0 ? b : NearestOfKind(from, BuildingKind.Exchange);

    /// A worker fetches good g for its workplace while the workplace holds less than a sack of it; at most MaxFetchers of
    /// its workers on the way at once (lead, after the first goods-dev run: one fetcher at a time below 10 grain baked a
    /// third of the bread while the granaries filled). Sources: any placed building other than houses and the workplace,
    /// not of the same kind and craft (a shoemaker does not take another shoemaker's leather), not a shop's own food;
    /// grain at a granary only above its winter reserve; a granary before a farm, the exchange last.
    void StartFetch(Npc n, Good g, ref bool handled)
    {
        int dest = n.Work;
        double have = InvAt(dest, g);
        if (have >= Math.Max(BakeryLowGrain, Cfg.CarryMax) || InvCap(dest, g) <= have) return;
        int onTheWay = 0;
        foreach (var o in People)
            if (o.Alive && o.Id != n.Id && o.CarryTo == dest && (o.FetchWant > 0 || o.CarryAmount > 0 && o.CarryGood == g)) onTheWay++;
        if (onTheWay >= MaxFetchers) return;
        int src = -1, bd = int.MaxValue;
        var bk = Map.Buildings[dest];
        foreach (var b in Map.Buildings)
        {
            if (!b.Placed || b.Id == dest || b.Kind == BuildingKind.House) continue;
            if (b.Kind == bk.Kind && CraftAt(b.Id) == CraftAt(dest)) continue;
            if (IsFoodShop(b.Id) && Edible(g)) continue;
            double avail = Available(b.Id, g);
            if (avail < MinLoad) continue;
            int d = Math.Abs(b.DoorX - bk.DoorX) + Math.Abs(b.DoorY - bk.DoorY) + (b.Kind == BuildingKind.Farm ? 40 : b.Kind == BuildingKind.Exchange ? 80 : 0);
            if (d < bd) { bd = d; src = b.Id; }
        }
        if (src < 0) return;
        n.FetchWant = LoadMax(n); n.CarryGood = g; n.CarryFrom = src; n.CarryTo = dest; n.CarrySince = Tick;
        n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"fetching {g.ToString().ToLowerInvariant()} from {BName(src)}", -1, src));
        Set(n, Goal.Fetch, src); handled = true;
    }

    /// How much n can carry in one load: a sack (CarryMax), or a cart with Horses (Sim/Transport.Carts.cs, 17.4).
    double LoadMax(Npc n)
    {
        double max = Cfg.CarryMax;
        if (Cfg.Horses) CartCapacity(n, ref max);
        return max;
    }

    /// What may be taken of g at building b (a granary keeps its winter reserve of grain).
    double Available(int b, Good g) => g == Good.Grain && Map.Buildings[b].Kind == BuildingKind.Granary ? GranaryAvailable(b) : InvAt(b, g);

    partial void GoodsArrive(Npc n, int b, ref bool handled)
    {
        if (n.Goal == Goal.Deliver && b == n.CarryTo && n.CarryAmount > 0)
        {
            double put = AddInv(b, n.CarryGood, n.CarryAmount);
            if (Cfg.ClosedMoney && put > 0) PayDelivery(n, n.CarryFrom, b, n.CarryGood, put);   // stage 16.1: the receiver pays the supplier
            double rest = n.CarryAmount - put;
            if (rest > 1e-9 && n.CarryFrom >= 0) AddInv(n.CarryFrom, n.CarryGood, rest);   // no room: it goes back to where it came from
            n.AddEvent(new NpcEvent(Tick, EventKind.Worked, $"delivered {put:F0} {n.CarryGood.ToString().ToLowerInvariant()} to {BName(b)}", -1, b));
            Deliveries++;
            if (Cfg.Horses) CartArrived(n, b);   // 17.4: delivery times with and without carts
            ClearLoad(n);
            n.Goal = Goal.None; n.NextPlan = Tick; handled = true;
        }
        else if (n.Goal == Goal.Fetch && b == n.CarryFrom && n.FetchWant > 0)
        {
            var g = n.CarryGood;
            double take = TakeInv(b, g, Math.Min(n.FetchWant, Available(b, g)));
            int to = n.CarryTo;
            n.FetchWant = 0;
            if (take > 0)
            {
                n.CarryAmount = take; n.CarrySince = Tick;
                n.AddEvent(new NpcEvent(Tick, EventKind.Worked, $"took {take:F0} {g.ToString().ToLowerInvariant()} at {BName(b)}", -1, b));
                Fetches++;
                Set(n, Goal.Deliver, to);
            }
            else
            {
                n.AddEvent(new NpcEvent(Tick, EventKind.SoldOut, $"no {g.ToString().ToLowerInvariant()} to take at {BName(b)}", -1, b));
                FetchesFailed++;
                EndFetch(n);
                n.Goal = Goal.None; n.NextPlan = Tick;
            }
            handled = true;
        }
    }

    void EndFetch(Npc n) => ClearLoad(n);

    void ReturnLoad(Npc n)
    {
        if (n.CarryFrom >= 0) AddInv(n.CarryFrom, n.CarryGood, n.CarryAmount);
        else GoodsLost[(int)n.CarryGood] += n.CarryAmount;
        EndFetch(n);
    }

    void ClearLoad(Npc n)
    {
        n.CarryAmount = 0; n.CarryTo = -1; n.CarryFrom = -1; n.CarrySince = -1; n.FetchWant = 0;
    }

    /// Midnight: loads of the dead are lost.
    partial void TransportDay()
    {
        foreach (var n in People)
        {
            if (n.Alive || n.CarryAmount <= 0 && n.FetchWant <= 0) continue;
            GoodsLost[(int)n.CarryGood] += n.CarryAmount;
            EndFetch(n);
        }
    }
}
