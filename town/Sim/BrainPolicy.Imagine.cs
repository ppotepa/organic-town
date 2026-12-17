namespace Town.Sim;

public sealed partial class TownSim
{
    /// Weight of the imagined outcome in an option's score (kT per unit of reward).
    const double ImagineGain = 1.0;

    /// Measures only (stage 6.5): how many imagined terms were computed and their summed |value|.
    public long ImagineCalls; public double ImagineAbsSum;

    /// Outcomes are laid down like any own experience (gain 1; arousal acts through encoding). Lead's change after
    /// imagine-dev on dev seeds 1-10: with gain 1 + min(2, |r|) they took 36% of the smallest memories, pushing out
    /// what the NPC knew about shops (small brains 11.9% -> 16.9% hungry); with gain 1, 7% and 13.1%.
    partial void OnReward(Npc n, int ctx, int opt, double r, int dt)
    {
        if (Math.Abs(r) < 0.2) return;
        n.Mem.Store(new Memo { Kind = MemoKind.Outcome, Subject = opt, From = ctx, Value = (float)r, Count = dt, ObservedAt = Tick - dt, Source = -1 },
                    Tick, 1f);
    }

    partial void ImagineTerm(Npc n, Context ctx, Option o, ref double term)
    {
        term = ImagineGain * n.Mem.RecallOutcome((int)o, ctx.Index, Tick, n.Rng);
        ImagineCalls++; ImagineAbsSum += Math.Abs(term);
    }
}
