using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The finish painter on a wall whose thickness varies along its length (forum topic 370, decisions 2170–2172): the slanted
/// side is the face painted, so the finish lies on it all along, its openings where they are on it, and at an outer corner
/// it meets the next wall's finish with nothing missing and nothing twice, whatever the angle the slant leaves there.
/// </summary>
public class FinishZoneTaperedWallTests
{
    const double Length = 5, Height = 3;
    const double Etics = 0.005 + 0.10 + 0.01;

    static string Library(Fixture f, string name) => (string)f.Run("architecture.surfaceFinishTypeFromLibrary", new JsonObject { ["name"] = name })!["id"]!;
    static void Wedge(Fixture f, string id, double end) =>
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { [WallWedge.Key] = end } });
    static string Paint(Fixture f, string host, string face, string type) =>
        (string)f.Run("architecture.paintFinish", new JsonObject { ["hostId"] = host, ["face"] = face, ["whole"] = true, ["finishType"] = type })!["id"]!;
    static List<Solid> Solids(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Select(p => p.Solid).ToList();
    static double Volume(Fixture f, string id) => Solids(f, id).Sum(Measure.Volume);
    static double Net(Fixture f, string id) =>
        f.Session.Quantities(id).Single(q => q.Name == "Qto_CoveringBaseQuantities").Quantities.Single(q => q.Name == "NetArea").Value;
    static ISolidBooleans Booleans(Fixture f) => f.Session.Catalog.Get<ISolidBooleans>()!;

    // A 600 mm stone wall along x, 0.4 m thick at its end: its right face (y = −0.3) stays, its left one y = 0.3 − 0.04·x.
    static double LeftFace(double x) => 0.3 - 0.04 * x;
    static readonly double Cos = 1 / Math.Sqrt(1 + 0.04 * 0.04);
    /// <summary>How far a point lies out of the slanted left face, normal to it.</summary>
    static double OutOfLeft(Vec3 p) => (p.Y - LeftFace(p.X)) * Cos;

    [Fact]
    public void A_finish_on_the_slanted_side_of_a_tapered_wall_lies_on_it_all_along()
    {
        var f = new Fixture();
        var w = f.Wall(0, 0, Length, 0, f.Type("Stone 600", ("Stone", 0.6, true)), height: Height);
        Wedge(f, w, 0.4);
        var plaster = Paint(f, w, "Face.Left", Library(f, "Lime plaster 25"));
        // Every point of the plaster from the face out by its 25 mm, measured normal to the face, from one end to the other.
        var v = Solids(f, plaster).SelectMany(s => s.Vertices).ToList();
        Assert.All(v, p => Assert.True(Math.Abs(OutOfLeft(p)) < 1e-6 || Math.Abs(OutOfLeft(p) - 0.025) < 1e-6, $"{p} is {OutOfLeft(p):0.######} m out of the face"));
        Assert.Contains(v, p => Math.Abs(p.X) < 1e-6 && Math.Abs(p.Y - 0.3) < 1e-6);
        Assert.Contains(v, p => Math.Abs(p.X - Length) < 1e-6 && Math.Abs(p.Y - 0.1) < 1e-6);
        // Its area the slanted face's: as long as it is, by the wall's height.
        var side = Length / Cos;
        Assert.Equal(side * Height, Net(f, plaster), 6);
        Assert.Equal(side * Height * 0.025, Volume(f, plaster), 6);
        // The straight side, as before.
        var render = Paint(f, w, "Face.Right", Library(f, "Lime plaster 25"));
        Assert.Equal(Length * Height, Net(f, render), 6);
        Assert.All(Solids(f, render).SelectMany(s => s.Vertices), p => Assert.True(p.Y is > -0.325 - 1e-6 and < -0.3 + 1e-6));
    }

    [Fact]
    public void An_opening_in_a_tapered_wall_is_cut_out_of_the_finish_where_it_is_on_the_slanted_side()
    {
        var f = new Fixture();
        var w = f.Wall(0, 0, Length, 0, f.Type("Stone 600", ("Stone", 0.6, true)), height: Height);
        f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = w, ["along"] = 3.5, ["width"] = 1.2, ["height"] = 1.2, ["sill"] = 0.9 });
        Wedge(f, w, 0.4);
        var plaster = Paint(f, w, "Face.Left", Library(f, "Lime plaster 25"));
        var side = Length / Cos;
        Assert.Equal(side * Height - 1.2 / Cos * 1.2, Net(f, plaster), 6);
        // The hole's sides at 2.9 and 4.1 along the axis, on the slanted face.
        var v = Solids(f, plaster).SelectMany(s => s.Vertices).ToList();
        Assert.Contains(v, p => Math.Abs(p.X - 2.9) < 1e-6 && Math.Abs(p.Y - LeftFace(2.9)) < 1e-6 && Math.Abs(p.Z - 0.9) < 1e-6);
        Assert.Contains(v, p => Math.Abs(p.X - 4.1) < 1e-6 && Math.Abs(p.Y - LeftFace(4.1)) < 1e-6 && Math.Abs(p.Z - 2.1) < 1e-6);
        // Nothing of the finish inside the wall.
        foreach (var part in f.Session.Geometry(w)!.Parts)
        {
            var inside = Booleans(f).Intersection(Solids(f, plaster).Single(), part.Solid, "x");
            Assert.True(inside == null || Measure.Volume(inside) < 1e-9);
        }
    }

    [Fact]
    public void At_an_outer_corner_the_finishes_of_a_tapered_wall_and_a_plain_one_meet_with_no_gap_and_no_overlap()
    {
        var f = new Fixture();
        var stone = f.Type("Stone 600", ("Stone", 0.6, true));
        var brick = f.Type("Brick 300", ("Brick", 0.3, true));
        // A along x with its left face slanted; B up from A's end, its right face outside: A's left face and B's right one
        // are the outside of the corner when B goes down (−y): B from (5, 0) to (5, −4).
        var a = f.Wall(0, 0, Length, 0, stone, height: Height);
        var b = f.Wall(Length, 0, Length, -4, brick, height: Height);
        Wedge(f, a, 0.4);
        var etics = Library(f, "ETICS EPS 100");
        var za = Paint(f, a, "Face.Left", etics);
        // B runs down: its left side faces +x, the corner's outside.
        var zb = Paint(f, b, "Face.Left", etics);
        var sa = Solids(f, za);
        var sb = Solids(f, zb);
        // No overlap: each layer of the two together is as big as the two apart.
        for (var i = 0; i < sa.Count; i++)
        {
            var union = Booleans(f).Union([sa[i], sb[i]], "union")!;
            Assert.Equal(Measure.Volume(sa[i]) + Measure.Volume(sb[i]), Measure.Volume(union), 6);
        }
        // No gap: the outer corner of the render, where A's slanted outer line and B's outer line (x = 5.15 + 0.115) cross,
        // is a corner of both, at every layer boundary out to the render's face.
        var xb = Length + 0.15 + Etics;
        var corner = new Vec2(xb, LeftFace(xb) + Etics / Cos);
        Assert.Contains(sa.SelectMany(s => s.Vertices), p => (p.Xy - corner).Length < 1e-6);
        Assert.Contains(sb.SelectMany(s => s.Vertices), p => (p.Xy - corner).Length < 1e-6);
        // And where the two faces meet, both start from the same point.
        var inner = new Vec2(Length + 0.15, LeftFace(Length + 0.15));
        Assert.Contains(sa.SelectMany(s => s.Vertices), p => (p.Xy - inner).Length < 1e-6);
        Assert.Contains(sb.SelectMany(s => s.Vertices), p => (p.Xy - inner).Length < 1e-6);
    }

    [Fact]
    public void A_corner_stays_joined_when_the_taper_takes_the_slanted_face_past_the_axis_and_its_finish_stays_outside_the_walls()
    {
        // The forum's file: walls drawn on their axes, joined at their tips, then one made 100 mm thick at its end with its inner
        // face kept: its outer face crosses its axis before the corner, so the corner's point lies outside its body there.
        var f = new Fixture();
        f.Run("element.setJoinCapture", new JsonObject { ["project"] = 0.02 });
        var brick = f.Type("Brick 300", ("Brick", 0.3, true));
        var a = f.Wall(0, 0, 0, 8, brick, height: Height);
        var b = f.Wall(0, 8, 6, 8, brick, height: Height);
        Wedge(f, a, 0.1);
        // A's outer (left, −x) face: x = −0.15 + 0.025·y, at the corner +0.05, past the axis.
        Assert.Null(f.Session.Geometry(a)!.Diagnostics);
        Assert.Null(f.Session.Geometry(b)!.Diagnostics);
        var etics = Library(f, "ETICS EPS 100");
        var za = Paint(f, a, "Face.Left", etics);
        var zb = Paint(f, b, "Face.Left", etics);
        var walls = new[] { a, b }.SelectMany(w => Solids(f, w)).ToList();
        foreach (var z in new[] { za, zb })
            foreach (var s in Solids(f, z))
                foreach (var w in walls)
                    Assert.True(Booleans(f).Intersection(s, w, "x") is not { } i || Measure.Volume(i) < 1e-9, $"{z} runs into a wall");
        // B's wall runs on to A's slanted outer face: nothing of it out past that face.
        Assert.All(Solids(f, b).SelectMany(s => s.Vertices), p => Assert.True(p.X >= -0.15 + 0.025 * p.Y - 1e-6, $"{p} of B is out past A's face"));
        var (sa, sb) = (Solids(f, za), Solids(f, zb));
        // One piece each, layer by layer: the corner wall, drawn to A's axis, is no wall reaching out of A's face to split it at.
        Assert.Equal(3, sa.Count);
        Assert.Equal(3, sb.Count);
        for (var i = 0; i < sa.Count; i++)
            Assert.Equal(Measure.Volume(sa[i]) + Measure.Volume(sb[i]), Measure.Volume(Booleans(f).Union([sa[i], sb[i]], "union")!), 6);
    }
}
