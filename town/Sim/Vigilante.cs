namespace Town.Sim;

/// <summary>
/// Stage 9.5: crowd justice (Cfg.Vigilantes, and only without guards: not Cfg.Police). Once a day, a living suspect
/// that at least three different living NPCs name in their Incident memos is punished by the crowd: Health -20, an
/// injury, and each holder's affinity for the suspect falls. Each group of incidents is punished once. Violence is
/// numbers only.
/// </summary>
public sealed partial class TownSim
{
    const int VigilanteMinHolders = 3;
    const double VigilanteHealth = 20, VigilanteAffinity = -0.2;

    /// Punished (suspect id, suspect generation, incident id), so no one is punished twice for the same incident.
    readonly HashSet<(int Id, int Gen, int Incident)> _punished = new();

    /// Crowd punishments (one per suspect and day), and those whose suspect was not the culprit of any of their incidents.
    public long VigilanteActs, VigilanteWrong;

    partial void VigilanteDay()
    {
        if (Cfg.Police) return;

        // Who names whom: holders per (suspect, incident), from the Incident memos of living NPCs.
        var holders = new SortedDictionary<(int Suspect, int Incident), HashSet<int>>();
        foreach (var h in People)
        {
            if (!h.Alive) continue;
            var m = h.Mem;
            for (int i = 0; i < m.Count; i++)
            {
                if (m.Items[i].Kind != MemoKind.Incident) continue;
                int inc = m.Items[i].Subject, sus = m.Items[i].From;
                if (inc < 0 || inc >= Incidents.Count || sus < 0 || sus >= People.Count) continue;
                if (!holders.TryGetValue((sus, inc), out var set)) holders[(sus, inc)] = set = new HashSet<int>();
                set.Add(h.Id);
            }
        }

        foreach (var suspect in holders.Keys.Select(k => k.Suspect).Distinct().ToList())
        {
            var s = People[suspect];
            if (!s.Alive) continue;

            // The incidents this suspect is named for by enough living holders, and not yet punished for.
            var group = holders.Where(kv => kv.Key.Suspect == suspect && kv.Value.Count >= VigilanteMinHolders
                                            && !_punished.Contains((s.Id, s.Generation, kv.Key.Incident)))
                               .ToList();
            if (group.Count == 0) continue;

            s.Health = Math.Max(1, s.Health - VigilanteHealth);
            s.Stats.Injuries++;
            s.AddEvent(new NpcEvent(Tick, EventKind.Felt, "was punished by a crowd", -1));
            VigilanteActs++;

            bool culprit = false;
            var affected = new HashSet<int>();
            foreach (var kv in group)
            {
                int inc = kv.Key.Incident;
                _punished.Add((s.Id, s.Generation, inc));
                var culpr = Incidents[inc];
                if (culpr.Culprit == s.Id && culpr.CulpritGen == s.Generation) culprit = true;
                affected.UnionWith(kv.Value);
            }
            if (!culprit) VigilanteWrong++;

            foreach (int hid in affected.OrderBy(x => x))
            {
                if (hid == s.Id || !People[hid].Alive) continue;
                SetAffinity(People[hid], s, VigilanteAffinity);
            }
        }
    }
}
