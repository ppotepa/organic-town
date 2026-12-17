namespace Town.Sim;

/// <summary>
/// Stage 18.2 (lead): buying goods other than food (Cfg.Crafts or Cfg.Wear). Food keeps its old path (ChooseShop, Shop),
/// so nothing changes for it. A person who needs clothes, shoes, a tool or a weapon (Sim/Wear.cs) and can pay goes, out
/// of working hours and not hungry, to the workshop that makes it (or the exchange), chosen by distance and by what it
/// remembers of that place having goods. On arrival it buys one piece from the workshop's inventory at the good's price
/// (x the food price level with MarketPrices); the money goes into the workshop's till (ClosedMoney). Tools are paid by
/// the workplace's till when it can (ClosedMoney), a guard's weapon by the treasury when it can. A wasted trip (sold out,
/// cannot pay) means no trip for that day. Price memos are not written for goods (they are about food portions).
/// </summary>
public sealed partial class TownSim
{
    public long CraftSales;
    public double CraftSalesValue;
    public int ClothesBought, ShoesBought, ToolsBought, WeaponsBought, PotsBought, GoodsTripsWasted;
    int[] _housePots = [];

    /// Pots in a house (18.6): a house with a pot keeps 3 more portions in its pantry.
    public int HousePots(int house) => (uint)house < (uint)_housePots.Length ? _housePots[house] : 0;

    /// The pantry's room: Cfg.PantryMax, +3 in a house with a pot (Crafts).
    public int PantryCap(Npc n) => Cfg.PantryMax + (Cfg.Crafts && HousePots(n.Home) > 0 ? 3 : 0);

    /// The price of one piece of g at the town's base level.
    public static double BasePriceOf(Good g) => g switch
    {
        Good.Clothes => 24, Good.Shoes => 16, Good.Tools => 20, Good.Weapons => 30, Good.Pots => 6,
        Good.Cloth => 8, Good.Leather => 5, Good.Ore => 2, Good.Wool => 2, Good.Hide => 3, Good.Beer => 1,
        Good.Silver => 50, Good.Clay => 0.5, Good.Barley => 1, Good.Wood => 1, Good.Stone => 1,
        _ => 2,
    };

    /// The price now: the base price times the food price level against the starting price (MarketPrices), else the base.
    public double PriceOf(Good g) => BasePriceOf(g) * (Cfg.MarketPrices ? PriceLevel / Math.Max(0.01, Cfg.Price) : 1);

    /// Does building b sell good g to people? The workshop that makes it, and the exchange.
    bool SellsGood(int b, Good g)
    {
        if (Map.Buildings[b].Kind == BuildingKind.Exchange) return true;
        var c = CraftAt(b);
        return g switch
        {
            Good.Clothes => c == Craft.Tailor,
            Good.Shoes => c == Craft.Shoemaker,
            Good.Tools or Good.Weapons => c == Craft.Smithy,
            Good.Pots => c == Craft.Potter,
            _ => false,
        };
    }

    /// The generalised ChooseShop for a good: distance and the memory of the place having goods. -1 if none sells it.
    /// (Workshop visits store no Stock memo, so that talk about food shops is not crowded out (review); the belief is 0.5
    /// and the day-long pause after a wasted trip keeps people from walking there again and again.)
    int ChooseShopFor(Npc n, Good g)
    {
        int best = -1; double bs = double.MinValue;
        foreach (var b in Map.Buildings)
        {
            if (!b.Placed || !SellsGood(b.Id, g)) continue;
            double had = n.Mem.BeliefFor(b.Id)?.Result ?? 0.5;
            double s = 3 * (had - 0.5) - 0.02 * (Math.Abs(b.DoorX - n.X) + Math.Abs(b.DoorY - n.Y));
            if (s > bs) { bs = s; best = b.Id; }
        }
        return best;
    }

    /// What this person needs most now, if anything (Wear).
    bool NeedsGood(Npc n, out Good g)
    {
        g = Good.Clothes;
        if (Cfg.Crafts && n.Home >= 0 && HousePots(n.Home) == 0 && (n.Age < 0 || n.Age >= 18)) { g = Good.Pots; return true; }   // 18.6
        if (!Cfg.Wear) return false;
        if (n.Clothes < ClothesBuyAt) { g = Good.Clothes; return true; }
        if (n.Shoes < ShoesBuyAt) { g = Good.Shoes; return true; }
        if (UsesTools(n.Job) && n.Tool < ToolBuyAt) { g = Good.Tools; return true; }
        if (!n.Armed && (n.Job == Job.Guard || n.Stats.HuntsWon >= 2)) { g = Good.Weapons; return true; }
        return false;
    }

    /// Who pays for n's piece of g: a building's till (>= 0), the treasury (-1) or n itself (-2).
    int PayerFor(Npc n, Good g, double price)
    {
        if (g == Good.Tools && Cfg.ClosedMoney && n.Work >= 0 && TillOf(n.Work) >= price) return n.Work;
        if (g == Good.Weapons && n.Job == Job.Guard && Treasury >= price) return -1;
        return -2;
    }

    bool CanPay(Npc n, Good g, double price) => PayerFor(n, g, price) != -2 || n.Money >= price + 10;   // keeps money for food

    partial void CraftCues(Npc n, int hour, bool night, ref bool handled)
    {
        if (!n.Alive || n.IsStranger || night || n.JailUntil > Tick || n.Hunger >= Cfg.HungryAt) return;
        if (n.Age >= 0 && n.Age < 14) return;
        if (n.Goal == Goal.BuyGoods && n.GoalBuilding >= 0) { Set(n, Goal.BuyGoods, n.GoalBuilding); handled = true; return; }
        if (Tick < n.BuyGoodsAfter || AtWorkHours(n)) return;
        if (!NeedsGood(n, out var g) || !CanPay(n, g, PriceOf(g))) return;
        int b = ChooseShopFor(n, g);
        if (b < 0) return;
        n.BuyGood = g;
        n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"going to buy {Name(g)} at {BName(b)}", -1, b));
        Set(n, Goal.BuyGoods, b); handled = true;
    }

    partial void CraftShop(Npc n, int b, ref bool handled)
    {
        handled = true;
        n.Activity = Activity.Shopping;
        var g = n.BuyGood;
        double price = PriceOf(g);
        bool has = InvAt(b, g) >= 1;
        int payer = PayerFor(n, g, price);
        bool canPay = payer != -2 || n.Money >= price;
        if (has && canPay)
        {
            TakeInv(b, g, 1);
            if (payer >= 0) TillOf(payer) -= price; else if (payer == -1) Treasury -= price; else n.Money -= price;
            if (Cfg.ClosedMoney) TillOf(b) += price;
            switch (g)
            {
                case Good.Clothes: n.Clothes = 100; ClothesBought++; break;
                case Good.Shoes: n.Shoes = 100; ShoesBought++; break;
                case Good.Tools: n.Tool = 100; ToolsBought++; break;
                case Good.Weapons: n.Armed = true; WeaponsBought++; break;
                case Good.Pots:
                    if (n.Home >= 0)
                    {
                        if (n.Home >= _housePots.Length) Array.Resize(ref _housePots, Math.Max(Map.Buildings.Count, n.Home + 1));
                        _housePots[n.Home]++;
                    }
                    PotsBought++; break;
            }
            CraftSales++; CraftSalesValue += price;
            n.Emo.Feel(0.1, 0.1, $"bought {Name(g)}", Tick);
            n.AddEvent(new NpcEvent(Tick, EventKind.Bought, $"bought {Name(g)} at {BName(b)} for {price:F0}{(payer == -2 ? "" : payer == -1 ? " (paid by the town)" : " (paid by the workplace)")}", -1, b));
            Set(n, Goal.Home, n.Home);
        }
        else
        {
            GoodsTripsWasted++;
            n.BuyGoodsAfter = Tick + TownClock.TicksPerDay;
            n.AddEvent(new NpcEvent(Tick, EventKind.SoldOut, has ? $"can't pay for {Name(g)} at {BName(b)}" : $"no {Name(g)} at {BName(b)}", -1, b));
            n.Goal = Goal.None;
        }
        n.NextPlan = Tick;
    }

    static string Name(Good g) => g.ToString().ToLowerInvariant();

    /// The nearest placed building of a kind to a point; -1 if none.
    int NearestOfKindTo(int x, int y, BuildingKind kind)
    {
        int best = -1, bd = int.MaxValue;
        foreach (var b in Map.Buildings)
        {
            if (!b.Placed || b.Kind != kind) continue;
            int d = Math.Abs(b.DoorX - x) + Math.Abs(b.DoorY - y);
            if (d < bd) { bd = d; best = b.Id; }
        }
        return best;
    }

    /// The nearest building of craft c to a point (for hides from a hunt); -1 if none.
    int NearestCraftTo(int x, int y, Craft c)
    {
        int best = -1, bd = int.MaxValue;
        foreach (var b in Map.Buildings)
        {
            if (!b.Placed || CraftAt(b.Id) != c) continue;
            int d = Math.Abs(b.DoorX - x) + Math.Abs(b.DoorY - y);
            if (d < bd) { bd = d; best = b.Id; }
        }
        return best;
    }
}
