namespace Town.Sim;

/// <summary>
/// A digest of the whole simulation state after N days, for checking that a change which should not
/// change behaviour (a refactor, a switch turned off) really does not. FNV-1a over the exact bits.
/// </summary>
public static class StateHash
{
    /// Sets TownConfig fields from "Name=value" arguments (bool, int, double), e.g. "EncodingAttention=true".
    /// Returns the arguments it did not recognise.
    public static List<string> ApplySettings(TownConfig cfg, IEnumerable<string> args)
    {
        var rest = new List<string>();
        var list = args.ToList();
        // Stage 14.0: Preset=Name first, whatever its place; the other Name=value then override it. The full town's
        // room for people follows People unless PeopleCap is given.
        bool preset = false;
        foreach (var a in list)
            if (a.StartsWith("Preset=", StringComparison.OrdinalIgnoreCase))
            {
                if (!Presets.Apply(cfg, a[7..])) throw new ArgumentException($"no preset {a[7..]}");
                preset = true;
            }
        foreach (var a in list)
        {
            if (a.StartsWith("Preset=", StringComparison.OrdinalIgnoreCase)) continue;
            int eq = a.IndexOf('=');
            var f = eq > 0 ? typeof(TownConfig).GetField(a[..eq]) : null;
            if (f is null) { rest.Add(a); continue; }
            string v = a[(eq + 1)..];
            object val = f.FieldType == typeof(bool) ? bool.Parse(v) : f.FieldType == typeof(int) ? int.Parse(v)
                : f.FieldType == typeof(double) ? double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)
                : f.FieldType.IsEnum ? Enum.Parse(f.FieldType, v) : throw new ArgumentException($"cannot set {f.Name}");
            f.SetValue(cfg, val);
        }
        if (preset && cfg.PeopleCap > 0 && !list.Any(x => x.StartsWith("PeopleCap=", StringComparison.OrdinalIgnoreCase)))
            cfg.PeopleCap = Presets.CapFor(cfg.People);
        return rest;
    }

    public static string Run(int days, int seed, Action<TownConfig>? tweak = null)
    {
        var cfg = new TownConfig { Seed = seed, Mode = BrainMode.Chemical };
        tweak?.Invoke(cfg);
        var sim = new TownSim(cfg);
        for (int t = 0; t < days * TownClock.TicksPerDay; t++) sim.Step();
        return $"seed {seed}, {days} days: {Of(sim):x16}";
    }

    public static ulong Of(TownSim sim)
    {
        ulong h = 14695981039346656037UL;
        void U(ulong v) { for (int i = 0; i < 8; i++) { h ^= (v >> (8 * i)) & 0xff; h *= 1099511628211UL; } }
        void I(long v) => U((ulong)v);
        void D(double v) => U((ulong)BitConverter.DoubleToInt64Bits(v));
        I(sim.Tick);
        for (int b = 0; b < sim.Stock.Length; b++) if (sim.Map.Buildings[b].Placed) D(sim.Stock[b]);   // unplaced reserved lots (8b) left out
        foreach (var n in sim.People)
        {
            I(n.X); I(n.Y); I(n.Inside); D(n.Hunger); D(n.Social); D(n.Money); I(n.Pantry); D(n.Health);
            I((int)n.Goal); I(n.GoalBuilding); D(n.Emo.V); D(n.Emo.Arousal);
            I(n.Mem.Count); I(n.Mem.Forgets);
            for (int i = 0; i < n.Mem.Count; i++)
            {
                var m = n.Mem.Items[i];
                I((int)m.Kind); I(m.Subject); I(m.ObservedAt); D(m.Strength); D(m.Value); I(m.Source);
            }
        }
        foreach (var a in sim.Animals) { I(a.X); I(a.Y); D(a.Health); I((int)a.State); I(a.Target); }
        if (sim.Cfg.ClosedMoney || sim.Cfg.Barter)   // stage 16: tills, treasury, the bank's vault, wages owed
        {
            foreach (double v in sim.Till) D(v);
            D(sim.Treasury); D(sim.Vault);
            foreach (var n in sim.People) D(n.WageOwed);
        }
        if (sim.Cfg.MarketPrices) sim.HashPrices(D, I);   // stage 16.2
        if (sim.Cfg.LivingAnimals) sim.HashWild(D, I);    // stage 17.2
        if (sim.Cfg.Livestock) sim.HashLivestock(D, I);   // stage 17.3
        if (sim.Cfg.LabourMarket) sim.HashLabour(D, I);   // stage 16.4
        if (sim.Cfg.Wear) sim.HashWear(D, I);             // stage 18.1
        if (sim.Cfg.Crafts) sim.HashCrafts(D, I);         // stage 18.3-18.7
        if (sim.Cfg.Barter) sim.HashBarter(D, I);         // stage 16.6
        if (sim.Cfg.Horses) sim.HashHorses(D, I);         // stage 17.4
        if (sim.Cfg.Exchange) sim.HashExchange(D, I);     // stage 16.5
        if (sim.Cfg.Festivals) sim.HashFestivals(I);      // stage 19.1
        if (sim.Cfg.LivingForest && sim.Biomass is not null) foreach (float v in sim.Biomass) U(BitConverter.SingleToUInt32Bits(v));   // stage 17.1
        if (sim.Cfg.Goods && sim.Inv is not null)   // stage 15: goods in buildings and loads being carried
        {
            foreach (double v in sim.Inv) D(v);
            foreach (var n in sim.People) { I((int)n.CarryGood); D(n.CarryAmount); I(n.CarryTo); }
        }
        I(sim.Map.Width * 31 + sim.Hunts.Count);
        return h;
    }
}
