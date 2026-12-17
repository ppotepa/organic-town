namespace Town.Sim;

public enum Topic : byte { Stock, Animal }

/// <summary>Stage 4.2: trust in a person, per topic, learned from checking what they said; and lies.</summary>
public sealed partial class TownSim
{
    /// Who may lie (when Lies is on): the selfish and careless, agreeableness + conscientiousness below 0.8.
    public static bool IsLiar(Npc n) => n.P.A + n.P.C < 0.8;

    /// Starting trust in anyone, on any topic; TrustIn entries that still hold it were never checked.
    public const float TrustStart = 0.5f;

    /// Strength a listener gives hearsay from this teller on this topic (Memory.Store gain). Without trust:
    /// the trusting (high agreeableness) take hearsay more seriously, as before.
    float TrustGain(Npc listener, Npc teller, Topic t)
    {
        float basis = 0.5f + (float)listener.P.A;
        if (!Cfg.Trust) return basis;
        var ti = listener.TrustIn;
        float trust = ti == null ? TrustStart : ti[teller.Id * 2 + (int)t];
        return basis * 2 * trust;
    }

    float[] TrustOf(Npc n)
    {
        if (n.TrustIn == null) { n.TrustIn = new float[Cap * 2]; Array.Fill(n.TrustIn, TrustStart); }
        return n.TrustIn;
    }

    /// The teller may lie about a stock episode (returns it changed): a selfish teller who wants food claims "sold out".
    Memo MaybeLie(Npc teller, Npc listener, Memo m)
    {
        if (!IsLiar(teller) || m.Value <= 0.5f) return m;
        if (!(teller.Pantry < 2 || teller.Hunger >= Cfg.HungryAt)) return m;
        if (teller.Rng.NextDouble() >= 0.5) return m;
        m.Value = 0;
        teller.Stats.LiesTold++;
        return m;
    }

    /// The NPC has just seen for itself whether shop b had goods: check the hearsay it holds about b.
    void Verify(Npc n, int b, bool had)
    {
        var mem = n.Mem;
        for (int slot = 0; slot < mem.Count; slot++)
        {
            var m = mem.Items[slot];
            if (m.Kind != MemoKind.Stock || m.Subject != b || m.Source < 0) continue;
            // About this time of day (±2 h), from the last two days: shops keep a daily rhythm (lead, after dev check:
            // the first rule, ±2 h of now, almost never found anything to check).
            int dtod = Math.Abs(m.TimeOfDay - Tick % TownClock.TicksPerDay); dtod = Math.Min(dtod, TownClock.TicksPerDay - dtod);
            if (dtod > 120 || Tick - m.ObservedAt > 2 * TownClock.TicksPerDay) continue;
            if (mem.SourceMemory && !mem.SourceRemembered(slot, Tick)) continue;
            var ti = TrustOf(n);
            int k = m.Source * 2 + (int)Topic.Stock;
            float old = ti[k];
            bool match = (m.Value > 0.5f) == had;
            if (match) { ti[k] = old + 0.1f * (1 - old); n.Stats.Confirmed++; }
            else { ti[k] = old - 0.15f * old; n.Stats.Contradicted++; }
            n.Stats.Checked++;
            if (Math.Abs(ti[k] - old) > 0.05f)
                n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"{People[m.Source].Name} was {(match ? "right" : "wrong")} about {BName(b)}", m.Source, b));
        }
    }
}
