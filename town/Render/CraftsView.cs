using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Packet 18.8: the Crafts, Carts and Barter sections of the Town tab, and the workshop/stable lines of the building tooltip. Read-only.</summary>
public static class CraftsView
{
    static readonly Good[] Stock = [Good.Cloth, Good.Clothes, Good.Leather, Good.Shoes, Good.Ore, Good.Tools, Good.Weapons, Good.Barley, Good.Beer, Good.Clay, Good.Pots, Good.Silver];

    public static bool Shown(TownSim sim) => sim.Cfg.Crafts || sim.Cfg.Wear || sim.Cfg.Mining || sim.Cfg.Horses || sim.Cfg.Barter;

    public static int Draw(TownSim sim, int x, int y, int w)
    {
        var cfg = sim.Cfg;
        if (cfg.Crafts || cfg.Wear || cfg.Mining) y = Crafts(sim, x, y, w);
        if (cfg.Horses) y = Carts(sim, x, y, w);
        if (cfg.Barter) y = Barter(sim, x, y, w);
        return y;
    }

    static int Line(string s, int x, int y, Color c) { Ui.Text(s, x, y, 11, c); return y + 15; }

    static int Crafts(TownSim sim, int x, int y, int w)
    {
        var cfg = sim.Cfg;
        Ui.Text("Crafts", x, y, 12, Palette.Text); y += 17;
        if (cfg.Crafts && sim.Inv is not null)
        {
            string line = "";
            foreach (var g in Stock)
            {
                if (g == Good.Silver && !cfg.Mining) continue;
                double tot = 0;
                for (int b = 0; b < sim.Map.Buildings.Count; b++) tot += sim.InvAt(b, g);
                string part = $"{MapView.GoodName(g)} {tot:0}";
                string next = line.Length == 0 ? part : line + "   " + part;
                if (line.Length > 0 && Raylib.MeasureText(next, 11) > w) { y = Line(line, x + 4, y, Palette.Dim); next = part; }
                line = next;
            }
            if (line.Length > 0) y = Line(line, x + 4, y, Palette.Dim);
            y = Line($"bought: clothes {sim.ClothesBought}, shoes {sim.ShoesBought}, tools {sim.ToolsBought}, weapons {sim.WeaponsBought}, pots {sim.PotsBought}", x + 4, y, Palette.Dim);
            y = Line($"sales {sim.CraftSales} worth {sim.CraftSalesValue:0}   wasted trips {sim.GoodsTripsWasted}", x + 4, y, Palette.Dim);
        }
        if (cfg.Wear)
        {
            double c = 0, s = 0, t = 0; int n = 0;
            foreach (var p in sim.People) if (p.Alive) { c += p.Clothes; s += p.Shoes; t += p.Tool; n++; }
            if (n > 0) { c /= n; s /= n; t /= n; }
            int armed = 0;
            foreach (var p in sim.People) if (p.Alive && p.Armed) armed++;
            y = Line($"mean condition: clothes {c:0}  shoes {s:0}  tools {t:0}   armed {armed}", x + 4, y, Palette.Gold);
            y = Line($"cold today {sim.ColdToday}", x + 4, y, sim.ColdToday > 0 ? Palette.Bad : Palette.Dim);
        }
        if (cfg.Mining)
            y = Line($"silver mined {sim.SilverMined:0}, minted {sim.SilverMinted:0}   weapon orders {sim.WeaponOrders:0}", x + 4, y, Palette.Dim);
        return y + 6;
    }

    static int Carts(TownSim sim, int x, int y, int w)
    {
        Ui.Text("Carts", x, y, 12, Palette.Text); y += 17;
        int horses = 0, fed = 0;
        foreach (var s in sim.StableIds) { horses += sim.HorsesAt(s); fed += sim.HorsesFedAt(s); }
        y = Line($"cart trips {sim.CartTrips}, others {sim.OtherTrips}   mean delivery: cart {sim.MeanDeliveryTicksCart:0} vs on foot {sim.MeanDeliveryTicksOther:0} min", x + 4, y, Palette.Gold);
        y = Line($"horses {horses}, fed today {fed}   riders {sim.Riders}   bought {sim.HorsesBought}", x + 4, y, Palette.Dim);
        return y + 6;
    }

    static int Barter(TownSim sim, int x, int y, int w)
    {
        Ui.Text("Barter", x, y, 12, Palette.Text); y += 17;
        y = Line($"trades {sim.BarterTrades}: direct {sim.BarterDirect}, indirect {sim.BarterIndirect} ({100 * sim.BarterIndirectShare:0}%)", x + 4, y, Palette.Gold);
        var (g, share) = sim.BarterMedium();
        y = Line(g is null ? "leading medium: none yet" : $"leading medium: {MapView.GoodName(g.Value)} ({100 * share:0}% of trades)", x + 4, y, Palette.Dim);
        return y + 6;
    }

    /// Workshop, brewery, mine and stable lines of the building tooltip (added after the stock lines).
    public static void TooltipLines(TownSim sim, int b, List<string> lines)
    {
        var cfg = sim.Cfg;
        var k = sim.Map.Buildings[b].Kind;
        if (cfg.Crafts && k == BuildingKind.Workshop)
        {
            var c = sim.CraftAt(b);
            if (c != Craft.None) lines.Insert(0, $"craft: {c.ToString().ToLowerInvariant()}");
            var r = RecipeOf(sim, c);
            if (r is not null)
            {
                string ins = string.Join(", ", Array.ConvertAll(r.In, g => $"{MapView.GoodName(g)} {sim.InvAt(b, g):0}"));
                lines.Add($"in: {ins}");
                lines.Add($"out: {MapView.GoodName(r.Out)} {sim.InvAt(b, r.Out):0}");
            }
        }
        else if (cfg.Crafts && k == BuildingKind.Brewery) lines.Add($"brewery: barley {sim.InvAt(b, Good.Barley):0} -> beer {sim.InvAt(b, Good.Beer):0}");
        else if (cfg.Mining && k == BuildingKind.Mine) lines.Add($"mine: ore {sim.InvAt(b, Good.Ore):0}, silver {sim.InvAt(b, Good.Silver):0}");
        if (cfg.Horses && k == BuildingKind.Stable)
            lines.Add($"horses {sim.HorsesAt(b)}, fed {sim.HorsesFedAt(b)}, hungry {sim.HorsesHungryAt(b)}");
    }

    static CraftRecipe? RecipeOf(TownSim sim, Craft c)
    {
        Job j = c switch { Craft.Smithy => Job.Smith, Craft.Weaver => Job.Weaver, Craft.Tailor => Job.Tailor, Craft.Tannery => Job.Tanner, Craft.Shoemaker => Job.Shoemaker, Craft.Potter => Job.Potter, _ => Job.None };
        return j == Job.None ? null : sim.RecipeFor(j);
    }
}
