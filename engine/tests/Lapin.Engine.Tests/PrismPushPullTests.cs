using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Push/Pull on a prism's faces (forum topic 597): an extruded region's side pulled out moves that side, as the preview
/// shows, never its height; its top and base change its depth; a turned region's side moves along its own normal; a pulled
/// face's side moves its outline; a solid placed off its sketch takes a step at the face picked.
/// </summary>
public class PrismPushPullTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static JsonObject Pick(string id, Vec3 p, Vec3 n, double d) => new() { ["id"] = id, ["point"] = J3(p.X, p.Y, p.Z), ["normal"] = J3(n.X, n.Y, n.Z), ["distance"] = d };
    static string Draw(Fixture f, string view, JsonObject shape) => (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    static JsonObject Rect(double x0, double y0, double x1, double y1) =>
        new() { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1)), ["closed"] = true };

    /// <summary>A region extruded as a new solid (Push/Pull on a drawn rectangle): a prism of its own.</summary>
    static string Region(Fixture f, IEnumerable<Vec3> outline, double height) => Id(f.Run("studio.extrudeNew", new JsonObject
    {
        ["outline"] = new JsonArray(outline.Select(q => (JsonNode)J3(q.X, q.Y, q.Z)).ToArray()), ["normal"] = J3(0, 0, 1),
        ["storeyId"] = f.Storey, ["distance"] = height,
    }));

    [Fact]
    public void An_extruded_regions_side_pulled_out_moves_that_side_not_its_height()
    {
        var f = F();
        var box = Region(f, [new(0, 0, 0), new(2, 0, 0), new(2, 1, 0), new(0, 1, 0)], 1);
        Assert.Equal(2, Vol(f, box), 6);
        // The east side pulled 0.5 out: 2.5 long, still 1 high (topic 597: it grew 0.5 taller).
        var r = f.Run("studio.pushPull", Pick(box, new Vec3(2, 0.5, 0.5), new Vec3(1, 0, 0), 0.5))!;
        Assert.Equal("outline", (string)r["how"]!);
        var b = f.Bounds(box);
        Assert.Equal(0, b.Min.X, 6); Assert.Equal(2.5, b.Max.X, 6);
        Assert.Equal(0, b.Min.Z, 6); Assert.Equal(1, b.Max.Z, 6);
        Assert.Equal(2.5, Vol(f, box), 6);
        // The north side pushed 0.25 in.
        f.Run("studio.pushPull", Pick(box, new Vec3(1, 1, 0.5), new Vec3(0, 1, 0), -0.25));
        b = f.Bounds(box);
        Assert.Equal(0.75, b.Max.Y, 6); Assert.Equal(1, b.Max.Z, 6);
        // The top pulled: taller; the base pulled down: its top stays.
        f.Run("studio.pushPull", Pick(box, new Vec3(1, 0.5, 1), Vec3.UnitZ, 0.5));
        Assert.Equal(1.5, f.Bounds(box).Max.Z, 6);
        f.Run("studio.pushPull", Pick(box, new Vec3(1, 0.5, 0), -Vec3.UnitZ, 0.25));
        b = f.Bounds(box);
        Assert.Equal(-0.25, b.Min.Z, 6); Assert.Equal(1.5, b.Max.Z, 6);
        Assert.Equal(2.5 * 0.75 * 1.75, Vol(f, box), 6);
        // Each one undo step.
        f.Session.Undo(); f.Session.Undo(); f.Session.Undo(); f.Session.Undo();
        Assert.Equal(2, Vol(f, box), 6);
        Assert.Equal(2, f.Bounds(box).Max.X, 6);
        // A side pushed through its other side is refused by the shape, a base through its top too.
        Assert.Throws<CommandException>(() => f.Run("studio.pushPull", Pick(box, new Vec3(1, 0.5, 0), -Vec3.UnitZ, -1)));
    }

    [Fact]
    public void A_turned_regions_side_moves_along_its_own_normal()
    {
        var f = F();
        // A 2 × 1 rectangle turned 30° about the origin.
        var (c, s) = (Math.Cos(Math.PI / 6), Math.Sin(Math.PI / 6));
        Vec3 T(double x, double y) => new(x * c - y * s, x * s + y * c, 0);
        var box = Region(f, [T(0, 0), T(2, 0), T(2, 1), T(0, 1)], 1);
        var n = new Vec3(c, s, 0);
        var mid = T(2, 0.5) + new Vec3(0, 0, 0.5);
        f.Run("studio.pushPull", Pick(box, mid, n, 0.5));
        Assert.Equal(2.5, Vol(f, box), 6);
        Assert.Equal(1, f.Bounds(box).Max.Z, 6);
        // The moved face is where the preview drew it: 0.5 along its normal.
        var far = T(2.5, 0.5);
        var verts = f.Session.Geometry(box)!.Parts.SelectMany(p => p.Solid.Vertices).ToList();
        Assert.Contains(verts, v => Math.Abs(Vec3.Dot(v - far, n)) < 1e-6 && Math.Abs(v.Z - 1) < 1e-6);
        Assert.DoesNotContain(verts, v => Vec3.Dot(v - far, n) > 1e-6);
    }

    [Fact]
    public void A_pulled_faces_side_moves_its_outline_and_its_end_its_depth()
    {
        var f = F();
        var wall = f.Wall(0, 0, 4, 0);
        var wb = f.Bounds(wall);
        // The wall's south face pulled 0.5: a solid of the face, standing on it.
        var pulled = Id(f.Run("studio.pushPull", Pick(wall, new Vec3(2, wb.Min.Y, 1), -new Vec3(0, 1, 0), 0.5)));
        var pb = f.Bounds(pulled);
        // Its east side pulled 1 out: 1 longer, as deep and as high.
        f.Run("studio.pushPull", Pick(pulled, new Vec3(pb.Max.X, wb.Min.Y - 0.25, 1), new Vec3(1, 0, 0), 1));
        var b2 = f.Bounds(pulled);
        Assert.Equal(pb.Max.X + 1, b2.Max.X, 6);
        Assert.Equal(pb.Min.Y, b2.Min.Y, 6); Assert.Equal(pb.Max.Z, b2.Max.Z, 6);
        // Its end pulled further: deeper.
        f.Run("studio.pushPull", Pick(pulled, new Vec3(2, b2.Min.Y, 1), -new Vec3(0, 1, 0), 0.25));
        Assert.Equal(b2.Min.Y - 0.25, f.Bounds(pulled).Min.Y, 6);
    }

    [Fact]
    public void A_solid_placed_off_its_section_takes_its_side_pushed_where_it_stands()
    {
        var f = F();
        var section = Id(f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = J(0, 10), ["end"] = J(10, 10) }));
        var s = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, section, Rect(1, 0, 2, 1)), ["depth"] = 0.5 }));
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(s), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        Assert.NotNull(StudioModule.Placed(f.Model.Get(s)!));
        var b = f.Bounds(s);
        var v0 = Vol(f, s);
        // Its top pulled 0.5 up: only higher, wherever it was turned to.
        f.Run("studio.pushPull", Pick(s, ((b.Min + b.Max) * 0.5) with { Z = b.Max.Z }, Vec3.UnitZ, 0.5));
        var b2 = f.Bounds(s);
        Assert.Equal(b.Max.Z + 0.5, b2.Max.Z, 6);
        Assert.Equal(b.Min.X, b2.Min.X, 6); Assert.Equal(b.Max.X, b2.Max.X, 6);
        Assert.Equal(b.Min.Y, b2.Min.Y, 6); Assert.Equal(b.Max.Y, b2.Max.Y, 6);
        Assert.True(Vol(f, s) > v0 + 1e-6);
        // Its east side pulled 0.3: only wider eastwards.
        f.Run("studio.pushPull", Pick(s, ((b2.Min + b2.Max) * 0.5) with { X = b2.Max.X }, new Vec3(1, 0, 0), 0.3));
        var b3 = f.Bounds(s);
        Assert.Equal(b2.Max.X + 0.3, b3.Max.X, 6);
        Assert.Equal(b2.Min.X, b3.Min.X, 6); Assert.Equal(b2.Max.Z, b3.Max.Z, 6);
    }
    /// <summary>A rotation step about an axis through a point (the 3D view's gizmo, or Rotate 3D).</summary>
    static void Turn(Fixture f, string id, Vec3 centre, Vec3 axis, double degrees) => f.Run("studio.addFeature", new JsonObject
    {
        ["id"] = id, ["feature"] = new JsonObject { ["op"] = "rotate", ["centre"] = J3(centre.X, centre.Y, centre.Z), ["axis"] = J3(axis.X, axis.Y, axis.Z), ["angle"] = degrees, ["world"] = true },
    });

    static List<Vec3> Verts(Fixture f, string id) => f.Session.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices).ToList();

    /// <summary>
    /// Forum topic 597, Goe's question: a region turned 30° about X or about Y (tilted, not only turned in plan) still has its
    /// faces pushed and pulled along their own normals: its tilted top and base change its depth, a side moves that side, as
    /// the preview shows, and the solid stays a region with its turn (one undo step each).
    /// </summary>
    [Theory]
    [InlineData(1, 0, 0, 30)]
    [InlineData(0, 1, 0, 30)]
    [InlineData(1, 0, 0, -30)]
    [InlineData(0, 1, 0, 90)]
    [InlineData(1, 0, 0, 90)]
    [InlineData(1, 1, 0, 45)]
    public void A_region_tilted_about_x_or_y_has_its_faces_pushed_along_their_own_normals(double ax, double ay, double az, double degrees)
    {
        var f = F();
        var box = Region(f, [new(0, 0, 0), new(2, 0, 0), new(2, 1, 0), new(0, 1, 0)], 1);
        var axis = new Vec3(ax, ay, az).Normalized();
        var centre = new Vec3(0.3, 0.2, 0.1);
        Turn(f, box, centre, axis, degrees);
        var t = degrees * Math.PI / 180;
        Vec3 W(Vec3 q) => Features.Turn(q, centre, axis, t);
        Vec3 N(Vec3 n) => Features.Turn(n, Vec3.Zero, axis, t);
        Assert.Equal(2, Vol(f, box), 6);
        // Each face of the 2 × 1 × 1 box, picked where it is now: its middle and its normal, turned.
        void Push(Vec3 mid, Vec3 n, double d, double vol)
        {
            var r = f.Run("studio.pushPull", Pick(box, W(mid), N(n), d))!;
            Assert.NotEqual("step", (string)r["how"]!);
            Assert.Equal(vol, Vol(f, box), 6);
        }
        Push(new(1, 0.5, 1), Vec3.UnitZ, 0.5, 3);             // the top: 1.5 high
        Push(new(2, 0.5, 0.75), new Vec3(1, 0, 0), 0.5, 3.75);       // the east side: 2.5 long
        Push(new(1.25, 1, 0.75), new Vec3(0, 1, 0), -0.25, 2.8125);  // the north side pushed in: 0.75 wide
        Push(new(1.25, 0.375, 0), -Vec3.UnitZ, 0.25, 3.28125); // the base pulled down: 1.75 high
        // Every corner of the box is where the preview put it: the box 2.5 × 0.75 × 1.75 from (0, 0, -0.25), turned.
        var want = new List<Vec3>();
        foreach (var x in new[] { 0, 2.5 }) foreach (var y in new[] { 0, 0.75 }) foreach (var z in new[] { -0.25, 1.5 }) want.Add(W(new Vec3(x, y, z)));
        var got = Verts(f, box);
        foreach (var w in want) Assert.Contains(got, v => (v - w).Length < 1e-6);
        Assert.All(got, v => Assert.Contains(want, w => (v - w).Length < 1e-6));
        // The turn is still its own step, and each push was one undo step.
        var steps = (JsonArray)f.Model.Get(box)!.Attrs["features"]!;
        Assert.Single(steps);
        for (var i = 0; i < 4; i++) f.Session.Undo();
        Assert.Equal(2, Vol(f, box), 6);
    }

    [Fact]
    public void A_pulled_faces_prism_tilted_about_x_still_moves_its_end_by_its_depth()
    {
        var f = F();
        var wall = f.Wall(0, 0, 4, 0);
        var wb = f.Bounds(wall);
        var pulled = Id(f.Run("studio.pushPull", Pick(wall, new Vec3(2, wb.Min.Y, 1), -new Vec3(0, 1, 0), 0.5)));
        var v0 = Vol(f, pulled);
        var depth0 = f.Model.Get(pulled)!.Num("depth");
        var pb = f.Bounds(pulled);
        var centre = new Vec3(0, pb.Min.Y, 0);
        Turn(f, pulled, centre, new Vec3(1, 0, 0), 30);
        var t = Math.PI / 6;
        // Its far end, tilted, pulled 0.25 further: deeper by a half, along the tilted normal.
        var mid = new Vec3((pb.Min.X + pb.Max.X) / 2, pb.Min.Y, (pb.Min.Z + pb.Max.Z) / 2);
        var r = f.Run("studio.pushPull", Pick(pulled, Features.Turn(mid, centre, new Vec3(1, 0, 0), t), Features.Turn(-new Vec3(0, 1, 0), Vec3.Zero, new Vec3(1, 0, 0), t), 0.25))!;
        Assert.Equal("depth", (string)r["how"]!);
        Assert.Equal(depth0 + 0.25, f.Model.Get(pulled)!.Num("depth"), 6);
        Assert.Equal(1.5, Vol(f, pulled) / v0, 3);
        Assert.Single((JsonArray)f.Model.Get(pulled)!.Attrs["features"]!);
    }
}
