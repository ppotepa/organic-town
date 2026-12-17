using Town.Sim;

Console.OutputEncoding = System.Text.Encoding.UTF8;
int seed = 1;
for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--seed") seed = int.Parse(args[i + 1]);

if (args.Length > 0 && args[0] == "hash")
{
    int days = args.Length > 1 && int.TryParse(args[1], out var hd) ? hd : 5;
    int hseed = args.Length > 2 && int.TryParse(args[2], out var hs) ? hs : seed;
    var settings = args.Skip(3).ToArray();
    Console.WriteLine(StateHash.Run(days, hseed, c => StateHash.ApplySettings(c, settings)) + (settings.Length > 0 ? "  [" + string.Join(" ", settings) + "]" : ""));
    return;
}

if (args.Length > 0 && args[0] == "exp")
{
    Environment.Exit(Town.Sim.Experiments.Experiments.Dispatch(args));
    return;
}

if (args.Length > 0 && args[0] == "headless")
{
    int days = args.Length > 1 && int.TryParse(args[1], out var d) ? d : 20;
    Headless.Run(days, seed);
    return;
}

// The window starts with the big town of stage 13 (256 x 160, three districts, 400 people), roads that change (stage 8b),
// the cemetery, mourning and the church. `BigTown=false` gives the organic town of 100 people, and `BigTown=false
// Organic=false` the grid town. Experiments and hashes keep the TownConfig defaults (all off).
var winCfg = new TownConfig { Seed = seed, BigTown = true, People = 400, Organic = true, RoadBuilding = true, RoadDecay = true, Graves = true, Mourning = true, Church = true };
StateHash.ApplySettings(winCfg, args);   // e.g. dotnet run -c Release -- EncodingAttention=true UseConfidence=true
if (!winCfg.BigTown && !args.Any(x => x.StartsWith("People=", StringComparison.OrdinalIgnoreCase))) winCfg.People = 100;
Town.Render.Viewer.Run(new TownSim(winCfg));
