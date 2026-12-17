namespace Town.Sim;

/// <summary>Stage 11.2 (Cfg.Alcohol): drinking in the tavern, intoxication that wears off, and its effects on attention,
/// fatigue and anger (through AngerBoost, declared in Violence.cs).</summary>
public sealed partial class Npc
{
    /// Intoxication, 0-1: rises while drinking in the tavern, halves every 2 hours.
    public double Intox;
}

public sealed partial class TownSim
{
    /// Sobering per tick: intoxication halves every 2 hours (120 minutes).
    static readonly double SoberPerTick = Math.Pow(0.5, 1.0 / 120);
    /// Below this, intoxication is taken as zero (so that the early exit in AlcoholStep is reached again).
    const double IntoxFloor = 1e-6;

    /// Minutes spent drinking, summed over all NPCs.
    public long DrinksMinutes;
    double _intoxSum;
    long _intoxSamples;

    /// Mean intoxication at 22:00 over every 22:00 sample so far (one sample per living NPC per day).
    public double MeanIntoxAt22() => _intoxSamples == 0 ? 0 : _intoxSum / _intoxSamples;

    /// Every tick per living NPC, after the attention budget is set (Update).
    partial void AlcoholStep(Npc n)
    {
        if (Tick % TownClock.TicksPerDay == 22 * 60) { _intoxSum += n.Intox; _intoxSamples++; }
        if (n.Intox == 0 && !IsTavern(n.Inside)) return;

        // Drinking: only while socialising in the tavern with money for a drink.
        if (IsTavern(n.Inside) && n.Activity == Activity.Socialising && n.Money >= Cfg.Price && BeerDrink(n.Inside))
        {
            n.Intox = Math.Min(1, n.Intox + 0.004 * (0.5 + n.P.E));
            n.Money -= 0.01;
            if (Cfg.ClosedMoney) { TillOf(n.Inside) += 0.01; Settle(n.Inside); }   // stage 16.1: into the tavern's till
            DrinksMinutes++;
        }

        // Sobering.
        n.Intox *= SoberPerTick;
        if (n.Intox < IntoxFloor) n.Intox = 0;
        if (n.Intox == 0) return;

        // Effects: less attention to lay things down, more fatigue.
        if (Cfg.EncodingAttention) n.Mem.AttentionBudget = Math.Max(0.05, n.Mem.AttentionBudget * (1 - 0.6 * n.Intox));
        if (Cfg.UseDrives) n.D.Fatigue += 0.02 * n.Intox;
    }

    /// Stage 11.2: drink makes anger come easier (multiplies the anger added in Provoke and AngerStep).
    partial void AngerBoost(Npc n, ref double add)
    {
        if (n.Intox > 0) add *= 1 + n.Intox;
    }
}
