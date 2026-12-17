using Raylib_cs;
using Town.Sim;

namespace Town.Render;

/// <summary>Law (stage 9): thefts and fights counted, testimonies, who is in jail, the latest incidents with the
/// culprit the viewer knows and the suspect people named, and the selected NPC's anger, guilt and crimes.
/// Violence is counts and neutral words only.</summary>
public sealed class LawTab
{
    const int RecentCount = 12;            // incidents listed, newest first
    const int JailedShown = 6;             // names listed before "and N more"
    const int OwnShown = 4;                // the selected NPC's own incidents listed
    const int NamedShown = 3;              // suspects listed per incident before "+N"
    static readonly string[] KindNames = { "pantry theft", "shop theft", "pickpocket", "fight" };   // in IncidentKind order
    readonly int[] _counts = new int[Enum.GetValues<IncidentKind>().Length];

    public void Draw(PanelContext c, int y)
    {
        int x = c.X, w = c.W, bottom = c.Bottom;
        var sim = c.Sim;
        var cfg = sim.Cfg;
        bool crime = cfg.Theft || cfg.Fights || cfg.Witnesses || cfg.Police || cfg.Court || cfg.Dogs || cfg.Vigilantes;
        if (!crime)
        {
            Ui.Text("Crime and justice are off (stage 9 switches).", x, y, 12, Palette.Dim);
            if (cfg.Bandits) Ui.Text(RaidText(sim), x, y + 16, 12, Palette.Text);   // stage 11.4 is not a crime switch
            return;
        }

        // Counters: thefts by kind and fights.
        Array.Clear(_counts);
        foreach (var inc in sim.Incidents) _counts[(int)inc.Kind]++;
        int thefts = 0;
        for (int k = 0; k < _counts.Length; k++) if ((IncidentKind)k != IncidentKind.Fight) thefts += _counts[k];
        Ui.Text($"thefts {thefts}: pantry {_counts[(int)IncidentKind.PantryTheft]}, shop {_counts[(int)IncidentKind.ShopTheft]}, pickpocket {_counts[(int)IncidentKind.Pickpocket]}", x, y, 12, Palette.Text); y += 16;
        Ui.Text($"fights {_counts[(int)IncidentKind.Fight]}", x, y, 12, Palette.Text); y += 16;
        if (cfg.Bandits) { Ui.Text(RaidText(sim), x, y, 12, Palette.Text); y += 16; }
        y += 4;
        bool districts = sim.DistrictCentres().Count > 1;
        if (districts)
        {
            // Packet 14.3: incidents per district (by where they happened).
            var per = new int[sim.DistrictCentres().Count];
            foreach (var inc in sim.Incidents) per[sim.DistrictOfTile(inc.X, inc.Y)]++;
            var parts = new List<string>();
            for (int d = 0; d < per.Length; d++) parts.Add($"{sim.DistrictName(d)} {per[d]}");
            Ui.Text("by district: " + string.Join(", ", parts), x, y, 11, Palette.Dim); y += 18;
        }

        // Testimonies: how many were right about the culprit (known only to the simulation).
        int right = 0;
        foreach (var t in sim.Testimonies) if (t.Right) right++;
        int total = sim.Testimonies.Count;
        Ui.Text($"testimonies {total}: {right} right, {total - right} wrong", x, y, 12, Palette.Text); y += 20;

        // Jailed now, with the tick they are released.
        int jailed = 0, listed = 0;
        foreach (var n in sim.People)
        {
            if (!n.Alive || n.JailUntil <= sim.Tick) continue;
            jailed++;
            if (listed < JailedShown && y < bottom - 30)
            {
                Ui.Text($"{n.Name}{(districts ? $" ({sim.DistrictName(sim.DistrictOfTile((int)n.X, (int)n.Y))})" : "")}, free {TownClock.Format(n.JailUntil)}", x + 4, y, 11, Palette.Dim); y += 15; listed++;
            }
        }
        Ui.Text($"jailed now {jailed}", x, y, 12, Palette.Text); y += 16;
        if (jailed > listed && y < bottom - 30) { Ui.Text($"and {jailed - listed} more", x + 4, y, 11, Palette.Dim); y += 15; }
        y += 6;

        // The latest incidents, newest first: the culprit as the viewer knows it, and who was named.
        Ui.Text($"latest incidents (newest first, last {RecentCount})", x, y, 12, Palette.Text); y += 16;
        if (sim.Incidents.Count == 0) { Ui.Text("no incidents yet", x + 4, y, 11, Palette.Dim); y += 15; }
        for (int i = sim.Incidents.Count - 1, k = 0; i >= 0 && k < RecentCount && y < bottom - 30; i--, k++)
        {
            var inc = sim.Incidents[i];
            string place = inc.Building < 0 ? "street" : sim.BName(inc.Building);
            Ui.Text($"{Ui.When(inc.Tick)}  {KindNames[(int)inc.Kind]}, {place}", x + 4, y, 11, Palette.Text);
            if (districts) { string dn = sim.DistrictName(sim.DistrictOfTile(inc.X, inc.Y)); Ui.Text(dn, x + w - Raylib.MeasureText(dn, 11) - 6, y, 11, Palette.Gold); }
            y += 15;
            string really = $"really: {NameOf(sim, inc.Culprit, inc.CulpritGen)}";
            Ui.Text(really, x + 14, y, 11, Palette.Dim);
            string named = Named(sim, inc.Id);
            if (named.Length > 0) Ui.Text($"named: {named}", x + 14 + Raylib.MeasureText(really, 11) + 12, y, 11, Palette.Text);
            y += 16;
        }
        y += 6;

        // The selected NPC: anger, guilt, jail, and the incidents it was culprit or victim in.
        var sel = c.Npc;
        if (y < bottom - 60)
        {
            Ui.Text($"selected: {sel.Name}", x, y, 12, Palette.Gold); y += 16;
            Ui.Text($"anger {sel.Anger:0.00}   guilt {sel.Guilt:0.00}", x + 4, y, 11, Palette.Text); y += 15;
            if (sel.JailUntil > sim.Tick) { Ui.Text($"in jail until {TownClock.Format(sel.JailUntil)}", x + 4, y, 11, Palette.Dim); y += 15; }
            int asCulprit = 0, asVictim = 0;
            foreach (var inc in sim.Incidents)
            {
                if (inc.Culprit == sel.Id && inc.CulpritGen == sel.Generation) asCulprit++;
                if (inc.Victim == sel.Id) asVictim++;
            }
            Ui.Text($"culprit in {asCulprit}, victim in {asVictim}", x + 4, y, 11, Palette.Dim); y += 15;
            int own = 0;
            for (int i = sim.Incidents.Count - 1; i >= 0 && own < OwnShown && y < bottom - 14; i--)
            {
                var inc = sim.Incidents[i];
                bool culprit = inc.Culprit == sel.Id && inc.CulpritGen == sel.Generation;
                if (!culprit && inc.Victim != sel.Id) continue;
                string place = inc.Building < 0 ? "street" : sim.BName(inc.Building);
                Ui.Text($"{Ui.When(inc.Tick)}  {KindNames[(int)inc.Kind]}, {place}, as {(culprit ? "culprit" : "victim")}", x + 4, y, 11, Palette.Dim);
                y += 15; own++;
            }
        }
    }

    // Stage 11.4 (Cfg.Bandits): the raids, how many were driven off, and the injuries the residents took fighting them.
    static string RaidText(TownSim sim) => $"raids {sim.Raids}, repelled {sim.RaidsRepelled}, raid injuries {sim.RaidInjuries}";

    // The culprit's name; the slot may have been reused by someone else since (Generation tells them apart).
    static string NameOf(TownSim sim, int id, int gen)
    {
        if (id < 0 || id >= sim.People.Count) return "unknown";
        var n = sim.People[id];
        return n.Generation == gen ? n.Name : "someone gone";
    }

    // The distinct suspects named by the testimonies of one incident, "" when there are none.
    static string Named(TownSim sim, int incident)
    {
        var names = new List<string>();
        int more = 0;
        foreach (var t in sim.Testimonies)
        {
            if (t.Incident != incident || t.Suspect < 0 || t.Suspect >= sim.People.Count) continue;
            string name = sim.People[t.Suspect].Name;
            if (names.Contains(name)) continue;
            if (names.Count < NamedShown) names.Add(name); else more++;
        }
        if (names.Count == 0) return "";
        return string.Join(", ", names) + (more > 0 ? $" +{more}" : "");
    }
}
