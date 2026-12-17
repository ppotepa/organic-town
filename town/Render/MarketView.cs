using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>
/// Packet 16.7: the Market section of the Town tab (prices and wages per shop, price level over 24 days, money by holder,
/// mint, wages by job, openings) and the market lines of the building tooltip. Read-only; the price level history is
/// sampled once a game day by <see cref="Sample"/> (called every frame, whatever tab is open).
/// </summary>
public sealed class MarketView
{
    const int Days = 24;
    readonly double[] _cpi = new double[Days];
    int _n, _lastDay = -1;

    /// <summary>Once a game day: remembers the price level (the CPI series of the window).</summary>
    public void Sample(TownSim sim)
    {
        int day = sim.Tick / TownClock.TicksPerDay;
        if (day == _lastDay) return;
        if (day < _lastDay) _n = 0;
        _lastDay = day;
        if (_n == Days) { Array.Copy(_cpi, 1, _cpi, 0, Days - 1); _n--; }
        _cpi[_n++] = sim.PriceLevel;
    }

    /// <summary>True when any switch of the section is on.</summary>
    public static bool Shown(TownSim sim) => sim.Cfg.ClosedMoney || sim.Cfg.MarketPrices || sim.Cfg.LabourMarket;

    static readonly string[] JobNames = Enum.GetNames<Job>();

    public int Draw(TownSim sim, int x, int y, int w)
    {
        var cfg = sim.Cfg;
        Ui.Text("Market", x, y, 12, Palette.Text); y += 17;
        if (cfg.MarketPrices) y = Prices(sim, x, y, w);
        if (cfg.ClosedMoney) y = Money(sim, x, y, w);
        if (cfg.MarketPrices || cfg.LabourMarket) y = Wages(sim, x, y, w);
        return y + 6;
    }

    int Prices(TownSim sim, int x, int y, int w)
    {
        double level = sim.PriceLevel, first = _n > 0 ? _cpi[0] : level;
        double infl = first > 0 && _n > 1 ? 100 * (level / first - 1) : 0;
        Ui.Text($"price level {level:0.00}   over {Math.Max(0, _n - 1)} days {infl:+0.0;-0.0;0.0}%", x, y, 11, Palette.Gold); y += 15;
        // sparkline of the last 24 days
        int ch = 34;
        Raylib.DrawRectangle(x, y, w, ch, new Color(30, 36, 52, 255));
        if (_n >= 2)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            for (int i = 0; i < _n; i++) { lo = Math.Min(lo, _cpi[i]); hi = Math.Max(hi, _cpi[i]); }
            double pad = Math.Max(0.02, (hi - lo) * 0.1); lo -= pad; hi += pad;
            for (int i = 1; i < _n; i++)
            {
                int x0 = x + 3 + (i - 1) * (w - 6) / (Days - 1), x1 = x + 3 + i * (w - 6) / (Days - 1);
                int y0 = y + ch - 3 - (int)((_cpi[i - 1] - lo) / (hi - lo) * (ch - 6)), y1 = y + ch - 3 - (int)((_cpi[i] - lo) / (hi - lo) * (ch - 6));
                Raylib.DrawLine(x0, y0, x1, y1, Palette.Gold);
            }
            Ui.Text($"{hi:0.00}", x + w - 30, y + 1, 9, Palette.Dim);
            Ui.Text($"{lo:0.00}", x + w - 30, y + ch - 11, 9, Palette.Dim);
        }
        else Ui.Text("sampled once a game day", x + 4, y + 11, 10, Palette.Dim);
        y += ch + 4;

        // one row per food shop: district, base price, wage, openings
        bool lab = sim.Cfg.LabourMarket;
        int nameW = 112, c1 = x + nameW, cw = Math.Max(40, (w - nameW) / 4);
        Ui.Text("shop (district)", x, y, 10, Palette.Dim); Ui.Text("price", c1, y, 10, Palette.Dim);
        Ui.Text("wage", c1 + cw, y, 10, Palette.Dim); if (lab) Ui.Text("open", c1 + 2 * cw, y, 10, Palette.Dim);
        Ui.Text("stock", c1 + 3 * cw, y, 10, Palette.Dim);
        y += 12;
        foreach (int b in sim.FoodShops)
        {
            string d = sim.DistrictName(sim.DistrictOfBuilding(b));
            string name = d.Length > 0 ? $"{sim.BName(b)} ({d})" : sim.BName(b);
            while (name.Length > 4 && Raylib.MeasureText(name, 11) > nameW - 4) name = name.Substring(0, name.Length - 2);
            Ui.Text(name, x, y, 11, Palette.Dim);
            Ui.Text($"{sim.BasePrice(b):0.00}", c1, y, 11, Palette.Gold);
            Ui.Text($"{sim.Wage(b):0.000}", c1 + cw, y, 11, Palette.Text);
            if (lab) { int o = sim.OpeningsAt(b); Ui.Text(o > 0 ? $"{o}" : "-", c1 + 2 * cw, y, 11, o > 0 ? Palette.Good : Palette.Dim); }
            double max = sim.ShopMax(b);
            Ui.Text($"{sim.Stock[b]:0}/{max:0}", c1 + 3 * cw, y, 11, Palette.Text);
            y += 13;
        }
        return y + 4;
    }

    int Money(TownSim sim, int x, int y, int w)
    {
        double people = 0;
        foreach (var n in sim.People) people += n.Money;
        double tills = 0;
        foreach (double t in sim.Till) tills += t;
        double total = sim.TotalMoney();
        Ui.Text($"money {total:0}   (people hold, tills, treasury, bank vault)", x, y, 11, Palette.Text); y += 15;
        (string, double, Color)[] parts =
        {
            ("people", people, Palette.Good), ("tills", tills, new Color(240, 170, 60, 255)),
            ("treasury", sim.Treasury, Palette.Gold), ("vault", sim.Vault, new Color(140, 170, 240, 255)),
        };
        foreach (var (name, v, col) in parts)
        {
            Ui.Text(name, x + 4, y, 11, Palette.Dim);
            Ui.Bar(x + 70, y + 2, w - 150, 9, total > 0 ? v / total : 0, col);
            Ui.Text($"{v:0}", x + w - 70, y, 11, Palette.Text);
            y += 13;
        }
        double err = sim.MoneyCheck();
        Ui.Text($"minted {sim.Minted:0}   imported {sim.Imported:0}   exported {sim.Exported:0}   error {err:0.00}", x, y + 2, 11, Math.Abs(err) > 0.5 ? Palette.Bad : Palette.Dim);
        return y + 20;
    }

    int Wages(TownSim sim, int x, int y, int w)
    {
        var parts = new List<string>();
        if (sim.Cfg.MarketPrices || sim.Cfg.LabourMarket)
        {
            var wages = sim.MeanWageByJob();
            for (int j = 1; j < wages.Length && j < JobNames.Length; j++)
                if (wages[j] > 0) parts.Add($"{JobNames[j]} {wages[j]:0.0}");
        }
        Ui.Text("daily wage by job (mean)", x, y, 11, Palette.Text); y += 14;
        string line = "";
        foreach (var p in parts)
        {
            string next = line.Length == 0 ? p : line + "   " + p;
            if (line.Length > 0 && Raylib.MeasureText(next, 11) > w) { Ui.Text(line, x + 4, y, 11, Palette.Dim); y += 14; next = p; }
            line = next;
        }
        if (line.Length > 0) { Ui.Text(line, x + 4, y, 11, Palette.Dim); y += 14; }
        if (sim.Cfg.LabourMarket)
        {
            int open = 0;
            for (int b = 0; b < sim.Map.Buildings.Count; b++) open += sim.OpeningsAt(b);
            Ui.Text($"openings {open}   hired today {sim.HiresToday}, fired {sim.FiresToday}   total hired {sim.HiresTotal}, fired {sim.FiresTotal}", x + 4, y, 11, Palette.Dim);
            y += 15;
        }
        return y;
    }

    /// <summary>Market lines of the building tooltip: till, price, wage and openings (only what the switches show).</summary>
    public static void TooltipLines(TownSim sim, int b, List<string> lines)
    {
        var cfg = sim.Cfg;
        if (cfg.ClosedMoney && (uint)b < (uint)sim.Till.Length && sim.Till[b] > 0.005) lines.Add($"till {sim.Till[b]:0.0}");
        if (cfg.MarketPrices)
        {
            if (sim.IsFoodShop(b)) lines.Add($"price {sim.BasePrice(b):0.00}");
            if (sim.Map.Buildings[b].Kind != BuildingKind.House) lines.Add($"wage {sim.Wage(b):0.000} per tick");
        }
        if (cfg.LabourMarket && sim.OpeningsAt(b) > 0) lines.Add($"openings {sim.OpeningsAt(b)}");
    }
}
