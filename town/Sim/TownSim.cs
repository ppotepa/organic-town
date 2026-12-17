namespace Town.Sim;

public sealed class TownConfig
{
    public int Seed = 1;
    public int People = 100;
    public int MinSlots = 8, MaxSlots = 1024;     // memory size, log-spaced over the NPCs
    public BrainMode Mode = BrainMode.Chemical;
    public int Vision = 5;                        // tiles: doors within this radius are noticed
    public double HungerPerTick = 0.07, MealRelief = 55, HungryAt = 60, StarvingAt = 90;
    public double SocialPerTick = 0.05;
    public int Price = 2, BuyAmount = 3, PantryMax = 6;
    public double WagePerTick = 1.0 / 60;         // one coin per hour of work
    public int Pension = 5;                       // coins per day for those without a job
    public double BreadPerBakerTick = 0.055, ProducePerFarmerTick = 0.012;
    public int BakeryMax = 60, MarketMax = 80;
    public double GossipChance = 0.05;            // per tick, per NPC in the tavern
    public bool Personalities = true;             // false: everyone has average traits (0.5)
    public bool EmotionalMemory = true;           // episodes stored while aroused start stronger
    public double MemoryArousalGain = 1.5;        // strength x (1 + gain * arousal)
    public bool GainInRecall = true;              // false: arousal protects a trace from forgetting but does not amplify it
    public double AffectKt = 1.0;                 // choice: kT per unit of feeling about a shop
    public double StockKt = 4, TravelKt = 0.04;

    // Walking: impatient people cut corners over grass; footsteps wear grass into trails overnight.
    public bool Trails = true;
    public double Beeline = 0.35;                 // weight of "straight at the door" against the best path (× (1.3 − C))
    public double Meander = 0.6;                  // noise in each step (organic movement)

    // Wild animals, calls and hunts.
    public bool Wildlife = true, Calls = true, Hunting = true;
    public int Woods = 4, DeerHerds = 3, DeerPerHerd = 5, Boars = 3, WolfPacks = 2, WolvesPerPack = 3;
    public int RespawnTicks = 2 * 1440;
    public bool AnimalPathfinding = true;

    // Stage 1: the quality of memory. All off = the memory of before, bit for bit.
    public bool EncodingAttention = true;         // what is laid down while distracted is weaker and blurred
    public double ConfidenceKt = 0.8, AskKt = 1.2;  // choice: kT for being sure; kT for asking in the tavern when unsure
    public bool UseConfidence = true;             // recalls say how sure they are; unsure NPCs check or ask
    public bool SourceMemory = true;              // who told me fades faster than what I was told
    public bool SleepConsolidation;               // at night memory is replayed, pruned and summarised into rules (off: it hurt, M3)
    public double SleepReplayBoost = 0.3;         // strength a replayed trace gains per night
    public bool SleepReplayByGain;         // false: only clear traces are replayed, not merely aroused or trusted ones
    public bool SleepSummarise = true;            // false: no rules from repeated episodes

    // Stage 2: the body and working memory. All off = stage 1, bit for bit.
    public bool UseDrives = true;                        // fatigue (sleep when tired), safety (fear after danger), curiosity (from uncertainty)
    public bool WorkingMemory = true;                    // a small agenda of intentions; interruptions can make an NPC forget why
    public bool Illness = true;

    // Stage 3: who decides. Rules = the plan rules of stages 0-2, bit for bit. Brain = learned values + memory + drives + habit.
    public PolicyKind Policy = PolicyKind.Rules;
    public double BrainRewardScale = 3;           // reward in kT units: = DriveGain, so a drop in needs is worth what it weighs in the drive term
    public bool BrainLearning = true;             // false: the learned values stay at zero (no reward learning)
    public bool BrainHabits = true;               // false: no habit term

    // Stage 4: people among themselves. All off = stage 3, bit for bit.
    public bool TalkAnywhere = true;                     // NPCs who meet in the street or at work talk; rumours change as they pass on
    public bool Trust = true;                            // trust per person and topic, learned from checking what they said
    public bool Lies = true;                             // the selfish (low A and C) sometimes lie about a shop they want for themselves
    public bool Relations = true;                        // households share a pantry; friends, enemies, quarrels
    public bool Requests = true;

    // Stage 5: the world. All off = stage 4, bit for bit.
    public bool DynamicPrices = true;                    // a shop's price rises as its stock runs low
    public bool Seasons = true;                          // seasons (harvest, cold) and rain
    public int DaysPerSeason = 3;                 // a year of four seasons = 12 days
    public bool Board = true;                            // a notice board in the tavern; the town's most liked person leads
    public bool Breeding;                         // animals breed instead of respawning
    public bool WarnOnly;                         // calls about a dangerous animal warn, they no longer recruit hunters
    public bool PreyBreeding;                     // stage 12.3: wolves breed only when deer are plentiful; deer breed faster when few
    public bool WolvesShy;                        // stage 12.3: wolves keep out of the built area unless starving
    public bool LifeCycle = true;                        // NPCs age and die; a newcomer moves into the empty place

    // Stage 6: foundations and a brain that learns delayed outcomes. All off = stage 5, bit for bit.
    public bool BrainShaping;                     // stage 6 (after B5): the pantry counts in the reward (BrainPolicy.PantryWorth)
    public bool BrainTraces;                      // eligibility traces: a reward also credits the decisions before the last one
    public bool BrainImagine;                     // before choosing, recall what followed similar choices (Outcome traces)
    public double BrainInertia = 4;               // score bonus for the option already being carried out
    public int MapScale = 1;                      // 1 = 128 x 80 tiles; 2 = 256 x 160 with a second district
    public bool BigTown;                          // stage 13: a 256 x 160 town of three districts (Sim/Map.Big.cs); set People too (400)
    public int PeopleCap;                         // room for this many people (births, newcomers); 0 = People
    public bool Districts;                        // stage 14.1: big-town fixes that change the stage 13 town (the after-work shopping intent goes to the nearest known shop)

    // Stage 7: family and generations. All off = stage 6, bit for bit.
    public bool Sexes;                            // names by sex (sex itself is only for couples and births: no difference in behaviour or jobs)
    public bool Families;                         // courtship, couples, moving in together
    public bool Births;                           // couples have children; a child's memory grows with age; parents teach
    public bool Graves;                           // a cemetery; a funeral the day after a death
    public bool Mourning;                         // grief for the dead, visits to the grave
    public bool Inheritance;                      // home and money pass to partner and children; a newcomer only without an heir
    public bool Evolution;                        // a child's memory size is its parents' mean with a small random change
    public bool BrainCost;                        // a bigger memory makes its owner hungrier: x (1 + 0.1 log2(slots / 64))
    public bool Legends;                          // stories of notable events are retold and drift
    public int LifeYearDays;                      // days per year of age; 0 = a year of four seasons (4 x DaysPerSeason)

    // Stage 8: property and economy. All off = stage 7, bit for bit.
    public bool Bank;                             // savings with interest at a bank
    public bool Loans;                            // loans with a due date; defaults cost reputation
    public bool Plots;                            // building plots for sale
    public bool Construction;                     // houses are built from wood, stone and builders' hours
    public bool NewJobs;                          // woodcutters, quarriers, builders, guards, priests, doctors, teachers, bankers
    public bool Skills;                           // skill grows with practice and raises output
    public bool Rent;                             // tenants pay rent to the owner of their house
    public bool Taxes;                            // a daily tax fills the town's treasury
    public bool Projects;                         // multi-day goals in the agenda ("save 300", "build a house")

    // Stage 9: crime and justice (violence as numbers only). All off = stage 8, bit for bit.
    public bool Theft;                            // stealing from pantries, shops and pockets; the Steal option
    public bool Fights;                           // anger, fights, grudges, revenge
    public bool Witnesses;                        // who saw a crime, how clearly; testimony, mistaken identity
    public bool Police;                           // guards patrol where crimes were reported (a Guardhouse)
    public bool PoliceVisible = true;             // false: guards patrol unseen and deter only through remembered arrests
    public bool Court;                            // the leader judges by testimony; jail
    public bool Bribes;                           // a guard with low conscientiousness may take a bribe
    public bool Vigilantes;                       // without guards, a crowd may punish a suspect
    public bool Dogs;                             // dogs guard pantries; wolves keep away from houses with a dog
    public bool Conscience;                       // guilt after a crime, strong in conscientious NPCs
    public bool TheoryOfMind;                     // a thief knows who saw it and whom it told; lies selectively

    // Stage 8b: the organic town. All off = the grid town, bit for bit.
    public bool Organic;                          // a town grown from a centre: plaza, curving lanes, houses along them
    public bool SlowGrass;                        // a step off grass or a field (not a trail) takes two minutes
    public bool RoadBuilding;                     // busy trails are paved into roads that do not grow back
    public bool RoadDecay;                        // roads nobody walks on turn back into grass (not the plaza or bridges)
    public bool Growth;                           // the town takes new plots and houses from a reserved pool of lots
    public int Lots = 24;                         // size of that pool (only with Growth)

    // Stage 11: health and the outside world. All off = the town before, bit for bit.
    public bool Contagion;                        // an illness spreads by contact: infected, sick, recovered
    public bool Doctor;                           // a doctor treats the sick
    public bool Remedies;                         // beliefs about remedies, true and false, travel in talk
    public bool Alcohol;                          // drink in the tavern: less attention, quicker anger, more fatigue
    public bool Nightmares;                       // sleep replays frightening memories: more fear in the morning
    public bool Strangers;                        // strangers and merchants come from the map edge with news
    public bool Bandits;                          // raids from outside, fought off together
    public bool Fires;                            // a house fire spreads; a bucket chain fights it
    public bool Floods;                           // a flood closes the bridge until it is repaired together

    // Stage 10: faith, rituals and institutions. All off = the town before, bit for bit.
    public bool Calendar;                         // sleep can learn rules keyed by the day of the week
    public bool MarketDay;                        // once a week a travelling merchant brings goods and news
    public bool Church;                           // Sunday mass: a gathering; the priest announces news people trust
    public bool ParishBook;                       // births, deaths and marriages written down, read in church; never fades
    public bool Signposts;                        // signposts at crossings put a place into the memory of passers-by
    public bool Generalise;                       // sleep forms categories; recall falls back to them

    // Stage 15: goods from work (town/PLAN-14-20.md). All off = the town before, bit for bit.
    public bool Goods;                            // buildings hold goods; food comes from fields, orchards and the woods, bread from grain; goods are carried
    public bool Gatherers;                        // gatherers of berries, mushrooms and herbs; every adult works; unemployment as an indicator
    public bool Spoilage;                         // goods spoil day by day; the granary keeps a reserve for winter (needs Goods)
    public double GrainPerFarmerTick = 0.030, VegPerFarmerTick = 0.018, FruitPerTick = 0.020, ForagePerTick = 0.015, HerbsPerTick = 0.005;
    public double GrainPerBread = 1.0;            // grain taken for each loaf
    public int CarryMax = 40;                     // units one person carries, a sack (a cart carries more, stage 17)

    // Stage 16: money and markets (town/PLAN-14-20.md). All off = the town before, bit for bit.
    public bool ClosedMoney;                      // money is neither made by wages nor destroyed by purchases: it moves between people, tills and the treasury
    public bool MarketPrices;                     // prices and wages follow supply and demand, day by day
    public bool PriceMemory;                      // people remember prices (Price memos) and weigh them when choosing a shop
    public bool LabourMarket;                     // workplaces hire and fire by need; the jobless look for the best wage
    public bool Exchange;                         // an exchange: merchants trade between districts and over time; a price index
    public bool Barter;                           // research: no coins, goods are traded for goods (not with ClosedMoney)
    public double StartMoney = 60, StartTill = 200, StartTreasury = 2000;

    // Stage 17: nature and transport (town/PLAN-14-20.md). All off = the town before, bit for bit.
    public bool LivingForest;                     // the forest grows over half a year, spreads, and is cut by woodcutters
    public bool LivingAnimals;                    // wild animals eat, breed in season and starve; no respawning from nothing
    public bool Livestock;                        // pastures with sheep, cows, pigs and hens; herders, a butcher; wool, milk, eggs, meat, hides
    public bool Horses;                           // stables, horses, carts that carry more and ride faster on roads; hay

    // Stage 18: crafts (town/PLAN-14-20.md). All off = the town before, bit for bit.
    public bool Crafts;                           // workshops have crafts (smithy, weaver, tailor, tannery, shoemaker, potter), a brewery and a mine; craft goods are made from inputs, carried and sold
    public bool Wear;                             // clothes, shoes and tools wear out and are bought anew; cold without clothes; tools raise output; weapons for guards and hunters
    public bool Mining;                           // a mine: ore and a little silver; with ClosedMoney the treasury mints coins from silver

    // Stage 19: festivals and common life (town/PLAN-14-20.md). All off = the town before, bit for bit.
    public bool Festivals;                        // harvest festival, fairs, the patron's day, weddings: the town gathers at the plaza
    public bool RestDays;                         // Sunday is a day off for most; bakers bake more on Saturday
    public int ShoutRange = 10;                   // tiles: who hears a call
    public int MeatPerHunter = 2;                 // pantry portions for each hunter at a deer kill
    public double CropsEatenPerTick = 0.004;      // market produce lost per deer-minute in a field   // choice: kT for "has goods", kT per tile walked
    public double ExploreKt = 1.4;                // choice: kT for "look for another shop" (≈ belief 0.35)
    public int ReplanTicks = 15;
    public double WrongTurn = 0.15;               // chance per step of a wrong turn while wayfinding (no remembered route)
}

public enum Job : byte { None, Baker, Farmer, Vendor, Smith, Barkeep, Woodcutter, Quarrier, Builder, Guard, Priest, Doctor, Teacher, Banker, Gatherer, Orchardist, Merchant, Herder, Butcher, Carter, Weaver, Tailor, Tanner, Shoemaker, Potter, Brewer, Miner }
public enum Goal : byte { None, Home, Work, Buy, Tavern, Stroll, Hunt, Deliver, Fetch, BuyGoods, Festival, Trade }
public enum Activity : byte { Walking, Sleeping, Resting, Working, Eating, Shopping, Socialising, Hunting, Fleeing }

public enum EventKind : byte { Decided, Bought, SoldOut, Ate, Talked, Discovered, Worked, Slept, Route, Blocked, Felt, Spotted, Called, Heard, Hunt, Killed, Injured, Fled }

/// <summary>Something that happened to an NPC, for the viewer's interaction log.</summary>
public readonly record struct NpcEvent(int Tick, EventKind Kind, string Text, int Other = -1, int Building = -1);

public sealed class NpcStats
{
    public long StarvingTicks, HungryTicks, Meals, Purchases, FailedTrips, GossipHeard, GossipTold, Steps;
    public long HuntsJoined, HuntsWon, Injuries;
    public long AwakeTicks, NegativeTicks, PositiveTicks; public double ValenceSum;
    public long Trips, TripSteps, RouteTrips, WayfindingTrips, WrongTurns, Blocked, RoutesLearned;
    // Stage 2.
    public long IntentsAdded, IntentsDone, IntentsForgotten, WorkTicks, SickTicks, Illnesses, InjuriesOutsideHunt;
    // Stage 4.
    public long StreetTalks, WorkTalks, LiesTold, Checked, Confirmed, Contradicted, Quarrels, Gifts, RequestsMade, RequestsGranted;
}

/// <summary>An NPC. Partial: stages 7+ add their own fields in their own files (Sim/Family.Fields.cs ...).</summary>
public sealed partial class Npc
{
    public readonly int Id;
    public string Name;
    public int Home, Work;                         // building ids; Work = −1 without a job (stage 6.2: can change)
    public Job Job;                                // stage 6.2: can change (SetJob)
    /// Stage 6.2: false once the NPC has died; the dead stay in the list (Id = index) but are skipped.
    public bool Alive = true;
    public readonly Memory Mem;
    public readonly Random Rng;
    public readonly NpcStats Stats = new();
    public int X, Y, PrevX, PrevY;
    public int Inside = -1;                        // building id, or −1 when outdoors
    public double Hunger, Social, Money;
    public int Pantry;
    public Goal Goal;
    public int GoalBuilding = -1;
    public Activity Activity;
    public int NextPlan;
    internal bool JustEntered;
    internal int NextShopTry;
    public bool Asking;                            // going to the tavern to ask about the shops (stage 1.2)

    /// Last conversation partner and when (for highlighting on the map).
    public int TalkingWith = -1, TalkTick = -1;

    // Walking: a remembered route being followed, or wayfinding (searching without one).
    public bool Wayfinding;
    public int RouteSlot = -1;
    internal int RouteIndex, TripFrom = -1, TripTo = -1;
    internal readonly List<int> TripTiles = new();

    // Ring buffer of the most recent events.
    readonly NpcEvent[] _log = new NpcEvent[80];
    int _logNext, _logCount;
    public int LogCount => _logCount;
    public void AddEvent(in NpcEvent e) { _log[_logNext] = e; _logNext = (_logNext + 1) % _log.Length; _logCount = Math.Min(_logCount + 1, _log.Length); }
    /// k = 0 is the newest event.
    public NpcEvent RecentEvent(int k) => _log[(_logNext - 1 - k + 2 * _log.Length) % _log.Length];

    public Npc(int id, string name, int home, int work, Job job, Memory mem, int seed, Personality p, int buildings)
    {
        Id = id; Name = name; Home = home; Work = work; Job = job; Mem = mem; Rng = new Random(seed);
        P = p; Emo = new Emotion(p); PlaceFeeling = new float[buildings];
        Agenda = new Agenda(Agenda.CapacityFor(mem.Capacity));
    }

    // Stage 2: drives beyond hunger and social need, working memory, illness.
    public readonly Drives D = new();
    public readonly Agenda Agenda;
    public bool Sick;
    public int SickUntil = -1;
    /// Tick of the last intention lost to an interruption ("forgot why I came"), or −1; set by the agenda (2.2).
    public int ForgotAt = -1;
    /// Stage 3: the brain's learned values and habits, and why it made its last choice.
    public BrainState? Brain;
    /// Stage 4.2: trust in each person per topic (index person * 2 + topic), 0-1; null until first needed.
    public float[]? TrustIn;
    /// Stage 5.5: age in years (set when LifeCycle starts), and how many NPCs have lived in this place before.
    public double Age = -1;
    public int Generation;
    /// Stage 6: patience, 0-1 (how much the future counts; drawn from its own stream, used by BrainTraces).
    public double Patience = 0.5;
    public Why? LastWhy;
    public string? ForgotWhat;

    // Personality and feelings.
    public Personality P;
    public Emotion Emo;
    /// How this NPC feels about each building, in [−1, 1] (a somatic marker: good and bad experiences there).
    public readonly float[] PlaceFeeling;
    public Mood Mood => Emo.Mood(Hunger, Activity == Activity.Sleeping);
    internal Mood LoggedMood = Sim.Mood.Calm;

    // Body, hunting and calls.
    public double Health = 100;
    public int HuntTarget = -1, HuntParty = -1, HuntX, HuntY;
    internal int LastBfs = -999;
    internal int HuntSeen, HuntUntil, LastCall = -999, HeardAnimal = -1, HeardTick = -999, TripBudget;
    public bool Fleeing;
    internal readonly List<int> HuntPath = new();
    internal int MoodSince;
}

/// <summary>
/// A town of NPCs. Each tick is one minute. NPCs sleep, work, eat, shop and gossip; what they know
/// about the town (which buildings exist, when shops have goods, who they met) lives in their Memory.
/// Sequential and deterministic for a given seed.
/// </summary>
public sealed partial class TownSim
{
    public readonly TownConfig Cfg;
    public readonly Map Map;
    public Paths Paths { get; private set; }
    public readonly List<Npc> People = new();
    /// Room for people: the most NPCs the list may hold (births, newcomers). Equal to People when PeopleCap is 0 (stage 6.2).
    public int Cap => Cfg.PeopleCap > 0 ? Math.Max(Cfg.PeopleCap, Cfg.People) : Cfg.People;
    public readonly double[] Stock;                // per building (only shops use it)
    public int Tick { get; private set; }
    /// The first bakery, market and tavern (the only ones in the small town).
    public readonly int Bakery, Market, Tavern;
    /// The food shops: every bakery, then every market, by id (stage 6.1; in the small town [Bakery, Market]).
    public readonly int[] FoodShops;
    /// Every tavern, by id (stage 13; in the small town [Tavern]).
    public readonly int[] Taverns;
    readonly List<int>[] _inside;                  // who is in each building
    readonly Random _patienceRng;                  // own stream: patience of everyone who arrives (stage 6)
    internal double NextPatience() => _patienceRng.NextDouble();

    public TownSim(TownConfig cfg)
    {
        Cfg = cfg;
        Map = cfg.BigTown
            ? Map.Generate(256, 160, cfg.Seed, ExtrasFor(cfg), organic: false, cfg.Growth ? cfg.Lots : 0, big: true)
            : Map.Generate(128 * cfg.MapScale, 80 * cfg.MapScale, cfg.Seed, ExtrasFor(cfg), cfg.Organic, cfg.Growth ? cfg.Lots : 0);
        if (cfg.RoadBuilding || cfg.RoadDecay) Map.TrackRoadUse();   // stage 8b
        _patienceRng = new Random(cfg.Seed * 6700417 + 29);
        _wildRng = new Random(cfg.Seed * 977 + 3);
        if (cfg.Wildlife) Woods.AddRange(Map.GrowWoods(cfg.Woods, cfg.Seed));
        Paths = new Paths(Map);
        _bridges = FindBridges();
        Stock = new double[Map.Buildings.Count];
        _inside = Map.Buildings.Select(_ => new List<int>()).ToArray();
        Bakery = Map.OfKind(BuildingKind.Bakery).First().Id;
        Market = Map.OfKind(BuildingKind.Market).First().Id;
        Tavern = Map.OfKind(BuildingKind.Tavern).First().Id;
        FoodShops = Map.OfKind(BuildingKind.Bakery).Concat(Map.OfKind(BuildingKind.Market)).Concat(Map.OfKind(BuildingKind.Butcher)).Select(b => b.Id).ToArray();   // butchers: stage 17.3
        Taverns = Map.OfKind(BuildingKind.Tavern).Select(b => b.Id).ToArray();
        foreach (int b in FoodShops) Stock[b] = Map.Buildings[b].Kind == BuildingKind.Bakery ? 20 : 30;

        var rng = new Random(cfg.Seed);
        var houses = Map.OfKind(BuildingKind.House).Select(b => b.Id).ToArray();
        var farms = Map.OfKind(BuildingKind.Farm).Select(b => b.Id).ToArray();
        var shops = Map.OfKind(BuildingKind.Workshop).Select(b => b.Id).ToArray();
        var jobs = new List<(Job, int)>();
        var orchards = Map.OfKind(BuildingKind.Orchard).Select(b => b.Id).ToArray();
        var huts = Map.OfKind(BuildingKind.ForagerHut).Select(b => b.Id).ToArray();
        bool goodsJobs = cfg.Goods;
        var stables = cfg.Horses && cfg.Goods ? Map.OfKind(BuildingKind.Stable).Where(b => b.Placed).Select(b => b.Id).ToArray() : [];
        var pastures = cfg.Livestock ? Map.OfKind(BuildingKind.Pasture).Select(b => b.Id).ToArray() : [];
        var butcherShops = cfg.Livestock ? Map.OfKind(BuildingKind.Butcher).Select(b => b.Id).ToArray() : [];
        if (cfg.BigTown) AddBigJobs(jobs, cfg.People, goodsJobs, orchards.Length > 0, cfg.Gatherers && huts.Length > 0, pastures.Length * 2, butcherShops.Length * 2, stables.Length * 2);
        else if (goodsJobs)   // stage 15.4: the goods split
        {
            for (int k = 0; k < 6; k++) jobs.Add((Job.Baker, Bakery));
            for (int k = 0; k < 30; k++) jobs.Add((Job.Farmer, farms[k % farms.Length]));
            if (orchards.Length > 0) for (int k = 0; k < 4; k++) jobs.Add((Job.Orchardist, orchards[k % orchards.Length]));
            if (cfg.Gatherers && huts.Length > 0) for (int k = 0; k < 8; k++) jobs.Add((Job.Gatherer, huts[k % huts.Length]));
            for (int k = 0; k < 4; k++) jobs.Add((Job.Vendor, Market));
            for (int k = 0; k < 14; k++) jobs.Add((Job.Smith, shops[k % shops.Length]));
            for (int k = 0; k < 4; k++) jobs.Add((Job.Barkeep, Taverns[k % Taverns.Length]));
            LivestockJobs(jobs, pastures, butcherShops);
            CarterJobs(jobs, stables);   // 17.4
        }
        else
        {
        for (int k = 0; k < 6; k++) jobs.Add((Job.Baker, Bakery));
        for (int k = 0; k < 20; k++) jobs.Add((Job.Farmer, farms[k % farms.Length]));
        for (int k = 0; k < 4; k++) jobs.Add((Job.Vendor, Market));
        for (int k = 0; k < 30; k++) jobs.Add((Job.Smith, shops[k % shops.Length]));
        for (int k = 0; k < 4; k++) jobs.Add((Job.Barkeep, Taverns[k % Taverns.Length]));
        LivestockJobs(jobs, pastures, butcherShops);
        }
        CraftJobs(jobs, !cfg.BigTown);   // 18.7: craft jobs from the Smith share (Sim/Crafts.Place.cs)
        while (jobs.Count < cfg.People) jobs.Add((Job.None, -1));
        var order = jobs.OrderBy(_ => rng.Next()).ToArray(); // jobs are independent of brain size

        int[]? bigWork = cfg.BigTown ? AssignBigWorkplaces(order, houses) : null;
        if (cfg.BigTown) SetBigShopCaps(houses);
        var personalityRng = new Random(cfg.Seed * 104729 + 17); // own stream: traits independent of brain and job
        string[] first = ["Ada", "Bo", "Cyra", "Dag", "Ela", "Finn", "Gaja", "Hux", "Iga", "Jur", "Kai", "Lena", "Mir", "Nel", "Oto", "Pia", "Rex", "Sola", "Tam", "Ula"];
        for (int i = 0; i < cfg.People; i++)
        {
            double f = cfg.People == 1 ? 0 : (double)i / (cfg.People - 1);
            int slots = (int)Math.Round(cfg.MinSlots * Math.Pow((double)cfg.MaxSlots / cfg.MinSlots, f));
            var mem = MakeMemory(i, slots);
            var (job, work) = order[i];
            if (bigWork != null) work = bigWork[i];
            int home = houses[i % houses.Length];
            var traits = Personality.Draw(personalityRng);
            if (!cfg.Personalities) traits = new Personality(0.5f, 0.5f, 0.5f, 0.5f, 0.5f);
            var npc = new Npc(i, $"{first[i % first.Length]} {i}", home, work, job, mem, cfg.Seed * 7919 + i, traits, Map.Buildings.Count)
            {
                Hunger = rng.NextDouble() * 40, Social = rng.NextDouble() * 50, Money = 10, Pantry = 2,
            };
            var h = Map.Buildings[home];
            npc.X = npc.PrevX = h.DoorX; npc.Y = npc.PrevY = h.DoorY;
            npc.Inside = home; _inside[home].Add(i);
            mem.Store(new Memo { Kind = MemoKind.Place, Subject = home, Value = 1, Source = -1, Pinned = true }, 0);
            if (work >= 0) mem.Store(new Memo { Kind = MemoKind.Place, Subject = work, Value = 1, Source = -1, Pinned = true }, 0);
            npc.Patience = NextPatience();
            People.Add(npc);
            npc.Health = 100;
        }
        InitAttention();
        if (cfg.Wildlife) SpawnWildlife();
        InitFamily();                             // stage 7.1: sexes from their own stream (Sim/Hooks.cs)
        if (cfg.NewJobs) InitJobs();              // stage 8.3
        InitProperty();
        if (cfg.Goods) GoodsInit();               // stage 15.0 (Sim/Goods.cs)
        if (cfg.ClosedMoney || cfg.Barter) MoneyInit();   // stage 16 (Sim/Hooks.cs)
        if (cfg.Exchange) ExchangeInit();
        if (cfg.LivingForest) ForestInit();      // stage 17
        if (cfg.Livestock) LivestockInit();
        if (cfg.Horses) HorsesInit();
        if (cfg.Crafts) CraftsInit();            // stage 18 (Sim/Crafts.cs)
    }

    /// 17.3: 2 herders per pasture and 2 butchers per butcher shop, taken from the Smith share (same count of jobs).
    static void LivestockJobs(List<(Job, int)> jobs, int[] pastures, int[] butcherShops)
    {
        void Take(Job j, int place) { int i = jobs.FindLastIndex(x => x.Item1 == Job.Smith); if (i >= 0) jobs[i] = (j, place); }
        foreach (int p in pastures) { Take(Job.Herder, p); Take(Job.Herder, p); }
        foreach (int b in butcherShops) { Take(Job.Butcher, b); Take(Job.Butcher, b); }
    }

    /// The memory of NPC `id` with `slots` trace slots, set up as every NPC of the town is (shared by the ctor and AddPerson).
    Memory MakeMemory(int id, int slots)
    {
        int molecules = Math.Max(1, (int)Math.Round(Math.Sqrt(slots)));
        return new Memory(slots, molecules, Cfg.Mode, Map.Buildings.Count, Cap)
        {
            GainInRecall = Cfg.GainInRecall,
            EncodingAttention = Cfg.EncodingAttention, UseConfidence = Cfg.UseConfidence,
            SourceMemory = Cfg.SourceMemory, SleepConsolidation = Cfg.SleepConsolidation,
            ReplayBoost = Cfg.SleepReplayBoost, ReplayByGain = Cfg.SleepReplayByGain, Summarise = Cfg.SleepSummarise,
            EncodeRng = new Random(Cfg.Seed * 15485863 + id * 7 + 1), // own stream: does not move the NPC's draws
            Weekdays = Cfg.Calendar, Generalising = Cfg.Generalise,   // stage 10 (10.1, 10.4)
        };
    }

    public IReadOnlyList<int> Occupants(int building) => _inside[building];

    // ---------------------------------------------------------------- bridges

    readonly List<int[]> _bridges;
    readonly List<bool> _bridgeClosed = new();
    public int BridgeCount => _bridges.Count;
    public ReadOnlySpan<int> BridgeTiles(int i) => _bridges[i];
    public bool IsBridgeClosed(int i) => _bridgeClosed[i];

    /// Close or reopen a bridge. Remembered routes over it stay in memory until someone walks into it.
    public void SetBridgeClosed(int i, bool closed)
    {
        if (_bridgeClosed[i] == closed) return;
        _bridgeClosed[i] = closed;
        foreach (int t in _bridges[i]) Map.SetClosed(t % Map.Width, t / Map.Width, closed);
        Paths = new Paths(Map);
    }

    List<int[]> FindBridges()
    {
        var seen = new bool[Map.Width * Map.Height];
        var list = new List<int[]>();
        for (int y = 0; y < Map.Height; y++)
            for (int x = 0; x < Map.Width; x++)
            {
                if (Map[x, y] != Tile.Bridge || seen[y * Map.Width + x]) continue;
                var comp = new List<int>(); var stack = new Stack<int>();
                stack.Push(y * Map.Width + x); seen[y * Map.Width + x] = true;
                while (stack.Count > 0)
                {
                    int u = stack.Pop(); comp.Add(u);
                    int ux = u % Map.Width, uy = u / Map.Width;
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int vx = ux + dx, vy = uy + dy, v = vy * Map.Width + vx;
                        if (Map[vx, vy] == Tile.Bridge && !seen[v]) { seen[v] = true; stack.Push(v); }
                    }
                }
                list.Add(comp.ToArray());
                _bridgeClosed.Add(false);
            }
        return list;
    }
    public string BName(int b) => b < 0 ? "-" : Map.Buildings[b].Name;
    public bool IsFoodShop(int b) => Array.IndexOf(FoodShops, b) >= 0;
    /// Stock cap of a food shop (Bakery, Market); 0 for anything else.
    public double ShopMax(int b) => (uint)b >= (uint)Map.Buildings.Count ? 0 : _shopCap != null ? _shopCap[b] : Map.Buildings[b].Kind == BuildingKind.Bakery ? Cfg.BakeryMax : Map.Buildings[b].Kind == BuildingKind.Market ? Cfg.MarketMax : Map.Buildings[b].Kind == BuildingKind.Butcher ? Cfg.MarketMax / 2 : 0;

    (int start, int end) Shift(Job j) => j switch
    {
        Job.Baker => (5, 13), Job.Farmer or Job.Orchardist => (6, 14), Job.Gatherer => (7, 15), Job.Barkeep => (16, 23), Job.None => (0, 0), _ => (8, 16),
    };

    public bool AtWorkHours(Npc n)
    {
        var (s, e) = Shift(n.Job);
        int h = TownClock.Hour(Tick);
        bool at = n.Job != Job.None && h >= s && h < e;
        if (at && (Cfg.RestDays || Cfg.Festivals)) OffWork(n, h, ref at);   // stage 19: Sunday, festival afternoons
        return at;
    }

    public void Step()
    {
        Tick++;
        if (Cfg.Seasons) WeatherStep();
        if (Tick % TownClock.TicksPerDay == 0)
        {
            if (Cfg.Board) UpdateLeader();
            if (Cfg.LifeCycle) LifeDay();
            if (Cfg.Families) FamilyDay();       // stages 7-8 hooks (Sim/Hooks.cs)
            if (Cfg.Births) BirthsDay();
            if (Cfg.Bank || Cfg.Loans) BankDay();   // loans and defaults work with Loans alone (review of 8.1)
            if (Cfg.Rent || Cfg.Taxes) TreasuryDay();
            if (Cfg.Construction) ConstructionDay();
            if (Cfg.Growth) { bool placed = false; GrowthDay(ref placed); if (placed) Paths = new Paths(Map); }   // stage 8b
            if (Cfg.Police || Cfg.Court) JusticeDay();   // stage 9
            if (Cfg.Calendar || Cfg.MarketDay) CalendarDay();   // stage 10
            if (Cfg.ParishBook) RecordsDay();
            if (Cfg.Church) ChurchDay();
            if (Cfg.Contagion || Cfg.Doctor || Cfg.Remedies) HealthDay();   // stage 11
            if (Cfg.Strangers || Cfg.Bandits) OutsidersDay();
            if (Cfg.Fires || Cfg.Floods) DisasterDay();
            if (Cfg.Vigilantes) VigilanteDay();
            if (Cfg.Goods) GoodsDay();           // stage 15 (Sim/Hooks.cs)
            if (Cfg.Goods && Cfg.Spoilage) SpoilageDay();
            if (Cfg.Gatherers) GatherersDay();
            if (Cfg.ClosedMoney || Cfg.Barter) MoneyDay();   // stage 16
            if (Cfg.MarketPrices) PriceDay();
            if (Cfg.LabourMarket) LabourDay();
            if (Cfg.Exchange) ExchangeDay();
            if (Cfg.LivingAnimals) WildDay();       // stage 17
            if (Cfg.Livestock) LivestockDay();
            if (Cfg.Horses) HorsesDay();
            if (Cfg.Wear) WearDay();                // stage 18
            if (Cfg.Crafts || Cfg.Mining) CraftsDay();
            if (Cfg.Festivals) FestivalDay();       // stage 19
        }
        if (Tick % TownClock.TicksPerDay == 0)
            foreach (var n in People)
            {
                if (!n.Alive) continue;
                bool due = true;
                if (Cfg.Gatherers) PensionDue(n, ref due);   // stage 15.4: only the old and the sick
                if (n.Job == Job.None && due)
                {
                    if (Cfg.ClosedMoney) PayPension(n);   // stage 16.1: from the treasury
                    else n.Money += Cfg.Pension;
                }
            }
        foreach (var n in People)
        {
            if (!n.Alive) continue;
            Update(n);
        }
        if (Cfg.MarketDay) MarketTick();         // stage 10.1: the merchant comes and goes, tops up the Market
        if (Cfg.Wildlife) StepWildlife();
        if (Cfg.Fires || Cfg.Floods) DisasterStep();   // stage 11.5: once per tick for the whole town
        if (Cfg.Livestock) LivestockStep();      // stage 17.3: herds graze, wolves at the pastures
        if (Cfg.Festivals) FestivalStep();       // stage 19.1: the plaza during a festival
        if (Cfg.Goods) GoodsStep();              // stage 15.0: shop stock and goods agree
        // Overnight the grass recovers or gives way to trails; the way-finding fields follow.
        if (Tick % TownClock.TicksPerDay == 4 * 60)
        {
            bool changed = Cfg.Trails && Map.UpdateTrails();
            if (Cfg.RoadBuilding || Cfg.RoadDecay) RoadsNight(ref changed);   // stage 8b: paving and decay
            if (Cfg.LivingForest) ForestNight(ref changed);                    // stage 17.1: trees grow, spread, stumps
            if (changed) Paths = new Paths(Map);
        }
    }

    void Update(Npc n)
    {
        n.PrevX = n.X; n.PrevY = n.Y;
        bool asleep = n.Activity == Activity.Sleeping;
        n.Hunger = Math.Min(100, n.Hunger + Cfg.HungerPerTick * (asleep ? 0.5 : 1) * (Cfg.Seasons ? HungerFactor() : 1) * (Cfg.BrainCost ? BrainCostFactor(n) : 1) * (Cfg.Wear ? ColdFactor(n) : 1));   // 18.1: the cold
        if (!IsTavern(n.Inside)) n.Social = Math.Min(100, n.Social + Cfg.SocialPerTick * (0.5 + n.P.E));
        n.Emo.Tick(Tick, n.Hunger, asleep);
        if (Cfg.EncodingAttention) n.Mem.AttentionBudget = AttentionOf(n);
        if (Cfg.Alcohol) AlcoholStep(n);         // stage 11.2 (after the budget is set, so drink can lower it)
        if (Cfg.SleepConsolidation) SleepStep(n);
        if (Cfg.UseDrives) DriveStep(n);
        if (Cfg.Illness) BodyStep(n);
        if (Cfg.Relations) HouseholdStep(n);
        if (Cfg.TalkAnywhere && !asleep) StreetTalk(n);
        if (Cfg.Requests && !asleep) RequestStep(n);
        if (Cfg.Families) FamilyStep(n);         // stage 7 hooks (Sim/Hooks.cs)
        if (Cfg.Births) ChildStep(n);
        if (Cfg.Mourning) MourningStep(n);
        if (Cfg.Theft) CrimeStep(n);             // stage 9 hooks (Sim/Hooks.cs)
        if (Cfg.Fights) AngerStep(n);
        if (Cfg.Nightmares) NightmareStep(n);    // stage 11.3
        if (Cfg.Generalise) GeneraliseStep(n);   // stage 10.4
        if (Cfg.Contagion) ContagionStep(n);     // stage 11.1
        if (Cfg.Strangers || Cfg.Bandits) OutsiderStep(n);   // stage 11.4
        if (!asleep)
        {
            n.Stats.AwakeTicks++; n.Stats.ValenceSum += n.Emo.V;
            if (n.Emo.V < -0.25) n.Stats.NegativeTicks++; else if (n.Emo.V > 0.25) n.Stats.PositiveTicks++;
        }
        LogMood(n);
        if (n.Hunger >= Cfg.HungryAt) n.Stats.HungryTicks++;
        if (n.Hunger >= Cfg.StarvingAt) n.Stats.StarvingTicks++;

        n.Health = Math.Min(100, n.Health + (n.Inside == n.Home ? 0.06 : 0.015));
        if (n.Goal == Goal.Hunt)
        {
            if (n.Inside >= 0) { _inside[n.Inside].Remove(n.Id); var hb = Map.Buildings[n.Inside]; n.X = hb.DoorX; n.Y = hb.DoorY; n.Inside = -1; }
            Hunt(n);
            if (n.Goal != Goal.Hunt) return;
            if (Cfg.Wildlife) Watch(n);
            return;
        }
        if (Tick >= n.NextPlan || n.Goal == Goal.None) Plan(n);

        if (n.Inside >= 0)
        {
            if (n.GoalBuilding == n.Inside) { Inside(n); return; }
            Leave(n);
        }
        Walk(n);
        if (Cfg.Wildlife && n.Inside < 0) Watch(n);
    }
}
