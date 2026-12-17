using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Town: shop stocks, activity counts and the most recent conversations.</summary>
public sealed class TownTab
{
    readonly MarketView _market = new();
    /// <summary>Once a frame, whatever tab is open: the price level history of the Market section.</summary>
    public void Sample(TownSim sim) => _market.Sample(sim);
    readonly int[] _counts = new int[Enum.GetValues<Activity>().Length];
    static readonly string[] Names = { "walking", "sleeping", "resting", "working", "eating", "shopping", "socialising", "hunting", "fleeing" };
    const int RecentWindow = 30;

    /// <summary>Draws the tab and returns the y below its last line (the panel uses it to scroll).</summary>
    public int Draw(PanelContext c, int y)
    {
        int x = c.X, w = c.W;
        var sim = c.Sim;
        Ui.Text(TownClock.Format(sim.Tick), x, y, 20, Palette.Gold); y += 28;
        y = IndicatorStrip(sim, x, y, w);
        y = Shops(sim, x, y, w);
        if (sim.Cfg.Goods && sim.Inv != null) y = Goods(sim, x, y, w);
        if (MarketView.Shown(sim)) y = _market.Draw(sim, x, y, w);   // packet 16.7 (Render/MarketView.cs)
        if (CraftsView.Shown(sim)) y = CraftsView.Draw(sim, x, y, w);   // packet 18.8 (Render/CraftsView.cs)
        if (sim.Cfg.Festivals) y = Festival(sim, x, y, w);            // packet 19.3

        Array.Clear(_counts);
        int living = 0;
        foreach (var n in sim.People) if (n.Alive) { _counts[(int)n.Activity]++; living++; }
        Ui.Text("What everybody is doing", x, y, 12, Palette.Text); y += 16;
        for (int i = 0; i < _counts.Length; i++)
        {
            Raylib.DrawCircle(x + 5, y + 6, 4, Palette.OfActivity((Activity)i));
            Ui.Text(Names[i], x + 16, y, 12, Palette.Text);
            Ui.Bar(x + 100, y + 2, w - 150, 10, _counts[i] / (double)Math.Max(1, living), Palette.OfActivity((Activity)i));
            Ui.Text($"{_counts[i]}", x + w - 40, y, 12, Palette.Text);
            y += 17;
        }
        y += 8;
        Ui.Text("Bridges (click here or on the map to close / open)", x, y, 12, Palette.Text); y += 17;
        for (int i = 0; i < sim.BridgeCount; i++)
        {
            bool closed = sim.IsBridgeClosed(i);
            var r = new Rectangle(x + i * 128, y, 124, 22);
            if (Ui.Hover(r)) c.HoverBridge = i;
            if (Ui.Button(r, $"Bridge {i + 1}: {(closed ? "CLOSED" : "open")}", closed, 12)) sim.SetBridgeClosed(i, !closed);
        }
        y += 32;
        Ui.Text($"Conversations in the last {RecentWindow} minutes (click: select)", x, y, 12, Palette.Text); y += 17;
        Span<int> top = stackalloc int[5];
        int nTop = 0;
        for (int i = 0; i < sim.People.Count; i++)
        {
            var n = sim.People[i];
            if (!n.Alive || n.TalkingWith < n.Id || n.TalkTick < 0 || sim.Tick - n.TalkTick > RecentWindow) continue; // each pair once (lower id first)
            int pos = nTop;
            while (pos > 0 && sim.People[top[pos - 1]].TalkTick < n.TalkTick) pos--;
            if (pos >= top.Length) continue;
            for (int j = Math.Min(nTop, top.Length - 1); j > pos; j--) top[j] = top[j - 1];
            top[pos] = i; if (nTop < top.Length) nTop++;
        }
        if (nTop == 0) { Ui.Text("nobody is talking", x, y, 11, Palette.Dim); y += 14; }
        for (int k = 0; k < nTop; k++)
        {
            var n = sim.People[top[k]]; var o = sim.People[n.TalkingWith];
            var rect = new Rectangle(x, y, w, 16);
            if (Ui.Hover(rect))
            {
                Raylib.DrawRectangleRec(rect, new Color(60, 70, 100, 160));
                c.HoverNpc = n.Id;
                if (Ui.Click(rect)) c.Select = n.Id;
            }
            Ui.Text($"{Ui.Clock(n.TalkTick % TownClock.TicksPerDay)}  {n.Name}  <->  {o.Name}", x + 2, y + 2, 12, new Color(245, 120, 185, 255));
            y += 17;
        }
        y += 6;
        var cfg = sim.Cfg;
        if (cfg.Board)
        {
            Ui.Text(sim.Leader >= 0 ? $"leader: {sim.People[sim.Leader].Name} (reputation {sim.Reputation(sim.Leader):0.0})" : "no leader yet", x, y, 12, Palette.Gold); y += 17;
            Ui.Text($"board ({sim.Notices.Count})", x, y, 12, Palette.Text); y += 16;
            for (int i = sim.Notices.Count - 1, k = 0; i >= 0 && k < 6; i--, k++)
            {
                var nt = sim.Notices[i];
                Ui.Text($"{sim.BName(nt.Shop)} {(nt.HadGoods ? "had goods" : "sold out")} {TownClock.Hour(nt.ObservedAt):00}:{nt.ObservedAt % 60:00} - by {sim.People[nt.Author].Name}", x + 4, y, 11, Palette.Dim); y += 15;
            }
        }
        if (cfg.LifeCycle)
        {
            Ui.Text($"deaths {sim.Deaths.Count}", x, y, 12, Palette.Text); y += 16;
            for (int i = sim.Deaths.Count - 1, k = 0; i >= 0 && k < 3; i--, k++)
            {
                var d = sim.Deaths[i];
                Ui.Text($"{d.Name} {d.Id}, {d.Age:0}, {d.Cause}, day {d.Tick / TownClock.TicksPerDay}", x + 4, y, 11, Palette.Dim); y += 15;
            }
        }
        if (cfg.Families || cfg.Births || cfg.Graves) y = Generations(sim, x, y);
        if (cfg.RoadBuilding || cfg.RoadDecay) y = Roads(sim, x, y);
        if (cfg.Growth) y = Lots(sim, x, y);
        y = Institutions(sim, x, y, w);
        y = HealthBlock(sim, x, y, w);
        y = Outside(sim, x, y, w);
        return Economy(sim, x, y, w);
    }

    // Packet 19.3: today's festival with attendance, or the next one (from the same calendar as Sim/Festivals.cs; weddings
    // follow a new couple and cannot be foretold). Counts and neutral words only.
    static int Festival(TownSim sim, int x, int y, int w)
    {
        Ui.Text("Festival", x, y, 12, Palette.Text); y += 16;
        int going = 0;
        foreach (var n in sim.People) if (n.Alive && n.Goal == Goal.Festival) going++;
        if (sim.FestivalToday != FestivalKind.None)
        {
            int h = TownClock.Hour(sim.Tick);
            string when = h < 12 ? "from 12:00" : h < 22 ? "on now" : "over";
            Ui.Text($"{sim.FestivalName}: {when}, {sim.FestivalAttendance} decided to come, {going} going or there", x + 4, y, 11, Palette.Gold); y += 15;
            Ui.Text($"at {sim.FestivalVenues.Count} market square(s), 12:00 to 22:00, archery at 15:00", x + 4, y, 11, Palette.Dim); y += 15;
        }
        else
        {
            string next = "none in the next 12 days";
            int dps = Math.Max(1, sim.Cfg.DaysPerSeason), day = sim.Tick / TownClock.TicksPerDay;
            for (int d = 0; d < 12; d++)
            {
                int dd = day + d, dy = dd % (4 * dps), wd = TownClock.Weekday(sim.Tick + d * TownClock.TicksPerDay);
                string? name = sim.Cfg.Seasons && dy == 3 * dps - 1 ? "Harvest festival" : sim.Cfg.Seasons && dy == 1 ? "Patron's day"
                    : wd == TownSim.MarketWeekday && dd / 7 % 2 == 1 ? "Fair" : null;
                if (name is null || (d == 0 && TownClock.Hour(sim.Tick) >= 22)) continue;
                next = d == 0 ? $"{name} today" : $"{name} on day {dd + 1} ({TownClock.WeekdayNames[wd]})"; break;
            }
            Ui.Text($"next: {next}", x + 4, y, 11, Palette.Dim); y += 15;
        }
        Ui.Text($"held {sim.FestivalsHeld}   archery contests {sim.ContestsHeld}   talks {sim.FestivalTalks}", x + 4, y, 11, Palette.Dim);
        return y + 20;
    }

    // Packet 14.3: the indicators of the town in a few compact lines (computed on demand, read-only).
    static int IndicatorStrip(TownSim sim, int x, int y, int w)
    {
        var d = sim.ComputeIndicators();
        string gini = double.IsNaN(d.Gini) ? "n/a" : d.Gini.ToString("0.00");
        string[] lines =
        {
            $"people {d.Residents} (children {d.Children}, strangers {d.StrangersHere})  born {d.BirthsToday} died {d.DeathsToday} today",
            $"unemployment {d.UnemploymentPct:0.0}% ({d.Jobless}/{d.Adults})  hungry {d.Hungry}  sick {d.Sick}",
            $"crimes today {d.CrimesToday}   in jail {d.Jailed}   money {d.Money:0}  Gini {gini}",
        };
        Raylib.DrawRectangle(x - 4, y - 2, w + 8, lines.Length * 15 + 4, new Color(30, 36, 52, 255));
        foreach (var l in lines) { Ui.Text(l, x, y, 11, Palette.Text); y += 15; }
        return y + 6;
    }

    // Packet 14.3: every food shop (name, stock / its own maximum, price with DynamicPrices) and every tavern (guests now),
    // in 11 px rows; a shop name is cut so that the row fits the panel with seven or more shops.
    static int Shops(TownSim sim, int x, int y, int w)
    {
        bool prices = sim.Cfg.DynamicPrices;
        int priceW = prices ? 34 : 0, nameW = 92, countW = 60;
        foreach (int b in sim.FoodShops)
        {
            double s = sim.Stock[b], max = sim.ShopMax(b);
            string name = sim.BName(b);
            Ui.Text(name, x, y, 11, Palette.Dim);
            int bx = x + nameW, bw = Math.Max(20, w - nameW - countW - priceW - 6);
            Ui.Bar(bx, y + 1, bw, 10, max > 0 ? s / max : 0, s < 3 ? Palette.Bad : Palette.Good);
            Ui.Text($"{s:0}/{max:0}", bx + bw + 4, y, 11, Palette.Text);
            if (prices) Ui.Text($"{sim.PriceAt(b):0.0}", x + w - priceW + 4, y, 11, Palette.Gold);
            y += 14;
        }
        var parts = new List<string>();
        foreach (int t in sim.Taverns) parts.Add($"{sim.BName(t)} {sim.Occupants(t).Count}");
        string line = "guests: ";
        foreach (var p in parts)
        {
            string next = line.Length == 8 ? line + p : line + "  " + p;
            if (line.Length > 8 && Raylib.MeasureText(next, 11) > w) { Ui.Text(line, x, y, 11, Palette.Dim); y += 14; next = p; }
            line = next;
        }
        Ui.Text(line, x, y, 11, Palette.Dim);
        return y + 20;
    }

    // Packet 15.6: goods of the town, one 11 px line per good that exists anywhere, and the days of food in store.
    // Yesterday's sales are kept by the viewer: the largest SoldToday seen during the previous day.
    long _soldDay = -1;
    readonly double[] _soldSeen = new double[TownSim.GoodCount], _soldPrev = new double[TownSim.GoodCount];

    int Goods(TownSim sim, int x, int y, int w)
    {
        int gc = TownSim.GoodCount;
        long day = sim.Tick / TownClock.TicksPerDay;
        if (day != _soldDay) { if (day == _soldDay + 1) Array.Copy(_soldSeen, _soldPrev, gc); else Array.Clear(_soldPrev); Array.Clear(_soldSeen); _soldDay = day; }
        double sold = 0, soldPrev = 0, edibleShops = 0, grainGranary = 0;
        for (int g = 0; g < gc; g++) { _soldSeen[g] = Math.Max(_soldSeen[g], sim.SoldToday[g]); sold += _soldSeen[g]; soldPrev += _soldPrev[g]; }
        Ui.Text("Goods", x, y, 12, Palette.Text); y += 16;
        int cw = Math.Max(36, (w - 80) / 6);
        string[] heads = { "total", "shops", "granary", "made", "spoiled", "carried" };
        for (int i = 0; i < heads.Length; i++) Ui.Text(heads[i], x + 80 + i * cw, y, 10, Palette.Dim);
        y += 13;
        var buildings = sim.Map.Buildings;
        for (int g = 0; g < gc; g++)
        {
            var good = (Good)g;
            double total = 0, shops = 0, gran = 0;
            for (int b = 0; b < buildings.Count; b++)
            {
                double v = sim.InvAt(b, good);
                if (v <= 0) continue;
                total += v;
                if (sim.IsFoodShop(b)) shops += v;
                if (buildings[b].Kind == BuildingKind.Granary) gran += v;
            }
            double made = sim.MadeToday[g], spoiled = sim.SpoiledToday[g], carried = sim.InTransit(good);
            if (TownSim.Edible(good)) edibleShops += shops;
            if (good == Good.Grain) grainGranary = gran;
            if (total + made + spoiled + carried < 0.5) continue;
            Raylib.DrawRectangle(x + 2, y + 2, 7, 7, MapView.GoodColor(good));
            Ui.Text(MapView.GoodName(good), x + 13, y, 11, Palette.Dim);
            double[] vals = { total, shops, gran, made, spoiled, carried };
            for (int i = 0; i < vals.Length; i++)
                Ui.Text(vals[i] < 0.5 ? "-" : $"{vals[i]:0}", x + 80 + i * cw, y, 11, i == 4 && vals[i] >= 0.5 ? Palette.Bad : Palette.Text);
            y += 13;
        }
        double perDay = soldPrev > 0 ? soldPrev : sold;
        string food = perDay >= 1 ? $"food for {(edibleShops + grainGranary) / perDay:0.0} days" : "food for - days (nothing sold yet)";
        Ui.Text(food, x, y + 2, 11, Palette.Gold);
        return y + 22;
    }

    // Stage 11.4: the strangers and the bandit raids. Shown only with Strangers or Bandits on; each part only with its own
    // switch. Counts and neutral words only. The parts are wrapped to the tab width, as in Economy. Returns the y below.
    static int Outside(TownSim sim, int x, int y, int w)
    {
        var cfg = sim.Cfg;
        if (!(cfg.Strangers || cfg.Bandits)) return y;
        Ui.Text("Outside", x, y, 12, Palette.Text); y += 16;

        var parts = new List<string>();
        if (cfg.Strangers)
        {
            int inTown = 0;
            foreach (var n in sim.People) if (n.IsStranger && n.Alive) inTown++;
            parts.Add($"strangers in town {inTown}, visits {sim.StrangerVisits.Count}");
        }
        if (cfg.Bandits)
        {
            parts.Add($"raids {sim.Raids}, repelled {sim.RaidsRepelled}");
            parts.Add($"losses: food {sim.RaidFoodLost}, coins {sim.RaidMoneyLost:0}");
            parts.Add($"injuries {sim.RaidInjuries}");
        }

        string line = "";
        foreach (var p in parts)
        {
            string next = line.Length == 0 ? p : line + "  " + p;
            if (line.Length > 0 && Raylib.MeasureText(next, 11) > w) { Ui.Text(line, x + 4, y, 11, Palette.Dim); y += 15; next = p; }
            line = next;
        }
        if (line.Length > 0) { Ui.Text(line, x + 4, y, 11, Palette.Dim); y += 15; }
        return y + 6;
    }

    // Stage 11: illness, the doctor, remedies, drink, nightmares, fires and floods. Shown only when one of their switches is
    // on; each part only with its own switch. The short parts are wrapped to the tab width, as in Economy. Returns the y below.
    static int HealthBlock(TownSim sim, int x, int y, int w)
    {
        var cfg = sim.Cfg;
        if (!(cfg.Contagion || cfg.Doctor || cfg.Remedies || cfg.Alcohol || cfg.Nightmares || cfg.Fires || cfg.Floods)) return y;
        Ui.Text("Health", x, y, 12, Palette.Text); y += 16;

        var parts = new List<string>();
        if (cfg.Contagion)
        {
            int sick = 0, exposed = 0, recovered = 0;
            foreach (var n in sim.People)
            {
                if (!n.Alive) continue;
                if (n.HState == HealthState.Sick) sick++;
                else if (n.HState == HealthState.Exposed) exposed++;
                else if (n.HState == HealthState.Recovered) recovered++;
            }
            parts.Add($"sick {sick}, exposed {exposed}, recovered {recovered}");
            parts.Add(sim.PeakSick > 0 ? $"infections {sim.Infections}, peak {sim.PeakSick} on day {sim.PeakSickDay}" : $"infections {sim.Infections}, no peak yet");
        }
        if (cfg.Doctor) parts.Add($"doctor visits {sim.DoctorVisits}");
        if (cfg.Remedies) parts.Add($"remedy tries {sim.RemedyTries}");
        if (cfg.Alcohol)
        {
            int drunk = 0;
            foreach (var n in sim.People) if (n.Alive && n.Intox > 0.3) drunk++;
            parts.Add($"drunk now {drunk}");
        }
        if (cfg.Nightmares) parts.Add($"nightmares {sim.NightmaresHad}");
        if (cfg.Fires) parts.Add($"fires started {sim.FiresStarted}, out {sim.FiresOut}, burnt {sim.HousesBurnt}");
        if (cfg.Floods) parts.Add($"floods {sim.Floods}, bridge closed {sim.BridgeClosedMinutes / 60.0:0.0} h");

        string line = "";
        foreach (var p in parts)
        {
            string next = line.Length == 0 ? p : line + "  " + p;
            if (line.Length > 0 && Raylib.MeasureText(next, 11) > w) { Ui.Text(line, x + 4, y, 11, Palette.Dim); y += 15; next = p; }
            line = next;
        }
        if (line.Length > 0) { Ui.Text(line, x + 4, y, 11, Palette.Dim); y += 15; }
        return y + 6;
    }

    // Stage 10: the weekday, the next market day, mass, the parish book, signposts and categories. Shown only when one of the
    // stage 10 switches is on; each part only with its own switch. The parts are wrapped to the tab width, as in Economy.
    // Returns the y below the block.
    static int Institutions(TownSim sim, int x, int y, int w)
    {
        var cfg = sim.Cfg;
        if (!(cfg.Calendar || cfg.MarketDay || cfg.Church || cfg.ParishBook || cfg.Signposts || cfg.Generalise)) return y;
        int today = TownClock.Weekday(sim.Tick);
        string head = $"Institutions: {TownClock.WeekdayNames[today]}";
        if (cfg.MarketDay)
        {
            if (sim.MerchantHere(sim.Tick)) head += ", the merchant is at the Market";
            else
            {
                // The next market day: today before the Market opens, else the next one (a day after today once it has closed).
                int ahead = (TownSim.MarketWeekday - today + 7) % 7;
                if (ahead == 0 && TownClock.Hour(sim.Tick) >= TownSim.MarketCloseHour) ahead = 7;
                head += ahead == 0 ? ", market day today" : $", next market day {TownClock.WeekdayNames[TownSim.MarketWeekday]}, day {sim.Tick / TownClock.TicksPerDay + ahead + 1}";
            }
        }
        Ui.Text(head, x, y, 12, Palette.Text); y += 17;

        var parts = new List<string>();
        if (cfg.Church)
            parts.Add(sim.MassAttendance.Count > 0
                ? $"last mass {sim.MassAttendance[^1]} inside, {sim.Announcements} with news, {sim.DeathsAnnounced} deaths told"
                : "no mass yet");
        if (cfg.ParishBook) parts.Add($"parish book {sim.BookEntries} entries, {sim.BookCorrections} corrections");
        if (cfg.Signposts) parts.Add($"signposts {sim.SignpostsCount}, reads {sim.SignpostReads}");
        if (cfg.Generalise) parts.Add($"categories {sim.CategoriesFormed}, recalls {sim.CategoryRecalls}, prejudice {sim.PrejudiceHits}");

        string line = "";
        foreach (var p in parts)
        {
            string next = line.Length == 0 ? p : line + "  " + p;
            if (line.Length > 0 && Raylib.MeasureText(next, 11) > w) { Ui.Text(line, x + 4, y, 11, Palette.Dim); y += 15; next = p; }
            line = next;
        }
        if (line.Length > 0) { Ui.Text(line, x + 4, y, 11, Palette.Dim); y += 15; }
        return y + 6;
    }

    // Stage 8b, O.4: the roads that build and fade. Two lines: paved, faded and road tiles now; the share of the roads
    // outside the plaza at the first night that have gone. Returns the y below the block.
    static int Roads(TownSim sim, int x, int y)
    {
        int start = sim.StartRoadsOutsidePlaza;
        string gone = start > 0 ? $"{100.0 * sim.StartRoadsGone() / start:0}%" : "n/a";
        Ui.Text($"Roads: paved {sim.RoadsPaved}  faded {sim.RoadsFaded}  road tiles {sim.RoadTiles()}", x, y, 12, Palette.Text); y += 16;
        Ui.Text($"start roads gone {gone}", x + 4, y, 11, Palette.Dim);
        return y + 15;
    }

    // Stage 8b, O.4: reserved lots placed so far, as "placed k of n". The map appends its n lots last (Map.AddLots), in id
    // order, so they are the last n buildings; a placed lot keeps its new kind, so the count goes by id, not by kind.
    static int Lots(TownSim sim, int x, int y)
    {
        var bs = sim.Map.Buildings;
        int total = sim.Cfg.Lots, first = Math.Max(0, bs.Count - total), placed = 0;
        for (int i = first; i < bs.Count; i++) if (bs[i].Placed) placed++;
        Ui.Text($"Lots: placed {placed} of {total}", x, y, 12, Palette.Text);
        return y + 16;
    }

    // Stage 7: the living, births and deaths, couples, generations and memory size; the stories only with Legends.
    // Returns the y below the block.
    static int Generations(TownSim sim, int x, int y)
    {
        var cfg = sim.Cfg;
        int living = 0, couples = 0, top = -1;
        double sumLog = 0;
        foreach (var n in sim.People)
        {
            if (!n.Alive) continue;
            living++; sumLog += Math.Log2(n.Mem.Capacity); top = Math.Max(top, n.Generation);
            if (n.Partner >= 0 && sim.People[n.Partner].Alive) couples++;
        }
        couples /= 2;   // each couple is seen from both partners
        // Three lines at most: the tab is already full at the bottom of the window.
        Ui.Text("Generations", x, y, 12, Palette.Text); y += 16;
        string first = $"living {living}  births {sim.Births}  deaths {sim.Deaths.Count}";
        if (living > 0) first += $"  mean memory ~{Math.Pow(2, sumLog / living):0} slots";
        Ui.Text(first, x + 4, y, 11, Palette.Dim); y += 15;
        string second = cfg.Families ? $"couples now {couples}" : "";
        if (living > 0) second += (second.Length > 0 ? "  " : "") + $"highest generation {top}";
        if (second.Length > 0) { Ui.Text(second, x + 4, y, 11, Palette.Dim); y += 15; }
        if (cfg.Legends) { Ui.Text($"stories {sim.Stories.Count}, outlived their witnesses {sim.StoriesOutlivingWitnesses()}", x + 4, y, 11, Palette.Dim); y += 15; }
        return y;
    }

    // Stage 8: wealth and the economy. Shown only when a stage 8 switch is on, and each figure only when its switch is on.
    // Wealth is money + savings - debt of the living; the Gini coefficient is n/a when the total wealth is not positive.
    static int Economy(TownSim sim, int x, int y, int w)
    {
        var cfg = sim.Cfg;
        if (!(cfg.Bank || cfg.Loans || cfg.Plots || cfg.Construction || cfg.NewJobs || cfg.Skills || cfg.Rent || cfg.Taxes || cfg.Projects)) return y;
        var wealth = new List<double>();
        double money = 0, savings = 0, debt = 0;
        foreach (var n in sim.People)
        {
            if (!n.Alive) continue;
            money += n.Money; savings += n.Savings; debt += n.Debt;
            wealth.Add(n.Money + n.Savings - n.Debt);
        }
        var parts = new List<string>();
        if (wealth.Count > 0) parts.Add($"wealth Gini {Gini(wealth)}  mean money {money / wealth.Count:0.0}");
        if (cfg.Bank) parts.Add($"savings {savings:0}");
        if (cfg.Bank || cfg.Loans) parts.Add($"debt {debt:0}");
        if (cfg.Loans) parts.Add($"loans {sim.Loans}  defaults {sim.Defaults}");
        if (cfg.Rent || cfg.Taxes) parts.Add($"treasury {sim.Treasury:0}");
        if (cfg.Rent) parts.Add($"rent paid {sim.RentPaid}");
        if (cfg.Taxes) parts.Add($"taxes {sim.TaxCollected:0}  relief {sim.ReliefCount}");
        if (cfg.NewJobs || cfg.Construction) parts.Add($"wood {sim.Wood:0}  stone {sim.Stone:0}");
        if (cfg.Plots || cfg.Construction) parts.Add($"plots bought {sim.PlotsBought}  houses built {sim.HousesBuilt}");
        if (cfg.Skills) parts.Add($"mean skill {sim.MeanSkill() * 100:0}%");
        if (parts.Count == 0) return y;

        Ui.Text("Economy", x, y, 12, Palette.Text); y += 16;
        string line = "";
        foreach (var p in parts)
        {
            string next = line.Length == 0 ? p : line + "  " + p;
            if (line.Length > 0 && Raylib.MeasureText(next, 11) > w) { Ui.Text(line, x + 4, y, 11, Palette.Dim); y += 15; next = p; }
            line = next;
        }
        Ui.Text(line, x + 4, y, 11, Palette.Dim);
        return y + 20;
    }

    // Gini coefficient of the values (sorted ascending: sum (2i - n - 1) x_i / (n sum x)), "n/a" when the sum is not positive.
    static string Gini(List<double> values)
    {
        values.Sort();
        int n = values.Count;
        double sum = 0, weighted = 0;
        for (int i = 0; i < n; i++)
        {
            sum += values[i];
            weighted += (2 * (i + 1) - n - 1) * values[i];
        }
        return sum > 0 ? (weighted / (n * sum)).ToString("0.00") : "n/a";
    }
}
