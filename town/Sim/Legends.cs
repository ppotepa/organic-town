namespace Town.Sim;

/// <summary>A story about a notable death. Id = its index in TownSim.Stories; Day = the day of the death (1-based, as
/// the viewer shows days); Witnesses = the living housemates and friends of the dead at the time, with their generation.</summary>
public sealed record StoryRecord(int Id, int DeadId, string DeadName, int Day, string Cause, (int Id, int Gen)[] Witnesses);

/// <summary>
/// Stage 7.6: legends. A death is notable when the dead was aged 70 or more, or had 3 or more housemates or friends.
/// Its living witnesses hold a Story memory of it. When two NPCs talk (street, work, tavern), each may retell the
/// story it holds most often; the listener's copy may drift by a day. Stories can outlive every witness.
/// Only with Cfg.Legends.
/// </summary>
public sealed partial class TownSim
{
    /// Every story made, in order; a story's id is its index.
    public readonly List<StoryRecord> Stories = new();
    /// Stories made, and times a story was told (each telling counts once, in either direction).
    public long StoriesMade, StoriesTold;

    Random? _storyRng;                       // own stream: the tellings and drifts of stories
    const int StoryAge = 70, StoryCrowd = 3;
    const double StoryTellChance = 0.3, StoryDriftChance = 0.2;

    /// Called in LifeDay before the slot is taken over, so the dead one's housemates and friends are still in place.
    partial void LegendOnDeath(Npc n)
    {
        var witnesses = new List<Npc>();
        foreach (var o in People)
        {
            if (o.Id == n.Id || !o.Alive) continue;
            if (o.Home == n.Home || IsFriend(n, o.Id)) witnesses.Add(o);
        }
        if (n.Age < StoryAge && witnesses.Count < StoryCrowd) return;

        string cause = n.Sick && n.Health < 30 ? "illness" : "old age";   // the same test as LifeDay's cause
        int id = Stories.Count;
        int day = Tick / TownClock.TicksPerDay + 1;
        Stories.Add(new StoryRecord(id, n.Id, n.Name, day, cause, witnesses.Select(w => (w.Id, w.Generation)).ToArray()));
        StoriesMade++;
        foreach (var w in witnesses)
            w.Mem.Store(new Memo { Kind = MemoKind.Story, Subject = id, Value = day, ObservedAt = Tick, Source = -1 }, Tick);
    }

    /// Called after every conversation when Cfg.Legends is on: each side may retell its favourite story.
    partial void StoryTalk(Npc a, Npc b)
    {
        var rng = _storyRng ??= new Random(Cfg.Seed * 67867967 + 41);
        TellStory(a, b, rng);
        TellStory(b, a, rng);
    }

    /// One direction of a conversation: with probability 0.3 the teller passes on its most told story (ties: lowest id),
    /// unless the listener already knows it. The listener's copy may drift by one day (probability 0.2).
    void TellStory(Npc teller, Npc listener, Random rng)
    {
        if (rng.NextDouble() >= StoryTellChance) return;
        int slot = FavouriteStory(teller.Mem);
        if (slot < 0) return;
        var told = teller.Mem.Items[slot];
        if (StorySlot(listener.Mem, told.Subject) >= 0) return;

        double value = told.Value;
        if (rng.NextDouble() < StoryDriftChance) value += rng.Next(2) == 0 ? -1 : 1;
        listener.Mem.Store(new Memo { Kind = MemoKind.Story, Subject = told.Subject, Value = (float)value, ObservedAt = Tick, Source = teller.Id }, Tick);
        teller.Mem.Items[slot].Count++;
        StoriesTold++;
    }

    /// The Story memory with the highest Count, ties going to the lowest Subject; −1 if none.
    static int FavouriteStory(Memory mem)
    {
        int best = -1;
        for (int i = 0; i < mem.Count; i++)
        {
            var m = mem.Items[i];
            if (m.Kind != MemoKind.Story) continue;
            if (best < 0 || m.Count > mem.Items[best].Count || (m.Count == mem.Items[best].Count && m.Subject < mem.Items[best].Subject))
                best = i;
        }
        return best;
    }

    /// The slot of the Story memory of this story in a memory, or −1.
    static int StorySlot(Memory mem, int story)
    {
        for (int i = 0; i < mem.Count; i++)
            if (mem.Items[i].Kind == MemoKind.Story && mem.Items[i].Subject == story) return i;
        return -1;
    }

    /// Stories whose witnesses are all dead (replaced or not alive) while some living NPC still holds a Story memory of them.
    public int StoriesOutlivingWitnesses()
    {
        int count = 0;
        foreach (var s in Stories)
        {
            if (!s.Witnesses.All(w => !People[w.Id].Alive && !People[w.Id].IsStranger || People[w.Id].Generation != w.Gen)) continue;
            if (People.Any(p => p.Alive && StorySlot(p.Mem, s.Id) >= 0)) count++;
        }
        return count;
    }

    /// Mean |believed day - true day| over all Story memories of the living; 0 if there are none.
    public double MeanDriftDays()
    {
        double sum = 0; int n = 0;
        foreach (var p in People)
        {
            if (!p.Alive) continue;
            var mem = p.Mem;
            for (int i = 0; i < mem.Count; i++)
            {
                var m = mem.Items[i];
                if (m.Kind != MemoKind.Story) continue;
                sum += Math.Abs(m.Value - Stories[m.Subject].Day);
                n++;
            }
        }
        return n == 0 ? 0 : sum / n;
    }
}
