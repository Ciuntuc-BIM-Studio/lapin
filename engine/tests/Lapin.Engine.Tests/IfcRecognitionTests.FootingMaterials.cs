using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// The stated need (issue #120's reference house, whose footings are IfcMaterialLayerSetUsage): a footing whose IFC material is a
/// layer set comes in with that material, so the footing checks of EN 1992-1-1 9.8.2 run on it.
/// </summary>
public partial class IfcRecognitionTests
{
    [Fact]
    public void A_footing_whose_material_is_a_layer_set_comes_in_with_it_and_is_checked()
    {
        var x = new Foreign();
        var materials = new[] { "HA-25/B/20/IIa", "HA-30/B/20/IIa", "HM-20/B/20/I" }
            .ToDictionary(n => n, n => x.F.Add("IFCMATERIAL", S(n), Null, S("concrete")));
        // As IfcOpenShell writes it: the layers bottom up (mm), one set and its usage on the footing.
        void Layered(string footing, params (string Material, double Thickness, bool Core)[] layers)
        {
            var list = layers.Select(l => x.F.Add("IFCMATERIALLAYER", materials[l.Material], R(l.Thickness), Null, Null, Null, l.Core ? S("Core") : Null, Null)).ToList();
            var set = x.F.Add("IFCMATERIALLAYERSET", L(list), S("Footing"), Null);
            x.Material(footing, x.F.Add("IFCMATERIALLAYERSETUSAGE", set, E("AXIS3"), E("POSITIVE"), "0.", Null));
        }
        // A 300 × 300 column on the storey at (at, 0), and under it a pad 1500 × 1500 whose top is the column's base.
        string Pad(string key, double at, double height)
        {
            x.Element("IFCCOLUMN", key + "-column", "C " + key, x.Place(at, 0, 0), x.Shape(x.Box(0, 0, 0, 300, 300, 3000)), E("COLUMN"));
            return x.Element("IFCFOOTING", key, "F " + key, x.Place(at, 0, 0), x.Shape(x.Box(0, 0, -height, 1500, 1500, height)), E("PAD_FOOTING"));
        }
        string Strip(string key, double y) =>
            x.Element("IFCFOOTING", key, "S " + key, x.Place(0, y, 0), x.Shape(x.Box(3000, 0, -400, 6000, 600, 400)), E("STRIP_FOOTING"));

        // Pads and strips of one size and two concretes.
        Layered(Pad("pad-25", 0, 500), ("HA-25/B/20/IIa", 500, false));
        Layered(Pad("pad-30", 4000, 500), ("HA-30/B/20/IIa", 500, false));
        Layered(Strip("strip-25", 5000), ("HA-25/B/20/IIa", 400, false));
        Layered(Strip("strip-30", 8000), ("HA-30/B/20/IIa", 400, false));
        // Blinding under the reinforced concrete: the thickest layer is the footing's. A mass fill thicker than the footing: the core is.
        Layered(Pad("blinded", 8000, 600), ("HM-20/B/20/I", 100, false), ("HA-25/B/20/IIa", 500, false));
        Layered(Pad("filled", 12000, 1000), ("HM-20/B/20/I", 600, false), ("HA-30/B/20/IIa", 400, true));
        // A round footing deeper than it is wide comes in as a pile.
        var pier = x.Element("IFCFOOTING", "pier", "Pier", x.Place(16000, 0, 0), x.Shape(Cylinder(x, 0, 0, -3000, 600, 3000)), E("PAD_FOOTING"));
        Layered(pier, ("HA-30/B/20/IIa", 3000, false));

        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new AnalysisModule());
        IfcImport.Run(f.Session, x.Write(Path.Combine(_dir, "footing-materials.ifc")), null, out _);
        var m = f.Session.Model;

        string? Concrete(string key) =>
            m.Get(m.RelatingOf(x.Gid(key), IfcClass.RelDefinesByType)!.Str("concrete")!)?.Name;
        Assert.Equal("HA-25/B/20/IIa", Concrete("pad-25"));
        Assert.Equal("HA-30/B/20/IIa", Concrete("pad-30"));
        Assert.Equal("HA-25/B/20/IIa", Concrete("strip-25"));
        Assert.Equal("HA-30/B/20/IIa", Concrete("strip-30"));
        Assert.Equal("HA-25/B/20/IIa", Concrete("blinded"));
        Assert.Equal("HA-30/B/20/IIa", Concrete("filled"));
        Assert.Equal("HA-30/B/20/IIa", m.Get(Piles.Spec(m, m.Get(x.Gid("pier"))!).Material!)?.Name);

        f.Run("analysis.defaultCases", []);
        f.Run("analysis.addMissingCases", []);
        var checks = f.Session.Query("analysis.checks", [])!;
        output.WriteLine(checks["notes"]!.ToJsonString());
        var checkedIds = checks["footings"]!.AsArray().Select(c => (string)c!["sourceId"]!).ToHashSet();
        Assert.Superset(new HashSet<string> { x.Gid("pad-25"), x.Gid("pad-30"), x.Gid("blinded"), x.Gid("filled") }, checkedIds);
    }
}
