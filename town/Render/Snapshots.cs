using Town.Sim;

namespace Town.Render;

/// <summary>Own copy of an NPC's last belief about one shop (slots can be rewritten after the recall).</summary>
public sealed class BeliefSnapshot
{
    public bool Valid;
    public int Tick, Count;
    public double Result, Sink;
    public double Confidence = -1;   // how sure the recall is, 0-1; −1 = not computed (stage 1.2)
    public readonly int[] Tod;
    public readonly double[] Weight;
    public readonly float[] Value;
    public readonly bool[] Heard;

    public BeliefSnapshot(int capacity)
    {
        Tod = new int[capacity]; Weight = new double[capacity]; Value = new float[capacity]; Heard = new bool[capacity];
    }

    public void Capture(Memory mem, Recall rec)
    {
        Valid = true; Tick = rec.Tick; Result = rec.Result; Sink = rec.SinkShare; Confidence = rec.Confidence;
        int n = Math.Min(rec.Used.Count, Tod.Length);
        for (int k = 0; k < n; k++)
        {
            var (slot, w) = rec.Used[k];
            ref var m = ref mem.Items[slot];
            Tod[k] = m.TimeOfDay; Weight[k] = w; Value[k] = m.Value; Heard[k] = m.Source >= 0;
        }
        Count = n;
    }
}

/// <summary>Beliefs of one NPC about the two food shops (index 0 = Bakery, 1 = Market).</summary>
public sealed class NpcSnapshot
{
    public readonly BeliefSnapshot[] Belief;
    long _recalls;

    public NpcSnapshot(int capacity) => Belief = new[] { new BeliefSnapshot(capacity + 1), new BeliefSnapshot(capacity + 1) };

    /// <summary>Call right after each sim step; does work only when the NPC recalled something.</summary>
    public void Update(TownSim sim, Npc npc)
    {
        var mem = npc.Mem;
        if (mem.Recalls == _recalls) return;
        _recalls = mem.Recalls;
        Refresh(mem, 0, sim.Bakery);
        Refresh(mem, 1, sim.Market);
    }

    void Refresh(Memory mem, int i, int shop)
    {
        var rec = mem.BeliefFor(shop);
        if (rec != null && (!Belief[i].Valid || rec.Tick != Belief[i].Tick)) Belief[i].Capture(mem, rec);
    }
}
