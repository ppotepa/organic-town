namespace Town.Sim;

/// <summary>Per-NPC witness state (stage 9.3).</summary>
public sealed partial class Npc
{
    /// The last incident this NPC caused (−1 = none), and the witnesses it knows of (theory of mind; at most 8).
    public int LastIncident = -1;
    public List<int>? KnownWitnesses;
}

/// <summary>
/// Stage 9.3 (Cfg.Witnesses, Cfg.TheoryOfMind): who saw a crime, how clearly, whom they name (sometimes the wrong
/// person), rumours of crimes in chats, and a thief that knows who watched and plants false rumours.
/// </summary>
public sealed partial class TownSim
{
    public long Witnessings, WrongNamings, RumoursTold, LiesPlanted;
    /// Testimonies and wrong ones, by clarity group: [0] clarity below 0.3, [1] 0.3 and above (prediction C3).
    public readonly long[] TestimoniesByClarity = new long[2], WrongByClarity = new long[2];

    Random? _lookRng, _witRng, _rumourRng, _plantRng;
    int _looksDrawn;
    readonly List<int> _witNear = new();
    const int WitnessCap = 8;
    const double RumourChance = 0.3, PlantChance = 0.3, PlantConfidence = 0.6;

    /// Draw the missing Look codes, in id order, from the own stream.
    void EnsureLooks()
    {
        if (_looksDrawn >= People.Count) return;
        _lookRng ??= new Random(Cfg.Seed * 275604541 + 101);
        for (int k = _looksDrawn; k < People.Count; k++)
            if (People[k].Look < 0) People[k].Look = _lookRng.Next(16);
        _looksDrawn = People.Count;
    }

    static int IncidentSlot(Memory mem, int incident)
    {
        for (int i = 0; i < mem.Count; i++)
            if (mem.Items[i].Kind == MemoKind.Incident && mem.Items[i].Subject == incident) return i;
        return -1;
    }

    partial void OnIncidentWitness(Incident i)
    {
        _witRng ??= new Random(Cfg.Seed * 275604541 + 103);
        EnsureLooks();
        var culprit = People[i.Culprit];
        culprit.LastIncident = i.Id;

        // Who is there: outdoors within Vision, or inside the incident's building (the victim only if it is there too).
        var ids = new List<int>();
        PeopleNear(i.X, i.Y, Cfg.Vision, _witNear);
        ids.AddRange(_witNear);
        if (i.Building >= 0)
            foreach (var p in People) if (p.Alive && p.Inside == i.Building) ids.Add(p.Id);
        ids.Sort();

        var seenBy = Cfg.TheoryOfMind ? (culprit.KnownWitnesses ??= new List<int>()) : null;
        int last = -1;
        foreach (int id in ids)
        {
            if (id == last) continue;
            last = id;
            var w = People[id];
            if (!w.Alive || id == i.Culprit || w.Activity == Activity.Sleeping) continue;
            bool inside = i.Building >= 0 && w.Inside == i.Building;
            int d = inside ? 0 : Math.Max(Math.Abs(w.X - i.X), Math.Abs(w.Y - i.Y));
            double clarity = Math.Clamp(w.Mem.AttentionBudget * (1 - d / (Cfg.Vision + 1.0)), 0, 1);
            Witnessings++;

            int suspect = i.Culprit;
            if (_witRng.NextDouble() < 0.6 * (1 - clarity)) suspect = MistakenSuspect(w, culprit, i);
            double conf = 0.4 + 0.6 * clarity;
            bool right = suspect == i.Culprit;
            if (!right) WrongNamings++;
            double aff = w.Mem.PersonSlot(i.Culprit) is int s and >= 0 ? w.Mem.Items[s].Value : 0;   // before naming lowers it
            w.Mem.Store(new Memo { Kind = MemoKind.Incident, Subject = i.Id, From = suspect, Value = (float)conf, ObservedAt = Tick, Source = -1, Clarity = (float)clarity },
                        Tick, (float)(0.4 + 0.6 * clarity));
            NamedSuspect(w, suspect, i);

            if (seenBy != null && d <= Cfg.Vision && !seenBy.Contains(id))
            {
                if (seenBy.Count >= WitnessCap) seenBy.RemoveAt(0);
                seenBy.Add(id);
            }

            if (!(Cfg.Police || Cfg.Court)) continue;
            if (IsLiar(w) && aff > 0.3) continue;            // a liar covers for a friend
            Testimonies.Add(new Testimony(id, suspect, conf, Tick, i.Id, right, clarity));
            int g = clarity < 0.3 ? 0 : 1;
            TestimoniesByClarity[g]++;
            if (!right) WrongByClarity[g]++;
        }
    }

    /// Mistaken identity: the nearest living NPC within 10 tiles with a similar Look (within 2), else any other near one,
    /// else the culprit itself.
    int MistakenSuspect(Npc w, Npc culprit, Incident i)
    {
        PeopleNear(i.X, i.Y, 10, _witNear, false);
        int bestLook = -1, bestAny = -1, dLook = int.MaxValue, dAny = int.MaxValue;
        foreach (int id in _witNear)
        {
            var o = People[id];
            if (!o.Alive || id == w.Id || id == culprit.Id) continue;
            int d = Math.Max(Math.Abs(o.X - i.X), Math.Abs(o.Y - i.Y));
            if (d < dAny) { dAny = d; bestAny = id; }
            if (Math.Abs(o.Look - culprit.Look) <= 2 && d < dLook) { dLook = d; bestLook = id; }
        }
        return bestLook >= 0 ? bestLook : bestAny >= 0 ? bestAny : culprit.Id;
    }

    /// n now believes suspect did it (saw it, or was told with confidence of 0.5 or more): trust, liking and anger.
    void NamedSuspect(Npc n, int suspect, Incident i)
    {
        if (suspect == n.Id || suspect < 0 || !People[suspect].Alive) return;
        if (Cfg.Trust)
        {
            var ti = TrustOf(n);
            ti[suspect * 2] *= 0.8f; ti[suspect * 2 + 1] *= 0.8f;
        }
        SetAffinity(n, People[suspect], -0.1);
        if (Cfg.Fights && i.Victim >= 0 && (n.Id == i.Victim || (People[i.Victim].Alive && People[i.Victim].Home == n.Home)))
            Provoke(n, suspect, 35);
    }

    partial void IncidentTalk(Npc a, Npc b)
    {
        _rumourRng ??= new Random(Cfg.Seed * 275604541 + 107);
        if (Cfg.TheoryOfMind)
        {
            if (Avoids(a, b) || Avoids(b, a)) return;
            Plant(a, b);
            Plant(b, a);
        }
        Rumour(a, b);
        Rumour(b, a);
    }

    /// A thief avoids chatting with those it knows saw it.
    static bool Avoids(Npc thief, Npc other) => thief.KnownWitnesses != null && thief.KnownWitnesses.Contains(other.Id);

    void Rumour(Npc teller, Npc listener)
    {
        if (_rumourRng!.NextDouble() >= RumourChance) return;
        int best = -1;
        var mem = teller.Mem;
        for (int k = 0; k < mem.Count; k++)
        {
            var m = mem.Items[k];
            if (m.Kind != MemoKind.Incident || IncidentSlot(listener.Mem, m.Subject) >= 0) continue;
            if (best < 0 || m.Value > mem.Items[best].Value || (m.Value == mem.Items[best].Value && m.Subject < mem.Items[best].Subject)) best = k;
        }
        if (best < 0) return;
        var told = mem.Items[best];
        Hear(listener, teller, told.Subject, told.From, told.Value);
        RumoursTold++;
    }

    /// The listener stores a crime as hearsay; confidence becomes the teller's, weighed by trust in the teller.
    void Hear(Npc listener, Npc teller, int incident, int suspect, float tellerConfidence)
    {
        float trust = Cfg.Trust ? TrustOf(listener)[teller.Id * 2 + (int)Topic.Stock] : 1f;
        listener.Mem.Store(new Memo { Kind = MemoKind.Incident, Subject = incident, From = suspect, Value = tellerConfidence * trust, ObservedAt = Tick, Source = teller.Id },
                           Tick, TrustGain(listener, teller, Topic.Stock));
        if (tellerConfidence >= 0.5f) NamedSuspect(listener, suspect, Incidents[incident]);
    }

    /// A thief (theory of mind) may tell a non-witness a false story naming the person it likes least.
    void Plant(Npc thief, Npc other)
    {
        if (thief.LastIncident < 0 || thief.KnownWitnesses == null || thief.KnownWitnesses.Contains(other.Id)) return;
        if (!(IsLiar(thief) || thief.Guilt < 20)) return;
        if (IncidentSlot(other.Mem, thief.LastIncident) >= 0) return;
        _plantRng ??= new Random(Cfg.Seed * 275604541 + 109);
        if (_plantRng.NextDouble() >= PlantChance) return;
        int target = -1; float low = float.MaxValue;
        var mem = thief.Mem;
        for (int k = 0; k < mem.Count; k++)
        {
            var m = mem.Items[k];
            if (m.Kind != MemoKind.Person || m.Subject == thief.Id || !People[m.Subject].Alive) continue;
            if (m.Value < low || (m.Value == low && m.Subject < target)) { low = m.Value; target = m.Subject; }
        }
        if (target < 0) return;
        Hear(other, thief, thief.LastIncident, target, (float)PlantConfidence);
        LiesPlanted++;
    }
}
