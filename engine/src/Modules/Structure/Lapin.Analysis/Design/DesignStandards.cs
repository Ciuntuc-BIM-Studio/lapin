using System.Text.Json.Nodes;

namespace Lapin.Analysis.Design;

/// <summary>
/// A design standard the checks can take for one material (docs/plan-aci-aisc.md §2): its key (what a project stores), the
/// material it designs, its name and edition as the results show it, what it checks and what it leaves out. The project
/// chooses one for concrete and one for steel, independently (<c>analysisDesign.concreteStandard</c>, <c>steelStandard</c>);
/// a project that names none keeps the Eurocodes, as every project before this.
/// </summary>
public sealed record DesignStandard(string Key, string Material, string Label, string Edition, string Checks, string NotChecked)
{
    public JsonObject ToJson() => new()
    {
        ["key"] = Key, ["material"] = Material, ["label"] = Label, ["edition"] = Edition, ["checks"] = Checks, ["notChecked"] = NotChecked,
    };
}

/// <summary>The standards the checks know, by material, the Eurocode first (the default).</summary>
public static class DesignStandards
{
    public const string ConcreteKey = "concreteStandard", SteelKey = "steelStandard";
    public const string Ec2 = "EC2", Aci318 = "ACI318-25", Ec3 = "EC3", Aisc360 = "AISC360-22";

    public static readonly DesignStandard Ec2Standard = new(Ec2, "concrete", "SR EN 1992-1-1", "EN 1992-1-1:2004 with the project's NDP profile",
        "beams, columns, slabs and walls (docs/plan-fem.md §12.3)", "");
    public static readonly DesignStandard Aci318Standard = new(Aci318, "concrete", "ACI CODE-318-25", "ACI CODE-318-25 (SI)",
        "beams: flexure (22.2, 21.2.2, 9.3.3.1, 9.6.1), shear (22.5, 9.6.3, 9.7.6.2.2), the torsion threshold (22.7.4.1), the minimum depth (Table 9.3.1.1); the bars and stirrups modelled against those required",
        "columns, slabs (flexure, one-way shear, punching), walls, torsion design past the threshold (22.7.6), development and splices, crack control (24.3), deflections by calculation (24.2), seismic detailing (Chapter 18)");
    public static readonly DesignStandard Ec3Standard = new(Ec3, "steel", "SR EN 1993-1-1", "EN 1993-1-1:2005, the recommended γM",
        "members (docs/plan-fem.md §12.2)", "");
    public static readonly DesignStandard Aisc360Standard = new(Aisc360, "steel", "ANSI/AISC 360-22", "ANSI/AISC 360-22, LRFD",
        "doubly symmetric rolled I shapes, rectangular and round HSS: tension (D2), compression (E3, E4 for I shapes), flexure about both axes with lateral-torsional buckling (F2, F3, F6, F7, F8; Cb by F1-1), shear (G2, G4, G5, G6), axial force with flexure (H1.1, H1.2)",
        "other shapes (channels, angles, tees, built-up and slender sections: E7, F4, F5), torsion (H3), Chapter C stability (direct analysis, B1/B2 amplification), net section and block shear, connections (Chapter J), web local yielding and crippling, serviceability, ASD");

    public static readonly DesignStandard[] All = [Ec2Standard, Aci318Standard, Ec3Standard, Aisc360Standard];
    public static readonly string[] Concrete = [Ec2, Aci318];
    public static readonly string[] Steel = [Ec3, Aisc360];

    public static DesignStandard Of(string key) => All.First(s => s.Key == key);

    /// <summary>The project's concrete standard (EC2 when it names none).</summary>
    public static DesignStandard ConcreteOf(JsonObject? project) => Of(DesignSettings.Choice(project, ConcreteKey, Concrete));

    /// <summary>The project's steel standard (EC3 when it names none).</summary>
    public static DesignStandard SteelOf(JsonObject? project) => Of(DesignSettings.Choice(project, SteelKey, Steel));
}
