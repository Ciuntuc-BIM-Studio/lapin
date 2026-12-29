using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 655 (decision 4953): a leader note copied with COPY (element.transform) came with its text where it was put and
/// its leader's arrow and bends left where the original's were, the copy's leader running back across the drawing. Its leader is
/// free points on its view, so it goes with the text in every carry: copy, move, rotate, mirror, a linear or polar array, and a
/// clip pasted; each one undo step. A tag's leader end stays on the element it tags unless that element goes too (as before).
/// </summary>
public sealed class LeaderNoteCarryTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static string Detail(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "drafting", ["name"] = "Footing details" })!["id"]!;

    /// <summary>A note at (3, 1) whose leader points at (1, 1) with a bend at (2, 2).</summary>
    static string Note(Fixture f, string view) => (string)f.Run("drafting.addText", new JsonObject
    {
        ["viewId"] = view, ["at"] = new JsonArray(3.0, 1.0), ["text"] = "Compacted gravel",
        ["leader"] = new JsonArray(new JsonArray(1.0, 1.0), new JsonArray(2.0, 2.0)),
    })!["id"]!;

    static List<Vec2> Leader(Fixture f, string id) => Texts.Leader(f.Model.Get(id)!);
    static Vec2 At(Fixture f, string id) => Args.PointOf(f.Model.Get(id)!.Attrs["at"]);
    static void Near(Vec2 want, Vec2 got) { Assert.Equal(want.X, got.X, 6); Assert.Equal(want.Y, got.Y, 6); }
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);

    [Fact]
    public void A_copied_note_takes_its_leader_along_and_the_original_keeps_its_own()
    {
        var f = F();
        var v = Detail(f);
        var n = Note(f, v);
        var c = (string)f.Run("element.transform", new JsonObject { ["ids"] = Ids(n), ["op"] = "copy", ["by"] = new JsonArray(10, -5) })!["ids"]![0]!;
        Near(new Vec2(13, -4), At(f, c));
        var lc = Leader(f, c);
        Assert.Equal(2, lc.Count);
        Near(new Vec2(11, -4), lc[0]);
        Near(new Vec2(12, -3), lc[1]);
        // The original is as it was.
        Near(new Vec2(1, 1), Leader(f, n)[0]);
        Near(new Vec2(2, 2), Leader(f, n)[1]);
        // Independent: the copy's arrow moved by its grip leaves the original's alone.
        f.Run("drafting.moveLeaderPoint", new JsonObject { ["id"] = c, ["index"] = 0, ["at"] = new JsonArray(20, 20) });
        Near(new Vec2(1, 1), Leader(f, n)[0]);
        // The copy is one undo step, its leader with it.
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(f.Model.Get(c));
    }

    [Fact]
    public void A_note_moved_turned_and_mirrored_carries_its_leader()
    {
        var f = F();
        var v = Detail(f);
        var n = Note(f, v);
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(n), ["op"] = "move", ["by"] = new JsonArray(1, 1) });
        Near(new Vec2(2, 2), Leader(f, n)[0]);
        Near(new Vec2(3, 3), Leader(f, n)[1]);
        // A quarter turn about (0, 0).
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(n), ["op"] = "rotate", ["center"] = new JsonArray(0, 0), ["angle"] = 90 });
        Near(new Vec2(-2, 4), At(f, n));
        Near(new Vec2(-2, 2), Leader(f, n)[0]);
        Near(new Vec2(-3, 3), Leader(f, n)[1]);
        // Mirrored across x = 0.
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(n), ["op"] = "mirror", ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(0, 1) });
        Near(new Vec2(2, 2), Leader(f, n)[0]);
        Near(new Vec2(3, 3), Leader(f, n)[1]);
        // Each was one step: three undos bring it back where it was drawn.
        f.Session.Undo(); f.Session.Undo(); f.Session.Undo();
        Near(new Vec2(1, 1), Leader(f, n)[0]);
        Near(new Vec2(3, 1), At(f, n));
    }

    [Fact]
    public void A_note_arrayed_in_a_row_or_round_a_point_gives_each_copy_its_own_leader()
    {
        var f = F();
        var v = Detail(f);
        var n = Note(f, v);
        var row = f.Run("element.array", new JsonObject { ["ids"] = Ids(n), ["count"] = 3, ["step"] = new JsonArray(0, -2, 0) })!["ids"]!.AsArray()
            .Select(x => (string)x!).Where(id => f.Model.Get(id) is { PredefinedType: "TEXT" }).ToList();
        Assert.Equal(2, row.Count);
        var tips = row.Select(id => Leader(f, id)[0]).OrderByDescending(p => p.Y).ToList();
        Near(new Vec2(1, -1), tips[0]);
        Near(new Vec2(1, -3), tips[1]);
        var polar = f.Run("element.array", new JsonObject { ["ids"] = Ids(n), ["kind"] = "polar", ["count"] = 4, ["angle"] = 360, ["center"] = new JsonArray(0, 0) })!["ids"]!.AsArray()
            .Select(x => (string)x!).Where(id => f.Model.Get(id) is { PredefinedType: "TEXT" }).ToList();
        Assert.Equal(3, polar.Count);
        // Each copy's arrow sits as far from the centre as the original's, turned with its text.
        foreach (var id in polar)
        {
            Assert.Equal(Math.Sqrt(2), Leader(f, id)[0].Length, 6);
            Assert.Equal(At(f, id).Length, Math.Sqrt(10), 6);
            Assert.Equal(2, (Leader(f, id)[0] - At(f, id)).Length, 6);
        }
    }

    [Fact]
    public void A_note_copied_and_pasted_comes_with_its_leader_where_it_is_pasted()
    {
        var f = F();
        var v = Detail(f);
        var n = Note(f, v);
        var text = (string)f.Session.Query("clip.copy", new JsonObject { ["ids"] = Ids(n), ["viewId"] = v })!["text"]!;
        var before = f.Model.OfClass(IfcClass.Annotation).Select(e => e.Id).ToHashSet();
        f.Run("clip.paste", new JsonObject { ["text"] = text, ["viewId"] = v, ["storeyId"] = f.Storey, ["at"] = new JsonArray(21, 1) });
        var pasted = Assert.Single(f.Model.OfClass(IfcClass.Annotation), e => !before.Contains(e.Id) && e.PredefinedType == "TEXT");
        // The text and its leader went the same way.
        var by = At(f, pasted.Id) - new Vec2(3, 1);
        Assert.True(by.Length > 1);
        Near(new Vec2(1, 1) + by, Leader(f, pasted.Id)[0]);
        Near(new Vec2(2, 2) + by, Leader(f, pasted.Id)[1]);
    }

    [Fact]
    public void A_tag_copied_alone_still_points_at_its_element_and_copied_with_it_at_the_copy()
    {
        var f = F();
        var w = f.Wall(0, 0, 5, 0);
        var view = "plan:" + f.Storey;
        var t = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = view, ["element"] = w, ["field"] = "name", ["at"] = new JsonArray(2.5, 3) })!["id"]!;
        f.Run("drafting.updateTag", new JsonObject { ["id"] = t, ["end"] = new JsonArray(1, 0) });
        var alone = (string)f.Run("element.transform", new JsonObject { ["ids"] = Ids(t), ["op"] = "copy", ["by"] = new JsonArray(0, 2) })!["ids"]![0]!;
        Assert.Equal(w, f.Model.Get(alone)!.Str("element"));
        Near(new Vec2(1, 0), Args.PointOf(f.Model.Get(alone)!.Attrs["end"]));
        var made = f.Run("element.transform", new JsonObject { ["ids"] = Ids(t, w), ["op"] = "copy", ["by"] = new JsonArray(0, 6) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        var tagCopy = Assert.Single(made, id => f.Model.Get(id) is { PredefinedType: "TAG" });
        var wallCopy = Assert.Single(made, id => f.Model.Get(id) is { Class: IfcClass.Wall });
        Assert.Equal(wallCopy, f.Model.Get(tagCopy)!.Str("element"));
        Near(new Vec2(1, 6), Args.PointOf(f.Model.Get(tagCopy)!.Attrs["end"]));
    }
}
