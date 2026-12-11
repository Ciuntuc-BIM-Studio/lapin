using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 473, post 8: "I drew the wall using Core: exterior face, and Lapin reverted it to Core centre". A wall drawn with
/// Remember reference line keeps its line through whatever is done to it afterwards: joined as it is drawn (an L, a T, a T near
/// another's corner, decision 2724), joined, filleted, trimmed or extended by the tools, its ends dragged, its type changed,
/// flipped or reversed. Drawn without it (the default), the line only places the wall and none is kept, as the guide says.
/// Walls as in the sample: plaster 15 + brick 200 + plaster 15 and plaster 15 + brick 100 + plaster 15.
/// </summary>
public sealed class WallReferenceKeptTests
{
    static (Fixture F, string Thick, string Thin) Make()
    {
        var f = new Fixture();
        var thick = f.Type("W230", ("Plaster", 0.015, false), ("Brick", 0.2, true), ("Plaster", 0.015, false));
        var thin = f.Type("W130", ("Plaster", 0.015, false), ("Brick", 0.1, true), ("Plaster", 0.015, false));
        return (f, thick, thin);
    }

    static string Draw(Fixture f, string type, double x1, double y1, double x2, double y2, string reference = "coreExterior", bool remember = true)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["reference"] = reference };
        if (remember) a["rememberReference"] = true;
        return (string)f.Run("architecture.addWall", a)!["id"]!;
    }

    static string? Kept(Fixture f, string id) => (string?)f.Model.Get(id)?.Attrs[WallReference.Key]?["kind"];

    static void AllKept(Fixture f, string kind, params string[] ids)
    {
        foreach (var id in ids) Assert.Equal(kind, Kept(f, id));
    }

    [Theory]
    [InlineData("coreExterior")]
    [InlineData("coreInterior")]
    [InlineData("exteriorFace")]
    [InlineData("interiorFace")]
    public void Walls_drawn_round_a_room_and_joined_as_they_are_drawn_keep_their_line(string kind)
    {
        var (f, thick, thin) = Make();
        var s = Draw(f, thick, 0, 0, 7, 0, kind);
        var e = Draw(f, thick, 7, 0, 7.2, 5, kind);
        var n = Draw(f, thick, 7.2, 5, 0, 5, kind);
        var w = Draw(f, thick, 0, 5, 0, 0, kind);
        // A partition in a T to the south wall, and one ending a few centimetres from the south-east corner (decision 2724).
        var t = Draw(f, thin, 3, 0, 3, 5, kind);
        var near = Draw(f, thin, 6.95, 2, 6.95, 0.02, kind);
        AllKept(f, kind, s, e, n, w, t, near);
        Assert.NotEmpty(Joins.Of(f.Model, s));
    }

    [Fact]
    public void Edited_afterwards_the_walls_keep_their_line()
    {
        var (f, thick, thin) = Make();
        var a = Draw(f, thick, 0, 0, 7, 0);
        var b = Draw(f, thick, 7.3, 0.2, 7.3, 5);
        var c = Draw(f, thin, 3, -3, 3, -0.5);
        f.Run("architecture.joinWalls", new JsonObject { ["a"] = a, ["b"] = b, ["extend"] = true });
        AllKept(f, "coreExterior", a, b);
        f.Run("architecture.extendWall", new JsonObject { ["id"] = c, ["at"] = new JsonArray(3.0, -1.0) });
        f.Run("architecture.updateWall", new JsonObject { ["id"] = b, ["x2"] = 7.3, ["y2"] = 6 });
        f.Run("architecture.setWallType", new JsonObject { ["ids"] = new JsonArray(a), ["typeId"] = thin });
        f.Run("architecture.flipWall", new JsonObject { ["ids"] = new JsonArray(b) });
        AllKept(f, "coreExterior", a, b, c);
        f.Run("architecture.reverseWall", new JsonObject { ["ids"] = new JsonArray(c) });
        // Reversed, the same line is now the core's interior face (the guide: "kept on the exterior face, it is now its interior face").
        Assert.Equal("coreInterior", Kept(f, c));
    }

    [Fact]
    public void Filleted_the_walls_keep_their_line()
    {
        var (f, thick, _) = Make();
        var a = Draw(f, thick, 0, 0, 6, 0);
        var b = Draw(f, thick, 7, 1, 7, 5);
        f.Run("architecture.filletWalls", new JsonObject { ["a"] = a, ["b"] = b });
        AllKept(f, "coreExterior", a, b);
    }

    [Fact]
    public void Drawn_without_remembering_it_the_line_only_places_the_wall()
    {
        var (f, thick, _) = Make();
        var a = Draw(f, thick, 0, 0, 7, 0, "coreExterior", remember: false);
        Assert.Null(Kept(f, a));
        // Placed on the core's exterior face: the axis 0.1 to the left of the line clicked.
        Assert.Equal(0.1, (double)f.Model.Get(a)!.Attrs["start"]![1]!, 9);
    }
}
