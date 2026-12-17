namespace Town.Sim.Experiments;

/// <summary>Stage 9.3 dev check on seeds 1-10: witnesses, testimonies, mistaken identity, rumours; with and without theory of mind.</summary>
public sealed class WitnessDev : IExperiment
{
    public string Name => "witness-dev";
    public string Description => "Dev check of witnesses and theory of mind (seeds 1-10): testimonies and wrong share by clarity, convictions, trust in thieves, fights/day, lies planted, % hungry.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        Console.WriteLine("  condition      witn  rumours  tLow  wLow%  tHigh wHigh%  convR convW  trustThief trustOther  fights/d  lies  %hungry");
        foreach (bool tom in new[] { false, true })
        {
            double wit = 0, rum = 0, tl = 0, wl = 0, th = 0, wh = 0, cr = 0, cw = 0, tt = 0, to = 0, fights = 0, lies = 0, hungry = 0;
            foreach (int seed in a.Seeds)
            {
                double hs = 0; long samples = 0;
                var sim = Experiments.RunTown(seed, a.Days, c =>
                {
                    c.Theft = true; c.Fights = true; c.Witnesses = true; c.Police = true; c.Court = true; c.Conscience = true;
                    c.Trust = true; c.TheoryOfMind = tom;
                }, (s, t) =>
                {
                    if (t % 60 != 0) return;
                    int live = 0, hg = 0;
                    foreach (var n in s.People) if (n.Alive) { live++; if (n.Hunger >= s.Cfg.HungryAt) hg++; }
                    if (live > 0) { hs += 100.0 * hg / live; samples++; }
                });
                wit += sim.Witnessings; rum += sim.RumoursTold;
                tl += sim.TestimoniesByClarity[0]; wl += sim.WrongByClarity[0]; th += sim.TestimoniesByClarity[1]; wh += sim.WrongByClarity[1];
                cr += sim.ConvictionsRight; cw += sim.ConvictionsWrong;
                fights += sim.Fights / (double)a.Days; lies += sim.LiesPlanted; hungry += samples > 0 ? hs / samples : 0;
                double sumT = 0, sumO = 0; long cT = 0, cO = 0;
                foreach (var p in sim.People)
                {
                    if (!p.Alive) continue;
                    bool thief = p.Thefts > 0;
                    foreach (var o in sim.People)
                    {
                        if (!o.Alive || o.Id == p.Id) continue;
                        double tr = o.TrustIn == null ? TownSim.TrustStart : o.TrustIn[p.Id * 2 + (int)Topic.Stock];
                        if (thief) { sumT += tr; cT++; } else { sumO += tr; cO++; }
                    }
                }
                tt += cT > 0 ? sumT / cT : 0; to += cO > 0 ? sumO / cO : 0;
            }
            int k = a.Seeds.Length;
            string pl = tl > 0 ? $"{100 * wl / tl:F0}" : "-", ph = th > 0 ? $"{100 * wh / th:F0}" : "-";
            Console.WriteLine($"  {(tom ? "+TheoryOfMind" : "base"),-13} {wit / k,5:F0} {rum / k,8:F0} {tl / k,5:F1} {pl,5} {th / k,6:F1} {ph,6} {cr / k,6:F1} {cw / k,5:F1} {tt / k,11:F3} {to / k,10:F3} {fights / k,9:F2} {lies / k,5:F1} {hungry / k,8:F2}");
        }
    }
}
