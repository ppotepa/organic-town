namespace Town.Sim;

/// <summary>Stage 9.2 (Cfg.Fights): anger, fights, grudges, revenge. Violence is abstract: health loss, an injury
/// count and one neutral log line.</summary>
public sealed partial class Npc
{
    /// The NPC this one is angry at (the last cause), or −1.
    public int AngerAt = -1;
    /// Quarrel counter already seen by AngerStep (to detect a new quarrel).
    internal long QuarrelSeen;
    /// Last lost fight: when and against whom (−1 = none).
    internal int LostTick = int.MinValue, LostTo = -1;
}

public sealed partial class TownSim
{
    Random? _fightRng;
    public long Fights, FightInjuries;
    static readonly double AngerDecay = Math.Pow(0.5, 1.0 / 360);   // half-life 6 hours

    /// Stage 11 (alcohol) can add anger here.
    partial void AngerBoost(Npc n, ref double add);

    /// Raise n's anger at `at` by `amount` (capped at 100; stage 11 may change it through AngerBoost) and remember the target.
    public void Provoke(Npc n, int at, double amount)
    {
        AngerBoost(n, ref amount);
        n.Anger = Math.Clamp(n.Anger + amount, 0, 100);
        if (at >= 0) n.AngerAt = at;
    }

    partial void AngerStep(Npc n)
    {
        _fightRng ??= new Random(Cfg.Seed * 160481183 + 67);
        // A new quarrel (Relations.AfterTalk logs "quarrelled with" and counts it): anger at the other.
        if (n.Stats.Quarrels != n.QuarrelSeen)
        {
            n.QuarrelSeen = n.Stats.Quarrels;
            for (int k = 0; k < 4 && k < n.LogCount; k++)
            {
                var e = n.RecentEvent(k);
                if (e.Other >= 0 && e.Text.StartsWith("quarrelled with", StringComparison.Ordinal)) { Provoke(n, e.Other, 40); break; }
            }
        }
        if (n.Hunger > 80) n.Anger = Math.Min(100, n.Anger + 0.01);
        double add = 0; AngerBoost(n, ref add);
        if (add != 0) n.Anger = Math.Clamp(n.Anger + add, 0, 100);
        if (n.Anger <= 0) return;
        n.Anger *= AngerDecay;
        if (n.Anger < 0.01) { n.Anger = 0; n.AngerAt = -1; return; }
        if (n.Anger <= 50 || n.AngerAt < 0 || n.JailUntil > Tick) return;
        var t = People[n.AngerAt];
        if (!t.Alive) { n.AngerAt = -1; return; }
        bool near = n.Inside >= 0 ? t.Inside == n.Inside
                                   : t.Inside < 0 && Math.Abs(t.X - n.X) <= 2 && Math.Abs(t.Y - n.Y) <= 2;
        if (!near) return;
        if (_fightRng.NextDouble() >= 0.02 * (1 - n.P.A) * (InFestivalCrowd(n) && n.Intox > 0.3 ? 1.5 : 1)) return;   // 19.1
        Fight(n, t);
    }

    void Fight(Npc a, Npc v)
    {
        double da = 5 + _fightRng!.NextDouble() * 5, dv = 10 + _fightRng.NextDouble() * 10;
        a.Health = Math.Max(1, a.Health - da); v.Health = Math.Max(1, v.Health - dv);
        a.Stats.Injuries++; v.Stats.Injuries++; FightInjuries += 2; Fights++;
        ReportIncident(IncidentKind.Fight, a, v.Id, a.Inside, da + dv);
        a.Anger = 20;
        Provoke(v, a.Id, 40);
        SetAffinity(a, v, -0.3); SetAffinity(v, a, -0.3);
        v.P = v.P with { N = Math.Min(1f, v.P.N + 0.02f) };
        v.LostTick = Tick; v.LostTo = a.Id;
        a.Emo.Feel(-0.2, 0.5, $"fight with {v.Name}", Tick);
        v.Emo.Feel(-0.4, 0.6, $"fight with {a.Name}", Tick);
        a.AddEvent(new NpcEvent(Tick, EventKind.Injured, $"fight with {v.Name} (health {a.Health:F0})", v.Id, a.Inside));
        v.AddEvent(new NpcEvent(Tick, EventKind.Injured, $"fight with {a.Name} (health {v.Health:F0})", a.Id, a.Inside));
        foreach (int id in Housemates()[v.Id])
            if (id != a.Id && People[id].Alive) SetAffinity(People[id], a, -0.1);
    }

    partial void FightCues(Npc n, int hour, bool night, ref bool handled)
    {
        // Avoidance: lost a fight within 2 days, and the winner is in the tavern: not going there.
        if (n.LostTo >= 0 && Tick - n.LostTick < 2 * TownClock.TicksPerDay && n.Goal == Goal.Tavern
            && People[n.LostTo].Alive && IsTavern(People[n.LostTo].Inside))
        {
            Set(n, Goal.Home, n.Inside >= 0 && !IsTavern(n.Inside) ? n.Inside : n.Home);
            handled = true; return;
        }
        // Revenge: where the target is expected, outside own work hours.
        if (n.Anger <= 70 || n.AngerAt < 0 || night || n.Activity == Activity.Sleeping || AtWorkHours(n)) return;
        var t = People[n.AngerAt];
        if (!t.Alive || n.JailUntil > Tick) return;
        _fightRng ??= new Random(Cfg.Seed * 160481183 + 67);
        if (_fightRng.NextDouble() >= 0.3 * (1 - n.P.A)) return;
        int b = AtWorkHours(t) && t.Work >= 0 ? t.Work : t.Home;
        Set(n, Goal.Home, b);
        handled = true;
    }

    /// Living pairs whose affinities are both below −0.5.
    public int FeudPairs()
    {
        int c = 0;
        for (int i = 0; i < People.Count; i++)
        {
            var a = People[i]; if (!a.Alive) continue;
            for (int j = i + 1; j < People.Count; j++)
            {
                var b = People[j]; if (!b.Alive) continue;
                if (a.Mem.PersonSlot(j) is int s and >= 0 && a.Mem.Items[s].Value < -0.5
                    && b.Mem.PersonSlot(i) is int u and >= 0 && b.Mem.Items[u].Value < -0.5) c++;
            }
        }
        return c;
    }
}
