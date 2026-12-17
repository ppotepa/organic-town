namespace Town.Sim;

/// <summary>Stage 4.3: households (one home, one pantry), friends and enemies, quarrels, reputation.</summary>
public sealed partial class TownSim
{
    int[][]? _housemates;

    int[][] Housemates()
    {
        if (_housemates != null) return _housemates;
        var res = new int[Cap][];
        for (int i = 0; i < Cap; i++)
        {
            // Room not yet filled, or the dead: no housemates. The living share a home with the living only.
            if (i >= People.Count || !People[i].Alive) { res[i] = Array.Empty<int>(); continue; }
            res[i] = People.Where(o => o.Alive && o.Id != i && o.Home == People[i].Home && !o.IsStranger && !People[i].IsStranger).Select(o => o.Id).OrderBy(x => x).ToArray();
        }
        return _housemates = res;
    }

    void SetAffinity(Npc x, Npc y, double delta)
    {
        float aff = x.Mem.PersonSlot(y.Id) is int s and >= 0 ? x.Mem.Items[s].Value : 0;
        x.Mem.Store(new Memo { Kind = MemoKind.Person, Subject = y.Id, Value = Math.Clamp(aff + (float)delta, -1, 1), ObservedAt = Tick, Source = -1 }, Tick);
    }

    /// Called every minute for every NPC when Relations is on: housemates share food.
    void HouseholdStep(Npc n)
    {
        if (n.Inside != n.Home || n.Hunger < Cfg.HungryAt || n.Pantry != 0) return;
        foreach (int id in Housemates()[n.Id])
        {
            var g = People[id];
            if (g.Pantry <= 0) continue;
            g.Pantry--; n.Pantry++;
            g.Stats.Gifts++;
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"ate from {g.Name}'s share", g.Id));
            SetAffinity(n, g, 0.05);
            return;
        }
    }

    /// After two NPCs talked: a frustrated, disagreeable one may quarrel.
    void AfterTalk(Npc a, Npc b)
    {
        for (int k = 0; k < 2; k++)
        {
            var x = k == 0 ? a : b; var y = k == 0 ? b : a;
            if (x.Mood != Mood.Frustrated || x.P.A >= 0.4) continue;
            if (x.Rng.NextDouble() >= 0.2) continue;
            SetAffinity(x, y, -0.3); SetAffinity(y, x, -0.3);
            x.Emo.Feel(-0.2, 0.3, $"quarrelled with {y.Name}", Tick);
            y.Emo.Feel(-0.2, 0.3, $"quarrelled with {x.Name}", Tick);
            x.Stats.Quarrels++; y.Stats.Quarrels++;
            x.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"quarrelled with {y.Name}", y.Id));
            y.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"quarrelled with {x.Name}", x.Id));
        }
    }

    /// What the town thinks of this NPC: mean affinity in the memories of those who know it, or 0.
    public double Reputation(int id)
    {
        double sum = 0; int cnt = 0;
        foreach (var o in People)
        {
            if (!o.Alive) continue;
            if (o.Id == id) continue;
            if (o.Mem.PersonSlot(id) is int s and >= 0) { sum += o.Mem.Items[s].Value; cnt++; }
        }
        return cnt == 0 ? 0 : sum / cnt;
    }

    public bool IsFriend(Npc a, int b) => a.Mem.PersonSlot(b) is int s and >= 0 && a.Mem.Items[s].Value > 0.5;
    public bool IsEnemy(Npc a, int b) => a.Mem.PersonSlot(b) is int s and >= 0 && a.Mem.Items[s].Value < -0.3;
}
