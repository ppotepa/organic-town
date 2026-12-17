namespace Town.Sim;

/// <summary>Stage 1.4, sleep consolidation: at night memory is replayed, pruned and summarised.</summary>
public sealed partial class TownSim
{
    /// Called every tick for every NPC when SleepConsolidation is on.
    void SleepStep(Npc n)
    {
        var mem = n.Mem;
        if (n.Activity != Activity.Sleeping) { mem.AsleepSince = -1; return; }
        if (mem.AsleepSince < 0) mem.AsleepSince = Tick;
        int hour = TownClock.Hour(Tick), day = Tick / TownClock.TicksPerDay;
        if (Tick - mem.AsleepSince < 3 * 60 || hour < 1 || hour > 5 || mem.LastNight == day) return;
        mem.LastNight = day;
        double hours = (Tick - mem.AsleepSince) / 60.0;
        long r0 = mem.RulesMade, m0 = mem.Merged, p0 = mem.Pruned;
        mem.Consolidate(Tick, Math.Min(1, hours / 6));
        long r = mem.RulesMade - r0, m = mem.Merged - m0, p = mem.Pruned - p0;
        if (r + m + p > 0) n.AddEvent(new NpcEvent(Tick, EventKind.Slept, $"slept: made {r} rules, merged {m}, pruned {p}", -1, -1));
    }
}
