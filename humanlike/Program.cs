using HumanLike;

Console.OutputEncoding = System.Text.Encoding.UTF8;
string mode = args.Length > 0 ? args[0] : "all";

switch (mode)
{
    case "chem":
        ChemistryDemo.EquilibriumIsSoftmax();
        ChemistryDemo.Kinetics();
        ChemistryDemo.Noise();
        break;
    case "gpt":
        ChemistryDemo.ChemicalTransformer();
        break;
    case "relax":
        Console.WriteLine("--- F. A network that learns by relaxing (equilibrium propagation, XOR) ---\n");
        EqPropDemo.Run();
        EqPropDemo.Check();
        break;
    case "budget":
        Budget.Print(null, null, true);
        break;
    case "check":
        return Checks.Run() ? 0 : 1;
    case "all":
        Console.WriteLine("HUMANLIKE BRAIN PROTOTYPE: attention by chemistry, learning by relaxation\n");
        ChemistryDemo.EquilibriumIsSoftmax();
        ChemistryDemo.Kinetics();
        ChemistryDemo.Noise();
        int minN = ChemistryDemo.ChemicalTransformer();
        Console.WriteLine("--- F. A network that learns by relaxing (equilibrium propagation, XOR) ---\n");
        var eq = EqPropDemo.Run();
        EqPropDemo.Check();
        Console.WriteLine();
        Budget.Print(minN > 0 ? minN : null, eq, true);
        break;
    default:
        Console.WriteLine("usage: dotnet run -c Release -- [all | chem | gpt | relax | budget | check]");
        return 2;
}
return 0;
