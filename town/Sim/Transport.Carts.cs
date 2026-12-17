namespace Town.Sim;

/// <summary>
/// Stage 17.4 (Cfg.Horses): stables, horses, carters, hay. Each placed Stable has 4 horses (numbers, not Animal objects);
/// a horse eats 1 Hay a day from its stable (HorsesDay), a hungry one is weak (the stable's carters ride at speed 1).
/// Carters (2 per stable, the Smith share) take jobs from a queue found by scanning: a building with more than 20 of a
/// good whose destination is elsewhere, or a bakery with less than a sack of grain. A job is a Fetch of up to 50 to the
/// destination, then Deliver, so payment and arrival work as in Transport.cs. A carter on a job with a fed horse, and the
/// owner of a horse on a trip over 30 tiles, make a second step in the same tick on road, bridge and trail tiles (Walk).
/// </summary>
public sealed partial class TownSim
{
    const int HorsesPerStable = 4, CartLoad = 50, CarterQueueMin = 20, HorsePrice = 150, RiderMoney = 300, RiderTrip = 30, HorsesForSale = 2;
    const double HayStart = 60;

    int[] _stableIds = [];
    /// Per stable (parallel to _stableIds): horses, horses fed today, horses still for sale.
    int[] _stHorses = [], _stFed = [], _stForSale = [];
    bool _riding2;

    /// Public, read-only.
    public IReadOnlyList<int> StableIds => _stableIds;
    public int HorsesAt(int stable) { int i = Array.IndexOf(_stableIds, stable); return i < 0 ? 0 : _stHorses[i]; }
    public int HorsesFedAt(int stable) { int i = Array.IndexOf(_stableIds, stable); return i < 0 ? 0 : _stFed[i]; }
    public int HorsesHungryAt(int stable) => HorsesAt(stable) - HorsesFedAt(stable);
    public long CartTrips, OtherTrips, CartTripTicks, OtherTripTicks, CartBakeryTrips, OtherBakeryTrips, CartBakeryTicks, OtherBakeryTicks;
    public long HorseDaysFed, HorseDaysHungry, HorsesBought;
    public double MeanDeliveryTicksCart => CartTrips == 0 ? 0 : (double)CartTripTicks / CartTrips;
    public double MeanDeliveryTicksOther => OtherTrips == 0 ? 0 : (double)OtherTripTicks / OtherTrips;
    public double MeanBakeryTicksCart => CartBakeryTrips == 0 ? 0 : (double)CartBakeryTicks / CartBakeryTrips;
    public double MeanBakeryTicksOther => OtherBakeryTrips == 0 ? 0 : (double)OtherBakeryTicks / OtherBakeryTrips;
    public int Riders { get { int c = 0; foreach (var n in People) if (n.Alive && n.OwnsHorse) c++; return c; } }

    /// 17.4: 2 carters per stable, taken from the Smith share (at least 3 smiths stay).
    static void CarterJobs(List<(Job, int)> jobs, int[] stables)
    {
        foreach (int s in stables)
            for (int k = 0; k < 2; k++)
            {
                int smiths = 0; foreach (var x in jobs) if (x.Item1 == Job.Smith) smiths++;
                int i = smiths > 3 ? jobs.FindLastIndex(x => x.Item1 == Job.Smith) : -1;
                if (i >= 0) jobs[i] = (Job.Carter, s);
            }
    }

    /// 17.4 (big town): the carters, taken from the Smith share; the workplaces are given by AssignBigWorkplaces.
    static void TakeCarterJobs(List<(Job, int)> jobs, int carters)
    {
        for (int k = 0; k < carters; k++)
        {
            int smiths = 0; foreach (var x in jobs) if (x.Item1 == Job.Smith) smiths++;
            if (smiths <= 3) return;
            jobs[jobs.FindLastIndex(x => x.Item1 == Job.Smith)] = (Job.Carter, -1);
        }
    }

    partial void HorsesInit()
    {
        var l = new List<int>();
        foreach (var b in Map.OfKind(BuildingKind.Stable)) if (b.Placed) l.Add(b.Id);
        _stableIds = l.ToArray();
        _stHorses = new int[l.Count]; _stFed = new int[l.Count]; _stForSale = new int[l.Count];
        for (int i = 0; i < l.Count; i++)
        {
            _stHorses[i] = HorsesPerStable; _stFed[i] = HorsesPerStable; _stForSale[i] = HorsesForSale;
            AddInv(l[i], Good.Hay, HayStart);
        }
    }

    partial void HorsesDay()
    {
        for (int i = 0; i < _stableIds.Length; i++)
        {
            int fed = 0;
            for (int h = 0; h < _stHorses[i]; h++)
                if (TakeInv(_stableIds[i], Good.Hay, 1) >= 1 - 1e-9) fed++;
            _stFed[i] = fed;
            HorseDaysFed += fed; HorseDaysHungry += _stHorses[i] - fed;
        }
        if (!Cfg.ClosedMoney) return;
        foreach (var n in People)   // a person with money buys a horse at the nearest stable (once)
        {
            if (!n.Alive || n.OwnsHorse || n.IsStranger || n.Money <= RiderMoney) continue;
            if (IsChild(n)) continue;
            int s = NearestStableIndex(n);
            if (s < 0 || _stForSale[s] <= 0) continue;
            n.Money -= HorsePrice; TillOf(_stableIds[s]) += HorsePrice;
            _stForSale[s]--; n.OwnsHorse = true; HorsesBought++;
            n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"bought a horse at {BName(_stableIds[s])}", -1, _stableIds[s]));
        }
    }

    int NearestStableIndex(Npc n)
    {
        if (_stableIds.Length == 0 || n.Home < 0) return -1;
        var h = Map.Buildings[n.Home];
        int best = -1, bd = int.MaxValue;
        for (int i = 0; i < _stableIds.Length; i++)
        {
            var s = Map.Buildings[_stableIds[i]];
            int d = Math.Abs(s.DoorX - h.DoorX) + Math.Abs(s.DoorY - h.DoorY);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    partial void CartCapacity(Npc n, ref double max)
    {
        if (n.Job == Job.Carter) max = CartLoad;
    }

    // ------------------------------------------------------------ riding (second step in Walk)

    /// Does n ride now: a carter on a job whose stable has a fed horse, or a horse owner on a trip over 30 tiles.
    bool Riding(Npc n)
    {
        if (n.Job == Job.Carter && (n.FetchWant > 0 || n.CarryAmount > 0))
        {
            int i = n.Work < 0 ? -1 : Array.IndexOf(_stableIds, n.Work);
            return i >= 0 && _stFed[i] > 0;
        }
        return n.OwnsHorse && n.TripBudget != 400 && (n.TripBudget - 30) / 2 > RiderTrip;
    }

    bool OnRoad(Npc n) => Map[n.X, n.Y] is Tile.Road or Tile.Bridge || Map.IsTrail(n.X, n.Y);

    /// Called from Walk after a normal step: one more step this tick when riding and standing on a road.
    bool RideAgain(Npc n) => Cfg.Horses && !_riding2 && n.Inside < 0 && n.GoalBuilding >= 0 && n.TripTo == n.GoalBuilding && OnRoad(n) && Riding(n);

    // ------------------------------------------------------------ carters' queue

    /// A carter's cue (from GoodsCues, with no load in hand): take the best job, or none.
    void CarterCues(Npc n, ref bool handled)
    {
        if (n.Work < 0 || !AtWorkHours(n) || n.Hunger >= Cfg.StarvingAt) return;
        // 1. a bakery short of grain, from the granary (above its reserve), else the nearest farm with grain.
        int bestSrc = -1, bestDst = -1; Good bestG = Good.Grain; double bestScore = 0;
        foreach (var bk in Map.Buildings)
        {
            if (!bk.Placed || bk.Kind != BuildingKind.Bakery) continue;
            double have = InvAt(bk.Id, Good.Grain);
            if (have >= Math.Max(BakeryLowGrain, Cfg.CarryMax) || InvCap(bk.Id, Good.Grain) <= have || OnTheWay(n, bk.Id, Good.Grain) >= MaxFetchers) continue;
            int src = -1, bd = int.MaxValue;
            foreach (var b in Map.Buildings)
            {
                if (!b.Placed || b.Id == bk.Id || b.Kind is not (BuildingKind.Granary or BuildingKind.Farm)) continue;
                double avail = Available(b.Id, Good.Grain);
                if (avail < MinLoad) continue;
                int d = Math.Abs(b.DoorX - bk.DoorX) + Math.Abs(b.DoorY - bk.DoorY) + (b.Kind == BuildingKind.Farm ? 40 : 0);
                if (d < bd) { bd = d; src = b.Id; }
            }
            if (src < 0) continue;
            double score = 1000 - have;   // bakeries first, the emptiest first
            if (score > bestScore) { bestScore = score; bestSrc = src; bestDst = bk.Id; bestG = Good.Grain; }
        }
        // 2. a building holding more than 20 of a good that goes elsewhere.
        if (bestSrc < 0)
            foreach (var b in Map.Buildings)
            {
                if (!b.Placed || b.Kind is not (BuildingKind.Farm or BuildingKind.Pasture or BuildingKind.Workshop or BuildingKind.Orchard
                    or BuildingKind.ForagerHut or BuildingKind.Mine or BuildingKind.Brewery)) continue;
                for (int gi = 0; gi < GoodCount; gi++)
                {
                    double v = InvAt(b.Id, (Good)gi);
                    if (v <= CarterQueueMin || v <= bestScore) continue;
                    int to = DestinationFrom(n, b.Id, (Good)gi);
                    if (to < 0 || to == b.Id || InvCap(to, (Good)gi) - InvAt(to, (Good)gi) < MinLoad) continue;
                    if (CarterTaken(n, b.Id, (Good)gi)) continue;
                    bestScore = v; bestSrc = b.Id; bestDst = to; bestG = (Good)gi;
                }
            }
        if (bestSrc < 0) return;
        n.FetchWant = LoadMax(n); n.CarryGood = bestG; n.CarryFrom = bestSrc; n.CarryTo = bestDst; n.CarrySince = Tick;
        n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"cart: {bestG.ToString().ToLowerInvariant()} from {BName(bestSrc)} to {BName(bestDst)}", -1, bestSrc));
        Set(n, Goal.Fetch, bestSrc); handled = true;
    }

    int OnTheWay(Npc n, int dest, Good g)
    {
        int c = 0;
        foreach (var o in People)
            if (o.Alive && o.Id != n.Id && o.CarryTo == dest && (o.FetchWant > 0 || o.CarryAmount > 0 && o.CarryGood == g)) c++;
        return c;
    }

    bool CarterTaken(Npc n, int src, Good g)
    {
        foreach (var o in People)
            if (o.Alive && o.Id != n.Id && o.Job == Job.Carter && o.CarryFrom == src && o.CarryGood == g && (o.FetchWant > 0 || o.CarryAmount > 0)) return true;
        return false;
    }

    /// Where good g of building src goes (as DestinationFor does for a worker there).
    int DestinationFrom(Npc n, int src, Good g)
    {
        if (Cfg.BigTown && g is Good.Vegetables or Good.Fruit or Good.Berries or Good.Mushrooms or Good.Herbs or Good.Milk or Good.Eggs or Good.Meat
            && !(IsFoodShop(src) && Edible(g)))
            return MarketOf(src);
        int w = n.Work;
        n.Work = src;
        try { return DestinationFor(n, g); } finally { n.Work = w; }
    }

    /// A delivery arrived (from GoodsArrive): ticks from load to arrival, with and without carts.
    internal void CartArrived(Npc n, int b)
    {
        if (n.CarrySince < 0) return;
        long t = Tick - n.CarrySince;
        bool bakery = Map.Buildings[b].Kind == BuildingKind.Bakery;
        if (n.Job == Job.Carter) { CartTrips++; CartTripTicks += t; if (bakery) { CartBakeryTrips++; CartBakeryTicks += t; } }
        else { OtherTrips++; OtherTripTicks += t; if (bakery) { OtherBakeryTrips++; OtherBakeryTicks += t; } }
    }

    // ------------------------------------------------------------ hash

    internal void HashHorses(Action<double> d, Action<long> i)
    {
        for (int k = 0; k < _stableIds.Length; k++) { i(_stableIds[k]); i(_stHorses[k]); i(_stFed[k]); i(_stForSale[k]); }
        i(CartTrips); i(OtherTrips); i(CartTripTicks); i(OtherTripTicks);
        i(CartBakeryTrips); i(OtherBakeryTrips); i(CartBakeryTicks); i(OtherBakeryTicks);
        i(HorseDaysFed); i(HorseDaysHungry); i(HorsesBought);
        foreach (var n in People) i(n.OwnsHorse ? 1 : 0);
    }
}
