namespace Town.Sim;

/// <summary>Per-NPC theft state (stage 9.1).</summary>
public sealed partial class Npc
{
    public int Thefts;
    /// What the NPC is on its way to steal: kind (−1 = none), the building, and the tick the plan lapses.
    public int TheftKind = -1, TheftBuilding = -1, TheftUntil;
}

/// <summary>
/// Stage 9.1: theft and guilt (Cfg.Theft, Cfg.Conscience). A hungry NPC with an empty pantry and no money may pick an
/// empty house, a busy food shop or a crowded street; the theft is carried out on arrival. Crime is numbers only.
/// </summary>
public sealed partial class TownSim
{
    public int PantryThefts, ShopThefts, Pickpockets;

    Random? _crimeRng;
    readonly List<int> _crimeNear = new();
    const int TkPantry = 0, TkShop = 1, TkPocket = 2, TheftPlanTicks = 180;

    /// Packet 9.4 adds the risk of arrests the NPC knows of.
    partial void RiskFromJustice(Npc n, ref double risk);

    bool TheftNeed(Npc n) =>
        n.Alive && n.Hunger >= Cfg.HungryAt && n.Pantry == 0 && n.Money < Cfg.Price && (n.Age < 0 || n.Age >= 14)
        && n.JailUntil < Tick && n.Guilt < 40;

    double PerceivedRisk(Npc n)
    {
        double r = 0.1;
        int inc = 0;
        for (int i = 0; i < n.Mem.Count && inc < 3; i++) if (n.Mem.Items[i].Kind == MemoKind.Incident) inc++;
        r += 0.1 * inc;
        if (Cfg.Police && Cfg.PoliceVisible)
        {
            PeopleNear(n.X, n.Y, 8, _crimeNear);
            foreach (int id in _crimeNear) if (People[id].Job == Job.Guard) { r += 0.3; break; }
        }
        RiskFromJustice(n, ref r);
        return Math.Clamp(r, 0, 0.95);
    }

    (int X, int Y) CrimePos(Npc n) => n.Inside >= 0 ? (Map.Buildings[n.Inside].DoorX, Map.Buildings[n.Inside].DoorY) : (n.X, n.Y);

    /// Target as in the spec: (a) an empty house with food and no dog, (b) a busy food shop with stock, (c) a pickpocket attempt.
    (int Kind, int Building) ChooseTheftTarget(Npc n)
    {
        var (px, py) = CrimePos(n);
        int best = -1, bestD = int.MaxValue;
        foreach (var h in Map.OfKind(BuildingKind.House))
        {
            if (h.Id == n.Home) continue;
            int d = Math.Abs(h.DoorX - px) + Math.Abs(h.DoorY - py);
            if (d >= bestD || !HouseRobbable(h.Id, n)) continue;
            best = h.Id; bestD = d;
        }
        if (best >= 0) return (TkPantry, best);
        bestD = int.MaxValue;
        foreach (int s in FoodShops)
        {
            var b = Map.Buildings[s];
            int d = Math.Abs(b.DoorX - px) + Math.Abs(b.DoorY - py);
            if (d < bestD && ShopRobbable(s, n)) { best = s; bestD = d; }
        }
        if (best >= 0) return (TkShop, best);
        return (TkPocket, Cfg.BigTown ? MarketNearTile(px, py) : Market);
    }

    bool HouseRobbable(int house, Npc thief)
    {
        bool food = false;
        foreach (var o in People)
        {
            if (!o.Alive || o.Home != house || o.Id == thief.Id) continue;
            if (o.Inside == house) return false;
            if (o.Pantry >= 1) food = true;
        }
        if (!food) return false;
        bool dog = false; DogAt(house, ref dog);
        return !dog;
    }

    bool ShopRobbable(int shop, Npc thief)
    {
        if (Stock[shop] < 1) return false;
        int others = 0;
        foreach (int id in _inside[shop]) if (id != thief.Id) others++;
        return others >= 2;
    }

    void SetTheftTarget(Npc n, (int Kind, int Building) t)
    {
        n.TheftKind = t.Kind; n.TheftBuilding = t.Building; n.TheftUntil = Tick + TheftPlanTicks;
        Set(n, Goal.Home, t.Building);
    }

    partial void CrimeCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (Cfg.Policy == PolicyKind.Brain) return;   // the brain decides through Option.Steal
        if (!TheftNeed(n)) { n.TheftKind = -1; return; }
        if (n.TheftKind >= 0 && Tick < n.TheftUntil) { Set(n, Goal.Home, n.TheftBuilding); handled = true; return; }
        n.TheftKind = -1;
        _crimeRng ??= new Random(unchecked(Cfg.Seed * 141650939 + 61));
        double risk = PerceivedRisk(n);
        double p = (1 - n.Patience) * (n.Hunger / 100) * (1 - risk) * (Cfg.Conscience ? 1 - 0.8 * n.P.C : 1);
        if (_crimeRng.NextDouble() >= p) return;
        SetTheftTarget(n, ChooseTheftTarget(n));
        handled = true;
    }

    partial void AddCrimeOptions(Npc n, List<Option> options)
    {
        if (TheftNeed(n)) options.Add(Option.Steal);
    }

    partial void DoSteal(Npc n) => SetTheftTarget(n, ChooseTheftTarget(n));

    partial void OptionDrive(Npc n, Option o, ref double drive)
    {
        switch (o)
        {
            case Option.Steal:
                drive = (1 - n.Patience) * 2 * n.Hunger / 100 - 2 * PerceivedRisk(n) - (Cfg.Conscience ? 2 * n.P.C : 0);
                break;
            case Option.Save: if (Saving(n)) drive = 0.5 * n.Patience; break;
            case Option.Build: if (OwnOpenSite(n) != null) drive = 1.0; break;
        }
    }

    const double GuildDecay = 0.99975939;   // 0.5 ^ (1 / 2880): half-life of 2 days

    partial void CrimeStep(Npc n)
    {
        if (!n.Alive) return;
        if (n.Guilt > 0)
        {
            n.Guilt *= GuildDecay;
            if (n.Guilt > 10) n.Emo.V = Math.Max(-1, n.Emo.V - 0.00001 * n.Guilt);
            else if (n.Guilt < 0.01) n.Guilt = 0;
        }
        if (n.TheftKind < 0) return;
        if (Tick >= n.TheftUntil || !TheftNeed(n)) { n.TheftKind = -1; return; }
        int tb = n.TheftBuilding;
        switch (n.TheftKind)
        {
            case TkPantry:
                if (n.Inside != tb) return;
                TakeFromPantry(n, tb);
                break;
            case TkShop:
                if (n.Inside != tb) return;
                if (!ShopRobbable(tb, n)) { n.TheftKind = -1; return; }
                Stock[tb] -= 1; n.Pantry++; ShopThefts++;
                FinishTheft(n, IncidentKind.ShopTheft, -1, tb, 1, $"took food from the {BName(tb)}");
                break;
            default:
                if (n.Inside >= 0) { n.TheftKind = -1; return; }   // went indoors without a chance: the attempt lapses
                if (CountNear(n.X, n.Y, 3) < 3) return;
                PeopleNear(n.X, n.Y, 3, _crimeNear);
                Npc? victim = null; int seen = 0;
                foreach (int id in _crimeNear)
                {
                    var o = People[id];
                    if (id == n.Id || o.Money < 1) continue;
                    if (_crimeRng!.Next(++seen) == 0) victim = o;   // uniform pick, reservoir sampling
                }
                if (victim == null) return;
                double take = Math.Min(2, victim.Money);
                victim.Money -= take; n.Money += take; Pickpockets++;
                FinishTheft(n, IncidentKind.Pickpocket, victim.Id, -1, take, "picked a pocket in the street");
                break;
        }
    }

    void TakeFromPantry(Npc n, int house)
    {
        Npc? from = null;
        foreach (var o in People)
        {
            if (!o.Alive || o.Home != house || o.Id == n.Id) continue;
            if (o.Inside == house || o.Pantry < 1) { if (o.Inside == house) { n.TheftKind = -1; return; } continue; }
            if (from == null || o.Pantry > from.Pantry) from = o;
        }
        if (from == null) { n.TheftKind = -1; return; }
        from.Pantry--; n.Pantry++; PantryThefts++;
        FinishTheft(n, IncidentKind.PantryTheft, from.Id, house, 1, $"took food from {BName(house)}");
    }

    void FinishTheft(Npc n, IncidentKind kind, int victim, int building, double amount, string text)
    {
        n.Thefts++; n.TheftKind = -1; n.TheftBuilding = -1;
        ReportIncident(kind, n, victim, building, amount);
        n.AddEvent(new NpcEvent(Tick, EventKind.Felt, text, -1, building));
        if (Cfg.Conscience) n.Guilt += 30 * (0.5 + n.P.C);
    }
}
