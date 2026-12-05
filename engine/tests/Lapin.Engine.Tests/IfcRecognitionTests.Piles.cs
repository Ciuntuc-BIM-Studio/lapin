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
    /// <summary>A faceted prism: an <paramref name="n"/>-gon on a circle of <paramref name="d"/> (mm) about (cx, cy), from z0 up <paramref name="h"/>, as a B-rep.</summary>
    static string FacetedRound(Foreign x, double cx, double cy, double z0, double d, double h, int n)
    {
        var f = x.F;
        string P(double a, double b, double c) => f.Add("IFCCARTESIANPOINT", $"({R(a)},{R(b)},{R(c)})");
        var lo = Enumerable.Range(0, n).Select(i => P(cx + d / 2 * Math.Cos(2 * Math.PI * i / n), cy + d / 2 * Math.Sin(2 * Math.PI * i / n), z0)).ToArray();
        var hi = Enumerable.Range(0, n).Select(i => P(cx + d / 2 * Math.Cos(2 * Math.PI * i / n), cy + d / 2 * Math.Sin(2 * Math.PI * i / n), z0 + h)).ToArray();
        string Face(IEnumerable<string> loop) => f.Add("IFCFACE", L([f.Add("IFCFACEOUTERBOUND", f.Add("IFCPOLYLOOP", L(loop)), True)]));
        var faces = new List<string> { Face(lo.Reverse()), Face(hi) };
        for (var i = 0; i < n; i++) faces.Add(Face([lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]]));
        return f.Add("IFCFACETEDBREP", f.Add("IFCCLOSEDSHELL", L(faces)));
    }

    /// <summary>
    /// Decision 1145: a drilled pier a program writes as an IfcFooting (Revit's "Structural Foundations"), a round prism deeper than
    /// it is wide, comes in as Lapin's pile; its 32 facets and Lapin's chords are two facetings of one circle (decision 955), so the
    /// gate allows their 1.5 mm apart in plan and no more. A round column of the same facets likewise. A round footing wider than it
    /// is deep stays a reference (Lapin's pad footings are rectangles).
    /// </summary>
    [Fact]
    public void A_faceted_round_footing_deeper_than_wide_comes_in_as_a_pile_and_a_faceted_round_column_native()
    {
        var x = new Foreign();
        x.Element("IFCFOOTING", "pier", "Pier", x.Place(2000, 3000, 0), x.Shape(FacetedRound(x, 0, 0, -6000, 610, 6000, 32), "Brep"), Null);
        x.Element("IFCFOOTING", "round-pad", "Round pad", x.Place(6000, 3000, 0), x.Shape(FacetedRound(x, 0, 0, -500, 1200, 500, 32), "Brep"), Null);
        x.Element("IFCCOLUMN", "round-column", "C1", x.Place(9000, 3000, 0), x.Shape(FacetedRound(x, 0, 0, 0, 610, 3000, 32), "Brep"), E("COLUMN"));
        var path = x.Write(Path.Combine(_dir, "round-footings.ifc"));
        var f = Full();
        var r = IfcImport.Run(f.Session, path, null, out _);
        output.WriteLine(r.ToJson().ToJsonString());

        var pier = f.Model.Get(Guid("foreign-test", "pier"))!;
        Assert.Equal(IfcClass.Pile, pier.Class);
        Assert.False(StoredBodies.Has(pier));
        Assert.Equal("BORED", pier.PredefinedType);
        var (section, _, length, _) = Piles.Spec(f.Model, pier);
        Assert.Equal(("circle", 0.61, 6.0), (section.Kind, section.Width, length));
        var (min, max) = f.Bounds(pier.Id);
        Assert.Equal((-6.0, 0.0), (Math.Round(min.Z, 6), Math.Round(max.Z, 6)));
        Assert.Equal(2.0, (min.X + max.X) / 2, 3);

        var column = f.Model.Get(Guid("foreign-test", "round-column"))!;
        Assert.Equal(IfcClass.Column, column.Class);
        Assert.False(StoredBodies.Has(column));
        Assert.Equal("circle", Columns.Spec(f.Model, column).Section.Kind);

        var pad = f.Model.Get(Guid("foreign-test", "round-pad"))!;
        Assert.True(StoredBodies.Has(pad));
    }

    /// <summary>
    /// The two facetings' allowance (decision 955) only for an outline that is Lapin's arc: a square column has none, and a round
    /// pile's file outline that strays from the circle by more than its facets' sagitta gets none either.
    /// </summary>
    [Fact]
    public void Only_an_arc_of_lapins_chords_takes_the_two_facetings_allowance()
    {
        var f = Full();
        var pile = (string)f.Run("structure.addPile", new System.Text.Json.Nodes.JsonObject { ["storeyId"] = f.Storey, ["x"] = 1.0, ["y"] = 2.0 })!["id"]!;
        var column = (string)f.Run("structure.addColumn", new System.Text.Json.Nodes.JsonObject { ["storeyId"] = f.Storey, ["x"] = 5.0, ["y"] = 2.0 })!["id"]!;
        // A 32-gon prism (m) on a circle of radius r about (cx, cy).
        static MeshBuilder Round(double cx, double cy, double r, int n = 32)
        {
            var b = new MeshBuilder();
            for (var k = 0; k < 2; k++)
                for (var i = 0; i < n; i++) b.V.Add(new Vec3(cx + r * Math.Cos(2 * Math.PI * i / n), cy + r * Math.Sin(2 * Math.PI * i / n), k * 3.0));
            for (var i = 1; i < n - 1; i++) { b.T.Add((0, i + 1, i)); b.T.Add((n, n + i, n + i + 1)); }
            for (var i = 0; i < n; i++) { var j = (i + 1) % n; b.T.Add((i, j, n + j)); b.T.Add((i, n + j, n + i)); }
            return b;
        }
        double Facet(string id, MeshBuilder file)
        {
            var native = f.Model.Get(id)!;
            var mine = RecognitionFidelity.Meshes(RecognitionFidelity.NativeGeometry(native, f.Model, f.Session.Catalog));
            return RecognitionFidelity.Facet(native, f.Model, f.Session.Catalog, [file], mine);
        }
        // The pile's 0.6 m circle as 32 facets: their sagitta (1.44 mm) and Lapin's chord tolerance.
        var allowed = Facet(pile, Round(1, 2, 0.3));
        Assert.InRange(allowed * 1000, 1.4, 2.5);
        // 3 mm wider than the circle: not a faceting of it, no allowance.
        Assert.Equal(0, Facet(pile, Round(1, 2, 0.303)));
        // A square column: its outline is no arc, whatever the file's facets.
        Assert.Equal(0, Facet(column, Round(5, 2, 0.2)));
    }
}
