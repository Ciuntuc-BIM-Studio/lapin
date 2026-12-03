using Lapin.Architecture;
using Lapin.Furniture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// Elements a file marks as components (Lapin's set <c>Lapin_Component</c>, decision 1015: Revit's family instances as the Revit import
/// writes them) come in as Lapin's furniture of a model of their body, as Archicad's objects do (decision 975): one model per shape,
/// the instances sharing it, each placed and turned as the file has it, measured by the gate; unmarked ones stay as they were.
/// </summary>
public partial class IfcRecognitionTests
{
    [Fact]
    public void Elements_marked_as_components_come_in_as_furniture_of_one_model_per_shape()
    {
        var x = new Foreign();
        var f = x.F;
        // An L-shaped body (600 × 400 with a 200 × 200 notch, 750 high), placed three times: twice turned, once 90°; and once unmarked.
        var ring = Plan([(0, 0), (600, 0), (600, 200), (400, 200), (400, 400), (0, 400)], 0);
        string Marked(string key, double px, double py, double angle, bool mark = true)
        {
            var body = TriangulatedPrism(x, ring, (0, 0, 750));
            var e = x.Element("IFCSANITARYTERMINAL", key, "Basin:Std:" + key, x.Place(px, py, 0, angle), x.Shape(body, "Tessellation"), Null, E("SINK"));
            if (mark)
            {
                var src = f.Add("IFCPROPERTYSINGLEVALUE", S("Source"), Null, Step.Typed("IFCLABEL", S("Basin:Std")), Null);
                f.Add("IFCRELDEFINESBYPROPERTIES", x.G("rel-" + key), Null, Null, Null, L([e]), f.Add("IFCPROPERTYSET", x.G("ps-" + key), Null, S(IfcImport.ComponentSet), Null, L([src])));
            }
            return e;
        }
        Marked("a", 1000, 1000, 0);
        Marked("b", 3000, 1000, 0);
        Marked("c", 5000, 1000, 90);
        Marked("plain", 7000, 1000, 0, mark: false);
        var fx = new Fixture(new ArchitectureModule(), new FurnitureModule());
        var r = IfcImport.Run(fx.Session, x.Write(Path.Combine(_dir, "components.ifc")), null, out _);
        var pieces = fx.Model.OfClass(FurnitureModule.Class).ToList();
        Assert.Equal(3, pieces.Count);
        Assert.All(pieces, p => Assert.False(StoredBodies.Has(p)));
        Assert.All(pieces, p => Assert.Equal("IfcSanitaryTerminal", p.Str("exportAs")));
        // One model, one type: the same shape, wherever it stands and however it turns.
        Assert.Single(fx.Model.OfClass(FurnitureModule.TypeClass));
        Assert.Contains(x.Gid("a"), pieces.Select(p => p.Id));
        // Each measured by the gate against the file's body, and passing.
        foreach (var id in new[] { "a", "b", "c" })
        {
            var check = r.Fidelity!.Checks.Single(c => c.Id == x.Gid(id));
            Assert.True(check.Pass, check.Reason);
        }
        // The unmarked one stays the reference it was.
        Assert.True(StoredBodies.Has(fx.Model.Get(x.Gid("plain"))!));
    }
}
