using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A wall's length along its reference line (GitHub #207): a wall drawn on its exterior face keeps its axis on its core's
/// centre, so where it is mitred at a corner its axis is shorter than the face it was drawn on, and Length (the axis's) is
/// not the number typed. "Length along reference line" is that face's length as the joins leave it (to the corner where the
/// faces meet), and a curved wall's the reference arc's. Length itself, and the quantities, keep their meaning. The wall:
/// 100 mm of insulation outside (its first layer, the right as drawn), a 250 mm core and 15 mm of plaster inside (365 mm);
/// the exterior face is 0.225 right of the axis, the interior face 0.140 left of it.
/// </summary>
public class WallReferenceLengthTests
{
    static Vec2 P(JsonNode? n) => new((double)n![0]!, (double)n[1]!);

    static string ThreeLayers(Fixture f) => f.Type("Insulated 365", ("Insulation", 0.1, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));

    static string Draw(Fixture f, string type, string reference, double x1, double y1, double x2, double y2, JsonObject? more = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["reference"] = reference, ["rememberReference"] = true };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    static JsonNode? Ask(Fixture f, string id) => f.Session.Query("architecture.wallReferenceLength", new JsonObject { ["id"] = id });

    static double Along(Fixture f, string id) => (double)Ask(f, id)!["length"]!;

    static double Axis(Fixture f, string id) => (P(f.Model.Get(id)!.Attrs["end"]) - P(f.Model.Get(id)!.Attrs["start"])).Length;

    [Fact]
    public void Two_walls_mitred_on_their_exterior_faces_measure_what_was_drawn_along_them()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        var south = Draw(f, type, "exteriorFace", 0, 0, 10, 0);
        var east = Draw(f, type, "exteriorFace", 10, 0, 10, 8);
        // Length (the axis's) as today: each axis 0.225 in from the face, so 0.225 shorter at the corner.
        Assert.Equal(9.775, Axis(f, south), 9);
        Assert.Equal(7.775, Axis(f, east), 9);
        // Along the exterior face, to the corner where the two faces meet: the 10 and 8 drawn.
        Assert.Equal(10, Along(f, south), 9);
        Assert.Equal(8, Along(f, east), 9);
        Assert.Equal(9.775, (double)Ask(f, south)!["axis"]!, 9);
        Assert.Equal("exteriorFace", (string?)Ask(f, south)!["kind"]);
    }

    [Fact]
    public void Drawn_on_the_interior_face_the_face_is_shorter_than_the_axis_at_the_corner()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        // Anticlockwise, the interior (left) inside: the interior faces 10 by 8, the axes 0.140 out from them.
        var south = Draw(f, type, "interiorFace", 0, 0, 10, 0);
        Draw(f, type, "interiorFace", 10, 0, 10, 8);
        Assert.Equal(10.14, Axis(f, south), 9);
        Assert.Equal(10, Along(f, south), 9);
    }

    [Fact]
    public void Typing_the_length_along_the_reference_line_moves_the_end_so_the_face_is_that_long_in_one_undo_step()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        var south = Draw(f, type, "exteriorFace", 0, 0, 10, 0);
        var east = Draw(f, type, "exteriorFace", 10, 0, 10, 8);
        // The end slides along the axis and the corner goes with it (the east wall's joined start too, as when Length is typed), so the
        // east wall leans and the mitre turns: the end is found where the face is 12 long as the corner then cuts it.
        f.Run("architecture.setWallReferenceLength", new JsonObject { ["id"] = south, ["length"] = 12 });
        // The ends are kept to the nanometre: the length within a micrometre.
        Assert.Equal(12, Along(f, south), 6);
        Assert.Equal(0.225, P(f.Model.Get(south)!.Attrs["end"]).Y, 9);
        Assert.Equal(0, (P(f.Model.Get(south)!.Attrs["end"]) - P(f.Model.Get(east)!.Attrs["start"])).Length, 9);
        Assert.Single(Joins.Of(f.Model, south));
        Assert.Equal(9.775, P(f.Model.Get(east)!.Attrs["end"]).X, 9);
        f.Session.Undo();
        Assert.Equal(10, Along(f, south), 9);
        Assert.Equal(9.775, Axis(f, south), 9);
        // Shorter too; a wall without a reference line, or a length of nothing, is refused.
        f.Run("architecture.setWallReferenceLength", new JsonObject { ["id"] = south, ["length"] = 7.5 });
        Assert.Equal(7.5, Along(f, south), 6);
        Assert.Throws<CommandException>(() => f.Run("architecture.setWallReferenceLength", new JsonObject { ["id"] = south, ["length"] = 0 }));
        var plain = f.Wall(0, 20, 5, 20, type);
        Assert.Throws<CommandException>(() => f.Run("architecture.setWallReferenceLength", new JsonObject { ["id"] = plain, ["length"] = 4 }));
    }

    [Fact]
    public void A_curved_wall_measures_its_reference_arc()
    {
        var f = new Fixture();
        // A half circle of radius 5 drawn on the exterior face (outside): the axis's radius 4.775, the face's 5.
        var id = Draw(f, ThreeLayers(f), "exteriorFace", 5, 0, -5, 0, new JsonObject { ["x3"] = 0, ["y3"] = 5 });
        Assert.Equal(Math.PI * 5, Along(f, id), 6);
        Assert.Equal(Math.PI * 4.775, (double)Ask(f, id)!["axis"]!, 6);
        Assert.True((bool)Ask(f, id)!["arc"]!);
    }

    [Fact]
    public void A_free_straight_wall_is_as_long_along_any_parallel_line_and_one_without_a_reference_has_none()
    {
        var f = new Fixture();
        var type = ThreeLayers(f);
        var id = Draw(f, type, "exteriorFace", 0, 0, 10, 0);
        Assert.Equal(10, Along(f, id), 9);
        Assert.Equal(10, Axis(f, id), 9);
        var plain = f.Wall(0, 5, 10, 5, type);
        Assert.Null(Ask(f, plain));
    }
}
