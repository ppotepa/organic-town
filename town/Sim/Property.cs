namespace Town.Sim;

/// <summary>Stage 6.2: ownership of buildings, moving house and changing jobs, a pool of people (added up to Cap,
/// dead ones stay in the list) and death. Nothing calls these in the default town, so behaviour is unchanged.</summary>
public sealed partial class TownSim
{
    /// Owner per building: an NPC id, or −1 for the town. Filled by InitProperty; not yet written by MoveHome or SetJob.
    public int[] Owner = [];

    void InitProperty()
    {
        Owner = new int[Map.Buildings.Count];
        Array.Fill(Owner, -1);
    }

    /// Give n a new home. The old home's trace is unpinned (it may be forgotten now); the new one is stored pinned.
    public void MoveHome(Npc n, int home)
    {
        if (n.Home != n.Work) n.Mem.Unpin(n.Home);
        n.Home = home;
        n.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = home, Value = 1, Source = -1, Pinned = true }, Tick);
        _housemates = null;
    }

    /// Give n a job at a workplace (work = −1: no job). The old workplace is unpinned; the new one is stored pinned.
    public void SetJob(Npc n, Job job, int work)
    {
        if (n.Work >= 0 && n.Work != n.Home) n.Mem.Unpin(n.Work);
        n.Job = job; n.Work = work;
        if (work >= 0) n.Mem.Store(new Memo { Kind = MemoKind.Place, Subject = work, Value = 1, Source = -1, Pinned = true }, Tick);
    }

    /// Add a person at the end of the list (Id = index), in home, as the ctor sets up the town's own people. Sex is not drawn here: the caller sets it.
    public Npc AddPerson(int home, int work, Job job, int slots, Personality p, string name)
    {
        int id = People.Count;
        if (id >= Cap) throw new InvalidOperationException($"no room for another person (capacity {Cap})");
        var mem = MakeMemory(id, slots);
        var npc = new Npc(id, name, home, work, job, mem, Cfg.Seed * 7919 + id, p, Map.Buildings.Count)
        {
            Hunger = 20, Money = 10, Pantry = 2, Health = 100,
            Age = 20,                              // the life cycle ages everyone; a newcomer starts at 20 (its range starts at 18)
        };
        if (Cfg.ClosedMoney) Imported += npc.Money;   // stage 16.1: a newcomer brings its purse from outside
        var h = Map.Buildings[home];
        npc.X = npc.PrevX = h.DoorX; npc.Y = npc.PrevY = h.DoorY;
        npc.Inside = home; _inside[home].Add(id);
        mem.Store(new Memo { Kind = MemoKind.Place, Subject = home, Value = 1, Source = -1, Pinned = true }, Tick);
        if (work >= 0) mem.Store(new Memo { Kind = MemoKind.Place, Subject = work, Value = 1, Source = -1, Pinned = true }, Tick);
        npc.Patience = NextPatience();
        People.Add(npc);
        mem.Similar = SimilarBuildings();
        _housemates = null;
        return npc;
    }

    /// Death: the NPC stays in the list but is skipped from now on. It leaves its building and any hunt.
    public void Die(Npc n)
    {
        if (!n.Alive) return;
        n.Alive = false;
        if (n.Inside >= 0) _inside[n.Inside].Remove(n.Id);
        n.Inside = -1;
        if (n.HuntParty >= 0) EndHunt(n, "died");
        n.Goal = Goal.None; n.GoalBuilding = -1;
        n.Activity = Activity.Resting;
        n.TalkingWith = -1; n.TalkTick = -1;
        foreach (var o in People)
            if (o.TalkingWith == n.Id) { o.TalkingWith = -1; o.TalkTick = -1; }
        if (n.Partner >= 0)
        {
            var p = People[n.Partner];
            if (p.Partner == n.Id) p.Partner = -1;
            n.Partner = -1;
        }
        _housemates = null;
    }
}
