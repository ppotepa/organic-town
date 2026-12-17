namespace Town.Sim;

/// <summary>Stage 18.3 + 18.4 (Cfg.Crafts): the textile and leather recipes. Wool and hides come from herds (17.3) and hunts,
/// or from merchants at the Exchange; cloth goes to the tailor, leather to the shoemaker (Transport.DestinationFor).</summary>
public sealed partial class TownSim
{
    partial void TextileRecipes(List<CraftRecipe> list)
    {
        list.Add(new CraftRecipe(Job.Weaver, [Good.Wool], [2], Good.Cloth, 0.015));         // 2 wool -> 1 cloth
        list.Add(new CraftRecipe(Job.Tailor, [Good.Cloth], [2], Good.Clothes, 0.010));      // 2 cloth -> 1 clothes
        list.Add(new CraftRecipe(Job.Tanner, [Good.Hide], [0.5], Good.Leather, 0.02));      // 1 hide -> 2 leather
        list.Add(new CraftRecipe(Job.Shoemaker, [Good.Leather], [1], Good.Shoes, 0.01));    // 1 leather -> 1 shoes
    }
}
