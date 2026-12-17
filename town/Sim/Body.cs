namespace Town.Sim;

/// <summary>Stage 2.3: illness and healing.</summary>
public sealed partial class TownSim
{
    /// One minute of the body, when Illness is on.
    void BodyStep(Npc n)
    {
        if (!n.Sick)
        {
            // About once in 20 days; more often when hungry (x3) and when weak (x2).
            double p = 1.0 / (20 * 1440);
            if (n.Hunger >= Cfg.HungryAt) p *= 3;
            if (n.Health < 50) p *= 2;
            if (n.Rng.NextDouble() < p)
            {
                n.Sick = true;
                n.SickUntil = Tick + 1440 + n.Rng.Next(1440);   // one to two days
                n.Stats.Illnesses++;
                n.Emo.Feel(-0.2, 0.1, "fell ill", Tick);
                n.AddEvent(new NpcEvent(Tick, EventKind.Felt, "fell ill"));
            }
            return;
        }

        n.Stats.SickTicks++;
        if (n.Health > 20) n.Health = Math.Max(20, n.Health - 0.01);
        if (n.Inside == n.Home) n.SickUntil--;          // at home the illness passes twice as fast
        if (Tick >= n.SickUntil)
        {
            n.Sick = false;
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, "recovered"));
        }
    }

    /// Share of normal work output (wage and goods), 0-1.
    double WorkFactor(Npc n) => n.Sick ? 0.4 : 1;
}
