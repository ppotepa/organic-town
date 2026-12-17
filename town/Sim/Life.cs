namespace Town.Sim;

/// <summary>Stage 5.5: life cycle. NPCs age; the old and the very ill die, and a newcomer moves into the same home, job
/// and memory size (so groups by memory size keep their meaning) with a fresh memory and personality.</summary>
public sealed partial class TownSim
{
    /// Deaths so far (when LifeCycle is on).
    public readonly List<(int Tick, int Id, string Name, double Age, string Cause)> Deaths = new();

    Random? _lifeRng;
    static readonly string[] LifeNames = ["Ada", "Bo", "Cyra", "Dag", "Ela", "Finn", "Gaja", "Hux", "Iga", "Jur", "Kai", "Lena", "Mir", "Nel", "Oto", "Pia", "Rex", "Sola", "Tam", "Ula"];

    /// Once a day when LifeCycle is on.
    void LifeDay()
    {
        if (_lifeRng is null)
        {
            _lifeRng = new Random(Cfg.Seed * 31337 + 5);
            foreach (var n in People)
            {
                if (!n.Alive) continue;
                n.Age = 18 + _lifeRng.NextDouble() * 62;
            }
        }
        var rng = _lifeRng;
        double daysPerYear = Cfg.LifeYearDays > 0 ? Cfg.LifeYearDays : 4.0 * Cfg.DaysPerSeason;
        foreach (var n in People)
        {
            if (!n.Alive) continue;
            n.Age += 1 / daysPerYear;
            double yearly = 0.01 * Math.Exp((n.Age - 60) / 8);
            bool grave = n.Sick && n.Health < 30;
            if (grave) yearly *= 5;
            double p = Math.Min(1, yearly / daysPerYear);
            if (rng.NextDouble() >= p) continue;

            Deaths.Add((Tick, n.Id, n.Name, n.Age, grave ? "illness" : "old age"));
            if (Cfg.Graves || Cfg.Mourning) FuneralOnDeath(n, grave ? "illness" : "old age");   // stage 7.4 (before the place is taken over)
            if (Cfg.Legends) LegendOnDeath(n);                                                    // stage 7.6
            bool heired = Cfg.Inheritance && InheritOnDeath(n);                                  // stage 7.5 (before the links are cut)
            // The slot is taken over by a newcomer below: kin links to the dead are cut (all −1 unless stage 7 set them).
            if (n.Partner >= 0) { People[n.Partner].Partner = -1; n.Partner = -1; }
            foreach (var c in People) { if (c.Mother == n.Id) c.Mother = -1; if (c.Father == n.Id) c.Father = -1; }
            n.Mother = n.Father = -1; n.BornTick = -1;
            foreach (var h in People)
            {
                if (!h.Alive) continue;
                if (h != n && h.Home == n.Home) h.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"{n.Name} died", n.Id, -1));
            }
            if (heired) { Vacate(n); Die(n); continue; }                      // stage 7.5: an heir exists, no newcomer

            int gen = n.Generation + 1;
            int pick = rng.Next(LifeNames.Length);                 // the same draw as always: keep it in the stream
            n.Sex = DrawSex();                                     // stage 7.1: from the sex stream, not from rng
            string first = Cfg.Sexes ? NameFor(n.Sex, pick) : LifeNames[pick];
            n.Name = $"{first} {n.Id}{(gen > 0 ? " " + Roman(gen + 1) : "")}";
            n.Age = 18 + rng.NextDouble() * 12;
            n.Generation = gen;
            n.P = Cfg.Personalities ? Personality.Draw(rng) : new Personality(0.5f, 0.5f, 0.5f, 0.5f, 0.5f);
            n.Patience = NextPatience();
            for (int i = n.Mem.Count - 1; i >= 0; i--) if (!n.Mem.Items[i].Pinned) n.Mem.Remove(i);
            n.Hunger = 20; n.Health = 100; n.Sick = false; n.SickUntil = -1; n.Pantry = 2;
            if (Cfg.ClosedMoney) { Treasury += Math.Max(n.Money, 0); Imported += 10; }   // stage 16.1: an unclaimed purse goes to the treasury, the newcomer brings 10
            n.Money = 10;
            n.Emo = new Emotion(n.P);
            Array.Clear(n.PlaceFeeling);
            n.Agenda.RemoveWhere(_ => true);
            n.D.Fatigue = 30; n.D.Safety = 0; n.D.Curiosity = 0; n.D.Danger = "danger"; n.D.FearLogged = -100000;
            n.Brain = null; n.TrustIn = null;
            ResetNewcomer(n);                                      // stages 9-11: no inherited illness, drink, anger or record
            n.AddEvent(new NpcEvent(Tick, EventKind.Felt, $"moved into House {n.Home}", -1, n.Home));
        }
        if (Cfg.Inheritance) FillVacancies();   // stage 7.5: jobs of the dead who left an heir (Sim/Vacancies.cs)
    }

    static string Roman(int n) => n switch { 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", 9 => "IX", _ => n.ToString() };
}
