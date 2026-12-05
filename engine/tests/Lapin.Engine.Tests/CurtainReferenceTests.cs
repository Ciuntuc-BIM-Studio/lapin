using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 380 (Leo9idas, feature 1), decision 1174: a curtain wall's reference line, as walls have theirs: its centre, its
/// exterior or interior face, or an offset. Drawn on it the axis is set off from the line; kept, the wall grows round it when its
/// type changes and turns round it when flipped; the boundary drawn in elevation is the same whatever the line. Without one a
/// curtain wall is as it always was. The default type's members are 150 mm deep, centred on the axis: its faces 75 mm either side.
/// </summary>
public class CurtainReferenceTests
{
    static string Draw(Fixture f, JsonNode? reference, string? typeId = null, double rise = 0)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["height"] = 3 };
        if (reference != null) a["reference"] = reference;
        if (typeId != null) a["typeId"] = typeId;
        if (rise != 0) a["arc"] = rise;
        return (string)f.Run("architecture.addCurtainWall", a)!["id"]!;
    }

    static string Type(Fixture f, double depth, double offset = 0) =>
        (string)f.Run("architecture.createCurtainWallType", new JsonObject
        {
            ["name"] = $"Deep {depth}",
            ["spec"] = new JsonObject
            {
                ["mullion"] = new JsonObject { ["width"] = 0.05, ["depth"] = depth, ["offset"] = offset },
                ["transom"] = new JsonObject { ["width"] = 0.05, ["depth"] = depth, ["offset"] = offset },
            },
        })!["id"]!;

    static Lapin.Geometry.Vec2 Start(Fixture f, string id) => Args.PointOf(f.Model.Get(id)!.Attrs["start"]);

    [Fact]
    public void Drawn_on_its_exterior_face_the_axis_is_set_off_inwards_and_the_face_lies_on_the_line()
    {
        var f = new Fixture();
        // Drawn along +x, out of the building is its right (−y): the exterior face on y = 0, the body from 0 to 0.15.
        var id = Draw(f, JsonValue.Create("exteriorFace"));
        Assert.Equal(0.075, Start(f, id).Y, 9);
        var (a, b) = f.Bounds(id);
        Assert.Equal(0, a.Y, 6);
        Assert.Equal(0.15, b.Y, 6);
        var props = new JsonObject();
        new CurtainReference.Props().Add(f.Model.Get(id)!, f.Model, props);
        Assert.Equal(-0.075, (double)props["referenceAxis"]!["left"]!, 9);
        Assert.Equal(0, (double)props["referenceAxis"]!["start"]![1]!, 9);
    }

    [Fact]
    public void Its_interior_face_and_an_offset_set_the_axis_off_the_other_way_and_by_the_offset()
    {
        var f = new Fixture();
        var inner = Draw(f, JsonValue.Create("interiorFace"));
        Assert.Equal(-0.075, Start(f, inner).Y, 9);
        var (a, b) = f.Bounds(inner);
        Assert.Equal(-0.15, a.Y, 6);
        Assert.Equal(0, b.Y, 6);
        // An offset is left of the centre: the line 0.1 left of the axis, so the axis 0.1 right of the line.
        var off = Draw(f, new JsonObject { ["kind"] = "offset", ["offset"] = 0.1 });
        Assert.Equal(-0.1, Start(f, off).Y, 9);
        // Its centre: none kept, as every curtain wall before.
        var centre = Draw(f, JsonValue.Create("centre"));
        Assert.Equal(0, Start(f, centre).Y, 9);
        Assert.Null(f.Model.Get(centre)!.Attrs[CurtainReference.Key]);
    }

    [Fact]
    public void A_line_set_later_moves_the_line_not_the_wall_and_a_deeper_type_grows_round_it()
    {
        var f = new Fixture();
        var id = Draw(f, null);
        f.Run("architecture.setCurtainWallReference", new JsonObject { ["ids"] = new JsonArray(id), ["kind"] = "exteriorFace" });
        Assert.Equal(0, Start(f, id).Y, 9);
        // Its exterior face is now on y = −0.075; a type 250 mm deep keeps it there: the axis goes to −0.075 + 0.125.
        f.Run("architecture.setCurtainWallType", new JsonObject { ["ids"] = new JsonArray(id), ["typeId"] = Type(f, 0.25) });
        Assert.Equal(0.05, Start(f, id).Y, 9);
        var (a, b) = f.Bounds(id);
        Assert.Equal(-0.075, a.Y, 6);
        Assert.Equal(0.175, b.Y, 6);
        // The type itself made deeper (300 mm): it grows round the line again.
        var type = f.Model.RelatingOf(id, IfcClass.RelDefinesByType)!;
        f.Run("architecture.updateCurtainWallType", new JsonObject { ["id"] = type.Id, ["spec"] = new JsonObject { ["mullion"] = new JsonObject { ["width"] = 0.05, ["depth"] = 0.3 }, ["transom"] = new JsonObject { ["width"] = 0.05, ["depth"] = 0.3 } } });
        Assert.Equal(-0.075, f.Bounds(id).Min.Y, 6);
    }

    [Fact]
    public void Flipped_it_is_mirrored_across_its_axis_and_one_that_keeps_a_face_turns_round_it()
    {
        var f = new Fixture();
        // Members standing 50 mm out of the building (−y for a wall along +x): from −0.125 to 0.025.
        var type = Type(f, 0.15, 0.05);
        var id = Draw(f, null, type);
        var (a, b) = f.Bounds(id);
        Assert.Equal(-0.125, a.Y, 6);
        Assert.Equal(0.025, b.Y, 6);
        f.Run("architecture.flipCurtainWall", new JsonObject { ["ids"] = new JsonArray(id) });
        (a, b) = f.Bounds(id);
        Assert.Equal(-0.025, a.Y, 6);
        Assert.Equal(0.125, b.Y, 6);
        // Kept on its exterior face (y = 0 as drawn): flipped, the face stays on the line and the body goes to its other side.
        var kept = Draw(f, JsonValue.Create("exteriorFace"));
        f.Run("architecture.flipCurtainWall", new JsonObject { ["ids"] = new JsonArray(kept) });
        (a, b) = f.Bounds(kept);
        Assert.Equal(-0.15, a.Y, 6);
        Assert.Equal(0, b.Y, 6);
        // Flipped back: where it was, its grid and keys as before.
        var keys = f.Session.Geometry(kept)!.Parts.Select(p => p.Key).ToHashSet();
        f.Run("architecture.flipCurtainWall", new JsonObject { ["ids"] = new JsonArray(kept) });
        Assert.Equal(0, f.Bounds(kept).Min.Y, 6);
        Assert.Equal(keys, f.Session.Geometry(kept)!.Parts.Select(p => p.Key).ToHashSet());
    }

    [Fact]
    public void On_an_arc_the_axis_is_concentric_with_the_line_drawn()
    {
        var f = new Fixture();
        // An arc 6 m across rising 1 m to its left (radius 5, its centre on its right): drawn on its exterior face (its right, towards
        // the centre), the axis is 75 mm further from the centre.
        var id = Draw(f, JsonValue.Create("exteriorFace"), rise: 1);
        var c = PathCurve.Of(f.Model.Get(id)!);
        Assert.Equal(5 + 0.075, c.Radius, 6);
        var props = new JsonObject();
        new CurtainReference.Props().Add(f.Model.Get(id)!, f.Model, props);
        Assert.Equal(0, (double)props["referenceAxis"]!["start"]![0]!, 6);
        Assert.Equal(1, (double)props["referenceAxis"]!["arc"]!, 6);
    }
}
