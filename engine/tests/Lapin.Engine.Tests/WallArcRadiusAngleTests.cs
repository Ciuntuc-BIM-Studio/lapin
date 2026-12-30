using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A curved wall's radius and angle (GitHub #387): Properties shows Arc radius (at the reference line the wall keeps, else at
/// its axis) and Arc angle (degrees), both derived from the stored axis; typed, each keeps the arc's centre. A radius moves both
/// ends radially (the angle kept, the joined neighbours' ends following); an angle turns the end along the circle (the radius
/// kept), or the start when only it is free, a joined end that moves letting go as a curved wall's length typed does. One undo
/// step each, the wall's id kept. The wall: 100 mm of insulation outside, a 250 mm core, 15 mm of plaster (its exterior face
/// 0.225 right of the axis).
/// </summary>
public class WallArcRadiusAngleTests
{
    static Vec2 P(JsonNode? n) => new((double)n![0]!, (double)n[1]!);

    static string ThreeLayers(Fixture f) => f.Type("Insulated 365", ("Insulation", 0.1, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));

    static string Draw(Fixture f, string type, string reference, double x1, double y1, double x2, double y2)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["reference"] = reference, ["rememberReference"] = true };
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    static JsonArray Ids(params string[] ids) => new(ids.Select(i => (JsonNode)i).ToArray());
    static void Rise(Fixture f, double rise, params string[] ids) => f.Run("architecture.setWallArcRise", new JsonObject { ["ids"] = Ids(ids), ["rise"] = rise });
    static void Radius(Fixture f, double radius, params string[] ids) => f.Run("architecture.setWallArcRadius", new JsonObject { ["ids"] = Ids(ids), ["radius"] = radius });
    static void Angle(Fixture f, double angle, params string[] ids) => f.Run("architecture.setWallArcAngle", new JsonObject { ["ids"] = Ids(ids), ["angle"] = angle });

    static PathCurve Line(Fixture f, string id) => WallReference.LineOf(f.Model, f.Model.Get(id)!) ?? PathCurve.Of(f.Model.Get(id)!);
    static PathCurve Axis(Fixture f, string id) => PathCurve.Of(f.Model.Get(id)!);

    static JsonObject Props(Fixture f, string id)
    {
        var props = new JsonObject();
        new WallArc.Props().Add(f.Model.Get(id)!, f.Model, props);
        return props;
    }

    static double Deg(PathCurve c) => c.Sweep * 180 / Math.PI;

    [Fact]
    public void Properties_reads_the_radius_at_the_reference_line_and_the_angle()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        var kept = Draw(f, type, "exteriorFace", 0, 0, 6, 0);
        Rise(f, 3, kept);
        var p = Props(f, kept);
        Assert.Equal(3, (double)p["arcRadius"]!, 9);
        Assert.Equal(180, (double)p["arcAngle"]!, 9);
        // A wall with no reference line of its own: its axis's radius; 1.5 off a 6 m chord is r 3.75, 4·atan(0.5) radians.
        var plain = f.Wall(0, 10, 6, 10, type);
        Rise(f, 1.5, plain);
        p = Props(f, plain);
        Assert.Equal(3.75, (double)p["arcRadius"]!, 9);
        Assert.Equal(4 * Math.Atan(0.5) * 180 / Math.PI, (double)p["arcAngle"]!, 9);
        // A straight wall says neither.
        var straight = f.Wall(0, 20, 6, 20, type);
        Assert.False(Props(f, straight).ContainsKey("arcRadius"));
        Assert.False(Props(f, straight).ContainsKey("arcAngle"));
    }

    [Fact]
    public void A_radius_typed_keeps_the_centre_and_the_angle_its_ends_moving_radially_in_one_undo_step()
    {
        var f = new Fixture();
        var id = Draw(f, ThreeLayers(f), "exteriorFace", 0, 0, 6, 0);
        Rise(f, 3, id);
        var before = f.Model.Get(id)!.Attrs.ToJsonString();
        var (c0, deg0) = (Line(f, id).Centre, Deg(Line(f, id)));
        Radius(f, 4.5, id);
        var line = Line(f, id);
        Assert.Equal(4.5, line.Radius, 9);
        Assert.Equal(0, (line.Centre - c0).Length, 9);
        Assert.Equal(deg0, Deg(line), 9);
        // Radially: the half circle's ends from (0,0) and (6,0) to 1.5 further out from the centre (3,0).
        Assert.Equal(0, (line.Start - new Vec2(-1.5, 0)).Length, 9);
        Assert.Equal(0, (line.End - new Vec2(7.5, 0)).Length, 9);
        // The axis concentric, 0.225 inside it; the wall keeps its id.
        Assert.Equal(4.725, Axis(f, id).Radius, 9);
        Assert.Equal(4.5, (double)Props(f, id)["arcRadius"]!, 9);
        f.Session.Undo();
        Assert.Equal(before, f.Model.Get(id)!.Attrs.ToJsonString());
    }

    [Fact]
    public void A_radius_typed_on_a_joined_wall_brings_its_neighbours_ends_along()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        var south = Draw(f, type, "exteriorFace", 0, 0, 6, 0);
        var east = Draw(f, type, "exteriorFace", 6, 0, 6, 4);
        Rise(f, 1, south);
        var c0 = Line(f, south).Centre;
        Radius(f, Line(f, south).Radius + 1, south);
        Assert.Equal(0, (Line(f, south).Centre - c0).Length, 9);
        Assert.Equal(0, (P(f.Model.Get(south)!.Attrs["end"]) - P(f.Model.Get(east)!.Attrs["start"])).Length, 9);
        Assert.Single(Joins.Of(f.Model, south));
    }

    [Fact]
    public void An_angle_typed_turns_the_end_along_the_circle_the_centre_and_radius_kept()
    {
        var f = new Fixture();
        var id = Draw(f, ThreeLayers(f), "exteriorFace", 0, 0, 6, 0);
        Rise(f, 3, id);
        var (c0, r0, s0) = (Line(f, id).Centre, Line(f, id).Radius, Line(f, id).Start);
        Angle(f, 90, id);
        var line = Line(f, id);
        Assert.Equal(90, Deg(line), 6);
        Assert.Equal(r0, line.Radius, 6);
        Assert.Equal(0, (line.Centre - c0).Length, 6);
        Assert.Equal(0, (line.Start - s0).Length, 9);
        // Bulging left of (0,0) → (6,0), i.e. through (3,3): a quarter turn ends at the top, (3,3).
        Assert.Equal(0, (line.End - new Vec2(3, 3)).Length, 6);
        // Past a half circle too, on the same circle.
        Angle(f, 270, id);
        line = Line(f, id);
        Assert.Equal(270, Deg(line), 6);
        Assert.Equal(0, (line.Centre - c0).Length, 6);
        Assert.Equal(0, (line.End - new Vec2(3, -3)).Length, 6);
        Assert.Equal(270, (double)Props(f, id)["arcAngle"]!, 6);
        f.Session.Undo();
        Assert.Equal(90, Deg(Line(f, id)), 6);
    }

    [Fact]
    public void An_angle_typed_moves_the_free_start_when_only_the_end_is_joined_the_corner_kept()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        var south = Draw(f, type, "exteriorFace", 0, 0, 6, 0);
        var east = Draw(f, type, "exteriorFace", 6, 0, 6, 4);
        Rise(f, 1, south);
        var (endBefore, eastBefore) = (Axis(f, south).End, f.Model.Get(east)!.Attrs.ToJsonString());
        var c0 = Axis(f, south).Centre;
        Angle(f, Deg(Axis(f, south)) + 20, south);
        Assert.Equal(0, (Axis(f, south).End - endBefore).Length, 9);
        Assert.Equal(0, (Axis(f, south).Centre - c0).Length, 6);
        Assert.Equal(eastBefore, f.Model.Get(east)!.Attrs.ToJsonString());
        Assert.Single(Joins.Of(f.Model, south));
    }

    [Fact]
    public void Joined_at_both_ends_the_end_turns_and_lets_go_of_the_wall_joined_there()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        Draw(f, type, "exteriorFace", 0, 4, 0, 0);
        var south = Draw(f, type, "exteriorFace", 0, 0, 6, 0);
        var east = Draw(f, type, "exteriorFace", 6, 0, 6, 4);
        Rise(f, 1, south);
        Assert.Equal(2, Joins.Of(f.Model, south).Count());
        var (startBefore, eastBefore) = (Axis(f, south).Start, f.Model.Get(east)!.Attrs.ToJsonString());
        // Shorter by 30°: the end turns back along the circle, away from the east wall, which stays where it was.
        Angle(f, Deg(Axis(f, south)) - 30, south);
        Assert.Equal(0, (Axis(f, south).Start - startBefore).Length, 9);
        Assert.Equal(eastBefore, f.Model.Get(east)!.Attrs.ToJsonString());
        Assert.DoesNotContain(Joins.Of(f.Model, south), j => Joins.Other(j, south) == east);
    }

    [Fact]
    public void Straight_walls_and_values_out_of_range_are_refused()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        var straight = f.Wall(0, 0, 6, 0, type);
        Assert.Throws<CommandException>(() => Radius(f, 3, straight));
        Assert.Throws<CommandException>(() => Angle(f, 90, straight));
        var id = Draw(f, type, "exteriorFace", 0, 10, 6, 10);
        Rise(f, 3, id);
        Assert.Throws<CommandException>(() => Angle(f, 0, id));
        Assert.Throws<CommandException>(() => Angle(f, 360, id));
        Assert.Throws<CommandException>(() => Radius(f, 0, id));
        // At its axis, the wall 0.365 thick about it: a radius of 0.1 would put its inner face past the centre.
        var plain = f.Wall(0, 20, 6, 20, type);
        Rise(f, 1, plain);
        Assert.Throws<CommandException>(() => Radius(f, 0.1, plain));
        Assert.Throws<CommandException>(() => f.Run("architecture.setWallArcAngle", new JsonObject { ["ids"] = new JsonArray(), ["angle"] = 90 }));
    }
}
