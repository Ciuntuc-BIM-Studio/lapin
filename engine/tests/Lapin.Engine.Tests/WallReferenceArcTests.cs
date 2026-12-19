using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A curved wall's arc rise measured on the reference line it keeps (GitHub #233): the rise typed in Properties is the reference
/// arc's, off the reference line's own chord, and the reference line's ends stay where they are; the axis, concentric with it,
/// follows. A rise of 3 on a 6 m reference line drawn on the exterior face is a half circle of radius exactly 3 whose centre is
/// the middle of the line. The wall keeps storing its axis's rise (the `arc` attribute, as IFC's Axis and every join read it), so
/// projects saved before open unchanged. The wall: 100 mm of insulation outside, a 250 mm core, 15 mm of plaster (the exterior face
/// 0.225 right of the axis).
/// </summary>
public class WallReferenceArcTests
{
    static Vec2 P(JsonNode? n) => new((double)n![0]!, (double)n[1]!);

    static string ThreeLayers(Fixture f) => f.Type("Insulated 365", ("Insulation", 0.1, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));

    static string Draw(Fixture f, string type, string reference, double x1, double y1, double x2, double y2)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["reference"] = reference, ["rememberReference"] = true };
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    static PathCurve Line(Fixture f, string id) => WallReference.LineOf(f.Model, f.Model.Get(id)!)!.Value;

    static void Rise(Fixture f, double rise, params string[] ids) =>
        f.Run("architecture.setWallArcRise", new JsonObject { ["ids"] = new JsonArray(ids.Select(i => (JsonNode)i).ToArray()), ["rise"] = rise });

    [Fact]
    public void A_rise_of_3_on_a_6_m_reference_line_is_a_half_circle_of_radius_3_centred_on_it()
    {
        var f = new Fixture();
        var id = Draw(f, ThreeLayers(f), "exteriorFace", 0, 0, 6, 0);
        Rise(f, 3, id);
        var line = Line(f, id);
        // The reference line's ends stay where they were drawn; its arc rises 3 off them: radius 3, centred on the line's middle.
        Assert.Equal(0, (line.Start - new Vec2(0, 0)).Length, 9);
        Assert.Equal(0, (line.End - new Vec2(6, 0)).Length, 9);
        Assert.Equal(3, line.Rise, 9);
        Assert.Equal(3, line.Radius, 9);
        Assert.Equal(0, (line.Centre - new Vec2(3, 0)).Length, 9);
        Assert.Equal(Math.PI * 3, (double)f.Session.Query("architecture.wallReferenceLength", new JsonObject { ["id"] = id })!["length"]!, 6);
        // The axis is concentric with it, 0.225 off (the exterior, right as drawn, inside the curve): what the wall stores, as before.
        var axis = PathCurve.Of(f.Model.Get(id)!);
        Assert.Equal(0, (axis.Centre - new Vec2(3, 0)).Length, 9);
        Assert.Equal(3.225, axis.Radius, 9);
        Assert.Equal(axis.Rise, f.Model.Get(id)!.Num(PathCurve.Key), 9);
        // The Properties panel reads the reference arc's rise.
        var props = new JsonObject();
        new WallReference.Props().Add(f.Model.Get(id)!, f.Model, props);
        Assert.Equal(3, (double)props["referenceAxis"]!["arc"]!, 9);
    }

    [Fact]
    public void Back_to_straight_the_reference_line_keeps_its_ends_and_each_change_is_one_undo_step()
    {
        var f = new Fixture();
        var id = Draw(f, ThreeLayers(f), "exteriorFace", 0, 0, 6, 0);
        var before = f.Model.Get(id)!.Attrs.ToJsonString();
        Rise(f, 2, id);
        Assert.Equal(2, Line(f, id).Rise, 9);
        Rise(f, 0, id);
        var line = Line(f, id);
        Assert.False(line.IsArc);
        Assert.Equal(0, (line.Start - new Vec2(0, 0)).Length, 9);
        Assert.Equal(0, (line.End - new Vec2(6, 0)).Length, 9);
        Assert.Null(f.Model.Get(id)!.Attrs[PathCurve.Key]);
        f.Session.Undo();
        Assert.Equal(2, Line(f, id).Rise, 9);
        f.Session.Undo();
        Assert.Equal(before, f.Model.Get(id)!.Attrs.ToJsonString());
    }

    [Fact]
    public void A_wall_without_a_reference_line_rises_off_its_axis_as_before_and_several_walls_take_it_at_once()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        var plain = f.Wall(0, 10, 6, 10, type);
        var kept = Draw(f, type, "exteriorFace", 0, 0, 6, 0);
        Rise(f, 1.5, plain, kept);
        var axis = PathCurve.Of(f.Model.Get(plain)!);
        Assert.Equal(1.5, axis.Rise, 9);
        Assert.Equal(0, (axis.Start - new Vec2(0, 10)).Length, 9);
        Assert.Equal(0, (axis.End - new Vec2(6, 10)).Length, 9);
        Assert.Equal(1.5, Line(f, kept).Rise, 9);
        Assert.Throws<CommandException>(() => f.Run("architecture.setWallArcRise", new JsonObject { ["ids"] = new JsonArray(), ["rise"] = 1 }));
        Assert.Throws<CommandException>(() => Rise(f, 100, kept));
    }

    [Fact]
    public void A_curved_wall_saved_before_keeps_its_axis_rise_and_its_reference_arc()
    {
        var f = new Fixture();
        var id = Draw(f, ThreeLayers(f), "exteriorFace", 0, 0, 6, 0);
        // As an older build left it: the rise typed into the axis (element.update), the reference arc derived from it.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(id), ["attrs"] = new JsonObject { [PathCurve.Key] = 3 } });
        var axis = PathCurve.Of(f.Model.Get(id)!);
        Assert.Equal(3, axis.Rise, 9);
        Assert.Equal(0.225, Math.Abs(Line(f, id).Radius - axis.Radius), 9);
    }

    [Fact]
    public void A_joined_wall_keeps_its_corner_as_its_reference_arc_changes()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        var south = Draw(f, type, "exteriorFace", 0, 0, 6, 0);
        var east = Draw(f, type, "exteriorFace", 6, 0, 6, 4);
        Rise(f, 1, south);
        // The joined neighbour's end goes with the curved wall's: the two still meet.
        Assert.Equal(0, (P(f.Model.Get(south)!.Attrs["end"]) - P(f.Model.Get(east)!.Attrs["start"])).Length, 9);
        Assert.Equal(1, Line(f, south).Rise, 9);
    }

    /// <summary>
    /// The reporter's follow-up on #233 (a video): a wall joined at both ends into a C, its reference line on its core's exterior
    /// face, Length 2 m, given a rise of 1. It rose off its axis's ends, set off onto the line (2.11 m apart past the corners), so its
    /// arc's radius was 1.057 and its Length 3.206, not a half circle of radius 1 (π). It now bends the line between its ends as
    /// the joins leave them, the 2 m that Length shows.
    /// </summary>
    [Theory]
    [InlineData("coreExterior")]
    [InlineData("exteriorFace")]
    [InlineData("interiorFace")]
    public void A_rise_on_a_wall_joined_at_both_ends_bends_the_reference_length_Properties_shows(string reference)
    {
        var f = new Fixture();
        var type = f.Type("Brick wall 285", ("Pladur", 0.015, false), ("Tijolo", 0.25, false), ("Ar", 0.05, false), ("Tijolo", 0.11, true), ("Reboco", 0.02, false));
        Draw(f, type, reference, -3, 2, 0, 2);
        var id = Draw(f, type, reference, 0, 2, 0, 0);
        Draw(f, type, reference, 0, 0, -3, 0);
        double Len() => (double)f.Session.Query("architecture.wallReferenceLength", new JsonObject { ["id"] = id })!["length"]!;
        var before = Len();
        Rise(f, before / 2, id);
        var line = Line(f, id);
        Assert.Equal(before / 2, line.Radius, 6);
        Assert.Equal(Math.PI * before / 2, Len(), 6);
        Assert.Equal(before / 2, line.Rise, 6);
    }
}
