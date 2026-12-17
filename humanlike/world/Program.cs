using HumanLikeWorld.Sim;

Console.OutputEncoding = System.Text.Encoding.UTF8;
var cfg = new Config();
for (int i = 0; i < args.Length - 1; i++)
    if (args[i] == "--seed") cfg.Seed = int.Parse(args[i + 1]);

if (args.Length > 0 && args[0] == "headless")
{
    int ticks = args.Length > 1 && int.TryParse(args[1], out var t) ? t : 30_000;
    Headless.Run(cfg, ticks);
    return;
}

if (args.Length > 0 && args[0] == "sweep")
{
    Sweep.Run();
    return;
}

HumanLikeWorld.Render.Viewer.Run(new Simulation(cfg));
