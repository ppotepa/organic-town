namespace Town.Sim;

/// <summary>
/// Stage 15.4 (Cfg.Gatherers): every jobless adult 18-60 who lives in town becomes a gatherer at the nearest
/// ForagerHut with room (40 per hut); the pension goes only to the young, the old and the sick.
/// </summary>
public sealed partial class TownSim
{
    const int HutRoom = 40;   // lead, after goods-dev: 15 a hut left a fifth of the adults without work or pension (hungry)

    partial void GatherersDay()
    {
        var huts = Map.OfKind(BuildingKind.ForagerHut).Select(b => b.Id).ToArray();
        if (huts.Length == 0) return;
        var count = new int[Map.Buildings.Count];
        foreach (var n in People) if (n.Alive && n.Job == Job.Gatherer && n.Work >= 0) count[n.Work]++;
        foreach (var n in People)   // Id order
        {
            if (!n.Alive || n.IsStranger || n.Job != Job.None || n.JailUntil > Tick) continue;
            if (n.Age >= 0 && (n.Age < 18 || n.Age > 60) || n.Home < 0) continue;
            var h = Map.Buildings[n.Home];
            int best = -1, bs = int.MaxValue;
            foreach (int b in huts)
            {
                if (count[b] >= HutRoom) continue;
                int st = Paths.Steps(b, h.DoorX, h.DoorY);
                if (st < bs) { bs = st; best = b; }
            }
            if (best < 0) continue;
            count[best]++;
            SetJob(n, Job.Gatherer, best);
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, "took work as a gatherer", -1, best));
        }
    }

    partial void PensionDue(Npc n, ref bool due) => due = n.Age >= 0 && (n.Age < 18 || n.Age >= 60) || n.Sick;
}
