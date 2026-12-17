namespace HumanLikeWorld.Sim;

public enum TraceKind : byte { Taste, Place }

/// <summary>One memory trace = one receptor patch in the humanlike's brain.</summary>
public struct Trace
{
    public TraceKind Kind;
    public int Species;
    public int X, Y;          // Place: where the bush is
    public float Value;       // Taste: how it tasted (+1 food, −1 poison). Place: 1 if last seen ripe, 0 if eaten
    public int Time;          // tick of the last update
    public float Strength;    // grows with use, fades with time
}

/// <summary>What the last recall did, for the viewer: which traces the molecules bound to.</summary>
public sealed class RecallRecord
{
    public TraceKind Kind;
    public int Tick;
    public int QuerySpecies = -1;          // Taste recall: the species asked about
    public int Molecules;                  // molecules released
    public int Free;                       // molecules that bound to nothing (the sink)
    public readonly List<(int Slot, int Count)> Bound = new(); // slot index -> molecules bound there
    public int Chosen = -1;                // Place recall: slot picked as the goal
}

/// <summary>
/// Chemical key-value memory (see humanlike/Chemistry.cs). A recall releases N query molecules. Each one
/// binds trace j with Boltzmann weight e^{score_j} or stays free (weight 1: the sink, c = 1). The readout
/// is what the bound molecules report. Few molecules give a noisy readout; many traces give crosstalk.
///
/// Scale: Capacity (number of traces) and Molecules (per recall). Both cost energy:
/// upkeep per tick for every slot, and a price per molecule per recall.
/// </summary>
public sealed class Brain
{
    public readonly int Capacity, Molecules;
    public readonly Trace[] Slots;
    public int Count { get; private set; }
    public readonly RecallRecord LastRecall = new();
    public long Recalls, Stores, Forgets;

    readonly Dictionary<int, int> _placeIndex = new();   // bush cell -> slot
    readonly int[] _tasteIndex;                          // species -> slot (or −1)
    readonly double[] _w;
    readonly int[] _hits;
    readonly double _decayTicks;

    public Brain(int capacity, int molecules, int species, double decayTicks)
    {
        Capacity = capacity; Molecules = molecules;
        Slots = new Trace[capacity];
        _tasteIndex = Enumerable.Repeat(-1, species).ToArray();
        _w = new double[capacity];
        _hits = new int[capacity];
        _decayTicks = decayTicks;
    }

    public bool HasTaste(int species) => _tasteIndex[species] >= 0;

    public void Clear()
    {
        Count = 0; _placeIndex.Clear(); Array.Fill(_tasteIndex, -1);
    }

    public double EffectiveStrength(int slot, int now) =>
        Slots[slot].Strength * Math.Exp(-(now - Slots[slot].Time) / _decayTicks);

    /// Write or refresh a trace. A full memory overwrites its weakest trace (forgetting).
    public void Store(Trace t, int now)
    {
        t.Time = now;
        int slot = t.Kind == TraceKind.Taste ? _tasteIndex[t.Species] : _placeIndex.GetValueOrDefault(t.Y * 65536 + t.X, -1);
        if (slot >= 0)
        {
            ref var old = ref Slots[slot];
            t.Strength = (float)Math.Min(5, EffectiveStrength(slot, now) + 1);
            old = t;
            Stores++;
            return;
        }
        if (Count < Capacity) slot = Count++;
        else
        {
            slot = 0; double weakest = double.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                double s = EffectiveStrength(i, now);
                if (s < weakest) { weakest = s; slot = i; }
            }
            Unindex(slot);
            Forgets++;
        }
        t.Strength = 1;
        Slots[slot] = t;
        if (t.Kind == TraceKind.Taste) _tasteIndex[t.Species] = slot; else _placeIndex[t.Y * 65536 + t.X] = slot;
        Stores++;
    }

    void Unindex(int slot)
    {
        ref var t = ref Slots[slot];
        if (t.Kind == TraceKind.Taste) { if (_tasteIndex[t.Species] == slot) _tasteIndex[t.Species] = -1; }
        else _placeIndex.Remove(t.Y * 65536 + t.X);
    }

    /// Chemical recall over all traces: score(slot) is the binding energy in kT. Fills LastRecall and
    /// returns per-slot molecule counts in LastRecall.Bound. Cost: one molecule batch.
    public RecallRecord Recall(TraceKind kind, Func<int, double> score, int now, Random rng, int querySpecies = -1)
    {
        Recalls++;
        var rec = LastRecall;
        rec.Kind = kind; rec.Tick = now; rec.QuerySpecies = querySpecies; rec.Molecules = Molecules;
        rec.Bound.Clear(); rec.Chosen = -1; rec.Free = 0;

        // Boltzmann weights relative to the best score, sink weight = e^{0}. A trace's receptor copy number
        // is its effective strength, so occupancy ∝ strength · e^{score}: faded memories bind fewer molecules.
        double max = 0;
        for (int i = 0; i < Count; i++)
        {
            _w[i] = Slots[i].Kind == kind ? score(i) + Math.Log(Math.Max(1e-9, EffectiveStrength(i, now))) : double.NegativeInfinity;
            if (_w[i] > max) max = _w[i];
        }
        // Cumulative weights (_w becomes a prefix sum), the sink takes the mass after the last slot.
        double cum = 0;
        for (int i = 0; i < Count; i++) { cum += double.IsNegativeInfinity(_w[i]) ? 0 : Math.Exp(_w[i] - max); _w[i] = cum; }
        double total = cum + Math.Exp(-max);

        // Release the molecules: each one binds slot i with probability w_i / total, or stays free.
        for (int m = 0; m < Molecules; m++)
        {
            double r = rng.NextDouble() * total;
            if (r >= cum || Count == 0) { rec.Free++; continue; }
            int lo = 0, hi = Count - 1;
            while (lo < hi) { int mid = (lo + hi) >> 1; if (_w[mid] <= r) lo = mid + 1; else hi = mid; }
            if (_hits[lo]++ == 0) rec.Bound.Add((lo, 0));
        }
        for (int k = 0; k < rec.Bound.Count; k++)
        {
            int slot = rec.Bound[k].Slot;
            rec.Bound[k] = (slot, _hits[slot]);
            _hits[slot] = 0;
            // Use strengthens memory a little.
            Slots[slot].Strength = (float)Math.Min(5, EffectiveStrength(slot, now) + 0.2);
            Slots[slot].Time = now;
        }
        return rec;
    }

    /// "Is this species good to eat?" Molecules carry the species tag of the trace they bound to, so only
    /// those bound to a trace of the asked species count. Returns (belief in [−1, 1], known).
    public (double Belief, bool Known) Taste(int species, double beta, int now, Random rng)
    {
        var rec = Recall(TraceKind.Taste, i => Slots[i].Species == species ? beta : 0, now, rng, species);
        int n = 0; double sum = 0;
        foreach (var (slot, count) in rec.Bound)
            if (Slots[slot].Species == species) { n += count; sum += count * Slots[slot].Value; }
        return n == 0 ? (0, false) : (sum / n, true);
    }
}
