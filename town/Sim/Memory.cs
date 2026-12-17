namespace Town.Sim;

/// Outcome (stage 6.5): what followed a choice. Subject = (int)Option, From = Context.Index, Value = reward,
/// Count = ticks from the choice to the reward, ObservedAt = tick of the choice.
/// Promise (stage 8.1): a debt or promise. Subject = the other NPC (or −1 = the bank), Value = amount, ObservedAt = when made,
/// Count = the tick it is due.
/// Story (stage 7.6): a story about a notable death. Subject = story id, Value = the believed day of the event (drifts
/// when retold), Count = how many times this NPC has told it, Source = the teller (−1 = saw it myself), ObservedAt = when heard.
/// Incident (stage 9.3): a crime this NPC saw or heard of. Subject = incident id, From = the suspect (who it believes did
/// it), Value = confidence, Source = the teller (−1 = saw it), ObservedAt = when.
/// Category (stage 10.4): a generalisation formed in sleep. Subject = category kind (see Memory.Generalise.cs),
/// From = its key (a time bin, a house ...), Value = what it says, Count = how many memos it summarises.
/// Remedy (stage 11.1): a belief about a cure. Subject = remedy id, Value = how much it is believed to help (0-1),
/// Source = the teller (−1 = tried it myself), Count = times retold (drift).
/// Price (stage 16.3): a price seen or paid. Subject = building * GoodCount + good, Value = the price, Source as Stock.
public enum MemoKind : byte { Place, Stock, Person, Route, Animal, Rule, Outcome, Promise, Story, Incident, Category, Remedy, Price }

/// <summary>One memory trace of an NPC.</summary>
public struct Memo
{
    public MemoKind Kind;
    public int Subject;        // Place/Stock/Route: building id (Route: destination). Person: NPC id
    public int From;           // Route: start building
    public float Gain;         // how strongly it was laid down (arousal, trust); 1 = plain
    public float Value;        // Stock: 1 had goods, 0 sold out. Person: affinity. Place: 1. Route: length in tiles
    public int ObservedAt;     // absolute tick of the observation (gossip keeps the original time)
    public int Time;           // last refresh (for fading)
    public float Strength;
    public int Source;         // −1 = seen myself, otherwise the NPC who told me
    public bool Pinned;        // home and workplace are never forgotten
    public float Clarity;      // how well it was attended to when laid down, 0-1 (set to 1 when not attending; stage 1.1)
    public short BlurMinutes;  // how far ObservedAt may be off, from poor attention (stage 1.1)
    public int Count;          // Rule: how many stock episodes it summarises (stage 1.4)
    public float SourceStrength; // how well I remember who told me; fades faster than the content (stage 1.3)
    public byte Hops;          // Stock hearsay: how many tellers it passed through (0 = seen myself; stage 4.1)
    public bool Altered;       // changed in a retelling (time or value; stage 4.1)

    public readonly int TimeOfDay => ObservedAt % TownClock.TicksPerDay;
}

public enum BrainMode : byte { Chemical, Minimal }

/// <summary>A recalled answer and how sure the memory is of it (stage 1.2): Confidence 0 = no idea, 1 = certain.</summary>
public readonly record struct Belief(double Value, double Confidence);

/// <summary>What the last recall looked at, for the viewer.</summary>
public sealed class Recall
{
    public string What = "";
    public int Tick;
    public readonly List<(int Slot, double Weight)> Used = new(); // traces that contributed, weight = share
    public double SinkShare;
    public double Result;
    public double Confidence = -1;   // how sure, 0-1; −1 = not computed (UseConfidence off; stage 1.2)
}

/// <summary>
/// NPC memory with a fixed number of slots. Recall is attention:
/// weights ∝ strength · e^{score} over the traces, plus a sink of weight 1 that answers with a prior.
///
/// Two ways to read it out (the test from the humanlike project):
///   Chemical: N molecules sample the weights; the answer is what the molecules report (noisy).
///   Minimal:  the exact weighted average (infinitely many molecules); choices are argmax + Gumbel noise.
/// </summary>
public sealed partial class Memory
{
    public readonly int Capacity, Molecules;
    public readonly BrainMode Mode;
    public readonly Memo[] Items;
    public int Count { get; private set; }
    public readonly Recall LastBelief = new(), LastChoice = new();
    Recall?[] _beliefs = new Recall?[16];   // by shop id; grows on demand (never removed from)
    /// The last "will this shop have goods?" recall for one shop (null if never asked).
    public Recall? BeliefFor(int shop) => (uint)shop < (uint)_beliefs.Length ? _beliefs[shop] : null;
    public long Stores, Forgets, Recalls;

    // Stage 1 switches, copied from TownConfig by TownSim. All off = the old memory, bit for bit.
    public bool EncodingAttention, UseConfidence, SourceMemory, SleepConsolidation;
    /// Attention available for what is laid down this minute (1 = full), set by TownSim each tick (stage 1.1).
    public double AttentionBudget = 1;
    /// Building id -> a building it can be confused with when poorly attended, or −1 (set by TownSim; stage 1.1).
    public int[]? Similar;
    /// Random stream for encoding noise (blur, confusion), owned by the NPC (set by TownSim; stage 1.1).
    public Random? EncodeRng;

    /// Stage 1.1 fills this in (Memory.Encode.cs): clarity, blur and confusion of a trace about to be stored.
    /// It may lower gain (how strongly the trace is laid down) and change m's time, blur or subject.
    partial void Encode(ref Memo m, int now, ref float gain);

    readonly int[] _placeSlot, _personSlot;
    readonly Dictionary<int, int> _animalSlot = new();       // animal id -> slot (Animal: Subject = animal, From = last tile)
    readonly Dictionary<int, int> _priceSlot = new();        // (shop, seen/told) -> slot (Price, stage 16.3)
    readonly Dictionary<int, int> _ruleSlot = new();         // (shop, time-of-day bin) -> slot (Rule)
    readonly Dictionary<long, int> _routeSlot = new();     // (from, to) -> slot
    readonly Dictionary<int, int[]> _routeTiles = new();   // slot -> tile indices (y * width + x), door to door
    readonly double[] _w;
    readonly int[] _hits;
    const double DecayTicks = 3.0 * TownClock.TicksPerDay;
    const double TodSigma = 90;           // minutes: how far apart in time of day two episodes still "match"

    public Memory(int capacity, int molecules, BrainMode mode, int buildings, int people)
    {
        Capacity = capacity; Molecules = molecules; Mode = mode; ActiveCapacity = capacity;
        Items = new Memo[capacity];
        _placeSlot = Enumerable.Repeat(-1, buildings).ToArray();
        _personSlot = Enumerable.Repeat(-1, people).ToArray();
        _w = new double[capacity];
        _hits = new int[capacity];
    }

    public bool KnowsPlace(int building) => _placeSlot[building] >= 0;

    /// Stage 6.2: clears the pin on this building's Place trace, if there is one, so it can be forgotten.
    public void Unpin(int building)
    {
        int s = _placeSlot[building];
        if (s >= 0) Items[s].Pinned = false;
    }
    public int AnimalSlot(int animal) => _animalSlot.GetValueOrDefault(animal, -1);
    static long RouteKey(int from, int to) => (long)from << 32 | (uint)to;
    public int RouteSlot(int from, int to) => _routeSlot.GetValueOrDefault(RouteKey(from, to), -1);
    public ReadOnlySpan<int> RouteTiles(int slot) => _routeTiles.TryGetValue(slot, out var t) ? t : ReadOnlySpan<int>.Empty;
    public int RuleSlot(int shop, int bin) => _ruleSlot.GetValueOrDefault(shop * 16 + bin, -1);
    public int PersonSlot(int npc) => _personSlot[npc];

    public double Effective(int slot, int now) =>
        Items[slot].Pinned ? 5 : Items[slot].Strength * Math.Exp(-(now - Items[slot].Time) / DecayTicks);

    /// Places and persons are refreshed in place; every stock observation is a new episode.
    /// gain scales how strongly the trace is laid down (e.g. arousal at encoding, trust in the teller).
    public void Store(Memo m, int now, float gain = 1)
    {
        Stores++;
        m.Time = now;
        if (m.Clarity == 0) m.Clarity = 1;
        if (m.SourceStrength == 0) m.SourceStrength = 1;
        if (EncodingAttention) Encode(ref m, now, ref gain);
        int slot = m.Kind switch
        {
            MemoKind.Place => _placeSlot[m.Subject],
            MemoKind.Person => _personSlot[m.Subject],
            MemoKind.Animal => AnimalSlot(m.Subject),
            MemoKind.Price => _priceSlot.GetValueOrDefault(PriceKey(m), -1),
            _ => -1,
        };
        if (slot >= 0)
        {
            m.Strength = (float)Math.Min(5, Effective(slot, now) + gain);
            m.Pinned |= Items[slot].Pinned;
            Items[slot] = m;
            return;
        }
        slot = Allocate(now);
        if (slot < 0) return; // everything pinned
        m.Strength = (m.Source < 0 ? 1f : 0.5f) * gain; // hearsay starts weaker than own experience
        m.Gain = gain;
        Items[slot] = m;
        if (m.Kind == MemoKind.Place) _placeSlot[m.Subject] = slot;
        else if (m.Kind == MemoKind.Person) _personSlot[m.Subject] = slot;
        else if (m.Kind == MemoKind.Animal) _animalSlot[m.Subject] = slot;
        else if (m.Kind == MemoKind.Price) _priceSlot[PriceKey(m)] = slot;
    }

    /// A free slot, or the weakest unpinned trace overwritten (forgetting). −1 if everything is pinned.
    int Allocate(int now)
    {
        if (Count < ActiveCapacity) return Count++;
        double weakest = double.MaxValue; int slot = -1;
        for (int i = 0; i < Count; i++)
        {
            if (Items[i].Pinned) continue;
            double s = Effective(i, now);
            if (s < weakest) { weakest = s; slot = i; }
        }
        if (slot < 0) return -1;
        Unindex(slot);
        Forgets++;
        return slot;
    }

    /// Remember the way from one building to another. A shorter way replaces a longer one.
    /// Returns true if the route is new or improved.
    public bool StoreRoute(int from, int to, int[] tiles, int now)
    {
        Stores++;
        int slot = RouteSlot(from, to);
        if (slot >= 0)
        {
            ref var r = ref Items[slot];
            r.Strength = (float)Math.Min(5, Effective(slot, now) + 1);
            r.Time = now;
            if (tiles.Length >= r.Value) return false;
            r.Value = tiles.Length; r.ObservedAt = now;
            _routeTiles[slot] = tiles;
            return true;
        }
        slot = Allocate(now);
        if (slot < 0) return false;
        Items[slot] = new Memo { Kind = MemoKind.Route, From = from, Subject = to, Value = tiles.Length, ObservedAt = now, Time = now, Strength = 1, Source = -1 };
        _routeSlot[RouteKey(from, to)] = slot;
        _routeTiles[slot] = tiles;
        return true;
    }

    /// Drop a trace (e.g. a route that turned out to be blocked). The last trace moves into its slot.
    public void Remove(int slot)
    {
        if ((uint)slot >= (uint)Count) return;
        Unindex(slot);
        int last = Count - 1;
        if (slot != last)
        {
            var moved = Items[last];
            var movedTiles = _routeTiles.GetValueOrDefault(last); // read before Unindex drops it
            Unindex(last);
            Items[slot] = moved;
            switch (moved.Kind)
            {
                case MemoKind.Place: _placeSlot[moved.Subject] = slot; break;
                case MemoKind.Person: _personSlot[moved.Subject] = slot; break;
                case MemoKind.Animal: _animalSlot[moved.Subject] = slot; break;
                case MemoKind.Price: _priceSlot[PriceKey(moved)] = slot; break;
                case MemoKind.Rule: _ruleSlot[moved.Subject * 16 + moved.From] = slot; break;
                case MemoKind.Route: _routeSlot[RouteKey(moved.From, moved.Subject)] = slot; if (movedTiles is not null) _routeTiles[slot] = movedTiles; break;
            }
        }
        Count--;
    }

    void Unindex(int slot)
    {
        ref var m = ref Items[slot];
        if (m.Kind == MemoKind.Place && _placeSlot[m.Subject] == slot) _placeSlot[m.Subject] = -1;
        if (m.Kind == MemoKind.Person && _personSlot[m.Subject] == slot) _personSlot[m.Subject] = -1;
        if (m.Kind == MemoKind.Animal && AnimalSlot(m.Subject) == slot) _animalSlot.Remove(m.Subject);
        if (m.Kind == MemoKind.Price && _priceSlot.GetValueOrDefault(PriceKey(m), -1) == slot) _priceSlot.Remove(PriceKey(m));
        if (m.Kind == MemoKind.Rule && _ruleSlot.GetValueOrDefault(m.Subject * 16 + m.From, -1) == slot) _ruleSlot.Remove(m.Subject * 16 + m.From);
        if (m.Kind == MemoKind.Route)
        {
            long key = RouteKey(m.From, m.Subject);
            if (_routeSlot.GetValueOrDefault(key, -1) == slot) _routeSlot.Remove(key);
            _routeTiles.Remove(slot);
        }
    }
}

public static class TownClock
{
    public const int TicksPerDay = 1440;   // one tick = one minute
    public static int Hour(int tick) => tick % TicksPerDay / 60;
    public static string Format(int tick) => $"day {tick / TicksPerDay + 1}, {Hour(tick):00}:{tick % 60:00}";
    /// Day of the week, 0-6, 0 = Monday (day 1 of a run is a Monday); 6 = Sunday. Stage 10.
    public static int Weekday(int tick) => tick / TicksPerDay % 7;
    public static readonly string[] WeekdayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
}
