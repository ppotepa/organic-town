namespace Town.Sim;

/// <summary>Stage 2.1: drives beyond hunger and the social need, each 0-100 like Hunger.
/// Fatigue: rises while awake (faster with exertion), falls while asleep. Safety: fear after danger, fades.
/// Curiosity: rises when the memory is unsure about what matters (stage 1 confidence).</summary>
public sealed class Drives
{
    public double Fatigue = 30, Safety, Curiosity;
    /// Stage 7.4: grief for the dead, 0-100; halves every 2 days (Sim/Death.cs).
    public double Grief;
    /// What last scared this NPC (for its log), and when a fear was last logged.
    public string Danger = "danger";
    public int FearLogged = -100000;
}

public sealed partial class TownSim
{
    static readonly double SafetyDecay = Math.Pow(0.5, 1.0 / 180);   // half-life 3 hours

    /// One minute of the drives, when UseDrives is on.
    void DriveStep(Npc n)
    {
        var d = n.D;
        if (n.Activity == Activity.Sleeping) d.Fatigue -= 0.25;
        else
        {
            double r = 0.055;   // 0.075 sent the town to bed at 18-20 h (lead, after the 2.4 screenshot)
            if (n.Goal == Goal.Hunt || n.Fleeing || n.Activity is Activity.Hunting or Activity.Fleeing) r *= 2.5;
            else if (n.Activity == Activity.Walking) r *= 1.5;
            if (n.Hunger >= Cfg.HungryAt) r += 0.03;
            d.Fatigue += r;
        }
        d.Fatigue = Math.Clamp(d.Fatigue, 0, 100);

        d.Safety = Math.Min(100, d.Safety * SafetyDecay);

        // Curiosity drifts (time constant 4 h) towards how unsure the memory is about the food shops.
        double best = -1;
        foreach (int b in FoodShops)
        {
            var rec = n.Mem.BeliefFor(b);
            if (rec is not null) best = Math.Max(best, Math.Clamp(rec.Confidence, 0, 1));
        }
        double target = (best < 0 ? 50 : 100 * (1 - best)) * (0.5 + n.P.O);
        d.Curiosity = Math.Clamp(d.Curiosity + (target - d.Curiosity) / 240, 0, 100);
    }

    /// Fear after danger: amount x (0.5 + neuroticism).
    void Scare(Npc n, double amount, Animal a)
    {
        n.D.Safety = Math.Min(100, n.D.Safety + amount * (0.5 + n.P.N));
        n.D.Danger = a.Species.ToString().ToLowerInvariant();
    }

    static string Clock(int tick) => $"{TownClock.Hour(tick):00}:{tick % 60:00}";
}
