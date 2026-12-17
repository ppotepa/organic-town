using HumanLikeWorld.Sim;

namespace HumanLikeWorld.Render;

/// <summary>
/// Own copy of a humanlike's last Place recall (Brain.LastRecall is overwritten by every later recall,
/// including taste recalls, and slots can be rewritten). Preallocated, so copying does not allocate.
/// </summary>
public sealed class RecallSnapshot
{
    public bool Valid;
    public int Tick, Molecules, Free, Count;
    public int ChosenIndex = -1;          // index into the arrays below, -1 if none
    public double WallTime;               // when it was captured, for fading
    public readonly int[] Slot, Bound, X, Y, Species;

    public RecallSnapshot(int maxBound)
    {
        Slot = new int[maxBound]; Bound = new int[maxBound]; X = new int[maxBound]; Y = new int[maxBound]; Species = new int[maxBound];
    }

    public void Capture(Brain brain, double wallTime)
    {
        var rec = brain.LastRecall;
        Valid = true; Tick = rec.Tick; Molecules = rec.Molecules; Free = rec.Free; WallTime = wallTime;
        ChosenIndex = -1;
        int n = Math.Min(rec.Bound.Count, Slot.Length);
        for (int k = 0; k < n; k++)
        {
            var (slot, count) = rec.Bound[k];
            ref var t = ref brain.Slots[slot];
            Slot[k] = slot; Bound[k] = count; X[k] = t.X; Y[k] = t.Y; Species[k] = t.Species;
            if (slot == rec.Chosen) ChosenIndex = k;
        }
        Count = n;
    }
}
