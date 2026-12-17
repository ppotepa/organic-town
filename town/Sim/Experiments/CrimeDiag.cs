namespace Town.Sim.Experiments;

/// <summary>
/// Stage 9.6 diagnostics (not preregistered): the crime town and its variants on dev seeds, for reading the mechanisms
/// before the registered test. Usage: exp crime-diag [--seeds 1-10] [--days 24] [Name=value ...].
/// Conditions: Base (stage 9 off); Crime (the crime town); NoPolice; Invisible (PoliceVisible off); Dogs; Bribes (crime
/// town + Bribes); Vigilantes (crime town + Vigilantes). Means over the seeds, except where a sum is printed.
/// </summary>
public sealed class CrimeDiag : IExperiment
{
    public string Name => "crime-diag";
    public string Description => "Dev diagnostics of the crime town (not preregistered): thefts by kind, fights, testimonies, wrong namings, convictions, hunger; with Bribes and Vigilantes.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    static readonly (string Label, Action<TownConfig> Apply)[] Conditions =
    [
        ("Base", CrimeRuns.Base),
        ("Crime", CrimeRuns.Crime),
        ("NoPolice", CrimeRuns.NoPolice),
        ("Invisible", CrimeRuns.Invisible),
        ("Dogs", CrimeRuns.Dogs),
        ("Bribes", CrimeRuns.Bribes),
        ("Vigilantes", CrimeRuns.Vigilantes),
    ];

    public void Run(ExpArgs a)
    {
        int days = a.Days, n = a.Seeds.Length, m = Conditions.Length;
        var res = new CrimeRuns.RunOut[n, m];
        // Each run writes only its own slot; the runs are independent and deterministic.
        Parallel.For(0, n * m, i =>
        {
            int s = i / m, c = i % m;
            res[s, c] = CrimeRuns.Simulate(a.Seeds[s], days, Conditions[c].Apply);
        });
        IEnumerable<CrimeRuns.RunOut> Col(int c) => Enumerable.Range(0, n).Select(i => res[i, c]);

        Console.WriteLine($"  (not preregistered) {n} seeds, {days} days; means per run unless a total is printed");
        Console.WriteLine("  condition    town % hungry  thefts  pantry   shop  pocket  fights  testimonies  wrong namings (share)  convictions (right/wrong, total)  vigilante acts (wrong)");
        for (int c = 0; c < m; c++)
        {
            var col = Col(c).ToList();
            int tests = col.Sum(o => o.Testimonies), wrong = col.Sum(o => o.WrongNamings);
            Console.WriteLine(
                $"  {Conditions[c].Label,-12} {col.Average(o => o.Hungry),13:F2}  {col.Average(o => (double)o.Thefts),6:F2}  " +
                $"{col.Average(o => (double)o.TheftsByKind[(int)IncidentKind.PantryTheft]),6:F2}  {col.Average(o => (double)o.TheftsByKind[(int)IncidentKind.ShopTheft]),6:F2}  " +
                $"{col.Average(o => (double)o.TheftsByKind[(int)IncidentKind.Pickpocket]),6:F2}  {col.Average(o => (double)o.Fights),6:F2}  " +
                $"{col.Average(o => (double)o.Testimonies),11:F1}  {col.Average(o => (double)o.WrongNamings),6:F1} ({(tests == 0 ? "n/a" : (100.0 * wrong / tests).ToString("F1") + "%")})  " +
                $"{col.Average(o => (double)o.Convictions),8:F2} ({col.Sum(o => o.ConvictionsRight)}/{col.Sum(o => o.ConvictionsWrong)}, {col.Sum(o => o.Convictions)})  " +
                $"{col.Average(o => (double)o.VigilanteActs),6:F2} ({col.Sum(o => o.VigilanteWrong)})");
        }
        Console.WriteLine();

        // Per seed: the crime town and the variants with Bribes and Vigilantes.
        Console.WriteLine("  seed | Crime: thefts  fights  testimonies  wrong  convicted (right/wrong) | Bribes: thefts  bribes  convicted | Vigilantes: thefts  acts (wrong)");
        for (int i = 0; i < n; i++)
        {
            var b = res[i, 1]; var br = res[i, 5]; var v = res[i, 6];
            Console.WriteLine(
                $"  {a.Seeds[i],4} | {b.Thefts,13} {b.Fights,7} {b.Testimonies,12} {b.WrongNamings,6}  {b.Convictions,8} ({b.ConvictionsRight}/{b.ConvictionsWrong}) | " +
                $"{br.Thefts,14} {br.Bribes,7} {br.Convictions,10} | {v.Thefts,19} {v.VigilanteActs,5} ({v.VigilanteWrong})");
        }
        Console.WriteLine();

        // Hunger, by kind of theft, and arrests, for the crime town.
        var crime = Col(1).ToList();
        Console.WriteLine($"  Crime: arrests per run {crime.Average(o => (double)o.Arrests):F2} (right {crime.Sum(o => o.ArrestsRight)}, wrong {crime.Sum(o => o.ArrestsWrong)}); " +
                          $"injuries per day {crime.Average(o => o.InjuriesPerDay):F2}; town % hungry {crime.Average(o => o.Hungry):F2} " +
                          $"against Base {Col(0).Average(o => o.Hungry):F2}");
    }
}
