namespace Town.Sim;

public sealed partial class TownSim
{
    // ---------------------------------------------------------------- deciding

    void Plan(Npc n)
    {
        n.NextPlan = Tick + Cfg.ReplanTicks;
        int h = TownClock.Hour(Tick);
        bool night = h >= 22 || h < 6;
        if (n.Fleeing && n.Goal == Goal.Home && n.Inside != n.Home && n.Health > 20) { BrainPreempted(n); return; } // running home: don't stop for errands
        if (Cfg.Police || Cfg.Court) { bool hd = false; JusticeCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }   // stage 9.4: jail, guard duty
        bool drives = Cfg.UseDrives;
        bool wm = Cfg.WorkingMemory;
        // Afraid: stay in (or go home) until the fear has faded; at night always home, not in a shop or the tavern.
        if (drives && n.D.Safety >= 50 && n.Hunger < Cfg.StarvingAt && !(AtWorkHours(n) && n.D.Safety < 70))
        {
            // Afraid: stay in (or go home) until the fear has faded.
            if (Tick - n.D.FearLogged > 360)
            {
                n.D.FearLogged = Tick;
                n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"afraid: staying in after the {n.D.Danger}", -1, -1));
            }
            Set(n, Goal.Home, n.Inside >= 0 && !night ? n.Inside : n.Home);
            BrainPreempted(n);
            return;
        }
        if (wm && AgendaCues(n, h, night)) { BrainPreempted(n); return; }
        // Stage 11.1: the sick stay home before any funeral, mass, project or bank errand (stage 12: it came after them, so
        // the sick went to funerals and mass and spread the illness there). After the agenda: the sick still run the
        // errands they planned (shopping), which keeps them fed (before the agenda, Contagion alone cost twice the hunger).
        if (Cfg.Contagion || Cfg.Doctor) { bool hd = false; HealthCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }
        if (Cfg.Graves || Cfg.Mourning) { bool hd = false; FuneralCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }   // stage 7.4
        if (Cfg.Births) { bool hd = false; ChildCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }                   // stage 7.3
        if (Cfg.Construction || Cfg.Projects) { bool hd = false; ProjectCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }   // stage 8
        if (Cfg.Bank || Cfg.Loans) { bool hd = false; BankCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }                 // stage 8.1
        if (Cfg.Fights) { bool hd = false; FightCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }                            // stage 9.2
        if (Cfg.Theft) { bool hd = false; CrimeCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }                             // stage 9.1
        if (Cfg.Church) { bool hd = false; ChurchCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }                           // stage 10.2
        if (Cfg.Strangers || Cfg.Bandits) { bool hd = false; OutsiderCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }      // stage 11.4
        if (Cfg.Fires || Cfg.Floods) { bool hd = false; DisasterCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }           // stage 11.5
        if (Cfg.Goods) { bool hd = false; GoodsCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }                            // stage 15.2
        if (Cfg.Festivals) { bool hd = false; FestivalCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }                     // stage 19
        if (Cfg.Wear || Cfg.Crafts) { bool hd = false; CraftCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }               // stage 18
        if (Cfg.Barter) { bool hd = false; BarterCues(n, h, night, ref hd); if (hd) { BrainPreempted(n); return; } }                         // stage 16.6
        // Keep walking to a chosen shop instead of re-choosing every few minutes.
        if (n.Goal == Goal.Buy && n.Inside != n.GoalBuilding && n.Hunger < Cfg.StarvingAt && n.Pantry == 0) return;

        if (n.Asking)
        {
            if (n.Goal == Goal.Tavern && !night && n.Hunger < Cfg.StarvingAt) return; // keep walking to the tavern to ask
            n.Asking = false;
        }

        bool noBuy = wm && Forgot(n, Goal.Buy), noTavern = wm && Forgot(n, Goal.Tavern) || SkipsTavern(n);
        if (Cfg.Policy == PolicyKind.Brain) { BrainDecide(n, Options(n, noBuy, noTavern)); return; }   // stage 3
        RulesDecide(n, h, night, drives, noBuy, noTavern);
    }

    /// The plan rules of stages 0-2 (RulesPolicy): a fixed order of "if" checks.
    void RulesDecide(Npc n, int h, bool night, bool drives, bool noBuy, bool noTavern)
    {
        if (n.Hunger >= Cfg.HungryAt && n.Pantry > 0) Set(n, Goal.Home, n.Home);
        else if (n.Hunger >= Cfg.HungryAt && n.Money >= Cfg.Price && !noBuy) ChooseShop(n);
        else if (night || drives && (n.D.Fatigue >= 70 || h >= 20 && n.D.Fatigue >= 60)) Set(n, Goal.Home, n.Home);
        else if (drives && n.Inside == n.Home && n.Activity == Activity.Sleeping && n.D.Fatigue > (AtWorkHours(n) ? 45 : 25)) Set(n, Goal.Home, n.Home); // still sleeping it off
        else if (AtWorkHours(n)) Set(n, Goal.Work, n.Work);
        else if (n.Pantry < (n.P.C > 0.65 ? 3 : 2) && n.Money >= Cfg.Price * Cfg.BuyAmount && !noBuy) ChooseShop(n); // the diligent restock earlier
        else if (n.Social > 60 && h >= 17 && KnowsATavern(n) && !noTavern) Set(n, Goal.Tavern, TavernFor(n));
        else if (n.Rng.NextDouble() < 0.15 * (0.4 + 1.2 * n.P.O) * (1 + 0.5 * n.Emo.V) * (drives && n.D.Curiosity >= 60 ? 1 + n.D.Curiosity / 100 : 1) * (Cfg.Seasons ? StrollFactor() : 1) && n.Inside >= 0) Stroll(n); // curious and cheerful NPCs wander more
        else if (n.Goal != Goal.Stroll || n.Inside == n.GoalBuilding) Set(n, Goal.Home, n.Home);
    }

    /// How often NPCs chose to ask in the tavern, and how often that got them a stock episode (measures only).
    public long AskChosen, AskSucceeded;

    static void Set(Npc n, Goal g, int b) { n.Goal = g; n.GoalBuilding = b; }

    /// Which food shop? Ask memory how likely each known shop has goods at arrival, weigh by distance.
    void ChooseShop(Npc n)
    {
        Span<int> cand = stackalloc int[FoodShops.Length + 1];
        int c = 0;
        foreach (int b in FoodShops) if (n.Mem.KnowsPlace(b)) cand[c++] = b;
        if (c == 0) { Stroll(n); return; } // knows no shop yet: go exploring
        bool canExplore = c < FoodShops.Length;           // the last option: look for a shop I don't know yet
        bool conf = Cfg.UseConfidence;
        int hr = TownClock.Hour(Tick);
        bool canAsk = conf && KnowsATavern(n) && hr >= 16 && hr < 22;
        Span<double> scores = stackalloc double[c + (canExplore ? 1 : 0) + (canAsk ? 1 : 0)];
        double maxConf = 0;
        int fx = n.Inside >= 0 ? Map.Buildings[n.Inside].DoorX : n.X, fy = n.Inside >= 0 ? Map.Buildings[n.Inside].DoorY : n.Y;
        for (int k = 0; k < c; k++)
        {
            int steps = Paths.Steps(cand[k], fx, fy);
            double belief = n.Mem.StockBelief(cand[k], Tick + steps, Tick, 0.5, n.Rng);
            scores[k] = Cfg.StockKt * belief - Cfg.TravelKt * steps + Cfg.AffectKt * n.PlaceFeeling[cand[k]];
            if (Cfg.PriceMemory) PriceTerm(n, cand[k], ref scores[k]);   // stage 16.3: a dear shop is less attractive
            if (conf)
            {
                double cf = n.Mem.BeliefFor(cand[k])?.Confidence ?? 0;
                if (cf < 0) cf = 0;
                maxConf = Math.Max(maxConf, cf);
                scores[k] += Cfg.ConfidenceKt * (cf - 0.5);
            }
        }
        bool askOpt = canAsk && maxConf < 0.3;
        if (canAsk && !askOpt) scores = scores[..^1];
        int askIdx = c + (canExplore ? 1 : 0);
        if (askOpt) scores[askIdx] = Cfg.AskKt * (1 - maxConf) - Cfg.TravelKt * Paths.Steps(TavernFor(n), fx, fy);
        // Curious NPCs explore more readily; frustration pushes towards trying something else.
        if (canExplore) scores[c] = Cfg.ExploreKt * (0.6 + 0.8 * n.P.O) + (n.Mood == Mood.Frustrated ? 0.5 : 0) + (Cfg.UseDrives ? 0.01 * n.D.Curiosity : 0);
        int pick = n.Mem.Choose(scores, n.Rng);
        var rec = n.Mem.LastChoice;
        rec.What = "which shop"; rec.Tick = Tick; rec.Used.Clear();
        for (int k = 0; k < c; k++) rec.Used.Add((cand[k], k == pick ? 1 : 0));
        bool asked = askOpt && pick == askIdx;
        rec.Result = pick < c ? cand[pick] : -1;
        var opts = new System.Text.StringBuilder();
        for (int k = 0; k < c; k++) opts.Append($"{BName(cand[k])} {n.Mem.BeliefFor(cand[k])?.Result ?? 0:F2} ({Paths.Steps(cand[k], fx, fy)} tiles)  ");
        if (conf) { opts.Clear(); for (int k = 0; k < c; k++) { var br = n.Mem.BeliefFor(cand[k]); double cf = Math.Max(0, br?.Confidence ?? 0); opts.Append($"{BName(cand[k])} {br?.Result ?? 0:F2} {Memory.Sureness(cf)} ({Paths.Steps(cand[k], fx, fy)} tiles)  "); } }
        if (canExplore) opts.Append("explore  ");
        if (askOpt) opts.Append("ask in the tavern");
        string chosen = asked ? "ask in the tavern" : pick < c ? BName(cand[pick]) : "explore";
        n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"buy food -> {chosen}   [{opts.ToString().TrimEnd()}]", -1, pick < c ? cand[pick] : -1));
        if (asked) { Set(n, Goal.Tavern, TavernFor(n)); n.Asking = true; AskChosen++; return; }
        if (pick >= c) { Stroll(n); return; }
        Set(n, Goal.Buy, cand[pick]);
        if (Cfg.WorkingMemory) { _lastShop[n.Id] = cand[pick]; AddIntent(n, new Intent(Goal.Buy, cand[pick], "pantry low", IntentCue.Now, Tick)); }
    }

    // ---------------------------------------------------------------- working memory (stage 2.2)

    readonly Dictionary<int, int> _lastShop = new();
    readonly Dictionary<(int, Goal), int> _forgotGoal = new();

    /// The NPC lost an intent with this goal less than an hour ago and is not starving: it does not pick the need up yet.
    bool Forgot(Npc n, Goal g) => n.Hunger < Cfg.StarvingAt && _forgotGoal.TryGetValue((n.Id, g), out int t) && Tick - t < 60;

    void AddIntent(Npc n, Intent i)
    {
        if (Forgot(n, i.Goal)) return;
        if (n.Agenda.Add(i, out var pushed)) n.Stats.IntentsAdded++;
        if (pushed is Intent p) { n.Stats.IntentsForgotten++; _forgotGoal[(n.Id, p.Goal)] = Tick; }
    }

    /// Big town (14.1): the food shop the NPC knows that is nearest its home door by steps (ties to the lowest id); -1 if none.
    int NearestKnownFoodShop(Npc n)
    {
        int best = -1, bs = int.MaxValue;
        foreach (int s in FoodShops)
        {
            if (!n.Mem.KnowsPlace(s)) continue;
            int st = n.Home >= 0 ? Paths.Steps(s, Map.Buildings[n.Home].DoorX, Map.Buildings[n.Home].DoorY) : 0;
            if (st < bs) { bs = st; best = s; }
        }
        return best;
    }

    /// Adds the intentions this moment gives rise to, drops stale ones and fires cues. True when an intent fired
    /// and became the goal.
    bool AgendaCues(Npc n, int h, bool night)
    {
        var ag = n.Agenda;
        var cur = ag.Current;
        if (cur is Intent c && (n.Goal != c.Goal || n.GoalBuilding != c.Building)) ag.Remove(c); // changed my mind or was turned away
        if (ag.Count > 0) ag.RemoveWhere(o => o.Cue != IntentCue.Project && Tick - o.Since > 1000);
        if (!night && AtWorkHours(n) && n.Pantry < (n.P.C > 0.65 ? 3 : 2) && n.Money >= Cfg.Price * Cfg.BuyAmount)
        {
            int shop = _lastShop.TryGetValue(n.Id, out int ls) ? ls : (Cfg.BigTown && Cfg.Districts ? NearestKnownFoodShop(n) : n.Mem.KnowsPlace(FoodShops[0]) ? FoodShops[0] : -1);
            if (shop >= 0) AddIntent(n, new Intent(Goal.Buy, shop, "pantry low", IntentCue.AfterWork, Tick));
        }
        if (!night && h < 17 && n.Social > 45 && KnowsATavern(n))
            AddIntent(n, new Intent(Goal.Tavern, TavernFor(n), "lonely", IntentCue.Evening, Tick));
        if (night || n.Hunger >= Cfg.HungryAt || ag.Count == 0) return false;
        foreach (var o in ag.Items)
        {
            bool fire = o.Cue == IntentCue.AfterWork ? n.Job != Job.None && !AtWorkHours(n)
                      : o.Cue == IntentCue.Evening && h >= 17;
            if (!fire) continue;
            if (o.Goal == Goal.Buy && n.Money < Cfg.Price || o.Goal == Goal.Tavern && (n.Social < 30 || SkipsTavern(n))) { ag.Remove(o); return false; }
            FireIntent(n, o);
            return true;
        }
        return false;
    }

    /// Walking past a building I meant to visit (cue PassingBy).
    void PassingByCue(Npc n)
    {
        foreach (var o in n.Agenda.Items)
        {
            if (o.Cue != IntentCue.PassingBy) continue;
            var b = Map.Buildings[o.Building];
            if (Math.Abs(b.DoorX - n.X) > 2 || Math.Abs(b.DoorY - n.Y) > 2) continue;
            FireIntent(n, o);
            return;
        }
    }

    void FireIntent(Npc n, Intent o)
    {
        var now = n.Agenda.Promote(o);
        n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"remembered: {(o.Goal == Goal.Buy ? "buy food" : "go to the tavern")} at {BName(o.Building)} ({o.Why})", -1, o.Building));
        if (n.Inside == o.Building) { n.Agenda.Remove(now); n.Stats.IntentsDone++; }
        Set(n, o.Goal, o.Building);
        n.Fleeing = false;
    }

    /// Arrived at the goal building: the intentions for it are done.
    void AgendaArrived(Npc n)
    {
        for (int k = n.Agenda.Count - 1; k >= 0; k--)
        {
            var o = n.Agenda.Items[k];
            if (o.Cue != IntentCue.Project && o.Goal == n.Goal && o.Building == n.GoalBuilding) { n.Agenda.Remove(o); n.Stats.IntentsDone++; }
        }
    }

    /// An interruption (running, a shout, a wound) may knock an intention out of mind.
    void Interrupted(Npc n)
    {
        if (!n.Agenda.Interrupt(n.Rng, out var lost)) return;
        n.Stats.IntentsForgotten++;
        n.ForgotAt = Tick; n.ForgotWhat = $"{lost.Goal} at {BName(lost.Building)}";
        _forgotGoal[(n.Id, lost.Goal)] = Tick;
        n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"forgot why I was going to the {BName(lost.Building).ToLowerInvariant()}", -1, lost.Building));
        if (lost.Cue == IntentCue.Now && n.Goal == lost.Goal && n.GoalBuilding == lost.Building) { n.Goal = Goal.None; n.GoalBuilding = -1; }
    }

    /// Walk towards a random building: the way NPCs discover the town.
    void Stroll(Npc n)
    {
        int b = Map.PlacedAt(n.Rng.Next(Map.PlacedCount));   // reserved lots (8b) are not on the map: draw among the placed
        // Big town (stage 13): a stroll stays within reach, 50 tiles from where the NPC stands (up to 40 draws). Drawn over
        // the whole 256 x 160 map, a stroll, the way to find a shop, crossed the town; the smallest memories, which keep
        // forgetting their shops, were 31% hungry by day 12 (exp big-town-diag). The small town fits within that reach.
        if (Cfg.BigTown)
            for (int k = 0; k < 40 && Math.Abs(Map.Buildings[b].DoorX - n.X) + Math.Abs(Map.Buildings[b].DoorY - n.Y) > 50; k++)
                b = Map.PlacedAt(n.Rng.Next(Map.PlacedCount));
        if (Map.Buildings[b].Kind is BuildingKind.Plot or BuildingKind.Lot) b = n.Home;   // nobody strolls onto an unbuilt plot (8.2) or a reserved lot (8b)
        Set(n, Goal.Stroll, b);
    }
}
