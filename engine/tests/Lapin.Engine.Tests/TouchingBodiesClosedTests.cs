using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Booleans;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Bodies a boolean leaves touching themselves along an edge stay closed (the Trei Ierarhi example's findings 6 and 7, decisions
/// 4290–4294). Manifold's result is closed by its indices, keeping the corners where two bodies touch apart; welded by position as
/// it was read back, those edges were shared by four faces: a polar array's copies meeting at a corner (the oblique arches, 19 open
/// edges; their intrados meeting in one point, 8), and a cutter whose apex edge lies on the face of what it cuts (a pointed window's
/// apex on a register's top, 2 a window). The cases that touch nowhere are as they were.
/// </summary>
public sealed class TouchingBodiesClosedTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray P(params double[] v) => new([.. v.Select(x => (JsonNode)x)]);
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static int Open(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.OpenEdges(p.Solid));

    /// <summary>A closed polyline (with its bulges) on the upright plane through <paramref name="origin"/>, u along <paramref name="xdir"/>, v up.</summary>
    static string Sketch(Fixture f, Vec3 origin, Vec3 xdir, (double U, double V)[] pts, double[]? bulges)
    {
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "plane", ["name"] = "Sketch " + Guid.NewGuid().ToString("N")[..6],
            ["points"] = new JsonArray(P(origin.X, origin.Y, origin.Z), P(origin.X + xdir.X, origin.Y + xdir.Y, origin.Z), P(origin.X, origin.Y, origin.Z + 1)) })!["id"]!;
        var shape = new JsonObject { ["type"] = "polyline", ["closed"] = true, ["pts"] = new JsonArray([.. pts.Select(p => (JsonNode)P(p.U, p.V))]) };
        if (bulges != null) shape["bulges"] = P(bulges);
        return (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    }

    static string Box(Fixture f, double cx, double cy, double w, double l, double h = 1) =>
        (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = P(cx, cy, 0), ["width"] = w, ["length"] = l, ["height"] = h, ["storeyId"] = f.Storey })!["id"]!;

    static JsonObject Polar(int count, double cx, double cy) =>
        new() { ["op"] = "array", ["kind"] = "polar", ["count"] = count, ["centre"] = P(cx, cy, 0), ["axis"] = P(0, 0, 1), ["angle"] = 360 };

    const double B = 3.0, L02 = 10, T = 0.4;
    static readonly double D1 = B / Math.Sqrt(2), Z1t = L02 + D1 + 0.3;

    /// <summary>
    /// The notebook's lower oblique arch over a bay 2B wide: on the side of the square turned 45° whose corners are the great arches'
    /// crowns, a semicircular intrados, pushed T toward the axis. <paramref name="ov"/> past the square's corner, springing
    /// <paramref name="sp"/> in from it (the notebook's workaround: 0.02 and 0.05).
    /// </summary>
    static string Arch(Fixture f, double ov, double sp)
    {
        var s = Math.Sqrt(0.5);
        (double, double)[] pts = ov == 0 && sp == 0
            ? [(-D1, Z1t), (-D1, L02), (D1, L02), (D1, Z1t)]
            : [(-D1 - ov, Z1t), (-D1 - ov, L02), (-D1 + sp, L02), (D1 - sp, L02), (D1 + ov, L02), (D1 + ov, Z1t)];
        double[] bulges = pts.Length == 4 ? [0, -1, 0, 0] : [0, 0, -1, 0, 0, 0];
        var profile = Sketch(f, new Vec3(B / 2, B / 2, 0), new Vec3(s, -s, 0), pts, bulges);
        return (string)f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = T, ["storeyId"] = f.Storey })!["id"]!;
    }

    static Vec3 Turn(Vec3 p, double deg)
    {
        var (c, s) = (Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180));
        return new Vec3(p.X * c - p.Y * s, p.X * s + p.Y * c, p.Z);
    }

    [Theory]
    [InlineData(0.0, 0.0)]   // copies meeting at the square's corners: 19 open edges before
    [InlineData(0.02, 0.0)]  // running past the corner, intrados meeting in one point: 8 before
    public void A_polar_array_whose_copies_touch_at_the_corners_is_one_closed_body(double ov, double sp)
    {
        var f = F();
        var arch = Arch(f, ov, sp);
        var one = Assert.Single(f.Session.Geometry(arch)!.Parts).Solid;
        f.Run("studio.addFeature", new JsonObject { ["id"] = arch, ["feature"] = Polar(4, 0, 0) });
        var g = f.Session.Geometry(arch)!;
        var body = Assert.Single(g.Parts).Solid;
        Assert.Equal(0, Measure.OpenEdges(body));
        // Its volume: four arches less what neighbours share (the corner's column), measured apart.
        var shared = Measure.Volume(new ManifoldBooleans().Intersection(one, SolidBuilder.Transform(one, p => Turn(p, 90)))!);
        var want = 4 * Measure.Volume(one) - 4 * shared;
        Assert.InRange(Measure.Volume(body), want * 0.995, want * 1.005);
        // A boolean takes it: a cutter through a corner cuts it, closed.
        var cutter = Box(f, 0, D1 * Math.Sqrt(2), 0.3, 0.3, 30);
        f.Run("group.create", new JsonObject { ["ids"] = new JsonArray(arch, cutter) });
        f.Run("studio.setCutter", new JsonObject { ["ids"] = new JsonArray(cutter), ["cutter"] = true });
        Assert.True(Vol(f, arch) < Measure.Volume(body) - 0.01);
        Assert.Equal(0, Open(f, arch));
        Assert.Null(f.Session.Geometry(arch)!.Diagnostics);
    }

    [Fact]
    public void The_array_is_one_undo_step_and_keeps_the_solids_GlobalId()
    {
        var f = F();
        var arch = Arch(f, 0, 0);
        var one = Vol(f, arch);
        f.Run("studio.addFeature", new JsonObject { ["id"] = arch, ["feature"] = Polar(4, 0, 0) });
        Assert.Equal(0, Open(f, arch));
        f.Session.Undo();
        Assert.Equal(one, Vol(f, arch), 9);
        f.Session.Redo();
        Assert.Equal(0, Open(f, arch));
        Assert.NotNull(f.Model.Get(arch));
    }

    [Fact]
    public void Boxes_arrayed_round_a_square_meeting_only_along_their_edges_are_one_closed_body()
    {
        var f = F();
        // 1 × 0.2 × 1 on the square's south side, outside it: four round its centre touch each other along the corners' uprights.
        var box = Box(f, 0.5, -0.1, 1, 0.2);
        f.Run("studio.addFeature", new JsonObject { ["id"] = box, ["feature"] = Polar(4, 0.5, 0.5) });
        var body = Assert.Single(f.Session.Geometry(box)!.Parts).Solid;
        Assert.Equal(0, Measure.OpenEdges(body));
        Assert.Equal(0.8, Measure.Volume(body), 9);
    }

    /// <summary>A box 2 × 0.5 × 1 (its top at 1 m) and a pointed window's cutter 0.6 wide through it, its apex at 1 m − <paramref name="below"/>.</summary>
    static (Fixture F, string Target, string Cutter) Window(bool arcs, double below)
    {
        var f = F();
        var target = Box(f, 0, 0.25, 2, 0.5);
        const double w = 0.6, h = 0.8;
        var z0 = 0.2 - below;
        var spring = z0 + h - w * Math.Sin(Math.PI / 3);
        var bulge = Math.Tan(Math.PI / 3 / 4);
        var profile = Sketch(f, new Vec3(0, -0.1, 0), new Vec3(-1, 0, 0), [(-w / 2, z0), (w / 2, z0), (w / 2, spring), (0, z0 + h), (-w / 2, spring)],
            arcs ? [0, 0, bulge, bulge, 0] : null);
        var cutter = (string)f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 0.7, ["storeyId"] = f.Storey })!["id"]!;
        f.Run("group.create", new JsonObject { ["ids"] = new JsonArray(target, cutter) });
        return (f, target, cutter);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_cutter_whose_apex_lies_on_the_face_it_reaches_leaves_a_closed_body(bool arcs)
    {
        var (f, target, cutter) = Window(arcs, 0);
        var section = Vol(f, cutter) / 0.7;
        f.Run("studio.setCutter", new JsonObject { ["ids"] = new JsonArray(cutter), ["cutter"] = true });
        Assert.Equal(0, Open(f, target));
        var want = 1 - section * 0.5;
        Assert.InRange(Vol(f, target), want * 0.995, want * 1.005);
        Assert.Null(f.Session.Geometry(target)!.Diagnostics);
        // One undo step: whole again; redo cuts it closed, the same element.
        f.Session.Undo();
        Assert.Equal(1, Vol(f, target), 9);
        f.Session.Redo();
        Assert.Equal(0, Open(f, target));
        Assert.NotNull(f.Model.Get(target));
    }

    // ------------------------------------------------------------ untouched: the numbers of the base commit (0609a3125)

    [Fact]
    public void Arches_that_overlap_past_the_corner_and_spring_in_from_it_are_as_before()
    {
        var f = F();
        var arch = Arch(f, 0.02, 0.05);
        f.Run("studio.addFeature", new JsonObject { ["id"] = arch, ["feature"] = Polar(4, 0, 0) });
        var body = Assert.Single(f.Session.Geometry(arch)!.Parts).Solid;
        Assert.Equal(0, Measure.OpenEdges(body));
        Assert.Equal(4.831673, Measure.Volume(body), 6);
        Assert.Equal(249, body.Faces.Length);
    }

    [Fact]
    public void A_window_whose_apex_stays_below_the_face_is_as_before()
    {
        var (f, target, cutter) = Window(true, 0.05);
        f.Run("studio.setCutter", new JsonObject { ["ids"] = new JsonArray(cutter), ["cutter"] = true });
        var body = Assert.Single(f.Session.Geometry(target)!.Parts).Solid;
        Assert.Equal(0, Measure.OpenEdges(body));
        Assert.Equal(0.805676, Measure.Volume(body), 6);
        Assert.Equal(29, body.Faces.Length);
    }
}
