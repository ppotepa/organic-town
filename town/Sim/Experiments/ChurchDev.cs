namespace Town.Sim.Experiments;

/// <summary>Stage 10.2 dev check: church off against on. Attendance per Sunday; among the attendees, the share who know both
/// food shops on the eve of the Sunday and on the Monday after; town % hungry; hunger of the smallest and largest memories.
/// The attendees of the off run are the people who attended in the on run of the same seed (a control). Not the registered test.</summary>
public sealed class ChurchDev : IExperiment
{
    public string Name => "church-dev";
    public string Description => "Stage 10.2: church off/on: attendance per Sunday, shop knowledge of attendees Saturday vs Monday, hungry %, memory-size gap.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static readonly int[] SundayIndex = [6, 13, 20];   // day index (0-based) of the Sundays within 24 days

    public void Run(ExpArgs a)
    {
        double ticks = (double)a.Days * TownClock.TicksPerDay;
        var sundays = SundayIndex.Where(d => d + 2 <= a.Days).ToArray();
        int k = a.Seeds.Length;
        var att = new double[sundays.Length];
        double[] satA = new double[2], monA = new double[2], satAll = new double[2], monAll = new double[2], hungry = new double[2], small = new double[2], large = new double[2];
        int[] shareN = new int[2];
        int masses = 0, announced = 0, talks = 0;

        foreach (int seed in a.Seeds)
        {
            int[][]? attendees = null;
            foreach (bool on in new[] { true, false })
            {
                int sw = on ? 1 : 0;
                var sat = new bool[sundays.Length][]; var mon = new bool[sundays.Length][];
                var satGen = new int[sundays.Length][];
                var sim = Experiments.RunTown(seed, a.Days, c => c.Church = on, (s, t) =>
                {
                    for (int i = 0; i < sundays.Length; i++)
                    {
                        if (t == sundays[i] * TownClock.TicksPerDay) { sat[i] = Knows(s); satGen[i] = s.People.Select(p => p.Generation).ToArray(); }
                        else if (t == (sundays[i] + 1) * TownClock.TicksPerDay + 12 * 60) mon[i] = Knows(s);
                    }
                });
                if (on)
                {
                    attendees = sundays.Select((_, i) => i < sim.MassPeople.Count ? sim.MassPeople[i] : []).ToArray();
                    for (int i = 0; i < sundays.Length && i < sim.MassAttendance.Count; i++) att[i] += sim.MassAttendance[i];
                    masses += sim.MassAttendance.Count; announced += (int)sim.Announcements; talks += (int)sim.MassTalks;
                }
                for (int i = 0; i < sundays.Length; i++)
                {
                    var ids = attendees![i].Where(id => sim.People[id].Generation == satGen[i][id] && sim.People[id].Alive).ToArray();
                    if (ids.Length == 0) continue;
                    satA[sw] += 100.0 * ids.Count(id => sat[i][id]) / ids.Length;
                    monA[sw] += 100.0 * ids.Count(id => mon[i][id]) / ids.Length;
                    satAll[sw] += 100.0 * sat[i].Count(x => x) / sat[i].Length;
                    monAll[sw] += 100.0 * mon[i].Count(x => x) / mon[i].Length;
                    shareN[sw]++;
                }
                var ppl = sim.People.Where(p => p.Alive).ToList();
                hungry[sw] += 100 * ppl.Average(p => p.Stats.HungryTicks / ticks);
                var bySize = ppl.OrderBy(p => p.Mem.Capacity).ThenBy(p => p.Id).ToList();
                small[sw] += 100 * bySize.Take(20).Average(p => p.Stats.HungryTicks / ticks);
                large[sw] += 100 * bySize.TakeLast(20).Average(p => p.Stats.HungryTicks / ticks);
            }
        }

        Console.WriteLine($"attendance per Sunday (mean over {k} seeds): " + string.Join("  ", sundays.Select((d, i) => $"day {d + 1}: {att[i] / k:F1}")));
        Console.WriteLine($"masses with a priest speaking: {announced} of {masses} (all seeds); talks held at mass: {talks / (double)k:F1} per seed");
        Console.WriteLine("switch  attendees know both shops Sat%  Mon%   whole town Sat%  Mon%   town % hungry  hungry 20 small  20 large  gap (pp)");
        foreach (bool on in new[] { false, true })
        {
            int sw = on ? 1 : 0, n = Math.Max(1, shareN[sw]);
            Console.WriteLine($"{(on ? "on" : "off"),-6}  {satA[sw] / n,29:F1}  {monA[sw] / n,5:F1}   {satAll[sw] / n,15:F1}  {monAll[sw] / n,5:F1}   {hungry[sw] / k,13:F2}  {small[sw] / k,15:F2}  {large[sw] / k,8:F2}  {(small[sw] - large[sw]) / k,8:F2}");
        }
        Console.WriteLine("(off: 'attendees' are the people who attended in the on run of the same seed; Sat = start of the Sunday, Mon = noon of the Monday after)");
    }

    static bool[] Knows(TownSim s) => s.People.Select(p => p.Alive && s.FoodShops.All(f => p.Mem.KnowsPlace(f))).ToArray();
}
