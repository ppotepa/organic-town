namespace Town.Sim.Experiments;

/// <summary>Stage 9.5: dogs off and on (wildlife at its defaults). Injuries, wolves turned away, animals, hunger.</summary>
public sealed class DogsDev : IExperiment
{
    public string Name => "dogs-dev";
    public string Description => "Stage 9.5: dogs off/on: injuries per day, dog deterrals, deer and wolves at the end, town % hungry.";
    public int[] DefaultSeeds => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    public int DefaultDays => 24;

    public void Run(ExpArgs a)
    {
        double days = a.Days, ticks = days * TownClock.TicksPerDay;
        Console.WriteLine("switch  injuries/day  DogDeterrals  dog houses  deer at end  wolves at end  town % hungry  vigilante acts");
        foreach (bool on in new[] { false, true })
        {
            double inj = 0, det = 0, houses = 0, deer = 0, wolves = 0, hungry = 0, acts = 0;
            foreach (int seed in a.Seeds)
            {
                var sim = Experiments.RunTown(seed, a.Days, c => c.Dogs = on);
                inj += sim.People.Sum(n => n.Stats.Injuries) / days;
                det += sim.DogDeterrals;
                houses += sim.Map.Buildings.Count(b => b.Kind == BuildingKind.House && sim.HasDog(b.Id));
                deer += sim.Animals.Count(x => !x.Dead && x.Species == Species.Deer);
                wolves += sim.Animals.Count(x => !x.Dead && x.Species == Species.Wolf);
                hungry += 100 * sim.People.Average(n => n.Stats.HungryTicks / ticks);
                acts += sim.VigilanteActs;
            }
            int k = a.Seeds.Length;
            Console.WriteLine($"{(on ? "on" : "off"),-6}  {inj / k,14:F2}  {det / k,12:F1}  {houses / k,10:F1}  {deer / k,11:F1}  {wolves / k,13:F1}  {hungry / k,13:F2}  {acts / k,14:F2}");
        }
    }
}
