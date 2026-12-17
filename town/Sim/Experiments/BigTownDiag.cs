#pragma warning disable CS0649, CS8618   // diagnostic record fields kept for later questions
namespace Town.Sim.Experiments;

/// <summary>
/// Stage 13.8d diagnostic (dev seeds only, nothing is changed in the simulation): why the big town is hungrier than the
/// small one. Per run (small = Organic 100 people, big = BigTown 400 people) it records, tick by tick:
/// hunger by day and memory fifth; why people were hungry (pantry, no money, no shop known, walking to buy, other);
/// at noon on days 3-12 what the memory holds (kinds, Place memos by building kind, own-district shops known);
/// every failed purchase (own-district shop or another, hour, empty shop or no money, was the own shop stocked);
/// the share of the day each food shop is empty; and who is in the hunger average (strangers, newborns, the dead).
/// Usage: exp big-town-diag [--seeds 1-10] [--days 12].
/// </summary>
public sealed class BigTownDiag : IExperiment
{
    public string Name => "big-town-diag";
    public string Description => "Stage 13.8d dev: time course, memory content, failed trips, single-shop code and hunger accounting of the big town.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 12;

    const int Fifths = 5;
    static readonly string[] Why = ["pantry", "no money", "no shop known", "walking to buy", "other"];

    sealed class Rec
    {
        public int Days;
        public double[,] DayHungry;            // [day, group 0..4 fifths, 5 = all first generation, 6 = everyone] hungry minutes
        public double[] GroupSize = new double[7];
        public double[,] WhyHungry = new double[2, 5];   // [smallest fifth / the rest, reason]
        // Noon samples, days 3-12 (kind arrays: day 6 only)
        public double[] SampN = new double[Fifths], KnowOwnBakery = new double[Fifths], KnowOwnMarket = new double[Fifths],
            KnowAnyFood = new double[Fifths], KnowNone = new double[Fifths], KnowFoodCount = new double[Fifths], KnowTavern = new double[Fifths],
            MemCount = new double[Fifths], StockOwn = new double[Fifths], StockOther = new double[Fifths];
        public double[,] Kinds6 = new double[Fifths, 12];         // memo kinds at day 6 noon
        public double[,] Place6 = new double[Fifths, 6];          // Place memos at day 6: food shop, tavern, house, workplace, other, (spare)
        public double N6;                                          // people sampled per fifth at day 6 (same for all fifths: counted per fifth below)
        public double[] N6f = new double[Fifths];
        // Failed trips and purchases: [own 0/1][hour]
        public double[,] Fail = new double[2, 24], Buy = new double[2, 24];
        public double[,] FailKindOwn = new double[2, 3];           // [bakery/market][own, other, ...] unused spare
        public double FailEmpty, FailMoney, FailOtherOwnStocked, FailOtherOwnAnyStocked, FailOtherN, FailOtherSteps, FailOtherNearSteps, FailOtherKnewOwn;
        public double FailOwnN, FailOwnSteps;
        public double[] FailByFifth = new double[Fifths], BuyByFifth = new double[Fifths], FailOtherByFifth = new double[Fifths];
        public double FailNoShop;                                  // failures counted where n.Inside is not a food shop
        // Shop empty by hour, by kind [0 bakery, 1 market]
        public double[,] EmptyHr = new double[2, 24];
        public double[] EmptyShop = new double[8], FilledShop = new double[8];
        // Accounting
        public int People, FirstGen, Strangers, Newborns, Dead, AliveEnd;
        public double HungAll, HungFirst, HungStrangers, HungNewborns, HungDeadFirst, HungFirstAlive;
        public double LivedFirstTicks, LivedNewTicks, HungNewLived, HungFirstLived;
        public double[] AliveTicks = new double[0];
        public long[] PrevFail = new long[0], PrevBuy = new long[0];
        public bool[] EverOwnBak = new bool[1024], EverOwnMkt = new bool[1024], EverAny = new bool[1024];
        public double[] ForgotOwnBak = new double[Fifths], ForgotOwnMkt = new double[Fifths], ForgotAny = new double[Fifths], EverAnyN = new double[Fifths];
        public double FailOtherBeliefOwn, FailOtherBeliefChosen, FailOtherBeliefN;
    }

    static int kcNow(TownSim sim, Npc n) { int k = 0; foreach (int f in sim.FoodShops) if (n.Mem.KnowsPlace(f)) k++; return k; }

    static void Hook(TownSim sim, int t, Rec r, bool big, Dictionary<(int, bool), int> ownCache, int[] aliveCount)
    {
        int tpd = TownClock.TicksPerDay;
        int day = (t - 1) / tpd, hr = (t - 1) % tpd / 60;
        int firstN = sim.Cfg.People;
        double hungryAt = sim.Cfg.HungryAt;

        int Own(Npc n, bool market)
        {
            if (n.Home < 0) return -1;
            if (ownCache.TryGetValue((n.Home, market), out int v)) return v;
            var h = sim.Map.Buildings[n.Home];
            int best = -1, bs = int.MaxValue;
            foreach (int f in sim.FoodShops)
            {
                if ((sim.Map.Buildings[f].Kind == BuildingKind.Market) != market) continue;
                int st = sim.Paths.Steps(f, h.DoorX, h.DoorY);
                if (st < bs) { bs = st; best = f; }
            }
            return ownCache[(n.Home, market)] = best;
        }

        var people = sim.People;
        if (r.AliveTicks.Length < people.Count) Array.Resize(ref r.AliveTicks, people.Count + 64);
        for (int i = 0; i < people.Count; i++)
        {
            var n = people[i];
            if (n.Alive) r.AliveTicks[i]++;
            bool hungry = n.Alive && n.Hunger >= hungryAt;   // same moment as TownSim counts HungryTicks (after Step)
            if (!hungry) continue;
            r.DayHungry[day, 6]++;
            if (i < firstN)
            {
                int q = Math.Min(Fifths - 1, i * Fifths / firstN);
                r.DayHungry[day, q]++; r.DayHungry[day, 5]++;
                int g = q == 0 ? 0 : 1;
                int why = n.Pantry > 0 ? 0 : n.Money < sim.Cfg.Price ? 1
                    : !sim.FoodShops.Any(f => n.Mem.KnowsPlace(f)) ? 2 : n.Goal == Goal.Buy ? 3 : 4;
                r.WhyHungry[g, why]++;
            }
        }
        // (Stats.HungryTicks is read at the end for the accounting; the per-day split above is the same count.)

        // Shops: empty share by hour and kind; stock fraction.
        for (int k = 0; k < sim.FoodShops.Length; k++)
        {
            int f = sim.FoodShops[k];
            int kind = sim.Map.Buildings[f].Kind == BuildingKind.Market ? 1 : 0;
            if (sim.Stock[f] < 1) { r.EmptyHr[kind, hr]++; if (k < 8) r.EmptyShop[k]++; }
            if (k < 8) r.FilledShop[k] += sim.Stock[f] / Math.Max(1, sim.ShopMax(f));
        }

        // Failed and successful purchases (delta of the counters; the NPC is still inside the shop on that tick).
        for (int i = 0; i < Math.Min(people.Count, firstN); i++)
        {
            var n = people[i];
            if (!n.Alive) continue;
            if (i < r.EverAny.Length)
            {
                int eb = Own(n, false), em = Own(n, true);
                if (!r.EverOwnBak[i] && eb >= 0 && n.Mem.KnowsPlace(eb)) r.EverOwnBak[i] = true;
                if (!r.EverOwnMkt[i] && em >= 0 && n.Mem.KnowsPlace(em)) r.EverOwnMkt[i] = true;
                if (!r.EverAny[i] && sim.FoodShops.Any(f => n.Mem.KnowsPlace(f))) r.EverAny[i] = true;
            }
            long f0 = n.Stats.FailedTrips, p0 = n.Stats.Purchases;
            if (i >= r.PrevFail.Length) continue;
            long df = f0 - r.PrevFail[i], dp = p0 - r.PrevBuy[i];
            r.PrevFail[i] = f0; r.PrevBuy[i] = p0;
            if (df == 0 && dp == 0) continue;
            int q = Math.Min(Fifths - 1, i * Fifths / firstN);
            int b = n.Inside;
            if (b < 0 || !sim.IsFoodShop(b)) { r.FailNoShop += df; continue; }
            bool market = sim.Map.Buildings[b].Kind == BuildingKind.Market;
            int own = Own(n, market);
            int o = b == own ? 1 : 0;
            if (dp > 0) { r.Buy[o, hr] += dp; r.BuyByFifth[q] += dp; }
            if (df > 0)
            {
                r.Fail[o, hr] += df; r.FailByFifth[q] += df;
                if (n.Money < sim.Cfg.Price) r.FailMoney += df; else r.FailEmpty += df;
                if (o == 0)
                {
                    r.FailOtherN += df; r.FailOtherByFifth[q] += df;
                    int ob = Own(n, false), om = Own(n, true);
                    int ownSame = market ? om : ob;
                    if (ownSame >= 0 && sim.Stock[ownSame] >= 1) r.FailOtherOwnStocked += df;
                    if ((ob >= 0 && sim.Stock[ob] >= 1) || (om >= 0 && sim.Stock[om] >= 1)) r.FailOtherOwnAnyStocked += df;
                    if (ownSame >= 0 && n.Mem.KnowsPlace(ownSame)) r.FailOtherKnewOwn += df;
                    var h = sim.Map.Buildings[n.Home];
                    if (ownSame >= 0 && n.Mem.BeliefFor(ownSame) is { } bo && n.Mem.BeliefFor(b) is { } bc) { r.FailOtherBeliefOwn += df * bo.Result; r.FailOtherBeliefChosen += df * bc.Result; r.FailOtherBeliefN += df; }
                    r.FailOtherSteps += df * sim.Paths.Steps(b, h.DoorX, h.DoorY);
                    if (ownSame >= 0) r.FailOtherNearSteps += df * sim.Paths.Steps(ownSame, h.DoorX, h.DoorY);
                }
                else
                {
                    r.FailOwnN += df;
                }
            }
        }

        // Noon samples on days 3-12 (day index 2..11).
        if ((t - 1) % tpd == 720 && day >= 2)
        {
            for (int i = 0; i < Math.Min(people.Count, firstN); i++)
            {
                var n = people[i];
                if (!n.Alive) continue;
                int q = Math.Min(Fifths - 1, i * Fifths / firstN);
                r.SampN[q]++;
                int ob = Own(n, false), om = Own(n, true);
                if (i < r.EverAny.Length) { r.EverAnyN[q] += r.EverAny[i] ? 1 : 0; if (r.EverAny[i] && kcNow(sim, n) == 0) r.ForgotAny[q]++; if (r.EverOwnBak[i] && !(ob >= 0 && n.Mem.KnowsPlace(ob))) r.ForgotOwnBak[q]++; if (r.EverOwnMkt[i] && !(om >= 0 && n.Mem.KnowsPlace(om))) r.ForgotOwnMkt[q]++; }
                if (ob >= 0 && n.Mem.KnowsPlace(ob)) r.KnowOwnBakery[q]++;
                if (om >= 0 && n.Mem.KnowsPlace(om)) r.KnowOwnMarket[q]++;
                int kc = 0; foreach (int f in sim.FoodShops) if (n.Mem.KnowsPlace(f)) kc++;
                r.KnowFoodCount[q] += kc; if (kc > 0) r.KnowAnyFood[q]++; else r.KnowNone[q]++;
                if (sim.KnowsATavern(n)) r.KnowTavern[q]++;
                r.MemCount[q] += n.Mem.Count;
                bool d6 = day == 5;
                if (d6) r.N6f[q]++;
                for (int s = 0; s < n.Mem.Count; s++)
                {
                    ref var m = ref n.Mem.Items[s];
                    if (d6) r.Kinds6[q, (int)m.Kind]++;
                    if (m.Kind == MemoKind.Stock) { if (m.Subject == ob || m.Subject == om) r.StockOwn[q]++; else r.StockOther[q]++; }
                    if (d6 && m.Kind == MemoKind.Place)
                    {
                        var bk = sim.Map.Buildings[m.Subject].Kind;
                        int pc = sim.IsFoodShop(m.Subject) ? 0 : sim.IsTavern(m.Subject) ? 1 : bk == BuildingKind.House ? 2 : m.Subject == n.Work ? 3 : 4;
                        r.Place6[q, pc]++;
                    }
                }
            }
        }
    }

    public void Run(ExpArgs a)
    {
        int n = a.Seeds.Length;
        var recs = new Rec[n, 2];
        var sims = new TownSim[n, 2];
        Parallel.For(0, 2 * n, i =>
        {
            int s = i / 2; bool big = i % 2 == 1;
            var r = new Rec { Days = a.Days };
            r.DayHungry = new double[a.Days, 7];
            var cache = new Dictionary<(int, bool), int>();
            r.PrevFail = new long[1024]; r.PrevBuy = new long[1024];
            var sim = Experiments.RunTown(a.Seeds[s], a.Days, c => { if (big) BigTownRuns.Big(c); else BigTownRuns.Small(c); }, (sm, t) => Hook(sm, t, r, big, cache, null!));
            int first = sim.Cfg.People;
            double ticks = (double)a.Days * TownClock.TicksPerDay;
            r.People = sim.People.Count; r.FirstGen = first;
            r.Strangers = sim.People.Count(p => p.IsStranger);
            r.Newborns = sim.People.Count(p => p.BornTick >= 0);
            r.Dead = sim.People.Count(p => !p.Alive);
            r.AliveEnd = sim.People.Count(p => p.Alive);
            for (int k = 0; k < sim.People.Count; k++)
            {
                var p = sim.People[k]; double h = p.Stats.HungryTicks;
                r.HungAll += h / ticks;
                if (k < first) { r.HungFirst += h / ticks; r.LivedFirstTicks += r.AliveTicks[k]; r.HungFirstLived += h; if (!p.Alive) r.HungDeadFirst += h / ticks; }
                else if (p.IsStranger) r.HungStrangers += h / ticks;
                else { r.HungNewborns += h / ticks; r.LivedNewTicks += r.AliveTicks[k]; r.HungNewLived += h; }
            }
            recs[s, big ? 1 : 0] = r; sims[s, big ? 1 : 0] = sim;
        });

        string[] names = ["small", "big"];
        double Sum(int c, Func<Rec, double> f) { double t = 0; for (int s = 0; s < n; s++) t += f(recs[s, c]); return t; }

        Console.WriteLine("== Q1 hungry % by day (first generation; fifth 1 = smallest memories; rest = fifths 2-5)");
        Console.Write("  day      ");
        for (int d = 1; d <= a.Days; d++) Console.Write($"{d,6}");
        Console.WriteLine();
        foreach (int c in new[] { 0, 1 })
        {
            foreach (var (label, groups) in new[] { ("all   ", new[] { 5 }), ("fifth1", new[] { 0 }), ("rest  ", new[] { 1, 2, 3, 4 }) })
            {
                Console.Write($"  {names[c],-5} {label}");
                for (int d = 0; d < a.Days; d++)
                {
                    double h = 0, size = 0;
                    for (int s = 0; s < n; s++)
                    {
                        int first = recs[s, c].FirstGen; int fif = first / Fifths;
                        foreach (int g in groups) { h += recs[s, c].DayHungry[d, g]; size += g == 5 ? first : fif; }
                    }
                    Console.Write($"{100 * h / (size * TownClock.TicksPerDay),6:F1}");
                }
                Console.WriteLine();
            }
        }
        Console.WriteLine();

        Console.WriteLine("== Hungry minutes by reason (share of hungry time of first-gen; smallest fifth | rest)");
        foreach (int c in new[] { 0, 1 })
        {
            Console.Write($"  {names[c],-5}");
            for (int g = 0; g < 2; g++)
            {
                double tot = Sum(c, r => Enumerable.Range(0, 5).Sum(w => r.WhyHungry[g, w]));
                Console.Write(g == 0 ? "  fifth1:" : "  rest:");
                for (int w = 0; w < 5; w++) Console.Write($" {Why[w]} {100 * Sum(c, r => r.WhyHungry[g, w]) / tot:F0}%");
                Console.Write($" (hungry min/person/day {tot / (n * (g == 0 ? 0.2 : 0.8) * recs[0, c].FirstGen * a.Days):F0})");
            }
            Console.WriteLine();
        }
        Console.WriteLine();

        Console.WriteLine("== Q2 memory at noon, days 3-12, by fifth (people alive in first gen): knows own bakery / own market / any food shop / none / food shops known / tavern / memos held / Stock memos own : other");
        foreach (int c in new[] { 0, 1 })
        {
            Console.WriteLine($"  {names[c]}");
            for (int q = 0; q < Fifths; q++)
            {
                double N = Sum(c, r => r.SampN[q]);
                Console.WriteLine($"    fifth {q + 1}: ownBak {100 * Sum(c, r => r.KnowOwnBakery[q]) / N:F0}%  ownMkt {100 * Sum(c, r => r.KnowOwnMarket[q]) / N:F0}%  anyFood {100 * Sum(c, r => r.KnowAnyFood[q]) / N:F0}%  none {100 * Sum(c, r => r.KnowNone[q]) / N:F1}%  shops known {Sum(c, r => r.KnowFoodCount[q]) / N:F1}/{sims[0, c].FoodShops.Length}  tavern {100 * Sum(c, r => r.KnowTavern[q]) / N:F0}%  memos {Sum(c, r => r.MemCount[q]) / N:F1}  stock own:other {Sum(c, r => r.StockOwn[q]) / N:F1}:{Sum(c, r => r.StockOther[q]) / N:F1}");
            }
        }
        Console.WriteLine("  forgotten (known earlier in the run, not known at noon): own bakery / own market / every food shop; % of people in the fifth");
        foreach (int c in new[] { 0, 1 })
        {
            Console.Write($"  {names[c],-5}");
            for (int q = 0; q < Fifths; q++) { double N = Sum(c, r => r.SampN[q]); Console.Write($" f{q + 1}: {100 * Sum(c, r => r.ForgotOwnBak[q]) / N:F0}/{100 * Sum(c, r => r.ForgotOwnMkt[q]) / N:F0}/{100 * Sum(c, r => r.ForgotAny[q]) / N:F0}%"); }
            Console.WriteLine();
        }
        Console.WriteLine();
        Console.WriteLine("== Q2 memo kinds per person at day 6 noon (Place Stock Person Route Animal Rule Outcome Promise Story Incident Category Remedy) and Place memos split (food shop, tavern, house, own work, other)");
        string[] kn = Enum.GetNames<MemoKind>();
        foreach (int c in new[] { 0, 1 })
            for (int q = 0; q < Fifths; q++)
            {
                if (q != 0 && q != 2 && q != 4) continue;
                double N = Sum(c, r => r.N6f[q]);
                Console.Write($"  {names[c],-5} fifth {q + 1}:");
                for (int k = 0; k < kn.Length; k++) { double v = Sum(c, r => r.Kinds6[q, k]) / N; if (v >= 0.05) Console.Write($" {kn[k]} {v:F1}"); }
                Console.Write("  | Place:");
                string[] pn = ["food", "tavern", "house", "work", "other"];
                for (int k = 0; k < 5; k++) Console.Write($" {pn[k]} {Sum(c, r => r.Place6[q, k]) / N:F1}");
                Console.WriteLine();
            }
        Console.WriteLine();

        Console.WriteLine("== Q3 purchase attempts per person per day (first gen): own-district shop vs other; failure share; by fifth");
        foreach (int c in new[] { 0, 1 })
        {
            double pd = Sum(c, r => r.FirstGen) * a.Days;
            double fOwn = Sum(c, r => Enumerable.Range(0, 24).Sum(h => r.Fail[1, h])), fOth = Sum(c, r => Enumerable.Range(0, 24).Sum(h => r.Fail[0, h]));
            double bOwn = Sum(c, r => Enumerable.Range(0, 24).Sum(h => r.Buy[1, h])), bOth = Sum(c, r => Enumerable.Range(0, 24).Sum(h => r.Buy[0, h]));
            Console.WriteLine($"  {names[c],-5} own shop: bought {bOwn / pd:F2} failed {fOwn / pd:F2} ({100 * fOwn / Math.Max(1, fOwn + bOwn):F0}% fail) | other shop: bought {bOth / pd:F2} failed {fOth / pd:F2} ({100 * fOth / Math.Max(1, fOth + bOth):F0}% fail) | failures not in a shop {Sum(c, r => r.FailNoShop) / pd:F3}");
            double fe = Sum(c, r => r.FailEmpty), fm = Sum(c, r => r.FailMoney);
            Console.WriteLine($"         failures: empty shop {100 * fe / (fe + fm):F0}%, shop had goods but no money {100 * fm / (fe + fm):F0}%");
            double on = Sum(c, r => r.FailOtherN);
            if (on > 0)
                Console.WriteLine($"         failed at another district's shop ({on / pd:F2}/day): own same-kind shop was stocked {100 * Sum(c, r => r.FailOtherOwnStocked) / on:F0}%, any own food shop stocked {100 * Sum(c, r => r.FailOtherOwnAnyStocked) / on:F0}%, knew own same-kind shop {100 * Sum(c, r => r.FailOtherKnewOwn) / on:F0}%, steps from home to chosen {Sum(c, r => r.FailOtherSteps) / on:F0} vs to own {Sum(c, r => r.FailOtherNearSteps) / on:F0}");
            if (Sum(c, r => r.FailOtherBeliefN) > 0) Console.WriteLine($"         believed stock (last recall) at the failed other shop {Sum(c, r => r.FailOtherBeliefChosen) / Sum(c, r => r.FailOtherBeliefN):F2} vs own same-kind shop {Sum(c, r => r.FailOtherBeliefOwn) / Sum(c, r => r.FailOtherBeliefN):F2}");
            Console.Write($"         by fifth: failed/day");
            for (int q = 0; q < Fifths; q++) Console.Write($" {Sum(c, r => r.FailByFifth[q]) / (pd / Fifths):F2}(other {Sum(c, r => r.FailOtherByFifth[q]) / (pd / Fifths):F2})");
            Console.WriteLine();
            Console.Write("         failures per person-day by hour (own/other) ");
            for (int h = 0; h < 24; h += 2) Console.Write($" {h:00}h {(Sum(c, r => r.Fail[1, h] + r.Fail[1, h + 1]) / pd):F3}/{(Sum(c, r => r.Fail[0, h] + r.Fail[0, h + 1]) / pd):F3}");
            Console.WriteLine();
        }
        Console.WriteLine("== Shops: share of the day empty (stock < 1) by hour, bakeries | markets; mean stock/cap");
        foreach (int c in new[] { 0, 1 })
        {
            int nb = sims[0, c].FoodShops.Count(f => sims[0, c].Map.Buildings[f].Kind == BuildingKind.Bakery), nm = sims[0, c].FoodShops.Length - nb;
            double days = a.Days * (double)n;
            Console.Write($"  {names[c],-5}");
            for (int k = 0; k < 2; k++)
            {
                int cnt = k == 0 ? nb : nm;
                Console.Write(k == 0 ? "  bakery:" : "  market:");
                for (int h = 0; h < 24; h += 3)
                    Console.Write($" {h:00}h {100 * Sum(c, r => r.EmptyHr[k, h] + r.EmptyHr[k, h + 1] + r.EmptyHr[k, h + 2]) / (days * 180 * cnt):F0}%");
            }
            Console.WriteLine();
            Console.Write($"         per shop (id order) empty share / mean stock-to-cap:");
            for (int k = 0; k < sims[0, c].FoodShops.Length; k++)
                Console.Write($" {sims[0, c].BName(sims[0, c].FoodShops[k])} {100 * Sum(c, r => r.EmptyShop[k]) / (days * TownClock.TicksPerDay):F0}%/{100 * Sum(c, r => r.FilledShop[k]) / (days * TownClock.TicksPerDay):F0}%");
            Console.WriteLine();
        }
        Console.WriteLine();

        Console.WriteLine("== Q5 hunger accounting (means per run over seeds)");
        foreach (int c in new[] { 0, 1 })
        {
            double m(Func<Rec, double> f) => Sum(c, f) / n;
            double ppl = m(r => r.People);
            Console.WriteLine($"  {names[c],-5} people in list {ppl:F0} (first gen {m(r => r.FirstGen):F0}, strangers {m(r => r.Strangers):F1}, born in town {m(r => r.Newborns):F1}), dead at end {m(r => r.Dead):F1}");
            Console.WriteLine($"         metric (all in list) {100 * m(r => r.HungAll) / ppl:F2}%  | first gen only {100 * m(r => r.HungFirst) / m(r => r.FirstGen):F2}%  | first gen, per tick alive {100 * Sum(c, r => r.HungFirstLived) / Sum(c, r => r.LivedFirstTicks):F2}%  | newborns per tick alive {100 * Sum(c, r => r.HungNewLived) / Math.Max(1, Sum(c, r => r.LivedNewTicks)):F2}% | strangers contribute {100 * m(r => r.HungStrangers) / ppl:F3} pp, newborns {100 * m(r => r.HungNewborns) / ppl:F3} pp, dead first gen {100 * m(r => r.HungDeadFirst) / ppl:F3} pp");
        }
    }
}
