using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Mesh;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// 3D to BIM, a leaning plate made a native roof (docs/plan-bimify.md stage 3, decision 1402; in-app idea #232): its plane read from its
/// box (the eave level, the pitch, the top's low edge cut square, the high end cut square to the slope, the sides plumb), a Lapin roof of
/// one plane and one layer made of it, measured by the fidelity gate against the plate, its GlobalId kept.
/// </summary>
public class BimifyRoofTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new StudioModule());

    /// <summary>A 6 × 4 m plate <paramref name="t"/> thick, pitched <paramref name="deg"/> about a line along x, its low edge at <paramref name="z0"/>, as an OBJ.</summary>
    static byte[] Plate(double deg, double t, double z0, double x0 = 0, double y0 = 0)
    {
        var (c, s) = (Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180));
        var n = new Vec3(0, -s, c);
        Vec3 P(double x, double y) => new(x0 + x, y0 + y * c, z0 + y * s);
        var bottom = new[] { P(0, 0), P(6, 0), P(6, 4), P(0, 4) };
        var pts = bottom.Concat(bottom.Select(p => p + n * t)).ToList();
        var obj = new StringBuilder("o Roof\n");
        foreach (var p in pts) obj.Append(string.Create(CultureInfo.InvariantCulture, $"v {p.X} {p.Y} {p.Z}\n"));
        foreach (var (a, b, d) in new[] { (1, 3, 2), (1, 4, 3), (5, 6, 7), (5, 7, 8), (1, 2, 6), (1, 6, 5), (2, 3, 7), (2, 7, 6), (3, 4, 8), (3, 8, 7), (4, 1, 5), (4, 5, 8) })
            obj.Append($"f {a} {b} {d}\n");
        return Encoding.UTF8.GetBytes(obj.ToString());
    }

    [Fact]
    public void A_leaning_plate_is_read_as_a_roof_plane_of_its_pitch_and_thickness()
    {
        var (c, s) = (Math.Cos(Math.PI / 6), Math.Sin(Math.PI / 6));
        Vec3 P(double x, double y) => new(x, y * c, 3 + y * s);
        var plate = Solids.Extrude([P(0, 0), P(6, 0), P(6, 4), P(0, 4)], [], new Vec3(0, -s, c) * 0.25)!;
        var intent = BimifyShapes.RoofIntent([plate], "Tiles", out var why)!;
        Assert.Null(why);
        Assert.Equal(30, (double)intent["edges"]![0]!["pitch"]!, 4);
        Assert.Equal("square", (string?)intent["edges"]![2]!["cut"]);
        Assert.Equal(0.25, (double)intent["layers"]![0]!["thickness"]!, 6);
        // The contour runs from the top's low edge (0.125 m back from the underside's, in plan) to the underside's high edge.
        var ys = intent["contour"]!.AsArray().Select(q => (double)q![1]!).ToList();
        Assert.Equal(-0.25 * s, ys.Min(), 6);
        Assert.Equal(4 * c, ys.Max(), 6);
        // A plate leaning two ways has no level eave.
        var twisted = Solids.Extrude([new Vec3(0, 0, 3), new Vec3(6, 0, 4), new Vec3(6, 4, 6), new Vec3(0, 4, 5)], [], new Vec3(0, 0, 0.25));
        Assert.Null(twisted == null ? null : BimifyShapes.RoofIntent([twisted], "Tiles", out _));
    }

    [Fact]
    public void A_leaning_plate_from_another_program_becomes_a_native_roof_within_the_gate()
    {
        var f = F();
        MeshImport.Run(f.Session, Plate(30, 0.2, 3), "roof.obj", new JsonObject { ["up"] = "z" }, null, out _);
        var mesh = f.Model.Entities.Single(x => x.Str("source") == "roof.obj").Id;
        var survey = f.Session.Query("studio.classify", new JsonObject { ["ids"] = new JsonArray(mesh) })!;
        Assert.Equal(IfcClass.Roof, (string?)survey["items"]![0]!["class"]);
        var r = (JsonObject)f.Run("studio.bimify", new JsonObject { ["items"] = new JsonArray(new JsonObject { ["id"] = mesh, ["class"] = "IfcRoof" }) })!;
        Assert.True(r["converted"]!.AsArray().Count == 1, r.ToJsonString());
        var roof = f.Model.Get(mesh)!;
        Assert.Equal(IfcClass.Roof, roof.Class);
        Assert.False(StoredBodies.Has(roof));
        Assert.Null(roof.Attrs[MeshRecognition.IntentKey]);
        var (lo, hi) = f.Bounds(mesh);
        Assert.Equal(6, hi.X - lo.X, 3);
        Assert.Equal(3, lo.Z, 3);
    }
}
