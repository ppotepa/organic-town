namespace Town.Sim;

/// <summary>A building site: a bought plot that is waiting for materials (Open = false), under construction (Open) or done.</summary>
public sealed class BuildingSite
{
    public int Plot;               // building id (the building becomes a House when done)
    public int Owner;              // NPC id
    public bool Open, Done;
    public int OwnerGen;           // the owner's Generation at purchase (a reused slot is another person)
    public int NoBuilderDays;      // days in a row an open site had no living builder assigned
    public double Progress;        // builder-ticks so far
    public const double Needed = 3600;   // 60 x 60 builder-ticks
}

/// <summary>Stage 8.2: building plots and house construction. Plots are placed at generation (Cfg.Plots or Cfg.Construction);
/// nothing is added at runtime. A finished house turns its plot into a house by changing the building's Kind. With the
/// switches off none of this runs.</summary>
public sealed partial class TownSim
{
    /// Counters and the sites in purchase order (public, for the viewer later).
    public int PlotsBought, SitesOpened, HousesBuilt;
    /// Day (1-based) of the first finished house; 0 = none yet.
    public int FirstHouseDay;
    public readonly List<BuildingSite> Sites = new();
    /// Price paid for each plot by building id (0 = not bought); counted in wealth by the economy check.
    public double[] PlotPricePaid = Array.Empty<double>();

    const int MaxOpenSites = 2, SiteWood = 40, SiteStone = 20, SiteCoins = 10, ConstructionBuilders = 3;
    const double BuyChance = 0.2;
    Random? _buildRng;
    (double X, double Y)? _plazaProxy;

    /// The plaza is not public on the map: take the middle of the Market, Tavern and Bakery doors (all next to it).
    (double X, double Y) Plaza()
    {
        if (_plazaProxy is { } p) return p;
        var bs = new[] { Bakery, Market, Tavern /* the first tavern: one place, the plaza */ }.Select(i => Map.Buildings[i]).ToArray();
        return (_plazaProxy = (bs.Average(b => (double)b.DoorX), bs.Average(b => (double)b.DoorY))).Value;
    }

    /// Price of a plot: max(10, 30 - distance from the plaza / 4) coins (lead, after dev: at 20-60 coins and 3+ residents
    /// almost nobody could buy one; most hold under 30 coins).
    double PlotPrice(Building b)
    {
        var (px, py) = Plaza();
        double d = Math.Sqrt((b.DoorX - px) * (b.DoorX - px) + (b.DoorY - py) * (b.DoorY - py));
        if (Cfg.BigTown && Taverns.Length > 1)   // 14.1: the distance to the nearest district centre (the Old Town plaza, or another district's tavern)
            foreach (int t in Taverns)
            {
                if (t == Tavern) continue;
                var c = Map.Buildings[t];
                d = Math.Min(d, Math.Sqrt((double)(b.DoorX - c.DoorX) * (b.DoorX - c.DoorX) + (double)(b.DoorY - c.DoorY) * (b.DoorY - c.DoorY)));
            }
        return Math.Max(10, 30 - d / 4);
    }

    bool OwnsSomething(int id)
    {
        for (int i = 0; i < Owner.Length; i++) if (Owner[i] == id) return true;
        return false;
    }

    int LivingResidents(int home) => People.Count(o => o.Alive && o.Home == home);

    /// Once a day: finish houses, let people buy plots, open sites, put the builders to work.
    partial void ConstructionDay()
    {
        _buildRng ??= new Random(Cfg.Seed * 86028121 + 31);
        int day = Tick / TownClock.TicksPerDay;

        // 1. Finished sites: the plot becomes a house, the owner moves in, the builders go back to the Yard.
        foreach (var s in Sites)
        {
            if (!s.Open || s.Done || s.Progress < BuildingSite.Needed) continue;
            s.Done = true; s.Open = false;
            Map.Buildings[s.Plot].Kind = BuildingKind.House;
            HousesBuilt++;
            if (FirstHouseDay == 0) FirstHouseDay = day;
            var owner = People[s.Owner];
            if (owner.Alive)
            {
                MoveHome(owner, s.Plot);
                owner.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"my new house is finished: {Map.Buildings[s.Plot].Name}", -1, s.Plot));
            }
        }

        // 1b. Sites whose owner is gone (dead, or the slot now holds another person): drop them and free the plot.
        foreach (var s in Sites)
        {
            if (s.Done) continue;
            var o = People[s.Owner];
            if (o.Alive && o.Generation == s.OwnerGen) continue;
            if (s.Open) { Wood += SiteWood; Stone += SiteStone; }
            Owner[s.Plot] = -1;
            if (s.Plot < PlotPricePaid.Length) PlotPricePaid[s.Plot] = 0;
            s.Done = true; s.Open = false; s.Progress = -1;   // marked for removal below
        }
        Sites.RemoveAll(s => s.Done && s.Progress < 0);
        // 1c. An open site without a living builder for 3 days is closed and its materials return.
        foreach (var s in Sites)
        {
            if (!s.Open || s.Done) continue;
            bool staffed = People.Any(n => n.Alive && n.Job == Job.Builder && n.Work == s.Plot);
            s.NoBuilderDays = staffed ? 0 : s.NoBuilderDays + 1;
            if (s.NoBuilderDays < 3) continue;
            s.Open = false; s.NoBuilderDays = 0; Wood += SiteWood; Stone += SiteStone;
        }

        // 2. Buying: adults who own nothing, share their home (2+ in it) and can pay the price and the materials.
        //    With Cfg.Projects the buying is done by the save projects (Projects.cs) instead.
        if (!Cfg.Projects) foreach (var n in People) TryBuyPlot(n, false);

        // 3. Open sites in purchase order while the town has materials and fewer than 2 are open.
        foreach (var s in Sites)
        {
            if (s.Open || s.Done) continue;
            if (Sites.Count(x => x.Open) >= MaxOpenSites) break;
            var owner = People[s.Owner];
            if (!owner.Alive || Wood < SiteWood || Stone < SiteStone || owner.Money + owner.Savings < SiteCoins) continue;
            Wood -= SiteWood; Stone -= SiteStone; Pay(owner, SiteCoins); Treasury += SiteCoins;
            s.Open = true; SitesOpened++;
            owner.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"building site opened at {Map.Buildings[s.Plot].Name}", -1, s.Plot));
        }

        // 4. Builders: spread evenly over the open sites, or at the Yard when none is open.
        var open = Sites.Where(s => s.Open).ToList();
        int yard = Map.OfKind(BuildingKind.Yard).Select(b => b.Id).DefaultIfEmpty(-1).First();
        int k = 0;
        foreach (var n in People)
        {
            if (!n.Alive || n.Job != Job.Builder) continue;
            int work = open.Count > 0 ? open[k++ % open.Count].Plot : yard;
            if (n.Work != work) SetJob(n, Job.Builder, work);
        }
    }

    /// One tick of work: a builder at an open site adds the work factor to its progress.
    partial void ConstructionWork(Npc n, double workFactor)
    {
        if (n.Job != Job.Builder) return;
        foreach (var s in Sites)
            if (s.Open && s.Plot == n.Work) { s.Progress += workFactor; return; }
    }

    /// Buy a plot for n if it may (alive adult owning nothing, sharing a home, able to pay price + site coins + reserve).
    /// force = a project decided it: the cheapest free plot and no random chance; otherwise the nearest and BuyChance.
    bool TryBuyPlot(Npc n, bool force)
    {
        _buildRng ??= new Random(Cfg.Seed * 86028121 + 31);
        if (!n.Alive || !(n.Age < 0 || n.Age >= 20) || OwnsSomething(n.Id)) return false;
        Building? best = null; int bd = int.MaxValue; double bp = double.MaxValue;
        var home = Map.Buildings[n.Home];
        foreach (var p in Map.OfKind(BuildingKind.Plot))
        {
            if (Owner[p.Id] >= 0) continue;
            if (force) { double pr = PlotPrice(p); if (pr < bp) { bp = pr; best = p; } }
            else { int d = Math.Abs(p.DoorX - home.DoorX) + Math.Abs(p.DoorY - home.DoorY); if (d < bd) { bd = d; best = p; } }
        }
        if (best == null || LivingResidents(n.Home) < 2) return false;
        double price = PlotPrice(best);
        if (n.Money + n.Savings < price + SiteCoins + Reserve) return false;   // keeps money for food (dev: buyers went hungry)
        if (!force && _buildRng.NextDouble() >= BuyChance) return false;
        Pay(n, price); Treasury += price;
        Owner[best.Id] = n.Id;
        if (PlotPricePaid.Length != Map.Buildings.Count) PlotPricePaid = new double[Map.Buildings.Count];
        PlotPricePaid[best.Id] = price;
        PlotsBought++;
        Sites.Add(new BuildingSite { Plot = best.Id, Owner = n.Id, OwnerGen = n.Generation });
        n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"bought {best.Name} for {price:F0} coins", -1, best.Id));
        return true;
    }

    /// Pay from money first, then savings.
    void Pay(Npc n, double amount)
    {
        double fromMoney = Math.Min(Math.Max(n.Money, 0), amount);
        n.Money -= fromMoney;
        n.Savings -= amount - fromMoney;
        if (Cfg.ClosedMoney) Vault -= amount - fromMoney;   // stage 16.1: savings are paid out of the bank's vault
    }
}
