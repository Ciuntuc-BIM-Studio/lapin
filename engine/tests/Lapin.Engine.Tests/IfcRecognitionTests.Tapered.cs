using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

public partial class IfcRecognitionTests
{
    /// <summary>A B-rep of eight corners (four at the bottom, then the four over them), six faces, a closed shell: a box or a tapered wall.</summary>
    static string Brep8(Foreign x, params (double X, double Y, double Z)[] c)
    {
        var f = x.F;
        var p = c.Select(q => f.Add("IFCCARTESIANPOINT", $"({R(q.X)},{R(q.Y)},{R(q.Z)})")).ToArray();
        string Face(params int[] ix) => f.Add("IFCFACE", L([f.Add("IFCFACEOUTERBOUND", f.Add("IFCPOLYLOOP", L(ix.Select(i => p[i]))), True)]));
        var faces = new[] { Face(0, 3, 2, 1), Face(4, 5, 6, 7), Face(0, 1, 5, 4), Face(1, 2, 6, 5), Face(2, 3, 7, 6), Face(3, 0, 4, 7) };
        return f.Add("IFCFACETEDBREP", f.Add("IFCCLOSEDSHELL", L(faces)));
    }

    /// <summary>
    /// Decision 1151: a wall written as a B-rep that tapers (698 mm at its base, 457 at its top, one face upright, the other leaning:
    /// a retaining wall, Revit's tapered wall) comes in native as Lapin's tapered wall, whichever face leans, its body the file's. Read
    /// from its triangles as a Speckle receive's are (no prism reads it).
    /// </summary>
    [Fact]
    public void A_tapered_wall_as_a_brep_comes_in_as_a_native_tapered_wall()
    {
        var x = new Foreign();
        // Along x, 4 m: the face at y = 0 upright; then one at y = 3 m whose face at y = 3 m leans instead.
        x.Element("IFCWALL", "taper-a", "TA", x.Place(0, 0, 0), x.Shape(Brep8(x, (0, 0, 0), (4000, 0, 0), (4000, 698, 0), (0, 698, 0), (0, 0, 4597), (4000, 0, 4597), (4000, 457, 4597), (0, 457, 4597)), "Brep"), E("STANDARD"));
        x.Element("IFCWALL", "taper-b", "TB", x.Place(0, 0, 0), x.Shape(Brep8(x, (0, 3000, 0), (4000, 3000, 0), (4000, 3698, 0), (0, 3698, 0), (0, 3241, 4597), (4000, 3241, 4597), (4000, 3698, 4597), (0, 3698, 4597)), "Brep"), E("STANDARD"));
        var path = x.Write(Path.Combine(_dir, "tapered.ifc"));
        var f = Full();
        var r = IfcImport.Run(f.Session, path, null, out _);
        output.WriteLine(r.ToJson().ToJsonString());
        var booleans = f.Session.Catalog.Get<ISolidBooleans>()!;
        foreach (var (key, plumbY) in new[] { ("taper-a", 0.0), ("taper-b", 3.698) })
        {
            var w = f.Model.Get(Guid("foreign-test", key))!;
            Assert.Equal(IfcClass.Wall, w.Class);
            Assert.False(StoredBodies.Has(w));
            Assert.Equal(0.457, w.Num(WallTaper.Key), 3);
            // The upright face where the file's is: at the top, the wall from that face 457 mm across.
            var g = f.Session.Geometry(w.Id)!;
            var top = g.Parts.SelectMany(p => p.Solid.Vertices).Where(v => v.Z > 4.597 - 1e-6).ToList();
            Assert.Equal(plumbY == 0 ? (0.0, 0.457) : (3.241, 3.698), (Math.Round(top.Min(v => v.Y), 4), Math.Round(top.Max(v => v.Y), 4)));
            Assert.Equal(4.0 * 4.597 * (0.698 + 0.457) / 2, g.Parts.Sum(p => Measure.Volume(p.Solid)), 4);
        }
    }
}

public partial class IfcRecognitionTests
{
    /// <summary>
    /// Forum topic 336, decision 1480: a wall whose footprint is a trapezoid (Archicad's trapezoid wall, a surveyed historic wall: one
    /// face straight, the other not parallel to it, the ends square to the straight one) comes in native as Lapin's wall whose
    /// thickness varies along its length, through the fidelity gate; one whose end is not square to either side stays the file's.
    /// </summary>
    [Fact]
    public void A_trapezoid_wall_comes_in_as_a_native_wall_whose_thickness_varies_along_it()
    {
        var x = new Foreign();
        // 600 mm at x = 0, 400 at x = 5000: the face at y = 0 straight; then the mirror image, its straight face at y = 3600 on the other side.
        FootprintWall(x, "a", (0, 0), (5000, 0), (5000, 400), (0, 600));
        FootprintWall(x, "b", (0, 3000), (5000, 3200), (5000, 3600), (0, 3600));
        // An end 2 mm off square: not a trapezoid Lapin draws.
        FootprintWall(x, "c", (0, 8000), (5000, 8000), (5002, 8400), (0, 8600));
        var (f, r, _) = Imported(x, "trapezoid.ifc");
        // b is drawn from its thin end, so its straight face is on its right.
        foreach (var (key, plumbY, end) in new[] { ("a", 0.0, 0.4), ("b", 3.6, 0.6) })
        {
            var w = f.Model.Get(Guid("foreign-test", key))!;
            Assert.Equal(IfcClass.Wall, w.Class);
            Assert.False(StoredBodies.Has(w));
            Assert.Equal(end, w.Num(WallWedge.Key), 6);
            Assert.NotNull(WallWedge.Of(f.Model, w));
            var g = f.Session.Geometry(w.Id)!;
            Assert.Equal(5.0 * 2.8 * 0.5, g.Parts.Sum(p => Measure.Volume(p.Solid)), 6);
            Assert.Contains(g.Parts.SelectMany(p => p.Solid.Vertices), v => Math.Abs(v.Y - plumbY) < 1e-9 && Math.Abs(v.X - 5) < 1e-9);
        }
        var c = f.Model.Get(Guid("foreign-test", "c"))!;
        Assert.True(StoredBodies.Has(c) || c.Attrs[WallWedge.Key] == null);
        foreach (var check in r.Fidelity!.Checks.Where(k => k.Id == Guid("foreign-test", "a") || k.Id == Guid("foreign-test", "b")))
            Assert.True(check.Pass, $"{check.Name}: {check.Reason}");
    }
}
