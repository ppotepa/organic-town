namespace Town.Sim;

/// <summary>Lead wiring for stage 11: one talk hook shared by remedies (11.1) and news from outside (11.4).</summary>
public sealed partial class TownSim
{
    void HealthTalk(Npc a, Npc b)
    {
        if (Cfg.Remedies) RemedyTalk(a, b);
        if (Cfg.Strangers) OutsiderTalk(a, b);
    }

    /// 11.1 (Sim/Contagion.cs): remedy beliefs told in a chat. (Cfg.Remedies)
    partial void RemedyTalk(Npc a, Npc b);
}
