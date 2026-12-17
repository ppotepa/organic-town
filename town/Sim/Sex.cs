namespace Town.Sim;

/// <summary>
/// Stage 7.1: every NPC has a sex. Sex is used only for couples and births (stages 7.2 and 7.3); nothing here, and
/// nothing else in the town, behaves differently by sex. With Cfg.Sexes the names fit the sex.
/// </summary>
public sealed partial class TownSim
{
    /// Own stream for sexes (seeded in InitFamily; newcomers draw from it too), so no other draw moves.
    Random? _sexRng;

    static readonly string[] FemaleNames = ["Ada", "Cyra", "Ela", "Gaja", "Iga", "Lena", "Nel", "Pia", "Sola", "Ula", "Vera", "Wren", "Zoi", "Ilse", "Mara", "Ona", "Rita", "Syl", "Tessa", "Yara"];
    static readonly string[] MaleNames = ["Bo", "Dag", "Finn", "Hux", "Jur", "Kai", "Mir", "Oto", "Rex", "Tam", "Abel", "Bran", "Cato", "Dov", "Emil", "Gus", "Idris", "Jonas", "Leo", "Ruan"];

    /// 7.1: at the end of the constructor. Sexes are drawn always (own stream, nothing else reads it); names only with Cfg.Sexes.
    partial void InitFamily()
    {
        _sexRng = new Random(Cfg.Seed * 2750159 + 7);
        foreach (var n in People)   // in id order
            n.Sex = _sexRng.Next(2) == 0 ? Sex.F : Sex.M;
        if (!Cfg.Sexes) return;
        foreach (var n in People)
            n.Name = $"{NameFor(n.Sex, n.Id)} {n.Id}";
    }

    /// The next sex from the sex stream (used for newcomers).
    public Sex DrawSex() => (_sexRng ??= new Random(Cfg.Seed * 2750159 + 7)).Next(2) == 0 ? Sex.F : Sex.M;

    /// The short name for this sex at list position k (k % 20).
    public static string NameFor(Sex s, int k) => (s == Sex.F ? FemaleNames : MaleNames)[k % 20];
}
