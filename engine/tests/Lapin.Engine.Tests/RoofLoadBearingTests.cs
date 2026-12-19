using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// IFC 4 ADD2 TC1's Pset_RoofCommon LoadBearing (IfcBoolean; its PSD-XML gives no DataType, the type every other Pset_…Common gives
/// it), which Lapin's list lacked (decision 3915's open point). Accepted in the set on a roof and a roof type, written as IFCBOOLEAN,
/// read back unchanged; filled by the one rule every class follows (<see cref="StructuralUsage"/>): what the roof or its type says
/// (the Structural tick, a Pset value), the views' rule (a roof bears load) only when the export is asked for derived values, the
/// value the user typed in the set over the tick; a foreign file's roof writes its own value.
/// </summary>
public sealed class RoofLoadBearingTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-roof-loadbearing").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static Fixture F() => new(new ArchitectureModule());

    static JsonArray House10x6 => new(new JsonArray(0, 0), new JsonArray(10, 0), new JsonArray(10, 6), new JsonArray(0, 6));

    static string AddRoof(Fixture f) =>
        (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = House10x6, ["style"] = "ro_saxon" })!["id"]!;

    static byte[] Export(Fixture f, IfcExportOptions? o = null)
    {
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "roof.ifc", o ?? new IfcExportOptions());
        return ms.ToArray();
    }

    /// <summary>The roof's Pset_RoofCommon properties by name (none when the file writes no such set on it).</summary>
    static Dictionary<string, StepEntity> RoofCommon(StepFile file)
    {
        var roof = file.OfType("IFCROOF").Single();
        var set = file.OfType("IFCRELDEFINESBYPROPERTIES")
            .Where(r => (r[4] as List<object?> ?? []).Contains(new StepRef(roof.Id)))
            .Select(r => file.Get(r[5])!)
            .FirstOrDefault(s => s.Type == "IFCPROPERTYSET" && (string?)s[2] == "Pset_RoofCommon");
        return set == null ? [] : ((List<object?>)set[4]!).Select(p => file.Get(p)!).ToDictionary(p => (string)p[0]!, p => p);
    }

    /// <summary>The roof's LoadBearing as the file writes it: "T", "F", or null when it writes none.</summary>
    static string? LoadBearing(byte[] bytes)
    {
        if (!RoofCommon(StepFile.Read(bytes)).TryGetValue("LoadBearing", out var p)) return null;
        var v = Assert.IsType<StepTyped>(p[2]);
        Assert.Equal("IFCBOOLEAN", v.Type);
        return ((StepEnum)v.Value!).Value;
    }

    [Fact]
    public void LoadBearing_is_in_Pset_RoofCommon_as_an_IfcBoolean()
    {
        var set = StandardPsets.All.Single(s => s.Name == "Pset_RoofCommon");
        // IFC 4 ADD2 TC1's list, every one: Reference, Status, AcousticRating, IsExternal, ThermalTransmittance, LoadBearing, FireRating.
        Assert.Equal(new[] { "AcousticRating", "FireRating", "IsExternal", "LoadBearing", "Reference", "Status", "ThermalTransmittance" }, set.Properties.Keys.Order());
        Assert.Equal("bool", set.Properties["LoadBearing"]);
        Assert.Equal("IFCBOOLEAN", StandardPsetTypes.Of("Pset_RoofCommon", "LoadBearing")!.Measure);
        Assert.Equal(("Pset_RoofCommon", "bool"), StandardPsets.Check("IfcRoof", "Pset_RoofCommon", "LoadBearing"));
        Assert.Equal(("Pset_RoofCommon", "bool"), StandardPsets.Check("IfcRoofType", "Pset_RoofCommon", "LoadBearing"));
    }

    [Fact]
    public void A_typed_value_is_written_as_IFCBOOLEAN_and_read_back_unchanged()
    {
        var f = F();
        var roof = AddRoof(f);
        f.Run("element.setParam", new JsonObject { ["ids"] = new JsonArray(roof), ["pset"] = "Pset_RoofCommon", ["name"] = "LoadBearing", ["value"] = false });
        // The resolver reads it: the roof is said not to bear load, by its own Pset value.
        Assert.Equal(new StructuralUsage.Usage(false, false, "ownPset"), StructuralUsage.ForViews(f.Model, f.Model.Get(roof)!));
        var bytes = Export(f);
        Assert.Equal("F", LoadBearing(bytes));

        var g = F();
        IfcImport.Run(g.Session, bytes, "roof.ifc", null, out _);
        var back = g.Model.Get(roof)!;
        var p = Assert.Single(((JsonArray)back.Attrs["params"]!).OfType<JsonObject>(), x => (string?)x["name"] == "LoadBearing");
        Assert.Equal(("Pset_RoofCommon", false), ((string?)p["pset"], (bool)p["value"]!));
        Assert.Equal("F", LoadBearing(Export(g)));
    }

    [Fact]
    public void The_export_fills_it_by_the_rule_every_class_follows_and_never_over_the_users_value()
    {
        var f = F();
        var roof = AddRoof(f);
        // Nothing said: none, as for a wall or a floor.
        Assert.Null(LoadBearing(Export(f)));
        // Derived values asked for: the views' rule, a roof bears load.
        Assert.Equal("T", LoadBearing(Export(f, new IfcExportOptions(DerivedLoadBearing: true))));
        // The Structural tick: written, and back from the file as the tick.
        f.Run("element.setStructural", new JsonObject { ["ids"] = new JsonArray(roof), ["value"] = false });
        var ticked = Export(f, new IfcExportOptions(DerivedLoadBearing: true));
        Assert.Equal("F", LoadBearing(ticked));
        var g = F();
        IfcImport.Run(g.Session, ticked, "roof.ifc", null, out _);
        Assert.False(StructuralUsage.Own(g.Model.Get(roof)!));
        // The value the user typed in the set is written over the tick's.
        f.Run("element.setParam", new JsonObject { ["ids"] = new JsonArray(roof), ["pset"] = "Pset_RoofCommon", ["name"] = "LoadBearing", ["value"] = true });
        Assert.Equal("T", LoadBearing(Export(f)));
        // Said on the roof's type, its roofs say it too.
        var h = F();
        var typed = AddRoof(h);
        var type = (string)h.Run("architecture.createRoofType", new JsonObject { ["name"] = "Green roof", ["roofId"] = typed })!["id"]!;
        h.Run("element.setParam", new JsonObject { ["ids"] = new JsonArray(type), ["pset"] = "Pset_RoofCommon", ["name"] = "LoadBearing", ["value"] = false });
        Assert.Equal(new StructuralUsage.Usage(false, false, "typePset"), StructuralUsage.ForViews(h.Model, h.Model.Get(typed)!));
        Assert.Equal("F", LoadBearing(Export(h, new IfcExportOptions(DerivedLoadBearing: true))));
    }

    [Fact]
    public void A_foreign_files_roof_keeps_its_own_value()
    {
        var x = new Step();
        var origin = x.Add("IFCCARTESIANPOINT", "(0.,0.,0.)");
        var world = x.Add("IFCAXIS2PLACEMENT3D", origin, Null, Null);
        var ctx = x.Add("IFCGEOMETRICREPRESENTATIONCONTEXT", Null, S("Model"), "3", "1.E-05", world, Null);
        var mm = x.Add("IFCSIUNIT", Derived, E("LENGTHUNIT"), E("MILLI"), E("METRE"));
        var project = x.Add("IFCPROJECT", S(Guid("rlb", "project")), Null, S("Foreign"), Null, Null, Null, Null, L([ctx]), x.Add("IFCUNITASSIGNMENT", L([mm])));
        var sitePl = x.Add("IFCLOCALPLACEMENT", Null, world);
        var site = x.Add("IFCSITE", S(Guid("rlb", "site")), Null, S("Site"), Null, Null, sitePl, Null, Null, E("ELEMENT"), Null, Null, Null, Null, Null);
        var bPl = x.Add("IFCLOCALPLACEMENT", sitePl, world);
        var building = x.Add("IFCBUILDING", S(Guid("rlb", "building")), Null, S("Building"), Null, Null, bPl, Null, Null, E("ELEMENT"), Null, Null, Null);
        var sPl = x.Add("IFCLOCALPLACEMENT", bPl, world);
        var storey = x.Add("IFCBUILDINGSTOREY", S(Guid("rlb", "storey")), Null, S("Roof"), Null, Null, sPl, Null, Null, E("ELEMENT"), "3000.");
        x.Add("IFCRELAGGREGATES", S(Guid("rlb", "a1")), Null, Null, Null, project, L([site]));
        x.Add("IFCRELAGGREGATES", S(Guid("rlb", "a2")), Null, Null, Null, site, L([building]));
        x.Add("IFCRELAGGREGATES", S(Guid("rlb", "a3")), Null, Null, Null, building, L([storey]));
        var prof = x.Add("IFCRECTANGLEPROFILEDEF", E("AREA"), Null, x.Add("IFCAXIS2PLACEMENT2D", x.Add("IFCCARTESIANPOINT", "(5000.,3000.)"), x.Add("IFCDIRECTION", "(1.,0.)")), "10000.", "6000.");
        var solid = x.Add("IFCEXTRUDEDAREASOLID", prof, x.Add("IFCAXIS2PLACEMENT3D", origin, Null, Null), x.Add("IFCDIRECTION", "(0.,0.,1.)"), "250.");
        var shape = x.Add("IFCPRODUCTDEFINITIONSHAPE", Null, Null, L([x.Add("IFCSHAPEREPRESENTATION", ctx, S("Body"), S("SweptSolid"), L([solid]))]));
        var roof = x.Add("IFCROOF", S(Guid("rlb", "roof")), Null, S("R"), Null, Null, x.Add("IFCLOCALPLACEMENT", sPl, world), shape, Null, E("FLAT_ROOF"));
        var prop = x.Add("IFCPROPERTYSINGLEVALUE", S("LoadBearing"), Null, "IFCBOOLEAN(.F.)", Null);
        var pset = x.Add("IFCPROPERTYSET", S(Guid("rlb", "pset")), Null, S("Pset_RoofCommon"), Null, L([prop]));
        x.Add("IFCRELDEFINESBYPROPERTIES", S(Guid("rlb", "defp")), Null, Null, Null, L([roof]), pset);
        x.Add("IFCRELCONTAINEDINSPATIALSTRUCTURE", S(Guid("rlb", "contained")), Null, Null, Null, L([roof]), storey);
        var path = Path.Combine(_dir, "foreign.ifc");
        x.Write(path, "foreign.ifc", "ViewDefinition [ReferenceView_V1.2]");

        var f = F();
        IfcImport.Run(f.Session, path, null, out _);
        var r = Assert.Single(f.Model.Entities, e => e.Class == IfcClass.Roof || e.Str("ifcClass") == "IfcRoof");
        // Read, not ticked: the import adds nothing of Lapin's.
        Assert.Null(r.Attrs[StructuralUsage.Key]);
        Assert.Equal((false, "file"), (StructuralUsage.ForViews(f.Model, r).Said, StructuralUsage.ForViews(f.Model, r).Source));
        // Written again, its own false, though the views' rule would say true.
        Assert.Equal("F", LoadBearing(Export(f, new IfcExportOptions(DerivedLoadBearing: true))));
    }
}
