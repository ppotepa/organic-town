namespace Town.Sim;

public sealed partial class TownSim
{
    void Inside(Npc n)
    {
        int b = n.Inside;
        bool entered = n.JustEntered; n.JustEntered = false;
        if (Cfg.Goods && (n.Goal == Goal.Deliver || n.Goal == Goal.Fetch))   // stage 15.2: hand over or pick up a load
        {
            bool handled = false;
            GoodsArrive(n, b, ref handled);
            if (handled) return;
        }
        if ((Cfg.Crafts || Cfg.Wear) && n.Goal == Goal.BuyGoods && b == n.GoalBuilding)   // stage 18.2: buying clothes, shoes, tools ...
        {
            bool handled = false;
            CraftShop(n, b, ref handled);
            if (handled) return;
        }
        if (Cfg.Barter) { bool handled = false; BarterInside(n, b, ref handled); if (handled) return; }   // stage 16.6: trading in kind
        if (Cfg.Festivals && n.Goal == Goal.Festival) { bool handled = false; FestivalInside(n, b, ref handled); if (handled) return; }   // stage 19
        if (b == n.Home)
        {
            if (n.Hunger >= Cfg.HungryAt && n.Pantry > 0)
            {
                n.Emo.Feel(0.05 + 0.35 * n.Hunger / 100, -0.1, "ate", Tick);
                n.Pantry--; n.Hunger = Math.Max(0, n.Hunger - Cfg.MealRelief); n.Stats.Meals++;
                n.AddEvent(new NpcEvent(Tick, EventKind.Ate, $"ate at home (pantry {n.Pantry} left)", -1, b));
                n.Activity = Activity.Eating; n.NextPlan = Tick;
            }
            else if (Cfg.UseDrives)
            {
                int h = TownClock.Hour(Tick);
                bool night = h >= 22 || h < 6;
                bool was = n.Activity == Activity.Sleeping;
                bool sleep = was ? !(n.D.Fatigue <= 10 && (!night || h >= 5) || !night && n.D.Fatigue <= 25) : n.D.Fatigue >= 50 || night && n.D.Fatigue >= 25;
                n.Activity = sleep ? Activity.Sleeping : Activity.Resting;
                if (sleep && !was && h >= 17 && h < 22)
                    n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"tired, going to bed at {Clock(Tick)}", -1, b));
            }
            else n.Activity = TownClock.Hour(Tick) is >= 22 or < 6 ? Activity.Sleeping : Activity.Resting;
        }
        else if (b == n.Work && AtWorkHours(n))
        {
            n.Activity = Activity.Working;
            double wf = Cfg.Illness ? WorkFactor(n) : 1;   // a sick NPC works less (stage 2.3)
            n.Stats.WorkTicks++;
            if (Cfg.ClosedMoney || Cfg.Barter) PayWage(n, wf);   // stage 16.1: from the workplace's till (or in kind)
            else n.Money += Cfg.WagePerTick * wf;
            if (Cfg.Skills) SkillWork(n, ref wf);          // stage 8.4: practice raises output (not the wage)
            if (Cfg.LabourMarket) wf *= WorkStartFactor(n); // stage 16.4: a newcomer works at half output for 2 days
            if (Cfg.Wear) ToolWork(n, ref wf);             // stage 18.1: a tool raises output (not the wage)
            if (Cfg.RestDays) wf *= SaturdayBake(n, Tick);  // stage 19.2: more bread on Saturday for Sunday
            if (Cfg.NewJobs) MaterialsWork(n, wf);         // stage 8.3
            if (Cfg.Construction) ConstructionWork(n, wf); // stage 8.2
            n.Emo.V += 0.0006 * (n.P.C - 0.35); // the diligent like working, the careless do not
            if (Cfg.Crafts) CraftWork(n, wf);      // stage 18: craft recipes (Sim/Crafts.cs)
            if (Cfg.Goods) GoodsWork(n, wf);       // stage 15.1: recipes (Sim/Recipes.cs) instead of the two lines below
            else
            {
                if (n.Job == Job.Baker) { int sb = Cfg.BigTown ? n.Work : Bakery; Stock[sb] = Math.Min(ShopMax(sb), Stock[sb] + Cfg.BreadPerBakerTick * wf); }
                if (n.Job == Job.Farmer) { int sm = Cfg.BigTown ? MarketForFarmer(n) : Market; Stock[sm] = Math.Min(ShopMax(sm), Stock[sm] + Cfg.ProducePerFarmerTick * wf * (Cfg.Seasons ? ProduceFactor() : 1)); }
            }
        }
        // Try to buy on arrival, and again every half hour while waiting inside (e.g. a hungry baker).
        if (IsFoodShop(b) && n.Goal == Goal.Buy && (entered || Tick >= n.NextShopTry)) Shop(n, b);
        if (Cfg.Board && entered && IsTavern(b)) BoardVisit(n);   // stage 5.3
        if ((Cfg.Bank || Cfg.Loans) && entered) BankVisit(n, b); // stage 8.1
        if (IsTavern(b) && n.Goal == Goal.Tavern) Socialise(n);
    }

    void Shop(Npc n, int b)
    {
        n.Activity = Activity.Shopping;
        bool has = Stock[b] >= 1;
        int want = Math.Min(Cfg.BuyAmount, (Cfg.Crafts ? PantryCap(n) : Cfg.PantryMax) - n.Pantry);   // 18.6: a pot holds 3 more
        double price = Cfg.DynamicPrices ? PriceAt(b) : Cfg.Price;   // stage 5.1
        if (Cfg.MarketDay) price *= MerchantFactor(b);               // stage 10.1: the travelling merchant sells cheaper
        if (Cfg.MarketPrices) ShopPrice(n, b, ref price);            // stage 16.2: the shop's price from supply and demand
        int can = Math.Min(want, Math.Min((int)Stock[b], (int)(n.Money / price)));
        if (Cfg.MarketPrices) ShopDemand(b, want, can);              // stage 16.2: what was wanted and what was sold
        if (Cfg.PriceMemory) SeePrice(n, b, price);                  // stage 16.3: a Price memo
        // Appraisal: how good was this, against what I expected? (prediction error on "has goods")
        double expected = n.Mem.BeliefFor(b)?.Result ?? 0.5;
        double surprise = (has ? 1 : 0) - expected;
        double dv = 0.5 * surprise + (can > 0 ? 0.1 : -0.15);
        n.Emo.Feel(dv, 0.4 * Math.Abs(surprise), can > 0 ? $"bought at {BName(b)}" : $"{BName(b)} {(has ? "too dear" : "sold out")}", Tick);
        n.PlaceFeeling[b] = (float)Math.Clamp(0.7 * n.PlaceFeeling[b] + dv, -1, 1);
        float gain = Cfg.EmotionalMemory ? (float)(1 + Cfg.MemoryArousalGain * n.Emo.Arousal) : 1f;
        n.Mem.Store(new Memo { Kind = MemoKind.Stock, Subject = b, Value = has ? 1 : 0, ObservedAt = Tick, Source = -1 }, Tick, gain);
        if (Cfg.Trust) Verify(n, b, has);   // stage 4.2: does what I was told about this shop hold?
        if (can > 0)
        {
            Stock[b] -= can; n.Money -= can * price; n.Pantry += can; n.Stats.Purchases++;
            if (Cfg.ClosedMoney) PaySale(n, b, can, price);          // stage 16.1: the money goes into the shop's till
            if (Cfg.MarketDay) MarketBought(n, b, can);              // stage 10.1
            n.AddEvent(new NpcEvent(Tick, EventKind.Bought, $"bought {can} at {BName(b)} ({Stock[b]:F0} left)", -1, b));
            Set(n, Goal.Home, n.Home);
        }
        else
        {
            n.Stats.FailedTrips++;
            n.NextShopTry = Tick + 30;
            n.AddEvent(new NpcEvent(Tick, EventKind.SoldOut, has ? $"{BName(b)} has goods but I can't pay" : $"{BName(b)} sold out", -1, b));
            n.Goal = Goal.None; // re-plan now: the fresh "sold out" memory makes the other shop or exploring likelier
        }
        n.NextPlan = Tick;
    }

    void Socialise(Npc n)
    {
        n.Activity = Activity.Socialising;
        n.Social = Math.Max(0, n.Social - 0.4);
        if (n.Social < 10) n.NextPlan = Tick;
        var here = _inside[n.Inside];
        if (here.Count < 2 || n.Rng.NextDouble() >= Cfg.GossipChance * (n.Asking ? 3 : 1) * (0.5 + n.P.E) * (1 + 0.5 * n.Emo.V)) return;
        var other = People[here[n.Rng.Next(here.Count)]];
        if (other.Id == n.Id) return;
        string heardByN = Tell(other, n), heardByOther = Tell(n, other);
        if (Cfg.Legends) StoryTalk(n, other);              // stage 7.6
        if (Cfg.Witnesses) IncidentTalk(n, other);         // stage 9.3
        if (Cfg.Remedies || Cfg.Strangers) HealthTalk(n, other);   // stage 11.1 / 11.4
        n.TalkingWith = other.Id; n.TalkTick = Tick; other.TalkingWith = n.Id; other.TalkTick = Tick;
        // A talk feels good (more so for extraverts), and moods spread: each moves towards the other's.
        double vn = n.Emo.V, vo = other.Emo.V;
        n.Emo.V += 0.2 * (vo - vn); other.Emo.V += 0.2 * (vn - vo);
        n.Emo.Feel(0.12 * (0.5 + n.P.E), 0.05, $"talked with {other.Name}", Tick);
        other.Emo.Feel(0.12 * (0.5 + other.P.E), 0.05, $"talked with {n.Name}", Tick);
        n.PlaceFeeling[n.Inside] = (float)Math.Clamp(0.9 * n.PlaceFeeling[n.Inside] + 0.1, -1, 1);
        other.PlaceFeeling[n.Inside] = (float)Math.Clamp(0.9 * other.PlaceFeeling[n.Inside] + 0.1, -1, 1);
        n.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"talked with {other.Name}{heardByN}", other.Id, n.Inside));
        other.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"talked with {n.Name}{heardByOther}", n.Id, n.Inside));
        if (Cfg.Relations) AfterTalk(n, other);   // stage 4.3: friendship, quarrels
        if (n.Asking && heardByN.Length > 0)
        {
            n.Asking = false; AskSucceeded++;
            n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"asked around{heardByN}", other.Id, n.Inside));
            n.NextPlan = Tick;
        }
    }

    /// Log a change of mood once it has lasted 20 minutes, with its most recent cause.
    void LogMood(Npc n)
    {
        var m = n.Mood;
        if (m == n.LoggedMood) { n.MoodSince = Tick; return; }
        if (Tick - n.MoodSince < 20) return;
        if (m != Mood.Tired && n.LoggedMood != Mood.Tired || Math.Abs(n.Emo.V) > 0.25)
        {
            string why = n.Emo.CauseTick >= Tick - 120 && n.Emo.Cause.Length > 0 ? $" ({n.Emo.Cause})" : "";
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"feels {m.ToString().ToLowerInvariant()}{why}", -1, -1));
        }
        n.LoggedMood = m; n.MoodSince = Tick;
    }
}
