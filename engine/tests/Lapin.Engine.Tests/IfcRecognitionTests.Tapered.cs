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
