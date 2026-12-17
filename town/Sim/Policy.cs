namespace Town.Sim;

public enum PolicyKind : byte { Rules, Brain }

/// <summary>What an NPC can decide to do next (stage 3). Buy picks the shop with ChooseShop as before.</summary>
public enum Option : byte { Home, Work, Buy, Tavern, Stroll, Save, Build, Steal }   // Save, Build: stage 8.6 (with Projects); Steal: stage 9.1 (with Theft)

/// <summary>The situation a decision is made in, coarse enough to learn values for: time of day in 6 bins of 4 h,
/// and which need presses most.</summary>
public enum Need : byte { None, Hunger, Social, Fatigue, Fear }

public readonly record struct Context(int TimeBin, Need Need)
{
    public const int TimeBins = 6, Needs = 5, Count = TimeBins * Needs;
    public int Index => TimeBin * Needs + (int)Need;
}

/// <summary>The breakdown of the last decision, for the viewer: one entry per option offered.</summary>
public sealed class Why
{
    public int Tick; public Context Ctx; public Option Chosen; public bool FromHabit;
    public readonly List<(Option Opt, double Value, double Memory, double Drives, double Habit, double Imagined, double Noise, double Total)> Terms = new();
}

/// <summary>Per-NPC learned state of the brain policy: a value per context and option, habit strength, and the
/// pending decision that waits for its reward.</summary>
public sealed class BrainState
{
    public const int Options = 8;                 // = the number of Option values
    public readonly double[] Q = new double[Context.Count * Options];
    public readonly double[] Habit = new double[Context.Count * Options];
    public int PendingCtx = -1, PendingOpt = -1, PendingTick;
    public double PendingDrives, PendingMoney, PendingPantry;
    public long Decisions, HabitDecisions, Updates;
    public double RewardSum;
    public long PendingInjuries, PendingFailed;
    public int LastChosen = -1;
    // Eligibility traces (Cfg.BrainTraces): the last decisions before the pending one, as (Q index, tick), newest at Head-1.
    public const int RingSize = 8;
    public readonly int[] RingIdx = new int[RingSize], RingTick = new int[RingSize];
    public int RingHead, RingCount;
    public void Push(int qi, int tick) { RingIdx[RingHead] = qi; RingTick[RingHead] = tick; RingHead = (RingHead + 1) % RingSize; if (RingCount < RingSize) RingCount++; }
    public readonly long[] Chosen = new long[Options];
}

public sealed partial class TownSim
{
    /// The options open to this NPC now (Home and Stroll always; Work in work hours with a job; Buy with money;
    /// Tavern when known). Order matches Option.
    List<Option> Options(Npc n, bool noBuy, bool noTavern)
    {
        var o = new List<Option>(5) { Option.Home };
        if (n.Job != Job.None && AtWorkHours(n)) o.Add(Option.Work);
        if (n.Money >= Cfg.Price && !noBuy) o.Add(Option.Buy);
        if (KnowsATavern(n) && !noTavern) o.Add(Option.Tavern);
        o.Add(Option.Stroll);
        if (Cfg.Projects) { if (Saving(n)) o.Add(Option.Save); if (OwnOpenSite(n) != null) o.Add(Option.Build); }   // stage 8.6
        if (Cfg.Theft) AddCrimeOptions(n, o);                                                                                   // stage 9.1
        return o;
    }

    /// Carry out an option (shared by both policies).
    void Do(Npc n, Option o)
    {
        switch (o)
        {
            case Option.Home: Set(n, Goal.Home, n.Home); break;
            case Option.Work: Set(n, Goal.Work, n.Work); break;
            case Option.Buy: ChooseShop(n); break;
            case Option.Tavern: Set(n, Goal.Tavern, TavernFor(n)); break;
            case Option.Save: case Option.Build: DoProject(n, o); break;
            case Option.Steal: DoSteal(n); break;
            default: if (n.Inside >= 0) Stroll(n); else Set(n, Goal.Home, n.Home); break;
        }
    }
}
