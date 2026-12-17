namespace Town.Sim;

/// <summary>
/// Stage 16.6 (research, Cfg.Barter with Cfg.Goods): a world without coins. Workers get 30% of what their workplace
/// holds of its output (capped per day) into their house; a person short of food that holds a surplus of some good goes
/// to the nearest market and looks, among those there, for a partner with food to spare who accepts that good: because
/// he wants it for use (direct) or because it is "easily saleable" in his memory (accepted in more than 60% of the
/// tries he remembers: indirect exchange, the start of a commodity money). Vendors trade from the market's stock.
/// </summary>
public sealed partial class TownSim
{
    static readonly Good[] Foods = [Good.Bread, Good.Meat, Good.Milk, Good.Eggs, Good.Vegetables, Good.Fruit, Good.Berries, Good.Mushrooms];
    static readonly Good[] Wares = [Good.Clothes, Good.Shoes, Good.Tools, Good.Pots, Good.Beer];
    const int FoodKeep = 4, WareKeep = 2;

    void BarterInit()
    {
        _barterRng = new Random(unchecked(Cfg.Seed * 15485863 + 11));
        _houseInv = new double[Map.Buildings.Count * GoodCount];
        _marketHeld = new double[Map.Buildings.Count * GoodCount];
        _tradeNext = new int[People.Count]; _tradeTries = new int[People.Count]; _tradeCool = new int[People.Count];
        foreach (var n in People) n.Money = 0;
    }

    void BarterGrow()
    {
        int need = Map.Buildings.Count * GoodCount;
        if (_houseInv.Length < need) { Array.Resize(ref _houseInv, need); Array.Resize(ref _marketHeld, need); }
        if (_tradeNext.Length < People.Count)
        {
            Array.Resize(ref _tradeNext, People.Count + 16); Array.Resize(ref _tradeTries, People.Count + 16); Array.Resize(ref _tradeCool, People.Count + 16);
        }
    }

    static bool ConsumerNeed(Good g) => Edible(g) || g is Good.Clothes or Good.Shoes or Good.Tools or Good.Pots or Good.Beer;

    bool IsInputOf(Job j, Good g)
    {
        if (j == Job.Baker) return g == Good.Grain;
        var r = Cfg.Crafts ? RecipeFor(j) : null;
        return r is not null && Array.IndexOf(r.In, g) >= 0;
    }

    double House(Npc n, Good g) => HouseInvAt(n.Home, g);

    double EdibleHouse(Npc n) { double s = 0; foreach (var g in Foods) s += House(n, g); return s; }

    bool IsVendorAt(Npc p, int b) => p.Job == Job.Vendor && p.Work == b && p.Inside == b && AtWorkHours(p);

    /// Does p want g for itself (use, or input of its job)?
    bool Wants(Npc p, Good g, int market)
    {
        if (IsVendorAt(p, market))
            return g == Good.Herbs && _marketHeld[market * GoodCount + (int)g] < 6 || !Edible(g) && ConsumerNeed(g) && _marketHeld[market * GoodCount + (int)g] < 6;
        double h = House(p, g);
        if (Edible(g)) return h < FoodKeep + 2;
        if (ConsumerNeed(g)) return h < WareKeep;
        return IsInputOf(p.Job, g) && h < 8;
    }

    /// What p can give away of g.
    double Spare(Npc p, Good g, int market)
    {
        if (IsVendorAt(p, market))
            return Edible(g) ? Math.Max(0, InvAt(market, g) - 1) : Math.Floor(_marketHeld[market * GoodCount + (int)g]);
        double h = House(p, g);
        double keep = Edible(g) ? FoodKeep : ConsumerNeed(g) ? WareKeep : IsInputOf(p.Job, g) ? 8 : 0;
        return Math.Floor(Math.Max(0, h - keep));
    }

    /// p's memory: was g accepted in more than 60% of at least 3 remembered tries?
    static bool Saleable(Npc p, Good g)
    {
        var m = p.Mem;
        for (int i = 0; i < m.Count; i++)
            if (m.Items[i].Kind == MemoKind.Outcome && m.Items[i].Subject == OutcomeBase + (int)g) return m.Items[i].Count >= 3 && m.Items[i].Value > 0.6f;
        return false;
    }

    /// One more try of g in p's memory: accepted (1) or refused (0); a running mean over the last 20 tries.
    void NoteAccept(Npc p, Good g, bool accepted)
    {
        var m = p.Mem;
        int subj = OutcomeBase + (int)g;
        for (int i = 0; i < m.Count; i++)
        {
            if (m.Items[i].Kind != MemoKind.Outcome || m.Items[i].Subject != subj) continue;
            int c = Math.Min(m.Items[i].Count + 1, 20);
            m.Items[i].Value += ((accepted ? 1f : 0f) - m.Items[i].Value) / c;
            m.Items[i].Count = Math.Min(m.Items[i].Count + 1, 1000);
            m.Items[i].ObservedAt = Tick;
            m.Items[i].Time = Tick;
            m.Items[i].Strength = (float)Math.Min(5, m.Effective(i, Tick) + 0.3);
            return;
        }
        m.Store(new Memo { Kind = MemoKind.Outcome, Subject = subj, Value = accepted ? 1f : 0f, Count = 1, ObservedAt = Tick, Source = -1 }, Tick);
    }

    // ------------------------------------------------------------------------------------------ cues and trading

    partial void BarterCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (!Cfg.Goods || Inv is null || n.IsStranger || !n.Alive || n.Id >= _tradeCool.Length) return;
        bool working = AtWorkHours(n);
        // Hungry with an empty pantry and food in the house: go home to eat.
        if (n.Hunger >= Cfg.HungryAt * 0.7 && n.Pantry == 0 && EdibleHouse(n) >= 1 && n.Inside != n.Home && n.Home >= 0 && n.Goal != Goal.Trade)
        {
            Set(n, Goal.Home, n.Home); handled = true; return;
        }
        if (n.Goal == Goal.Trade && n.GoalBuilding >= 0 && !night && Tick >= _tradeCool[n.Id]) { handled = true; return; }   // on the way (or at the market)
        if (night || Tick < _tradeCool[n.Id] || n.Home < 0) return;
        if (working && n.Hunger < Cfg.HungryAt) return;
        double have = n.Pantry + EdibleHouse(n);
        bool needFood = have < 3 && (n.Pantry == 0 || n.Hunger >= Cfg.HungryAt * 0.5);
        bool surplusX = false;
        for (int g = 0; g < GoodCount && !surplusX; g++) if (!Edible((Good)g) || have >= 3) surplusX |= Spare(n, (Good)g, -1) >= 1;
        bool seller = false;
        if (!needFood && !working && hour is >= 8 and < 20)
        {
            double spareFood = 0; foreach (var f in Foods) spareFood += Spare(n, f, -1);
            bool lacks = false; foreach (var w in Wares) lacks |= House(n, w) < 1;
            seller = spareFood >= 4 && lacks;
        }
        if (!(needFood && surplusX) && !seller) return;
        int mk = NearestOfKind(n.Home, BuildingKind.Market);
        if (mk < 0) return;
        if (n.Goal != Goal.Trade) n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"going to {BName(mk)} to trade", -1, mk));
        Set(n, Goal.Trade, mk); handled = true;
    }

    partial void BarterInside(Npc n, int b, ref bool handled)
    {
        if (!Cfg.Goods || Inv is null) return;
        if (b == n.Home && n.Pantry < Cfg.PantryMax && n.Home >= 0) { RefillPantry(n); return; }
        if (n.Goal != Goal.Trade || b != n.GoalBuilding || n.Id >= _tradeNext.Length) return;
        handled = true;
        n.Activity = Activity.Shopping;
        if (Tick < _tradeNext[n.Id]) return;
        _tradeNext[n.Id] = Tick + 3;
        if (TryTrade(n, b)) { _tradeTries[n.Id] = 0; }
        else if (++_tradeTries[n.Id] < 8) return;
        _tradeTries[n.Id] = 0;
        _tradeCool[n.Id] = Tick + (n.Pantry + EdibleHouse(n) >= 1 ? 120 : 240);
        Set(n, Goal.Home, n.Home); n.NextPlan = Tick;
    }

    void RefillPantry(Npc n)
    {
        foreach (var g in Foods)
        {
            if (n.Pantry >= Cfg.PantryMax) break;
            int i = n.Home * GoodCount + (int)g;
            if ((uint)i >= (uint)_houseInv.Length) return;
            while (n.Pantry < Cfg.PantryMax && _houseInv[i] >= 1) { _houseInv[i] -= 1; n.Pantry++; }
        }
    }

    /// One attempt of n at market b; true if it traded.
    bool TryTrade(Npc n, int b)
    {
        // Who is there: people on a trade errand, and the first vendor at work (he holds the market's stock).
        var here = _inside[b];
        Npc? vendor = null;
        var partners = new List<Npc>();
        foreach (int id in here)
        {
            var p = People[id];
            if (p.Id == n.Id || !p.Alive) continue;
            if (IsVendorAt(p, b)) { vendor ??= p; if (!ReferenceEquals(vendor, p)) continue; partners.Add(p); }
            else if (p.Goal == Goal.Trade && p.GoalBuilding == b && !p.IsStranger) partners.Add(p);
        }
        if (partners.Count == 0) return false;
        double have = n.Pantry + EdibleHouse(n);
        bool needFood = have < 3;
        // What n wants to get (food first when short), and what it can give.
        var gets = new List<Good>();
        if (needFood) gets.AddRange(Foods); else foreach (var w in Wares) if (House(n, w) < 1) gets.Add(w);
        if (gets.Count == 0) return false;
        var gives = new List<Good>();
        for (int g = 0; g < GoodCount; g++) if (Spare(n, (Good)g, -1) >= 1 && !(needFood && Edible((Good)g))) gives.Add((Good)g);
        if (!needFood) { gives.Clear(); for (int g = 0; g < GoodCount; g++) if (Edible((Good)g) && Spare(n, (Good)g, -1) >= 1) gives.Add((Good)g); }
        if (gives.Count == 0) return false;
        gives.Sort((a, c) => Spare(n, c, -1).CompareTo(Spare(n, a, -1)) is var r && r != 0 ? r : ((int)a).CompareTo((int)c));
        int start = n.Id % partners.Count;
        for (int k = 0; k < partners.Count; k++)
        {
            var p = partners[(start + k) % partners.Count];
            bool pv = IsVendorAt(p, b);
            foreach (var y in gets)
            {
                double sp = Spare(p, y, b);
                if (sp < 1) continue;
                foreach (var x in gives)
                {
                    if (x == y) continue;
                    bool wants = Wants(p, x, b);
                    bool saleable = !wants && Saleable(p, x);
                    if (!wants && !saleable)
                    {
                        if (_barterRng!.NextDouble() < 0.25) NoteAccept(p, x, false);   // the refusal is a try he remembers
                        continue;
                    }
                    double px = BasePriceOf(x), py = BasePriceOf(y);
                    double getQ = Math.Min(Math.Min(Spare(n, x, -1) * px / py, sp), 4);
                    getQ = Math.Floor(getQ);
                    if (getQ < 1) continue;
                    double giveQ = Math.Min(getQ * py / px, Spare(n, x, -1));
                    if (giveQ <= 0) continue;
                    if (!Exchange16(n, p, b, pv, x, giveQ, y, getQ, !wants)) continue;
                    return true;
                }
            }
        }
        return false;
    }

    bool Exchange16(Npc n, Npc p, int b, bool pVendor, Good x, double giveQ, Good y, double getQ, bool indirect)
    {
        int ni = n.Home * GoodCount, nx = ni + (int)x, ny = ni + (int)y;
        // The partner's side: where y is taken from and x goes.
        double took;
        if (pVendor) took = Edible(y) ? TakeInv(b, y, getQ) : TakeHeld(b, y, getQ);
        else { int pi = p.Home * GoodCount + (int)y; took = Math.Min(getQ, _houseInv[pi]); _houseInv[pi] -= took; }
        if (took <= 0) return false;
        if (took < getQ) giveQ = Math.Min(giveQ, giveQ * took / getQ);
        double gave = giveQ;
        if (pVendor)
        {
            if (Edible(x)) gave = AddInv(b, x, giveQ);
            else _marketHeld[b * GoodCount + (int)x] += giveQ;
        }
        else _houseInv[p.Home * GoodCount + (int)x] += giveQ;
        _houseInv[nx] -= gave;
        if (_houseInv[nx] < 1e-9) _houseInv[nx] = 0;
        _houseInv[ny] += took;
        BarterTrades++; BarterGivenBy[(int)x]++;
        if (indirect) { BarterIndirect++; BarterIndirectBy[(int)x]++; } else BarterDirect++;
        NoteAccept(n, x, true); NoteAccept(p, x, true);
        foreach (int id in _inside[b])   // those at the market see it
        {
            var o = People[id];
            if (o.Id == n.Id || o.Id == p.Id || !o.Alive || o.Goal != Goal.Trade) continue;
            NoteAccept(o, x, true);
        }
        n.Emo.V = Math.Min(1, n.Emo.V + 0.01);
        return true;
    }

    double TakeHeld(int b, Good g, double x)
    {
        int i = b * GoodCount + (int)g;
        double t = Math.Min(x, _marketHeld[i]);
        _marketHeld[i] -= t;
        return t;
    }

    // ------------------------------------------------------------------------------------------ once a day

    void BarterDay()
    {
        if (Inv is null) return;
        BarterGrow();
        int count = Map.Buildings.Count;
        var byB = new List<int>?[count];
        foreach (var n in People)
        {
            n.Money = 0;   // no coins anywhere (newcomers and strangers bring none)
            if (!n.Alive || n.IsStranger || n.Job == Job.None || n.Work < 0 || n.Work >= count || n.Home < 0) continue;
            (byB[n.Work] ??= new List<int>()).Add(n.Id);
        }
        var outs = new List<Good>();
        for (int b = 0; b < count; b++)
        {
            var w = byB[b];
            if (w is null) continue;
            outs.Clear();
            switch (Map.Buildings[b].Kind)
            {
                case BuildingKind.Farm: outs.AddRange([Good.Grain, Good.Vegetables, Good.Barley]); break;
                case BuildingKind.Orchard: outs.Add(Good.Fruit); break;
                case BuildingKind.ForagerHut: outs.AddRange([Good.Berries, Good.Mushrooms, Good.Herbs]); break;
                case BuildingKind.Bakery: outs.Add(Good.Bread); break;
                case BuildingKind.Butcher: outs.Add(Good.Meat); break;
                case BuildingKind.Market: outs.AddRange(Foods); break;
                case BuildingKind.Pasture: outs.AddRange([Good.Wool, Good.Milk, Good.Eggs, Good.Hide]); break;
                case BuildingKind.Yard: outs.AddRange([Good.Wood, Good.Stone]); break;
                case BuildingKind.Mine: outs.AddRange([Good.Ore, Good.Silver]); break;
                case BuildingKind.Brewery: outs.Add(Good.Beer); break;
            }
            if (Cfg.Crafts)
                foreach (int id in w) { var r = RecipeFor(People[id].Job); if (r is not null && !outs.Contains(r.Out)) outs.Add(r.Out); }
            foreach (var g in outs)
            {
                double total = Math.Min(0.3 * InvAt(b, g), 3.0 * w.Count);
                if (total < 1e-6) continue;
                double per = total / w.Count;
                foreach (int id in w)
                {
                    var n = People[id];
                    double t = TakeInv(b, g, per);
                    if (t > 0) _houseInv[n.Home * GoodCount + (int)g] += t;
                }
            }
            // Inputs of the job held at home go to the workplace.
            foreach (int id in w)
            {
                var n = People[id];
                for (int g = 0; g < GoodCount; g++)
                {
                    if (!IsInputOf(n.Job, (Good)g)) continue;
                    int hi = n.Home * GoodCount + g;
                    double h = _houseInv[hi];
                    if (h < 1e-9) continue;
                    double added = AddInv(b, (Good)g, Math.Min(h, 10));
                    _houseInv[hi] -= added;
                }
            }
        }
    }
}
