namespace Town.Sim;

/// <summary>What the last injury was, read from its log line: a fight, a wolf, or anything else.</summary>
internal enum HurtCause : byte { Other, Wolf, Fight }

/// <summary>
/// Stage 11.3 (Cfg.Nightmares): sleep can replay a frightening memory, so the NPC wakes more afraid. Fields of the NPC
/// for the nightmares (Sim/Nightmares.cs).
/// </summary>
public sealed partial class Npc
{
    /// Injury count seen by NightmareStep, and the tick and cause of the last injury it noticed.
    internal long SeenInjuries;
    internal int LastHurtTick = int.MinValue / 2;
    internal HurtCause LastHurtBy;
    /// When the current sleep began (−1 = awake), and the day of the last night checked for a nightmare.
    internal int NightAsleepSince = -1, LastNightCheckDay = -1;
    /// Nightmares this NPC has had.
    public int NightmaresHad;
}

/// <summary>Stage 11.3 (Cfg.Nightmares): frightening memories replayed in sleep. Fear and a bad mood, no new behaviour.</summary>
public sealed partial class TownSim
{
    Random? _nightmareRng;
    /// Nightmares had by all NPCs so far.
    public long NightmaresHad;

    /// Called every tick for every living NPC when Cfg.Nightmares is on (Update, after the anger step).
    partial void NightmareStep(Npc n)
    {
        // Remember harm: a rise in the injury count is a new injury, and its log line tells what it was.
        if (n.Stats.Injuries > n.SeenInjuries)
        {
            n.SeenInjuries = n.Stats.Injuries;
            n.LastHurtTick = Tick;
            n.LastHurtBy = HurtCauseOf(n);
        }

        // Sleep: asleep since when (own field, so the night does not depend on Cfg.SleepConsolidation).
        if (n.Activity != Activity.Sleeping) { n.NightAsleepSince = -1; return; }
        if (n.NightAsleepSince < 0) n.NightAsleepSince = Tick;
        int hour = TownClock.Hour(Tick), day = Tick / TownClock.TicksPerDay;
        if (Tick - n.NightAsleepSince < 3 * 60 || hour < 1 || hour > 5 || n.LastNightCheckDay == day) return;
        n.LastNightCheckDay = day;   // once a night, whether or not a dream comes

        double w = FrightWeight(n);
        if (w <= 0) return;
        _nightmareRng ??= new Random(Cfg.Seed * 236887699 + 89);
        double p = Math.Min(0.8, (0.3 + n.P.N) * w);
        if (_nightmareRng.NextDouble() >= p) return;
        Nightmare(n, w);
    }

    /// Fright weight of a night: 1 when hurt within 3 days; else 0.5 when holding a memo of a dangerous animal seen
    /// within 2 days (Animal memos hold the animal and a danger flag, not its species); else 0.
    double FrightWeight(Npc n)
    {
        if (Tick - n.LastHurtTick <= 3 * TownClock.TicksPerDay) return 1;
        for (int i = 0; i < n.Mem.Count; i++)
        {
            var m = n.Mem.Items[i];
            if (m.Kind == MemoKind.Animal && m.Value > 0.5f && Tick - m.ObservedAt <= 2 * TownClock.TicksPerDay) return 0.5;
        }
        return 0;
    }

    void Nightmare(Npc n, double w)
    {
        string what = w < 1 ? "the wolf" : n.LastHurtBy switch { HurtCause.Fight => "the fight", HurtCause.Wolf => "the wolf", _ => "being hurt" };
        if (Cfg.UseDrives) n.D.Safety = Math.Min(100, n.D.Safety + 20 * (0.5 + n.P.N));
        n.Emo.Feel(-0.1, 0, $"bad dream about {what}", Tick);
        n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"had a bad dream about {what}"));
        n.NightmaresHad++;
        NightmaresHad++;
    }

    /// Why the last injury happened, from its newest "Injured" log line (Hurt: "hurt by Wolf 3 ..."; Fight: "fight with ...").
    static HurtCause HurtCauseOf(Npc n)
    {
        for (int k = 0; k < 6 && k < n.LogCount; k++)
        {
            var e = n.RecentEvent(k);
            if (e.Kind != EventKind.Injured) continue;
            if (e.Text.StartsWith("fight with", StringComparison.Ordinal)) return HurtCause.Fight;
            if (e.Text.StartsWith("hurt by Wolf", StringComparison.Ordinal)) return HurtCause.Wolf;
            return HurtCause.Other;
        }
        return HurtCause.Other;
    }
}
