namespace Town.Sim;

/// <summary>Stage 4.4: asking for help (food, coins) and giving it.</summary>
public sealed partial class TownSim
{
    const int AskCooldown = 120;                  // ticks before the same NPC asks again
    const double AskMinLiking = 0.1;              // only ask someone whose affinity is at least this
    int[]? _lastAsk;                              // per NPC: tick of its last ask (very negative = never)

    /// Called every minute for an awake NPC when Requests is on.
    /// A hungry NPC with no food at home and no coins asks the person it likes most nearby for help.
    void RequestStep(Npc n)
    {
        if (n.Hunger < Cfg.HungryAt || n.Pantry != 0 || n.Money >= Cfg.Price) return;
        if (_lastAsk == null)
        {
            _lastAsk = new int[Cap];
            Array.Fill(_lastAsk, int.MinValue / 2);
        }
        if (Tick - _lastAsk[n.Id] < AskCooldown) return;

        // Who is near: the same building, or outdoors within 2 tiles.
        Npc? best = null;
        double bestAff = 0;
        if (n.Inside >= 0)
        {
            foreach (int id in _inside[n.Inside])
                best = Pick(n, People[id], best, ref bestAff);
        }
        else
        {
            foreach (var o in People)
            {
                if (!o.Alive) continue;
                if (o.Inside >= 0) continue;
                if (Math.Max(Math.Abs(o.X - n.X), Math.Abs(o.Y - n.Y)) > 2) continue;
                best = Pick(n, o, best, ref bestAff);
            }
        }
        if (best == null) return;

        // The ask.
        n.Stats.RequestsMade++;
        _lastAsk[n.Id] = Tick;
        double p = Math.Clamp(0.2 + 0.5 * AskAffinity(best, n) + 0.3 * best.P.A, 0, 1);
        bool willing = n.Rng.NextDouble() < p;
        bool canFood = best.Pantry >= 2;
        bool canCoins = !canFood && best.Money >= 2 * Cfg.Price;
        if (willing && (canFood || canCoins))
        {
            string got;
            if (canFood)
            {
                best.Pantry--; n.Pantry++;
                got = "got bread";
                best.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"gave {n.Name} some food", n.Id, n.Inside));
            }
            else
            {
                best.Money -= Cfg.Price; n.Money += Cfg.Price;
                got = $"got {Cfg.Price} coins";
                best.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"gave {n.Name} {Cfg.Price} coins", n.Id, n.Inside));
            }
            n.Stats.RequestsGranted++;
            n.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"asked {best.Name} for food: {got}", best.Id, n.Inside));
            Feel(n, best, +0.1f);
        }
        else
        {
            n.AddEvent(new NpcEvent(Tick, EventKind.Talked, $"asked {best.Name} for food: refused", best.Id, n.Inside));
            Feel(n, best, -0.05f);
        }
    }

    /// The candidate with the highest affinity from n (at least AskMinLiking); ties keep the earlier one.
    Npc? Pick(Npc n, Npc o, Npc? best, ref double bestAff)
    {
        if (o == n) return best;
        double aff = AskAffinity(n, o);
        if (aff < AskMinLiking || (best != null && aff <= bestAff)) return best;
        bestAff = aff;
        return o;
    }

    /// How much `of` likes `toward` (its memory of them, −1..1), or 0 if it does not know them.
    static double AskAffinity(Npc of, Npc toward) =>
        of.Mem.PersonSlot(toward.Id) is int s and >= 0 ? of.Mem.Items[s].Value : 0;

    /// Moves n's affinity to `other` by delta and stores it as a Person memo, as Tell does.
    void Feel(Npc n, Npc other, float delta)
    {
        float aff = (float)AskAffinity(n, other);
        n.Mem.Store(new Memo { Kind = MemoKind.Person, Subject = other.Id, Value = Math.Clamp(aff + delta, -1, 1), ObservedAt = Tick, Source = -1 }, Tick);
    }
}
