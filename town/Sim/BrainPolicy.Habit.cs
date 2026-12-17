namespace Town.Sim;

/// <summary>Stage 3.2: habits (what I usually do in this situation) and curiosity (the value of finding out).</summary>
public sealed partial class TownSim
{
    /// Habit pull of option o in context ctx, in the same units as the value term: 3 x share x habit strength (0-1).
    /// 0 when BrainHabits is off or the NPC has no brain state.
    double HabitTerm(Npc n, Context ctx, Option o)
    {
        if (!Cfg.BrainHabits || n.Brain == null) return 0;
        return 3.0 * HabitShare(n) * n.Brain.Habit[ctx.Index * BrainState.Options + (int)o];
    }

    /// After a choice: strengthen the habit for the chosen option in this context (h += 0.05 (1 - h)), weaken the
    /// other four (h -= 0.02 h). Values stay in 0-1; no randomness.
    void HabitUpdate(Npc n, Context ctx, Option o)
    {
        if (!Cfg.BrainHabits || n.Brain == null) return;
        var h = n.Brain.Habit;
        int baseIx = ctx.Index * BrainState.Options, chosen = (int)o;
        for (int k = 0; k < BrainState.Options; k++)
        {
            ref double v = ref h[baseIx + k];
            if (k == chosen) v += 0.05 * (1 - v); else v -= 0.02 * v;
        }
    }

    /// How much of the decision weight goes to habit rather than deliberation now, 0-1: 0.25 + 0.5 x stress,
    /// stress = max(arousal, fatigue/100, safety/100) (a tired or upset NPC thinks less and follows habit).
    /// 0 when BrainHabits is off.
    double HabitShare(Npc n)
    {
        if (!Cfg.BrainHabits) return 0;
        double stress = Math.Max(n.Emo.Arousal, Math.Max(n.D.Fatigue, n.D.Safety) / 100.0);
        return Math.Clamp(0.25 + 0.5 * Math.Clamp(stress, 0, 1), 0, 1);
    }

    /// Information value of an option: uncertainty x importance. Buy: 1.5 x (1 - c) x hunger/100, c = best confidence
    /// of the last recall of the known food shops (unknown or none = 0), so a hungry NPC unsure of the shops values
    /// going to find out. Stroll: 1.0 x curiosity/100 x share of places not yet known (curiosity 50 without drives).
    /// Other options 0. No allocation.
    double InfoGain(Npc n, Option o)
    {
        if (o == Option.Buy)
        {
            double c = 0;
            foreach (int s in FoodShops)
            {
                var a = n.Mem.BeliefFor(s);
                if (a is not null) c = Math.Max(c, a.Confidence);
            }
            return 1.5 * (1 - Math.Clamp(c, 0, 1)) * n.Hunger / 100.0;
        }
        if (o == Option.Stroll)
        {
            int total = Map.PlacedCount;   // reserved lots (8b) are not on the map
            if (total == 0) return 0;
            int known = 0;
            for (int b = 0; b < Map.Buildings.Count; b++) if (n.Mem.KnowsPlace(b)) known++;
            double cur = Cfg.UseDrives ? n.D.Curiosity : 50;
            return 1.0 * cur / 100.0 * (1.0 - (double)known / total);
        }
        return 0;
    }
}
