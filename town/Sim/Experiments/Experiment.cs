using System.Reflection;

namespace Town.Sim.Experiments;

public sealed record ExpArgs(int[] Seeds, int Days, string[] Rest);

public interface IExperiment
{
    string Name { get; }
    string Description { get; }
    int[] DefaultSeeds { get; }
    int DefaultDays { get; }
    void Run(ExpArgs a);
}

public static class Experiments
{
    public static IReadOnlyList<IExperiment> All { get; } = Assembly.GetExecutingAssembly().GetTypes()
        .Where(t => !t.IsAbstract && !t.IsInterface && typeof(IExperiment).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
        .Select(t => (IExperiment)Activator.CreateInstance(t)!)
        .OrderBy(e => e.Name, StringComparer.Ordinal).ToList();

    /// Name=value settings given after the experiment name; applied to every run before the experiment's own changes.
    public static string[] Settings = [];

    public static TownSim RunTown(int seed, int days, Action<TownConfig>? tweak = null, Action<TownSim, int>? everyTick = null)
    {
        var cfg = new TownConfig { Seed = seed, Mode = BrainMode.Minimal };
        if (Settings.Length > 0) StateHash.ApplySettings(cfg, Settings);   // Name=value from the command line, before the experiment's own
        tweak?.Invoke(cfg);
        var sim = new TownSim(cfg);
        int total = days * TownClock.TicksPerDay;
        for (int t = 1; t <= total; t++) { sim.Step(); everyTick?.Invoke(sim, t); }
        return sim;
    }

    /// <summary>Parses "1-5" or "1,3,7" into seeds.</summary>
    public static int[] ParseSeeds(string s)
    {
        var list = new List<int>();
        foreach (var part in s.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            int dash = part.IndexOf('-', 1);
            if (dash > 0) { int a = int.Parse(part[..dash]), b = int.Parse(part[(dash + 1)..]); for (int i = a; i <= b; i++) list.Add(i); }
            else list.Add(int.Parse(part));
        }
        return list.ToArray();
    }

    public static int Dispatch(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("Experiments:");
            foreach (var e in All) Console.WriteLine($"  {e.Name,-20} {e.Description}");
            return 0;
        }
        var exp = All.FirstOrDefault(e => e.Name == args[1]);
        if (exp == null)
        {
            Console.WriteLine($"Unknown experiment '{args[1]}'. Experiments:");
            foreach (var e in All) Console.WriteLine($"  {e.Name,-20} {e.Description}");
            return 1;
        }
        int[] seeds = exp.DefaultSeeds; int days = exp.DefaultDays; var rest = new List<string>(); var settings = new List<string>();
        for (int i = 2; i < args.Length; i++)
        {
            if (args[i] == "--seeds" && i + 1 < args.Length) seeds = ParseSeeds(args[++i]);
            else if (args[i] == "--days" && i + 1 < args.Length) days = int.Parse(args[++i]);
            else if (args[i].Contains('=')) settings.Add(args[i]);
            else rest.Add(args[i]);
        }
        Settings = settings.ToArray();
        Console.WriteLine($"== {exp.Name}  seeds {string.Join(",", seeds)}  days {days}{(settings.Count > 0 ? "  [" + string.Join(" ", settings) + "]" : "")} ==");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        exp.Run(new ExpArgs(seeds, days, rest.ToArray()));
        Console.WriteLine($"(elapsed {sw.Elapsed.TotalSeconds:F1} s)");
        return 0;
    }
}
