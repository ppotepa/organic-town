namespace Town.Sim;

/// <summary>
/// Hooks of stages 7 and 8, declared by the lead so that each packet fills its own in its own file. A partial method
/// that no file implements is removed by the compiler, so an unimplemented hook costs nothing. Every call site sits
/// behind the packet's switch in TownConfig; with the switches off, the town is the one of stage 6, bit for bit.
/// </summary>
public sealed partial class TownSim
{
    // ---- stage 7: family and generations
    /// 7.1 (Sim/Sex.cs): at the end of the constructor; give everyone a sex from an own random stream (always, it is
    /// not read unless a switch is on), and with Cfg.Sexes pick names by sex.
    partial void InitFamily();
    /// 7.2 (Sim/Family.cs): courtship and couples, every tick and once a day (Cfg.Families).
    partial void FamilyStep(Npc n);
    partial void FamilyDay();
    /// 7.3 (Sim/Children.cs): births once a day; children every tick; a child's cue to follow a parent (Cfg.Births).
    partial void BirthsDay();
    partial void ChildStep(Npc n);
    partial void ChildCues(Npc n, int hour, bool night, ref bool handled);
    /// 7.4 (Sim/Death.cs): a death in LifeDay (before the place is taken over), grief every tick, funeral and grave cues.
    partial void FuneralOnDeath(Npc n, string cause);
    partial void MourningStep(Npc n);
    partial void FuneralCues(Npc n, int hour, bool night, ref bool handled);
    /// 7.6 (Sim/Legends.cs): a death can become a story; stories are retold when two NPCs talk (street, work, tavern).
    partial void LegendOnDeath(Npc n);
    partial void StoryTalk(Npc a, Npc b);

    /// 7.5 BrainCost: a bigger memory needs more food, x (1 + 0.1 log2(slots / 64)): 8 slots 0.7, 64 slots 1, 1024 slots 1.4.
    static double BrainCostFactor(Npc n) => 1 + 0.1 * Math.Log2(n.Mem.Capacity / 64.0);

    // ---- stage 8: property and economy
    /// 8.1 (Sim/Bank.cs): interest, loans and defaults once a day (Cfg.Bank); the decision to go to the bank; what
    /// happens on entering a building (b may be any building) (Cfg.Bank or Cfg.Loans).
    partial void BankDay();
    partial void BankCues(Npc n, int hour, bool night, ref bool handled);
    partial void BankVisit(Npc n, int b);
    /// 8.2 (Sim/Construction.cs): building sites once a day; builders' work (Cfg.Construction).
    partial void ConstructionDay();
    partial void ConstructionWork(Npc n, double workFactor);
    /// 8.3 (Sim/Jobs.cs): new jobs handed out at the end of the constructor; woodcutters and quarriers produce materials
    /// while working (Cfg.NewJobs).
    partial void InitJobs();
    partial void MaterialsWork(Npc n, double workFactor);
    /// 8.4 (Sim/Skills.cs): practice; may raise the work factor used for output (Cfg.Skills).
    partial void SkillWork(Npc n, ref double workFactor);
    /// 8.5 (Sim/Treasury.cs): rent and taxes once a day (Cfg.Rent or Cfg.Taxes).
    partial void TreasuryDay();
    /// 8.6 (Sim/Projects.cs): multi-day goals and going to a building site (Cfg.Construction or Cfg.Projects).
    partial void ProjectCues(Npc n, int hour, bool night, ref bool handled);

    // ---- stage 9: crime and justice (violence as numbers only)
    /// 9.1 (Sim/Crime.cs): chances to steal every tick; the rules policy's decision to go and steal; the Steal option
    /// (offered and carried out); a drive term for any new option (also usable by 8.6 Save/Build). (Cfg.Theft)
    partial void CrimeStep(Npc n);
    partial void CrimeCues(Npc n, int hour, bool night, ref bool handled);
    partial void AddCrimeOptions(Npc n, List<Option> options);
    partial void DoSteal(Npc n);
    partial void OptionDrive(Npc n, Option o, ref double drive);
    /// 9.2 (Sim/Violence.cs): anger every tick; revenge and avoidance cues. (Cfg.Fights)
    partial void AngerStep(Npc n);
    partial void FightCues(Npc n, int hour, bool night, ref bool handled);
    /// 9.3 (Sim/Witness.cs): who saw an incident and how clearly; testimonies. Called from ReportIncident. (Cfg.Witnesses)
    partial void OnIncidentWitness(Incident i);
    /// 9.3: in a chat (street, work, tavern), the two may tell each other about crimes (Incident memos). (Cfg.Witnesses)
    partial void IncidentTalk(Npc a, Npc b);
    /// 9.4 (Sim/Justice.cs): reports to the guards; guard duty and jail; trials once a day. (Cfg.Police or Cfg.Court)
    partial void OnIncidentReport(Incident i);
    partial void JusticeCues(Npc n, int hour, bool night, ref bool handled);
    partial void JusticeDay();
    /// 9.5 (Sim/Dogs.cs, Sim/Vigilante.cs): whether a house has a dog (for thieves and wolves); crowd justice once a day.
    partial void DogAt(int house, ref bool dog);
    partial void VigilanteDay();

    // ---- stage 8b: the organic town (O.1, the generator, is a partial of Map: Sim/Map.Organic.cs)
    /// O.2 (Sim/Roads.cs): at 4:00 after the trails update; pave busy trails, let unused roads fade. Set changed when a
    /// tile changed, so Paths is rebuilt. (Cfg.RoadBuilding or Cfg.RoadDecay)
    partial void RoadsNight(ref bool changed);
    /// O.3 (Sim/Growth.cs): once a day; place reserved lots (Map.PlaceLot) as plots, houses, a farm or a workshop where
    /// the town needs them. Set placed when one was placed, so Paths is rebuilt. (Cfg.Growth)
    partial void GrowthDay(ref bool placed);

    // ---- stage 11: health and the outside world
    /// 11.2 (Sim/Alcohol.cs): every tick per living NPC, right after the attention budget is set; drinking in the tavern,
    /// intoxication and its effects (attention, fatigue). Anger goes through AngerBoost (declared in Violence.cs). (Cfg.Alcohol)
    partial void AlcoholStep(Npc n);
    /// 11.3 (Sim/Nightmares.cs): every tick per living NPC; a frightening memory replayed in sleep raises fear. (Cfg.Nightmares)
    partial void NightmareStep(Npc n);

    // ---- stage 10: faith, rituals and institutions (TownClock.Weekday: 0 = Monday ... 6 = Sunday)
    /// 10.1 (Sim/Calendar.cs): once a day; the market day (a travelling merchant's goods and news). (Cfg.Calendar or Cfg.MarketDay)
    /// Weekday rules in sleep live in Memory (Memory.Weekdays, set from Cfg.Calendar).
    partial void CalendarDay();
    /// 10.2 (Sim/Church.cs): Sunday mass and the priest's announcements. (Cfg.Church)
    partial void ChurchDay();
    partial void ChurchCues(Npc n, int hour, bool night, ref bool handled);
    /// 10.3 (Sim/Records.cs): the parish book once a day; signposts seen while walking. (Cfg.ParishBook, Cfg.Signposts)
    partial void RecordsDay();
    partial void SignpostSee(Npc n);
    /// 10.4 (Sim/Memory.Generalise.cs + a TownSim part): every tick per living NPC; once a night it forms categories
    /// (independent of SleepConsolidation). Recall's fallback lives in Memory (Memory.Generalising). (Cfg.Generalise)
    partial void GeneraliseStep(Npc n);

    /// 11.1 (Sim/Contagion.cs): infection by contact every tick; the day's recoveries and remedies; the sick going to the
    /// doctor or staying home. (Cfg.Contagion, Cfg.Doctor, Cfg.Remedies)
    partial void ContagionStep(Npc n);
    partial void HealthDay();
    partial void HealthCues(Npc n, int hour, bool night, ref bool handled);
    /// 11.4 (Sim/Outsiders.cs): strangers and merchants arrive (people pool) and leave; bandit raids; news told in
    /// chats (OutsiderTalk, called through HealthTalk in Sim/HealthTalk.cs). (Cfg.Strangers, Cfg.Bandits)
    partial void OutsiderStep(Npc n);
    partial void OutsidersDay();
    partial void OutsiderCues(Npc n, int hour, bool night, ref bool handled);
    partial void OutsiderTalk(Npc a, Npc b);
    /// 11.5 (Sim/Disasters.cs): fires and floods: once a day (start), every tick (spread, repair), the bucket chain. (Cfg.Fires, Cfg.Floods)
    partial void DisasterDay();
    partial void DisasterStep();
    partial void DisasterCues(Npc n, int hour, bool night, ref bool handled);
}
