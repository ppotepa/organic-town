namespace Town.Sim;

/// <summary>Stage 4.1: talk. Tell (moved here from TownSim.Inside.cs unchanged) passes gossip from one NPC to another;
/// StreetTalk lets NPCs who meet outdoors or at work talk too.</summary>
public sealed partial class TownSim
{
    /// Gossip: the teller passes on the freshest stock episode it saw itself, and one place.
    /// Returns what the listener learned, for its log.
    string Tell(Npc teller, Npc listener)
    {
        float aff = listener.Mem.PersonSlot(teller.Id) is int s and >= 0 ? listener.Mem.Items[s].Value : 0;
        // Agreeable listeners warm up faster, and the teller's good mood makes it a nicer talk.
        float warm = (float)(0.1 * (0.5 + listener.P.A) * (1 + 0.5 * teller.Emo.V));
        listener.Mem.Store(new Memo { Kind = MemoKind.Person, Subject = teller.Id, Value = Math.Clamp(aff + warm, -1, 1), ObservedAt = Tick, Source = -1 }, Tick);
        bool any = Cfg.TalkAnywhere;
        int slot = any ? FreshestTellable(teller) : teller.Mem.FreshestOwnStock(Tick);
        if (slot >= 0)
        {
            var m = teller.Mem.Items[slot];
            bool hearsay = m.Source >= 0;
            m.Source = teller.Id;
            if (any) Retell(teller, ref m);
            float told = m.Value;
            if (Cfg.Lies) m = MaybeLie(teller, listener, m);   // stage 4.2
            if (Cfg.PriceMemory) TellPrice(teller, listener, m.Subject, m.Value != told);   // stage 16.3
            listener.Mem.Store(m, Tick, TrustGain(listener, teller, Topic.Stock)); // trust: the trusting take hearsay more seriously
            if (!listener.Mem.KnowsPlace(m.Subject))
                listener.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = m.Subject, Value = 1, ObservedAt = Tick, Source = teller.Id }, Tick);
            teller.Stats.GossipTold++; listener.Stats.GossipHeard++;
            if (any && hearsay) return $": heard from {teller.Name} that {BName(m.Subject)} {(m.Value > 0 ? "had goods" : "was sold out")} at {TownClock.Hour(m.ObservedAt):00}:{m.ObservedAt % 60:00} (day {m.ObservedAt / TownClock.TicksPerDay + 1})";
            return $": heard {BName(m.Subject)} {(m.Value > 0 ? "had goods" : "was sold out")} at {TownClock.Hour(m.ObservedAt):00}:{m.ObservedAt % 60:00} (day {m.ObservedAt / TownClock.TicksPerDay + 1})";
        }
        return "";
    }

    /// Freshest stock memo the teller holds, its own or hearsay with fewer than 5 hops, seen within a day; or -1.
    int FreshestTellable(Npc teller)
    {
        var mem = teller.Mem; int best = -1;
        for (int i = 0; i < mem.Count; i++)
        {
            ref var it = ref mem.Items[i];
            if (it.Kind == MemoKind.Stock && it.Hops < 5 && (best < 0 || it.ObservedAt > mem.Items[best].ObservedAt)) best = i;
        }
        return best >= 0 && Tick - mem.Items[best].ObservedAt < TownClock.TicksPerDay ? best : -1;
    }

    /// Reconsolidation: each retelling may drift the time and flip the value (more for an unclear memory).
    void Retell(Npc teller, ref Memo m)
    {
        double unclear = 1 - Math.Clamp(m.Clarity, 0f, 1f);
        double range = 10 + 30 * unclear;
        int drift = (int)Math.Round((teller.Rng.NextDouble() * 2 - 1) * range);
        int t = Math.Min(Tick, m.ObservedAt + drift);
        if (Math.Abs(t - m.ObservedAt) >= 10) m.Altered = true;
        m.ObservedAt = t;
        if (teller.Rng.NextDouble() < 0.03 + 0.15 * unclear) { m.Value = m.Value > 0 ? 0 : 1; m.Altered = true; }
        m.Hops = (byte)(m.Hops + 1);
    }

    /// Called every minute for an awake NPC when TalkAnywhere is on.
    void StreetTalk(Npc n)
    {
        if (n.Fleeing || n.Goal == Goal.Hunt || n.Activity == Activity.Hunting || n.Activity == Activity.Fleeing) return;
        if (n.TalkTick >= 0 && Tick - n.TalkTick < 30) return;
        if (n.Inside < 0)
        {
            double p = 0.05 * (0.5 + n.P.E);
            // Cheap exit first: only scan when the roll succeeds-in-principle is not possible (the partner decides nothing), so scan then roll.
            Npc? other = StreetPartner(n, out bool viaGrid);
            if (!viaGrid)
            for (int i = 0; i < People.Count; i++)
            {
                var o = People[i];
                if (!o.Alive) continue;
                if (o.Id <= n.Id || o.Inside >= 0 || o.Fleeing || o.Goal == Goal.Hunt || o.Activity == Activity.Hunting || o.Activity == Activity.Fleeing || o.Activity == Activity.Sleeping) continue;
                if (Math.Abs(o.X - n.X) > 1 || Math.Abs(o.Y - n.Y) > 1) continue;
                if (o.TalkTick >= 0 && Tick - o.TalkTick < 30) continue;
                other = o; break;
            }
            if (other != null && n.Rng.NextDouble() < p) Chat(n, other, false);
        }
        else if (n.Work >= 0 && n.Inside == n.Work && n.Activity == Activity.Working)
        {
            var here = _inside[n.Work];
            if (here.Count < 2) return;
            var o = People[here[n.Rng.Next(here.Count)]];
            if (o.Id <= n.Id || o.Work != n.Work || o.Activity != Activity.Working) return;
            if (o.TalkTick >= 0 && Tick - o.TalkTick < 30) return;
            if (n.Rng.NextDouble() < 0.01 * (0.5 + n.P.E)) Chat(n, o, true);
        }
    }

    void Chat(Npc a, Npc b, bool work)
    {
        string ha = Tell(b, a), hb = Tell(a, b);
        a.TalkingWith = b.Id; a.TalkTick = Tick; b.TalkingWith = a.Id; b.TalkTick = Tick;
        a.Social = Math.Max(0, a.Social - 3); b.Social = Math.Max(0, b.Social - 3);
        a.Emo.Feel(0.06 * (0.5 + a.P.E), 0.025, $"talked with {b.Name}", Tick);
        b.Emo.Feel(0.06 * (0.5 + b.P.E), 0.025, $"talked with {a.Name}", Tick);
        if (work) { a.Stats.WorkTalks++; b.Stats.WorkTalks++; } else { a.Stats.StreetTalks++; b.Stats.StreetTalks++; }
        string where = work ? "at work" : "in the street";
        int at = work ? a.Work : -1;
        a.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"talked with {b.Name} {where}{ha}", b.Id, at));
        b.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"talked with {a.Name} {where}{hb}", a.Id, at));
        if (Cfg.Relations) AfterTalk(a, b);
        if (Cfg.Legends) StoryTalk(a, b);                  // stage 7.6
        if (Cfg.Witnesses) IncidentTalk(a, b);             // stage 9.3
        if (Cfg.Remedies || Cfg.Strangers) HealthTalk(a, b);   // stage 11.1 / 11.4
    }
}
