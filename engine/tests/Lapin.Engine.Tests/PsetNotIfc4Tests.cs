using System.Text.Json.Nodes;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The properties Lapin's standard sets held that IFC 4 ADD2 TC1 does not define (the user's decision of 18.12.2026):
/// Pset_RoofCommon's ProjectedArea and TotalArea (IFC 2x3's) and Pset_ChimneyCommon's AcousticRating. They are refused in those
/// sets, the export never writes them there (a roof's plan area is its Qto_RoofBaseQuantities' ProjectedArea, flat or sloped),
/// and a project saved with a value in one of them opens with it in Lapin_Parameters, under the same name.
/// </summary>
public sealed class PsetNotIfc4Tests
{
    static JsonArray House10x6 => new(new JsonArray(0, 0), new JsonArray(10, 0), new JsonArray(10, 6), new JsonArray(0, 6));

    static string AddRoof(Fixture f, string style) =>
        (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = House10x6, ["style"] = style })!["id"]!;

    static StepFile Export(Fixture f)
    {
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "roof.ifc", new IfcExportOptions());
        return StepFile.Read(ms.ToArray());
    }

    /// <summary>Every property and quantity set defined on the file's one IfcRoof: (set name, its members' names).</summary>
    static List<(string Name, List<string> Members)> SetsOfRoof(StepFile file)
    {
        var roof = file.OfType("IFCROOF").Single();
        return file.OfType("IFCRELDEFINESBYPROPERTIES")
            .Where(r => (r[4] as List<object?> ?? []).Contains(new StepRef(roof.Id)))
            .Select(r => file.Get(r[5])!)
            .Select(s => ((string)s[2]!, ((List<object?>)s[s.Type == "IFCELEMENTQUANTITY" ? 5 : 4]!).Select(x => (string)file.Get(x)![0]!).ToList()))
            .ToList();
    }

    [Fact]
    public void The_properties_IFC4_does_not_define_are_refused_in_their_standard_sets()
    {
        var roofCommon = StandardPsets.All.Single(s => s.Name == "Pset_RoofCommon");
        Assert.DoesNotContain("ProjectedArea", roofCommon.Properties.Keys);
        Assert.DoesNotContain("TotalArea", roofCommon.Properties.Keys);
        Assert.DoesNotContain("AcousticRating", StandardPsets.All.Single(s => s.Name == "Pset_ChimneyCommon").Properties.Keys);
        Assert.Throws<CommandException>(() => StandardPsets.Check("IfcRoof", "Pset_RoofCommon", "ProjectedArea"));
        Assert.Throws<CommandException>(() => StandardPsets.Check("IfcRoofType", "Pset_RoofCommon", "TotalArea"));
        Assert.Throws<CommandException>(() => StandardPsets.Check("IfcChimney", "Pset_ChimneyCommon", "AcousticRating"));
        // What IFC 4 has stays.
        Assert.Equal(("Pset_RoofCommon", "text"), StandardPsets.Check("IfcRoof", "Pset_RoofCommon", "AcousticRating"));
        Assert.Equal(("Pset_ChimneyCommon", "text"), StandardPsets.Check("IfcChimney", "Pset_ChimneyCommon", "FireRating"));

        var f = new Fixture();
        var roof = AddRoof(f, "ro_saxon");
        Assert.Throws<CommandException>(() => f.Run("element.setParam", new JsonObject { ["ids"] = new JsonArray(roof), ["pset"] = "Pset_RoofCommon", ["name"] = "ProjectedArea", ["value"] = 50 }));
        // In the user's own set the name is free.
        f.Run("element.setParam", new JsonObject { ["ids"] = new JsonArray(roof), ["name"] = "ProjectedArea", ["kind"] = "area", ["value"] = 50 });
    }

    [Fact]
    public void The_export_writes_a_roofs_areas_in_its_quantities_never_in_Pset_RoofCommon()
    {
        var f = new Fixture();
        var sloped = AddRoof(f, "ro_saxon");
        f.Run("element.setParam", new JsonObject { ["ids"] = new JsonArray(sloped), ["pset"] = "Pset_RoofCommon", ["name"] = "IsExternal", ["value"] = true });
        var sets = SetsOfRoof(Export(f));
        var common = sets.Single(s => s.Name == "Pset_RoofCommon").Members;
        Assert.Contains("IsExternal", common);
        Assert.DoesNotContain("ProjectedArea", common);
        Assert.DoesNotContain("TotalArea", common);
        Assert.Contains(sets, s => s.Name == "Qto_RoofBaseQuantities" && s.Members.Contains("ProjectedArea") && s.Members.Contains("GrossArea"));
        Assert.DoesNotContain(sets, s => s.Members.Contains("TotalArea"));

        // A flat roof's plan area too, its gross area.
        var g = new Fixture();
        var flat = AddRoof(g, "modern_minimalist");
        var q = Lapin.Architecture.Roofs.Roof.Quantities(g.Model.Get(flat)!, null, g.Model).First(s => s.Name == "Qto_RoofBaseQuantities").Quantities;
        Assert.Equal(q.Single(x => x.Name == "GrossArea").Value, q.Single(x => x.Name == "ProjectedArea").Value, 9);
        Assert.Contains(SetsOfRoof(Export(g)), s => s.Name == "Qto_RoofBaseQuantities" && s.Members.Contains("ProjectedArea"));
    }

    [Fact]
    public void A_project_saved_with_values_in_them_opens_with_the_values_in_Lapin_Parameters()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "ro_saxon");
        // As an older build saved it: the roof's values in Pset_RoofCommon's IFC 2x3 areas, one whose name Lapin_Parameters already has.
        var legacy = new JsonArray(
            new JsonObject { ["name"] = "ProjectedArea", ["kind"] = "area", ["value"] = 57.5, ["pset"] = "Pset_RoofCommon" },
            new JsonObject { ["name"] = "TotalArea", ["kind"] = "area", ["value"] = 63.0, ["pset"] = "Pset_RoofCommon" },
            new JsonObject { ["name"] = "TotalArea", ["kind"] = "text", ["value"] = "mine" },
            new JsonObject { ["name"] = "IsExternal", ["kind"] = "bool", ["value"] = true, ["pset"] = "Pset_RoofCommon" });
        var chimney = new Entity("chimney-1", "IfcChimney", "Chimney", new JsonObject
        {
            ["params"] = new JsonArray(new JsonObject { ["name"] = "AcousticRating", ["kind"] = "text", ["value"] = "Rw 52 dB", ["pset"] = "Pset_ChimneyCommon" }),
        });
        var entities = f.Model.Entities.Select(e => e.Id == roof ? e.With(attrs: With(e, legacy)) : e).Append(chimney).ToList();

        var (up, _) = new PsetNotIfc4Upgrade().Upgrade(entities, [.. f.Model.Relations]);
        var ps = ((JsonArray)up.Single(e => e.Id == roof).Attrs["params"]!).OfType<JsonObject>().ToList();
        Assert.Equal(4, ps.Count);
        Assert.Contains(ps, p => (string?)p["name"] == "ProjectedArea" && p["pset"] == null && (double)p["value"]! == 57.5 && (string?)p["kind"] == "area");
        Assert.Contains(ps, p => (string?)p["name"] == "TotalArea (Pset_RoofCommon)" && p["pset"] == null && (double)p["value"]! == 63.0);
        Assert.Contains(ps, p => (string?)p["name"] == "TotalArea" && p["pset"] == null && (string?)p["value"] == "mine");
        Assert.Contains(ps, p => (string?)p["name"] == "IsExternal" && (string?)p["pset"] == "Pset_RoofCommon");
        var cp = Assert.Single(((JsonArray)up.Single(e => e.Id == chimney.Id).Attrs["params"]!).OfType<JsonObject>());
        Assert.Equal(("AcousticRating", null, "Rw 52 dB"), ((string?)cp["name"], (string?)cp["pset"], (string?)cp["value"]));
        // Run again, nothing changes; a project with nothing to move comes back as it was.
        var (again, _) = new PsetNotIfc4Upgrade().Upgrade(up, []);
        Assert.Same(up, again);

        // Saved and opened: the session's upgrades move them, and the export writes them in Lapin_Parameters only.
        var g = new Fixture();
        g.Session.Load(entities.Where(e => e.Id != chimney.Id), [.. f.Model.Relations], null);
        var sets = SetsOfRoof(Export(g));
        Assert.DoesNotContain("ProjectedArea", sets.Single(s => s.Name == "Pset_RoofCommon").Members);
        Assert.DoesNotContain("TotalArea", sets.Single(s => s.Name == "Pset_RoofCommon").Members);
        var own = sets.Single(s => s.Name == IfcExport.ParamsSetName).Members;
        Assert.Contains("ProjectedArea", own);
        Assert.Contains("TotalArea (Pset_RoofCommon)", own);
    }

    static JsonObject With(Entity e, JsonArray ps)
    {
        var attrs = e.CloneAttrs();
        attrs["params"] = ps.DeepClone();
        return attrs;
    }
}
