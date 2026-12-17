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

    // ---- stage 15: goods from work (town/PLAN-14-20.md). Inventories and their API live in Sim/Goods.cs (lead, 15.0).
    /// 15.1 (Sim/Recipes.cs): one tick of work at the workplace, instead of the old baker and farmer lines in Inside;
    /// takes a recipe's inputs from the building's inventory and adds its output (Cfg.Goods).
    partial void GoodsWork(Npc n, double workFactor);
    /// 15.1/15.3: at the end of the constructor, after GoodsInit made the inventories: first stocks of the granaries,
    /// farms' crops (CropOf), anything a recipe needs at the start (Cfg.Goods).
    partial void RecipesInit();
    /// 15.2 (Sim/Transport.cs): the decision to carry a load (end of a shift) or fetch one (start of a shift), called
    /// early in Plan; arriving at the target with Goal.Deliver or Goal.Fetch (Cfg.Goods).
    partial void GoodsCues(Npc n, int hour, bool night, ref bool handled);
    partial void GoodsArrive(Npc n, int b, ref bool handled);
    /// 15.2: once a day at midnight (Cfg.Goods); e.g. loads left hanging, counters of the day.
    partial void TransportDay();
    /// 15.4 (Sim/Gatherers.cs): once a day, jobless adults become gatherers; whether a jobless NPC gets the pension (Cfg.Gatherers).
    partial void GatherersDay();
    partial void PensionDue(Npc n, ref bool due);
    /// 15.5 (Sim/Spoilage.cs): once a day at midnight, goods spoil (Cfg.Goods and Cfg.Spoilage). The winter reserve is
    /// read through GranaryReserve (Sim/Goods.cs), which this packet fills in.
    partial void SpoilageDay();
    partial void ReserveOf(int granary, ref double reserve);

    // ---- stage 16: money and markets (town/PLAN-14-20.md). Tills and money totals live in Sim/Money.cs (lead, 16.0).
    /// 16.1 (Sim/Money.Flow.cs): the start (people's money, tills, treasury); an hour's wage from the workplace's till
    /// (Inside, every working tick, instead of creating money); a sale's money into the shop's till (Shop); the pension
    /// from the treasury; a delivery paid by the receiving building to the supplying one; owners' profits and the
    /// treasury once a day. (Cfg.ClosedMoney; PayWage and MoneyDay also with Cfg.Barter.)
    partial void MoneyInit();
    partial void PayWage(Npc n, double workFactor);
    partial void PaySale(Npc n, int b, int units, double price);
    partial void PayPension(Npc n);
    partial void PayDelivery(Npc carrier, int from, int to, Good g, double amount);
    partial void MoneyDay();
    /// 16.2 (Sim/Prices.cs): a shop's price now (Shop, may replace price); the day's demand and sales; prices and
    /// wages once a day at midnight. (Cfg.MarketPrices)
    partial void ShopPrice(Npc n, int b, ref double price);
    partial void ShopDemand(int b, int wanted, int sold);
    partial void PriceDay();
    /// 16.3 (Sim/Memory.Price.cs): a price seen in a shop; a term in the choice of a shop. (Cfg.PriceMemory)
    partial void SeePrice(Npc n, int b, double price);
    partial void PriceTerm(Npc n, int shop, ref double score);
    /// 16.4 (Sim/Labour.cs): hiring and firing once a day. (Cfg.LabourMarket)
    partial void LabourDay();
    /// 16.5 (Sim/Exchange.cs): the exchange's start and its day (merchants, outside prices, price index). (Cfg.Exchange)
    partial void ExchangeInit();
    partial void ExchangeDay();

    // ---- stage 17: nature and transport (town/PLAN-14-20.md). Biomass lives in Sim/Nature.cs (lead, 17.0).
    /// 17.1 (Sim/Forest.cs): the forest's biomass at the start; at 4:00 growth, spreading and stumps (set changed when a
    /// tile changed, so Paths is rebuilt at night only). (Cfg.LivingForest)
    partial void ForestInit();
    partial void ForestNight(ref bool changed);
    /// 17.2 (Sim/Wild.cs, Sim/Graze.cs): once a day for living wild populations (grass regrowth, births in season, counts).
    /// Per-tick changes go into Wild.cs itself behind Cfg.LivingAnimals.
    partial void WildDay();
    /// 17.3 (Sim/Livestock.cs): herds on pastures as numbers (not Animal objects): the start, every tick (grazing,
    /// wolves at the pastures), once a day (yields, births, slaughter). (Cfg.Livestock)
    partial void LivestockInit();
    partial void LivestockStep();
    partial void LivestockDay();
    /// 17.4 (Sim/Transport.Carts.cs): stables and horses at the start; hay and horses once a day. Riding a cart is a
    /// second step in Walk (TownSim.Walk.cs), behind Cfg.Horses. (Cfg.Horses)
    partial void HorsesInit();
    partial void HorsesDay();
    /// 17.4 (Sim/Transport.Carts.cs): a carter with a cart carries more (Transport.LoadMax). The second step of a rider
    /// on a road is added by 17.4 in Sim/TownSim.Walk.cs itself.
    partial void CartCapacity(Npc n, ref double max);
    // 16.6 (Sim/Barter.cs): a world without coins (Cfg.Barter). Called in Plan after CraftCues and in Inside before the
    // shop; BarterInit and BarterDay are called by 16.6 from MoneyInit and MoneyDay (Sim/Money.Flow.cs).
    partial void BarterCues(Npc n, int hour, bool night, ref bool handled);
    partial void BarterInside(Npc n, int b, ref bool handled);

    // ---- stage 18: crafts (town/PLAN-14-20.md). The recipe engine, CraftOf and craft fetching live in Sim/Crafts.cs (lead, 18.0).
    /// 18.7 (Sim/Crafts.Place.cs): which craft each workshop has (CraftOf); called first in CraftsInit. Craftsmen's jobs
    /// are given in the constructor's job list (TownSim.cs, BigTown.cs) by the same packet.
    partial void AssignCrafts();
    /// 18.3, 18.4 (Sim/Crafts.Textiles.cs): weaver, tailor, tanner, shoemaker recipes. 18.5 (Sim/Crafts.Metal.cs): miner,
    /// smith. 18.6 (Sim/Crafts.Brew.cs): brewer, potter. Each adds its recipes to the list (called in CraftsInit).
    partial void TextileRecipes(List<CraftRecipe> list);
    partial void MetalRecipes(List<CraftRecipe> list);
    partial void BrewPotRecipes(List<CraftRecipe> list);
    /// 18.5: once a day (minting silver, the smith's orders) (Cfg.Crafts or Cfg.Mining).
    partial void MetalDay();
    /// 18.1 (Sim/Wear.cs): clothes, shoes and tools wear out once a day; the decision to go and buy them (Cfg.Wear).
    partial void WearDay();
    /// 18.2 (Sim/Retail.cs): the choice of a shop for a good (sets Goal.BuyGoods and n.BuyGood) and the purchase on
    /// arrival; called from CraftCues (Plan) and from Inside. (Cfg.Crafts)
    partial void CraftCues(Npc n, int hour, bool night, ref bool handled);
    partial void CraftShop(Npc n, int b, ref bool handled);

    // ---- stage 19: festivals and common life (town/PLAN-14-20.md).
    /// 19.0/19.1 (Sim/Festivals.cs): the day's festival (FestivalOn), the plaza every tick, going there, being there;
    /// a day off or a festival afternoon (AtWorkHours asks OffWork). (Cfg.Festivals, Cfg.RestDays)
    partial void FestivalDay();
    partial void FestivalStep();
    partial void FestivalCues(Npc n, int hour, bool night, ref bool handled);
    partial void FestivalInside(Npc n, int b, ref bool handled);
    partial void OffWork(Npc n, int hour, ref bool atWork);
}
