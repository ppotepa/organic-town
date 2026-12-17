namespace Town.Sim.Experiments;

/// <summary>Stage 9.4 dev check on seeds 1-10: injected shop thefts every 3 hours with testimonies; four justice conditions.</summary>
public sealed class JusticeDev : IExperiment
{
    public string Name => "justice-dev";
    public string Description => "Dev check of guards, court and jail (seeds 1-10): injected thefts; arrests, convictions right/wrong, bribes, jail-days, % hungry, mean ArrestsSeen.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        Console.WriteLine("  condition             arrests  right  wrong  convRight  convWrong  bribes  jailDays  %hungry  meanSeen");
        var conds = new (string Name, bool Court, bool Bribes, bool Visible)[]
        {
            ("Police", false, false, true), ("Police+Court", true, false, true),
            ("Police+Court+Bribes", true, true, true), ("P+C invisible", true, false, false),
        };
        foreach (var (name, court, bribes, visible) in conds)
        {
            double ar = 0, aR = 0, aW = 0, cR = 0, cW = 0, br = 0, jd = 0, hungry = 0, seen = 0;
            foreach (int seed in a.Seeds)
            {
                var rng = new Random(seed * 2750159 + 41);
                double hs = 0; long samples = 0;
                var sim = Experiments.RunTown(seed, a.Days, c => { c.Police = true; c.Court = court; c.Bribes = bribes; c.PoliceVisible = visible; }, (s, t) =>
                {
                    if (t % 60 == 0)
                    {
                        int live = 0, hg = 0;
                        foreach (var n in s.People) if (n.Alive) { live++; if (n.Hunger >= s.Cfg.HungryAt) hg++; }
                        if (live > 0) { hs += 100.0 * hg / live; samples++; }
                    }
                    if (t % 180 != 0) return;
                    var adults = s.People.Where(n => n.Alive && (n.Age < 0 || n.Age >= 18)).ToList();
                    if (adults.Count < 2) return;
                    var culprit = adults[rng.Next(adults.Count)];
                    var inc = s.ReportIncident(IncidentKind.ShopTheft, culprit, -1, culprit.Inside, 1);
                    var near = new List<int>();
                    s.PeopleNear(culprit.X, culprit.Y, 6, near, false);
                    near.RemoveAll(id => id == culprit.Id || !s.People[id].Alive);
                    int want = 2 + rng.Next(2);
                    for (int k = 0; k < want && near.Count > 0; k++)
                    {
                        int w = near[rng.Next(near.Count)]; near.Remove(w);
                        bool right = rng.NextDouble() < 0.8;
                        int suspect = culprit.Id;
                        if (!right) { var others = adults.Where(x => x.Id != culprit.Id && x.Id != w).ToList(); if (others.Count > 0) suspect = others[rng.Next(others.Count)].Id; else right = true; }
                        s.Testimonies.Add(new Testimony(w, suspect, 0.3 + 0.6 * rng.NextDouble(), t, inc.Id, right));
                    }
                });
                ar += sim.Arrests; aR += sim.ArrestsRight; aW += sim.ArrestsWrong; cR += sim.ConvictionsRight; cW += sim.ConvictionsWrong;
                br += sim.Bribes; jd += sim.JailDays; hungry += hs / samples;
                seen += sim.People.Where(n => n.Alive).Average(n => n.ArrestsSeen);
            }
            int k2 = a.Seeds.Length;
            Console.WriteLine($"  {name,-20} {ar / k2,8:F1} {aR / k2,6:F1} {aW / k2,6:F1} {cR / k2,10:F1} {cW / k2,10:F1} {br / k2,7:F1} {jd / k2,9:F1} {hungry / k2,8:F1} {seen / k2,9:F2}");
        }
    }
}
