namespace Town.Sim;

/// <summary>One intention held in working memory: what to do, where, why, and an optional cue that triggers it
/// ("after work: buy bread").</summary>
public record struct Intent(Goal Goal, int Building, string Why, IntentCue Cue, int Since);

public enum IntentCue : byte { Now, AfterWork, Evening, PassingBy, Project }   // Project: a multi-day goal (stage 8.6), kept until done

/// <summary>Stage 2.2: working memory, a few intentions at once. Capacity grows with the size of the memory.</summary>
public sealed class Agenda
{
    public readonly int Capacity;
    readonly List<Intent> _items = new();
    public IReadOnlyList<Intent> Items => _items;
    public Agenda(int capacity) { Capacity = capacity; }

    /// 3 slots for the smallest memories (8) up to 6 for the largest (1024), on a log scale.
    public static int CapacityFor(int memorySlots) =>
        Math.Clamp(3 + (int)Math.Round(3 * Math.Log((double)memorySlots / 8) / Math.Log(1024.0 / 8)), 3, 6);

    public int Count => _items.Count;

    /// The intent the NPC is acting on right now (cue Now), or none. Several: the most recent.
    public Intent? Current
    {
        get { for (int k = _items.Count - 1; k >= 0; k--) if (_items[k].Cue == IntentCue.Now) return _items[k]; return null; }
    }

    /// Hold a new intention. The same goal at the same building replaces the older one (an identical one is kept as it is,
    /// returns false). When full, the oldest intent that is not current is pushed out ("pushed": counts as forgotten).
    public bool Add(Intent i, out Intent? pushed)
    {
        pushed = null;
        for (int k = _items.Count - 1; k >= 0; k--)
        {
            var o = _items[k];
            if (o.Goal == i.Goal && o.Building == i.Building)
            {
                if (o.Cue == i.Cue) return false;
                _items.RemoveAt(k);
            }
            else if (i.Cue == IntentCue.Now && o.Cue == IntentCue.Now && o.Goal == i.Goal) _items.RemoveAt(k);
        }
        if (_items.Count >= Capacity)
        {
            int idx = _items.FindIndex(o => o.Cue != IntentCue.Now);
            if (idx < 0) idx = 0;
            pushed = _items[idx];
            _items.RemoveAt(idx);
        }
        _items.Add(i);
        return true;
    }

    public bool Remove(Intent i) => _items.Remove(i);
    public int RemoveWhere(Predicate<Intent> p) => _items.RemoveAll(p);

    public Intent? Find(Goal goal, int building)
    {
        foreach (var o in _items) if (o.Goal == goal && o.Building == building) return o;
        return null;
    }

    /// A cue fired: the intent becomes the current one.
    public Intent Promote(Intent i)
    {
        _items.Remove(i);
        _items.RemoveAll(o => o.Cue == IntentCue.Now && o.Goal == i.Goal);
        var now = i with { Cue = IntentCue.Now };
        _items.Add(now);
        return now;
    }

    /// An interruption: with probability 0.35 x (Count / Capacity) one intent is lost, the current one half the time,
    /// otherwise another one at random. Draws only from the given Random.
    public bool Interrupt(Random rng, out Intent lost)
    {
        lost = default;
        if (_items.Count == 0 || rng.NextDouble() >= 0.35 * _items.Count / Capacity) return false;
        int cur = _items.FindLastIndex(o => o.Cue == IntentCue.Now);
        int idx;
        if (cur >= 0 && (_items.Count == 1 || rng.NextDouble() < 0.5)) idx = cur;
        else
        {
            int others = cur >= 0 ? _items.Count - 1 : _items.Count;
            idx = rng.Next(others);
            if (cur >= 0 && idx >= cur) idx++;
        }
        lost = _items[idx];
        _items.RemoveAt(idx);
        return true;
    }

    internal List<Intent> List => _items;
}
