namespace Town.Sim;

/// <summary>Stage 9 types shared by its packets (lead). Violence is numbers only: injuries and a log line.</summary>
public enum IncidentKind : byte { PantryTheft, ShopTheft, Pickpocket, Fight }

/// A crime as it really happened (the simulation knows the culprit; people only believe). Culprit is (Id, Generation),
/// since a dead NPC's slot may be reused.
public sealed record Incident(int Id, IncidentKind Kind, int Culprit, int CulpritGen, int Victim, int X, int Y,
                              int Building, int Tick, double Amount);

/// A witness's statement: whom it names, how sure, and (known only to the simulation) whether that is the culprit.
/// Clarity: how clearly the witness encoded the scene (attention, distance); 1 when not known.
public sealed record Testimony(int Witness, int Suspect, double Confidence, int Tick, int Incident, bool Right, double Clarity = 1);

/// Stage 9 fields shared by several packets (lead).
public sealed partial class Npc
{
    public double Anger, Guilt;
    /// Appearance code for mistaken identity (9.3 draws it); −1 = not drawn yet.
    public int Look = -1;
    /// In jail until this tick; −1 = free.
    public int JailUntil = -1;
}

public sealed partial class TownSim
{
    public readonly List<Incident> Incidents = new();
    public readonly List<Testimony> Testimonies = new();

    /// Record a crime done by culprit (at its position, or in building) and let witnesses and the guards learn of it.
    public Incident ReportIncident(IncidentKind kind, Npc culprit, int victim, int building, double amount)
    {
        var i = new Incident(Incidents.Count, kind, culprit.Id, culprit.Generation, victim, culprit.X, culprit.Y, building, Tick, amount);
        Incidents.Add(i);
        if (Cfg.Witnesses) OnIncidentWitness(i);
        if (Cfg.Police || Cfg.Court) OnIncidentReport(i);
        return i;
    }
}

/// Lead wiring of stage 9 packets: what a thief knows of arrests (9.4) adds to the risk it perceives (9.1).
public sealed partial class TownSim
{
    partial void RiskFromJustice(Npc n, ref double risk)
    {
        if (Cfg.Police || Cfg.Court) risk += JusticeRisk(n);
    }
}
