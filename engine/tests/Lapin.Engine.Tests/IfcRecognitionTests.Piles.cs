using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// Decisions 1018 and 1019 (docs/spec-ifc.md, Recunoașterea): a foreign IfcPile of one vertical prism comes in as a native pile
/// where the file has it (its kind the file's), a pile cap stays PILE_CAP, and a column whose body is a shaft with a stepped
/// capital and a drop panel stacked on it comes in as a column whose type carries them, each measured by the fidelity gate.
/// </summary>
public partial class IfcRecognitionTests
{
    /// <summary>A circle of <paramref name="d"/> (mm) extruded up from (cx, cy, z0).</summary>
    static string Cylinder(Foreign x, double cx, double cy, double z0, double d, double h)
    {
        var p2 = x.F.Add("IFCCARTESIANPOINT", $"({R(cx)},{R(cy)})");
        var prof = x.F.Add("IFCCIRCLEPROFILEDEF", E("AREA"), Null, x.F.Add("IFCAXIS2PLACEMENT2D", p2, Null), R(d / 2));
        var at = x.F.Add("IFCAXIS2PLACEMENT3D", x.F.Add("IFCCARTESIANPOINT", $"(0.,0.,{R(z0)})"), Null, Null);
        return x.F.Add("IFCEXTRUDEDAREASOLID", prof, at, x.F.Add("IFCDIRECTION", "(0.,0.,1.)"), R(h));
    }

    [Fact]
    public void Foreign_piles_and_a_pile_cap_come_in_native_where_the_file_has_them()
    {
        var x = new Foreign();
        // A pile cap 2.4 × 2.4 × 0.8, its top 0.5 m down; a round driven pile Ø600 12 m long under it, its top 100 mm into the cap;
        // a square bored pile 300 × 300, 8 m long, turned 20°, under nothing.
        x.Element("IFCFOOTING", "cap", "PC1", x.Place(5000, 5000, 0), x.Shape(x.Box(0, 0, -1300, 2400, 2400, 800)), E("PILE_CAP"));
        x.Element("IFCPILE", "pile-round", "P1", x.Place(5000, 5000, 0), x.Shape(Cylinder(x, 0, 0, -13200, 600, 12000)), E("DRIVEN"), Null);
        x.Element("IFCPILE", "pile-square", "P2", x.Place(0, 0, 0), x.Shape(x.Box(0, 0, -9000, 300, 300, 8000, 20)), E("BORED"), E("CAST_IN_PLACE"));
        var path = x.Write(Path.Combine(_dir, "piles.ifc"));
        var f = Full();
        var r = IfcImport.Run(f.Session, path, null, out _);
        output.WriteLine(r.ToJson().ToJsonString());

        var cap = f.Model.Get(Guid("foreign-test", "cap"))!;
        Assert.False(StoredBodies.Has(cap));
        Assert.Equal("PILE_CAP", cap.PredefinedType);

        var round = f.Model.Get(Guid("foreign-test", "pile-round"))!;
        Assert.Equal(IfcClass.Pile, round.Class);
        Assert.False(StoredBodies.Has(round));
        Assert.Equal("DRIVEN", round.PredefinedType);
        var (section, _, length, bell) = Piles.Spec(f.Model, round);
        Assert.Equal(("circle", 0.6, 12.0), (section.Kind, section.Width, length));
        Assert.Null(bell);
        // Where the file has it: it carries no footing of Lapin's (an import reproduces the file).
        Assert.Null(round.Str(Piles.CapKey));
        Assert.Equal(-1.2, Piles.Level(round, f.Model).Top, 6);
        var (min, max) = f.Bounds(round.Id);
        Assert.Equal((-13.2, -1.2), (Math.Round(min.Z, 6), Math.Round(max.Z, 6)));

        var square = f.Model.Get(Guid("foreign-test", "pile-square"))!;
        Assert.False(StoredBodies.Has(square));
        var ss = Piles.Spec(f.Model, square);
        Assert.Equal(("rectangle", 0.3, 0.3, 8.0), (ss.Section.Kind, ss.Section.Width, ss.Section.Depth, ss.Length));
        Assert.Equal(20, square.Num("rotation"), 3);
        Assert.Equal(-1.0, square.Num("topOffset"), 6);
        Assert.Equal(2, r.RecognizedByClass!["IfcPile"]);
    }

    [Fact]
    public void A_foreign_column_with_a_stepped_capital_and_a_drop_panel_comes_in_with_its_head()
    {
        var x = new Foreign();
        // A shaft 400 × 400 from 0 to 2.5 m, turned 15°; a capital 900 × 900 × 300 on it; a drop panel 2000 × 2400 × 200 on top (3 m).
        var f3 = x.F;
        var items = new[] { x.Box(0, 0, 0, 400, 400, 2500, 15), x.Box(0, 0, 2500, 900, 900, 300, 15), x.Box(0, 0, 2800, 2000, 2400, 200, 15) };
        var shape = f3.Add("IFCPRODUCTDEFINITIONSHAPE", Null, Null, L([f3.Add("IFCSHAPEREPRESENTATION", x.Ctx, S("Body"), S("SweptSolid"), L(items))]));
        x.Element("IFCCOLUMN", "headed", "C1", x.Place(3000, 2000, 0), shape, E("COLUMN"));
        var path = x.Write(Path.Combine(_dir, "headed-column.ifc"));
        var f = Full();
        var r = IfcImport.Run(f.Session, path, null, out _);
        output.WriteLine(r.ToJson().ToJsonString());
        var c = f.Model.Get(Guid("foreign-test", "headed"))!;
        // Native under the enforced gate (its volume and box the file's).
        Assert.False(StoredBodies.Has(c));
        Assert.Equal(15, c.Num("rotation"), 3);
        var spec = Columns.Spec(f.Model, c);
        Assert.Equal((0.4, 0.4, 3.0), (spec.Section.Width, spec.Section.Depth, spec.Height));
        var head = ColumnHeads.Of(f.Model, c)!;
        Assert.Equal(new ColumnCapital("stepped", 0.9, 0.9, 0.3), head.Capital);
        Assert.Equal(new DropPanel(2.0, 2.4, 0.2), head.Drop);
        var volume = f.Session.Geometry(c.Id)!.Parts.Sum(p => Measure.Volume(p.Solid));
        Assert.Equal(0.16 * 2.5 + 0.81 * 0.3 + 2.0 * 2.4 * 0.2, volume, 6);
    }
}
