using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Reverse direction (forum topic 366, point 5; decision 1075): the wall's exterior and interior swap, its body staying where it
/// is. The wall: 100 mm of insulation (its first layer, the exterior, right as drawn), a 250 mm core, 15 mm of plaster; drawn
/// along +x its body runs y −0.225 … 0.140, the core −0.125 … 0.125.
/// </summary>
public class WallReverseTests
{
    static Vec2 P(JsonNode? n) => new((double)n![0]!, (double)n[1]!);

    static string ThreeLayers(Fixture f) => f.Type("Insulated 365", ("Insulation", 0.1, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));

    static void Reverse(Fixture f, params string[] ids) => f.Run("architecture.reverseWall", new JsonObject { ["ids"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]) });

    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    /// <summary>The y range of the wall's parts of a material (by its name).</summary>
    static (double Min, double Max) Across(Fixture f, string id, string material)
    {
        var mat = f.Model.OfClass(IfcClass.Material).First(m => m.Name == material).Id;
        var parts = f.Session.Geometry(id)!.Parts.Where(p => p.Material == mat).Select(p => Measure.Bounds(p.Solid)!.Value).ToList();
        return (parts.Min(b => b.Min.Y), parts.Max(b => b.Max.Y));
    }

    static void Same((Vec3 Min, Vec3 Max) a, (Vec3 Min, Vec3 Max) b)
    {
        Assert.Equal(a.Min.X, b.Min.X, 6); Assert.Equal(a.Min.Y, b.Min.Y, 6); Assert.Equal(a.Min.Z, b.Min.Z, 6);
        Assert.Equal(a.Max.X, b.Max.X, 6); Assert.Equal(a.Max.Y, b.Max.Y, 6); Assert.Equal(a.Max.Z, b.Max.Z, 6);
    }

    [Fact]
    public void The_body_stays_its_ends_change_places_and_the_insulation_goes_to_the_other_face_in_one_undo_step()
    {
        var f = new Fixture();
        var w = f.Wall(0, 0, 10, 0, ThreeLayers(f));
        var bounds = f.Bounds(w);
        var volume = Volume(f, w);
        Assert.Equal(-0.225, Across(f, w, "Insulation").Min, 6);
        Reverse(f, w);
        var wall = f.Model.Get(w)!;
        // Drawn the other way, its axis on its core, which lies mirrored in the body: 2 × 42.5 mm across.
        Assert.Equal(10, P(wall.Attrs["start"]).X, 9);
        Assert.Equal(0, P(wall.Attrs["end"]).X, 9);
        Assert.Equal(-0.085, P(wall.Attrs["start"]).Y, 9);
        Assert.False(f.Usage(w).Negative);
        Same(bounds, f.Bounds(w));
        Assert.Equal(volume, Volume(f, w), 6);
        var ins = Across(f, w, "Insulation");
        Assert.Equal(0.04, ins.Min, 6);
        Assert.Equal(0.14, ins.Max, 6);
        Assert.Equal(-0.225, Across(f, w, "Plaster").Min, 6);
        // Twice: as it was.
        Reverse(f, w);
        Assert.Equal(0, P(f.Model.Get(w)!.Attrs["start"]).X, 9);
        Assert.Equal(0, P(f.Model.Get(w)!.Attrs["start"]).Y, 9);
        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal(0, P(f.Model.Get(w)!.Attrs["start"]).X, 9);
        Assert.Equal(-0.225, Across(f, w, "Insulation").Min, 6);
    }

    [Fact]
    public void A_corner_keeps_both_walls_outlines_and_its_join()
    {
        var f = new Fixture();
        var t = ThreeLayers(f);
        var a = f.Wall(0, 0, 10, 0, t);
        var b = f.Wall(10, 0, 10, 8, t);
        Assert.NotNull(Joins.Between(f.Model, a, b));
        var (ba, bb, va, vb) = (f.Bounds(a), f.Bounds(b), Volume(f, a), Volume(f, b));
        Reverse(f, a);
        Assert.NotNull(Joins.Between(f.Model, a, b));
        Same(ba, f.Bounds(a));
        Same(bb, f.Bounds(b));
        // The layers meet differently at the corner now (the insulation inside on A), the two bodies together as much as before.
        Assert.Equal(va + vb, Volume(f, a) + Volume(f, b), 6);
        // The neighbour's end slid along its own line, to where the axes cross now.
        Assert.Equal(10, P(f.Model.Get(b)!.Attrs["start"]).X, 9);
        Assert.Equal(-0.085, P(f.Model.Get(b)!.Attrs["start"]).Y, 9);
    }

    [Fact]
    public void A_door_stays_where_it_is_turned_end_for_end_and_side_for_side()
    {
        var f = new Fixture();
        var w = f.Wall(0, 0, 10, 0, ThreeLayers(f));
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = w, ["x"] = 3, ["y"] = 0 })!["id"]!;
        var before = f.Bounds(door);
        var opening = Openings.OpeningOf(f.Model, door)!;
        Assert.Equal(3, opening.Num("along"), 6);
        Reverse(f, w);
        Assert.Equal(7, f.Model.Get(opening.Id)!.Num("along"), 6);
        var fill = f.Model.Get(door)!;
        Assert.True(fill.Bool("flipHand"));
        Assert.True(fill.Bool("flipSide"));
        Same(before, f.Bounds(door));
    }

    [Fact]
    public void Per_end_settings_lean_and_a_kept_reference_line_are_carried()
    {
        var f = new Fixture();
        var w = f.Wall(0, 0, 10, 0, ThreeLayers(f));
        f.Run("element.setAutoJoin", new JsonObject { ["ids"] = new JsonArray(w), ["start"] = false });
        f.Run("architecture.setWallReference", new JsonObject { ["ids"] = new JsonArray(w), ["kind"] = "exteriorFace" });
        var line = WallReference.LineOf(f.Model, f.Model.Get(w)!)!.Value;
        Assert.Equal(-0.225, line.Start.Y, 9);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = w, ["lean"] = 5 });
        var leaning = WallReference.LineOf(f.Model, f.Model.Get(w)!)!.Value;
        var leaningBounds = f.Bounds(w);
        Reverse(f, w);
        var wall = f.Model.Get(w)!;
        Assert.True(Joins.AutoAt(wall, 0));
        Assert.False(Joins.AutoAt(wall, 1));
        Assert.Equal(-5, wall.Num(WallLean.Key), 9);
        // The same line, now the interior face.
        Assert.Equal("interiorFace", (string?)wall.Attrs[WallReference.Key]!["kind"]);
        var after = WallReference.LineOf(f.Model, wall)!.Value;
        // (Within the lean's widening: a leaning wall's kept line is read off its plumb layers.)
        Assert.Equal(leaning.Start.Y, after.Start.Y, 3);
        // Leaning the same way, where it stood.
        Same(leaningBounds, f.Bounds(w));
        Assert.Equal(10, after.Start.X, 6);
    }

    [Fact]
    public void A_wall_with_its_core_in_the_middle_keeps_its_axis()
    {
        var f = new Fixture();
        var t = f.Type("Plastered", ("Plaster", 0.015, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        var w = f.Wall(0, 0, 10, 0, t);
        Reverse(f, w);
        Assert.Equal(0, P(f.Model.Get(w)!.Attrs["start"]).Y, 9);
        Assert.Equal(10, P(f.Model.Get(w)!.Attrs["start"]).X, 9);
        Assert.Throws<CommandException>(() => f.Run("architecture.reverseWall", new JsonObject { ["ids"] = new JsonArray() }));
    }
}
