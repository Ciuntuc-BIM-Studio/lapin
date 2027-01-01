using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A reference line stays where it is unless its own ends are edited (GitHub #377 and #378, PHSantos's videos). Walls as in the
/// videos: Brick wall 285 (plaster 15, brick 250, air 50, brick 110 core, render 20) drawn on the core's exterior face with
/// Remember reference line, 4 m long, joined at mitred corners.
/// <list type="bullet">
/// <item>#377: a wall's arc rise set to 2 and then back to 0 leaves every wall, and every join, exactly as it was.</item>
/// <item>#378: a flip swaps the wall's faces about its reference line: the line stays, and the joined neighbours keep their own
/// lines (their ends only slide along them to the flipped wall's new axis); a curved wall keeps its centre and its reference arc.</item>
/// </list>
/// </summary>
public sealed class WallReferenceStaysTests
{
    static Vec2 P(JsonNode? n) => new((double)n![0]!, (double)n[1]!);

    static string Brick285(Fixture f) =>
        f.Type("Brick wall 285", ("Pladur", 0.015, false), ("Tijolo", 0.25, false), ("Ar", 0.05, false), ("Tijolo", 0.11, true), ("Reboco", 0.02, false));

    static string Draw(Fixture f, string type, string reference, double x1, double y1, double x2, double y2)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["reference"] = reference, ["rememberReference"] = true };
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    static void Rise(Fixture f, double rise, string id) =>
        f.Run("architecture.setWallArcRise", new JsonObject { ["ids"] = new JsonArray(id), ["rise"] = rise });

    static void Flip(Fixture f, string id) => f.Run("architecture.flipWall", new JsonObject { ["ids"] = new JsonArray(id) });

    static PathCurve Line(Fixture f, string id) => WallReference.LineOf(f.Model, f.Model.Get(id)!)!.Value;

    /// <summary>Every wall's ends and rise, and every join between them (who, which ends, style).</summary>
    static string Snapshot(Fixture f, IEnumerable<string> ids)
    {
        var parts = new List<string>();
        foreach (var id in ids)
        {
            var w = f.Model.Get(id)!;
            var (s, e) = (P(w.Attrs["start"]), P(w.Attrs["end"]));
            parts.Add($"{id}: {s.X:F6},{s.Y:F6} {e.X:F6},{e.Y:F6} arc {w.NumOrNull(PathCurve.Key) ?? 0:F6}");
            foreach (var r in Joins.Of(f.Model, id).OrderBy(r => r.Id))
                parts.Add($"  {r.Relating}/{r.Attrs?["relatingConnection"]} {r.Related[0]}/{r.Attrs?["relatedConnection"]} {r.Attrs?["style"]}");
        }
        return string.Join("\n", parts);
    }

    static void Same(string a, string b) => Assert.Equal(a.Split('\n'), b.Split('\n'));

    /// <summary>The square of the video drawn clockwise (top, right, bottom, left), each wall 4 m, closed.</summary>
    static string[] Square(Fixture f, string type, string reference) =>
    [
        Draw(f, type, reference, 0, 4, 4, 4),
        Draw(f, type, reference, 4, 4, 4, 0),
        Draw(f, type, reference, 4, 0, 0, 0),
        Draw(f, type, reference, 0, 0, 0, 4),
    ];

    [Theory]
    [InlineData("coreExterior")]
    [InlineData("coreInterior")]
    [InlineData("exteriorFace")]
    [InlineData("interiorFace")]
    [InlineData("coreCentre")]
    public void A_rise_of_2_set_back_to_0_leaves_every_wall_and_join_as_it_was(string reference)
    {
        var f = new Fixture();
        var walls = Square(f, Brick285(f), reference);
        var before = Snapshot(f, walls);
        Rise(f, 2, walls[1]);
        Assert.NotEqual(before, Snapshot(f, walls));
        Rise(f, 0, walls[1]);
        Same(before, Snapshot(f, walls));
    }

    [Fact]
    public void An_open_U_as_in_the_video_comes_back_too_and_a_rise_of_0_on_a_straight_wall_changes_nothing()
    {
        var f = new Fixture();
        var type = Brick285(f);
        string[] walls = [Draw(f, type, "coreExterior", 0, 4, 4, 4), Draw(f, type, "coreExterior", 4, 4, 4, 0), Draw(f, type, "coreExterior", 4, 0, 0, 0)];
        var before = Snapshot(f, walls);
        Rise(f, 0, walls[1]);
        Same(before, Snapshot(f, walls));
        Rise(f, 2, walls[1]);
        Rise(f, 1, walls[1]);
        Rise(f, 0, walls[1]);
        Same(before, Snapshot(f, walls));
    }

    /// <summary>The reference line as an unbounded line: a point on it and its direction (sign-free), to 1e-6.</summary>
    static void SameLine(PathCurve a, PathCurve b)
    {
        var d = (a.End - a.Start).Normalized();
        Assert.Equal(0, Math.Abs(Vec2.Cross(d, (b.End - b.Start).Normalized())), 6);
        Assert.Equal(0, Vec2.Cross(d, b.Start - a.Start), 6);
    }

    static (Vec2 Far, Vec2 Dir) Neighbour(Fixture f, string id, Vec2 corner)
    {
        var w = f.Model.Get(id)!;
        var (s, e) = (P(w.Attrs["start"]), P(w.Attrs["end"]));
        var far = (s - corner).Length > (e - corner).Length ? s : e;
        var near = far == s ? e : s;
        return (far, (near - far).Normalized());
    }

    [Theory]
    [InlineData("coreExterior")]
    [InlineData("exteriorFace")]
    [InlineData("interiorFace")]
    public void A_flipped_straight_wall_keeps_its_line_and_its_neighbours_keep_theirs(string reference)
    {
        var f = new Fixture();
        var type = Brick285(f);
        // A U whose bottom leg leans (not square to the flipped wall): its end must slide along it, not be pushed across it.
        string[] walls = [Draw(f, type, reference, 0, 4, 4, 4), Draw(f, type, reference, 4, 4, 4, 0), Draw(f, type, reference, 4, 0, 0, -1)];
        var line = Line(f, walls[1]);
        var top = Neighbour(f, walls[0], new Vec2(4, 4));
        var bottom = Neighbour(f, walls[2], new Vec2(4, 0));
        var before = Snapshot(f, walls);
        Flip(f, walls[1]);
        SameLine(line, Line(f, walls[1]));
        foreach (var (id, was) in new[] { (walls[0], top), (walls[2], bottom) })
        {
            var now = Neighbour(f, id, line.Start);
            Assert.Equal(0, (now.Far - was.Far).Length, 9);
            Assert.Equal(0, Math.Abs(Vec2.Cross(now.Dir, was.Dir)), 9);
            Assert.True(Vec2.Dot(now.Dir, was.Dir) > 0);
        }
        // Still joined, end to end, and flipped back everything is as it was.
        Assert.Equal(2, Joins.Of(f.Model, walls[1]).Count());
        Flip(f, walls[1]);
        Same(before, Snapshot(f, walls));
    }

    [Fact]
    public void A_flipped_curved_wall_keeps_its_centre_and_reference_arc_and_its_neighbours_their_lines()
    {
        var f = new Fixture();
        var type = Brick285(f);
        string[] walls = [Draw(f, type, "coreExterior", 0, 4, 4, 4), Draw(f, type, "coreExterior", 4, 4, 4, 0), Draw(f, type, "coreExterior", 4, 0, 0, 0)];
        Rise(f, 1, walls[1]);
        var arc = Line(f, walls[1]);
        var top = Neighbour(f, walls[0], arc.Start);
        var bottom = Neighbour(f, walls[2], arc.End);
        var before = Snapshot(f, walls);
        Flip(f, walls[1]);
        var now = Line(f, walls[1]);
        Assert.Equal(0, (now.Centre - arc.Centre).Length, 6);
        Assert.Equal(arc.Radius, now.Radius, 6);
        Assert.Equal(Math.Sign(arc.Rise), Math.Sign(now.Rise));
        Assert.Equal(0, (PathCurve.Of(f.Model.Get(walls[1])!).Centre - arc.Centre).Length, 6);
        foreach (var (id, was, corner) in new[] { (walls[0], top, arc.Start), (walls[2], bottom, arc.End) })
        {
            var n = Neighbour(f, id, corner);
            Assert.Equal(0, (n.Far - was.Far).Length, 9);
            Assert.Equal(0, Math.Abs(Vec2.Cross(n.Dir, was.Dir)), 9);
        }
        Flip(f, walls[1]);
        Same(before, Snapshot(f, walls));
    }

    // ------------------------------------------------------------ #377, the type edited (PHSantos's third video)

    /// <summary>The type's layers rewritten through its own edit (Change wall type): one layer <paramref name="index"/> made <paramref name="thickness"/> thick.</summary>
    static void Widen(Fixture f, string type, int index, double thickness)
    {
        (string M, double T, bool C)[] layers = [("Pladur", 0.015, false), ("Tijolo", 0.25, false), ("Ar", 0.05, false), ("Tijolo", 0.11, true), ("Reboco", 0.02, false)];
        layers[index] = layers[index] with { T = thickness };
        f.Run("architecture.updateWallType", new JsonObject
        {
            ["id"] = type,
            ["layers"] = new JsonArray(layers.Select(l => (JsonNode)new JsonObject { ["material"] = l.M, ["thickness"] = l.T, ["core"] = l.C }).ToArray()),
        });
    }

    /// <summary>Joined end to end, the two walls' axes still meet: the corner stays closed.</summary>
    static void Closed(Fixture f, string a, string b)
    {
        var (wa, wb) = (f.Model.Get(a)!, f.Model.Get(b)!);
        Vec2[] ea = [P(wa.Attrs["start"]), P(wa.Attrs["end"])], eb = [P(wb.Attrs["start"]), P(wb.Attrs["end"])];
        Assert.Equal(0, ea.SelectMany(x => eb.Select(y => (x - y).Length)).Min(), 9);
    }

    /// <summary>The line the wall keeps (its axis when it keeps none, the core's centre) and its length along it as its joins leave it (GitHub #207).</summary>
    static (PathCurve Line, double Length) Kept(Fixture f, string id)
    {
        var w = f.Model.Get(id)!;
        var along = WallReference.LengthAlong(f.Model, f.Session.Catalog.Get<IPathElements>(), w);
        return (WallReference.LineOf(f.Model, w) ?? PathCurve.Of(w), along?.Length ?? PathCurve.Of(w).Length);
    }

    [Theory]
    [InlineData("coreExterior", 0)]
    [InlineData("coreExterior", 3)]
    [InlineData("coreExterior", 4)]
    [InlineData("exteriorFace", 0)]
    [InlineData("exteriorFace", 4)]
    [InlineData("interiorFace", 0)]
    [InlineData("interiorFace", 4)]
    [InlineData("coreCentre", 3)]
    public void A_layer_widened_in_the_type_leaves_every_reference_line_and_its_length_where_it_was(string reference, int layer)
    {
        var f = new Fixture();
        var type = Brick285(f);
        var walls = Square(f, type, reference);
        var kept = walls.Select(w => Kept(f, w)).ToArray();
        var before = Snapshot(f, walls);
        Widen(f, type, layer, 0.06);
        for (var i = 0; i < walls.Length; i++)
        {
            var now = Kept(f, walls[i]);
            SameLine(kept[i].Line, now.Line);
            Assert.Equal(kept[i].Length, now.Length, 6);
            Closed(f, walls[i], walls[(i + 1) % walls.Length]);
        }
        Assert.All(walls, w => Assert.Equal(2, Joins.Of(f.Model, w).Count()));
        f.Session.Undo();
        Same(before, Snapshot(f, walls));
    }

    [Fact]
    public void A_T_keeps_its_lines_when_the_type_gets_wider_and_back_again()
    {
        var f = new Fixture();
        var type = Brick285(f);
        string[] walls = [Draw(f, type, "coreExterior", 0, 4, 8, 4), Draw(f, type, "coreExterior", 4, 0, 4, 4)];
        var kept = walls.Select(w => Kept(f, w)).ToArray();
        var before = Snapshot(f, walls);
        Widen(f, type, 0, 0.08);
        for (var i = 0; i < walls.Length; i++)
        {
            SameLine(kept[i].Line, Kept(f, walls[i]).Line);
            // The crossbar's length along its line; the stem's stops at the crossbar's face, which has moved by the wider layer.
            if (i == 0) Assert.Equal(kept[i].Length, Kept(f, walls[i]).Length, 6);
        }
        Widen(f, type, 0, 0.015);
        Same(before, Snapshot(f, walls));
    }
}
