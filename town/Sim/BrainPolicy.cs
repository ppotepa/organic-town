namespace Town.Sim;

/// <summary>Stage 3.1: the brain policy. Each open option gets a score (learned value + what memory expects + how hard the
/// needs press + habit + the value of finding out); the best one wins, with the noise of the brain mode.</summary>
public sealed partial class TownSim
{
    // Innate weights, tuned on seeds 1-5 only (see brain-dev): DriveGain scales all drive terms against the Gumbel noise (1 kT);
    // Inertia = a bonus for the option already being carried out (stops flipping every 15 minutes); HungerGain / StrollGain / WorkBonus reshape single drives.
    const double DriveGain = 3, HG = 1.5, SG = 0.3, WG = 3;   // inertia: Cfg.BrainInertia (4)
    const double BrainAlpha = 0.1, BrainGamma = 0.8;

    static Option? OptionOfGoal(Npc n) => n.Goal switch { Goal.Home => Option.Home, Goal.Work => Option.Work, Goal.Buy => Option.Buy, Goal.Tavern => Option.Tavern, Goal.Stroll => Option.Stroll, _ => null };

    static double DriveSum(Npc n) => n.Hunger + 0.5 * n.Social + n.D.Fatigue + n.D.Safety;

    /// A reflex (running home, fear, a remembered intention) took over: what follows is not the pending choice's doing,
    /// so it is dropped unrewarded (review of 3.1).
    /// With Cfg.BrainTraces the pending choice is kept untouched: the next decision credits the reward over the whole gap,
    /// reflex included, to it and the earlier ones, discounted by their age. (Review of 6.4: crediting at every preemption
    /// pulled Q towards the small reflex rewards, about -65% after 10 replans, and counted updates many times.)
    void BrainPreempted(Npc n)
    {
        if (n.Brain is { } b && !Cfg.BrainTraces) b.PendingCtx = -1;
    }

    double BrainReward(Npc n, BrainState b) => Cfg.BrainRewardScale * ((b.PendingDrives - DriveSum(n)) / 100 + 0.01 * Math.Max(0, n.Money - b.PendingMoney)
                     - 1.0 * (n.Stats.Injuries - b.PendingInjuries) - 0.5 * (n.Stats.FailedTrips - b.PendingFailed)
                     + (Cfg.BrainShaping ? PantryWorth * (n.Pantry - b.PendingPantry) : 0));

    /// Shaping (Cfg.BrainShaping): food in the pantry counts as relief to come, 0.8 of a meal's (55 hunger / 100). Without it
    /// buying looks bad (hunger grows on the way, the relief comes later at home and is credited to Home), and eating from
    /// the pantry looks better than it is. Potential-based (the worth of what is held), so it does not change what is best.
    double PantryWorth => 0.8 * Cfg.MealRelief / 100;

    const double TraceLambda = 0.7, TraceMin = 0.05;

    /// Q[pending] and every decision in the ring move by alpha * delta * lambda^(age in replan periods). Replacing traces:
    /// each (context, option) is credited once, with its newest trace (review of 6.4: repeats in the ring added up to an
    /// effective rate of about 0.3 instead of alpha).
    void BrainTraceUpdate(BrainState b, int pi, double delta)
    {
        b.Q[pi] += BrainAlpha * delta;
        Span<int> done = stackalloc int[BrainState.RingSize + 1];
        int nd = 0; done[nd++] = pi;
        for (int j = 0; j < b.RingCount; j++)            // newest first
        {
            int idx = (b.RingHead - 1 - j + BrainState.RingSize) % BrainState.RingSize;
            int qi = b.RingIdx[idx];
            if (done[..nd].Contains(qi)) continue;
            done[nd++] = qi;
            double e = Math.Pow(TraceLambda, (Tick - b.RingTick[idx]) / (double)Cfg.ReplanTicks);
            if (e < TraceMin) continue;
            b.Q[qi] += BrainAlpha * delta * e;
        }
    }

    /// Stage 6.5 fills this in (BrainPolicy.Imagine.cs): what remembered outcomes of similar choices say option o is
    /// worth now, in kT units. Left at 0 when not implemented. Called only when BrainImagine is on.
    partial void ImagineTerm(Npc n, Context ctx, Option o, ref double term);

    /// Stage 6.5: the reward r that the pending choice (context ctx, option opt) earned, dt ticks after it was made.
    /// Called only when BrainImagine is on, before the learned values are updated.
    partial void OnReward(Npc n, int ctx, int opt, double r, int dt);

    void BrainDecide(Npc n, List<Option> options)
    {
        var b = n.Brain ??= new BrainState();
        int h = TownClock.Hour(Tick);
        bool night = h >= 22 || h < 6;
        var d = n.D;
        double top = Math.Max(Math.Max(n.Hunger, n.Social), Math.Max(d.Fatigue, d.Safety));
        Need need = top < 50 ? Need.None : n.Hunger == top ? Need.Hunger : n.Social == top ? Need.Social : d.Fatigue == top ? Need.Fatigue : Need.Fear;
        var ctx = new Context(h / 4, need);
        int k = options.Count;

        // Learning: what happened since the last decision.
        if (b.PendingCtx >= 0 && (Cfg.BrainLearning || Cfg.BrainImagine))
        {
            double r = BrainReward(n, b);
            if (Cfg.BrainImagine) OnReward(n, b.PendingCtx, b.PendingOpt, r, Tick - b.PendingTick);
            if (Cfg.BrainLearning)
            {
                double best = double.NegativeInfinity;
                foreach (var o in options) best = Math.Max(best, b.Q[ctx.Index * BrainState.Options + (int)o]);
                int pi = b.PendingCtx * BrainState.Options + b.PendingOpt;
                double gamma = Cfg.BrainTraces ? 0.6 + 0.35 * n.Patience : BrainGamma;
                double disc = Math.Pow(gamma, Math.Max(1, (Tick - b.PendingTick) / (double)Cfg.ReplanTicks));   // longer gaps discount more
                if (Cfg.BrainTraces) BrainTraceUpdate(b, pi, r + disc * best - b.Q[pi]);
                else b.Q[pi] += BrainAlpha * (r + disc * best - b.Q[pi]);
                b.Updates++; b.RewardSum += r;
            }
        }

        // Scores.
        double memBuy = 0;
        bool anyShop = false; double bestBelief = double.NegativeInfinity, bestConf = 0;
        foreach (int s in FoodShops)
        {
            if (!n.Mem.KnowsPlace(s)) continue;
            var rec = n.Mem.BeliefFor(s);
            if (rec is null) continue;
            if (!anyShop || rec.Result > bestBelief) { bestBelief = rec.Result; bestConf = rec.Confidence < 0 ? 0.5 : rec.Confidence; anyShop = true; }
        }
        if (anyShop) memBuy = Cfg.StockKt * (bestBelief - 0.5) * bestConf;

        var carrying = Cfg.Projects ? ProjectOption(n) ?? OptionOfGoal(n) : OptionOfGoal(n);
        Span<double> tot = stackalloc double[k], val = stackalloc double[k], mem = stackalloc double[k], drv = stackalloc double[k], hab = stackalloc double[k], img = stackalloc double[k];
        for (int i = 0; i < k; i++)
        {
            var o = options[i];
            val[i] = b.Q[ctx.Index * BrainState.Options + (int)o];
            mem[i] = (o == Option.Buy ? memBuy : o == Option.Tavern ? Cfg.AffectKt * n.PlaceFeeling[TavernFor(n)] : 0) + InfoGain(n, o);
            drv[i] = o switch
            {
                Option.Home => 3 * d.Fatigue / 100 + (n.Pantry > 0 ? 4 * HG * n.Hunger / 100 : 0) + 2 * d.Safety / 100 + (night ? 2 : 0),
                Option.Buy => (n.Pantry == 0 ? 4 : 1.5) * HG * n.Hunger / 100 + (n.Pantry < 2 && !options.Contains(Option.Work) ? 1 : 0),
                Option.Work => WG + 1.5 + 0.5 * (n.P.C - 0.5) + (n.Money < 3 * Cfg.Price * Cfg.BuyAmount ? 1 : 0) - 2 * d.Fatigue / 100,
                Option.Save or Option.Build or Option.Steal => 0,
                Option.Tavern => 2.5 * n.Social / 100 + (h >= 17 ? 0.5 : -1),
                _ => SG * (1.5 * d.Curiosity / 100 + 0.5 * (n.P.O - 0.5)) - (night ? 3 : 0),
            };
            if (Cfg.Theft || Cfg.Projects) { double extra = 0; OptionDrive(n, o, ref extra); drv[i] += extra; }   // stage 9 hook: drives of new options
            drv[i] = drv[i] * DriveGain + (o != Option.Stroll && carrying == o ? Cfg.BrainInertia : 0);
            hab[i] = HabitTerm(n, ctx, o);
            tot[i] = val[i] + mem[i] + drv[i] + hab[i];
            if (Cfg.BrainImagine) { double t = 0; ImagineTerm(n, ctx, o, ref t); img[i] = t; tot[i] += t; }
        }
        int pick = n.Mem.Choose(tot, n.Rng);

        // Habit: did it decide this?
        int habMax = 0, noHabBest = 0;
        for (int i = 1; i < k; i++) { if (hab[i] > hab[habMax]) habMax = i; if (tot[i] - hab[i] > tot[noHabBest] - hab[noHabBest]) noHabBest = i; }
        bool fromHabit = pick == habMax && hab[habMax] > 0 && noHabBest != pick;
        var chosen = options[pick];
        b.Decisions++; b.Chosen[(int)chosen]++;
        if (fromHabit) b.HabitDecisions++;
        HabitUpdate(n, ctx, chosen);
        if (Cfg.BrainTraces && b.PendingCtx >= 0) b.Push(b.PendingCtx * BrainState.Options + b.PendingOpt, b.PendingTick);
        b.PendingCtx = ctx.Index; b.PendingOpt = (int)chosen; b.PendingTick = Tick;
        b.PendingDrives = DriveSum(n); b.PendingMoney = n.Money; b.PendingPantry = n.Pantry; b.PendingInjuries = n.Stats.Injuries; b.PendingFailed = n.Stats.FailedTrips;

        var why = n.LastWhy ??= new Why();
        why.Tick = Tick; why.Ctx = ctx; why.Chosen = chosen; why.FromHabit = fromHabit; why.Terms.Clear();
        for (int i = 0; i < k; i++) why.Terms.Add((options[i], val[i], mem[i], drv[i], hab[i], img[i], 0, tot[i]));

        if (b.LastChosen != (int)chosen)
        {
            b.LastChosen = (int)chosen;
            n.AddEvent(new NpcEvent(Tick, EventKind.Decided, $"decided: {chosen.ToString().ToLowerInvariant()} (value {val[pick]:F1}, needs {drv[pick] + mem[pick]:F1}, habit {hab[pick]:F1})", -1, -1));
        }
        Do(n, chosen);
    }
}
