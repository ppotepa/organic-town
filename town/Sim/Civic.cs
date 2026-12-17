namespace Town.Sim;

/// <summary>A note on the tavern board: a stock report someone pinned up.</summary>
/// Tavern: where the note was pinned (stage 13: each tavern has its own board; −1 before).
public readonly record struct Notice(int Author, int Shop, bool HadGoods, int ObservedAt, int Posted, int Tavern = -1, double Price = 0);

/// <summary>Stage 5.3: a notice board in the tavern (written gossip that does not change when passed on) and a leader,
/// the NPC with the best reputation.</summary>
public sealed partial class TownSim
{
    public readonly List<Notice> Notices = new();
    /// The leader's id, or −1.
    public int Leader { get; private set; } = -1;

    /// An NPC entered the tavern when Board is on: take down old notes, read up to 3, pin the freshest own observation.
    void BoardVisit(Npc n)
    {
        Notices.RemoveAll(x => Tick - x.Posted > TownClock.TicksPerDay);
        int read = 0;
        for (int i = Notices.Count - 1; i >= 0 && read < 3; i--)
        {
            var nt = Notices[i];
            if (nt.Author == n.Id) continue;
            if (Taverns.Length > 1 && nt.Tavern != n.Inside) continue;   // stage 13: only this tavern's board
            var author = People[nt.Author];
            n.Mem.Store(new Memo { Kind = MemoKind.Stock, Subject = nt.Shop, Value = nt.HadGoods ? 1 : 0, ObservedAt = nt.ObservedAt, Source = nt.Author, Hops = 1 },
                Tick, TrustGain(n, author, Topic.Stock));
            if (Cfg.PriceMemory && nt.Price > 0)   // stage 16.3: the note carries the price
                n.Mem.Store(new Memo { Kind = MemoKind.Price, Subject = nt.Shop, Value = (float)nt.Price, ObservedAt = nt.ObservedAt, Source = nt.Author, Hops = 1 },
                    Tick, TrustGain(n, author, Topic.Stock));
            if (!n.Mem.KnowsPlace(nt.Shop))
                n.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = nt.Shop, Value = 1, ObservedAt = Tick, Source = nt.Author }, Tick);
            n.Stats.GossipHeard++; read++;
            n.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"read on the board: {BName(nt.Shop)} {(nt.HadGoods ? "had goods" : "was sold out")} at {TownClock.Hour(nt.ObservedAt):00}:{nt.ObservedAt % 60:00} (by {author.Name})", nt.Author, n.Inside));
        }
        int slot = n.Mem.FreshestOwnStock(Tick);
        if (slot < 0) return;
        var m = n.Mem.Items[slot];
        foreach (var x in Notices) if (x.Author == n.Id && x.Shop == m.Subject && (Taverns.Length == 1 || x.Tavern == n.Inside)) return;
        Notices.Add(new Notice(n.Id, m.Subject, m.Value > 0, m.ObservedAt, Tick, n.Inside, Cfg.PriceMemory ? n.Mem.OwnPrice(m.Subject) : 0));
        if (Notices.Count > 12 * Taverns.Length) Notices.RemoveAt(0);   // 12 notes a board
    }

    /// Once a day when Board is on: the best-liked NPC leads.
    void UpdateLeader()
    {
        int best = -1; double bv = 0;
        foreach (var p in People)
        {
            if (!p.Alive) continue;
            double r = Reputation(p.Id);
            if (r > bv) { bv = r; best = p.Id; }
        }
        if (best != Leader && best >= 0)
            People[best].AddEvent(new NpcEvent(Tick, EventKind.Felt, $"became the town's leader (reputation {bv:+0.00;-0.00})", -1, -1));
        Leader = best;
    }
}
