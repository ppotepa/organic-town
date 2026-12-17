namespace Town.Sim;

/// <summary>Stage 1.3, source memory: who told me fades faster than what I was told.</summary>
public sealed partial class Memory
{
    /// How long (ticks) it takes who-told-me to fade to 1/e of its strength: one day.
    public const double SourceDecayTicks = 1440;

    /// How much of the source (who told me) I still remember, 0-1. Own traces have no source to forget: 1.
    public double SourceLeft(int slot, int now) =>
        Items[slot].Source < 0 ? 1 : Items[slot].SourceStrength * Math.Exp(-(now - Items[slot].Time) / SourceDecayTicks);

    /// Whether I still remember who told me this (always true for what I saw myself).
    public bool SourceRemembered(int slot, int now) => SourceLeft(slot, now) >= 0.3;

    /// How much a trace counts in recall because of what I remember of its source (1 = as before).
    double SourceWeight(int slot, int now) => Items[slot].Source < 0 || SourceRemembered(slot, now) ? 1 : 0.5;

    /// What I know of where a trace came from, for the log: "seen myself", "heard from <name>" or "someone said".
    public string SourceText(int slot, int now, Func<int, string> name) =>
        Items[slot].Source < 0 ? "seen myself"
        : SourceRemembered(slot, now) ? "heard from " + name(Items[slot].Source)
        : "someone said";
}
