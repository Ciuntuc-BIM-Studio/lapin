using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Rotate grain (decision 2880): a click turns a board's grain a quarter on its face (vertical ↔ horizontal, along the longest side →
/// across it, a drawn direction → square to it); on a placed part with several boards only the board picked turns (its grain per
/// board), every board when no point is given; the part list swaps its length and width on the next ask; one undo step a click.
/// </summary>
public sealed class RotateGrainTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    static string Carcass(Fixture f) => (string)f.Run("studio.addBuiltinPart", O(("key", "cabinet-carcass")))!["ids"]!.AsArray().Single()!;
    static string Place(Fixture f, string type, double x = 0) =>
        (string)f.Run("studio.placePart", O(("typeId", type), ("storeyId", f.Storey), ("at", J(x, 0)), ("rotation", 0)))!["id"]!;

    static Dictionary<string, BoardRow> Boards(Fixture f, string id) => BoardList.Of(f.Session.Reader, [f.Model.Get(id)!]).ToDictionary(b => b.Board);
    static (string L, string W, string G) Of(BoardRow b) => (Lapin.Platform.Boards.Mm(b.Size.Length), Lapin.Platform.Boards.Mm(b.Size.Width), b.Grain.Label);

    /// <summary>A point on a board's big face, with the face's normal: the middle of the face as the measure finds it.</summary>
    static (JsonArray Point, JsonArray Normal) OnFace(BoardRow b)
    {
        var s = b.Size;
        var at = s.Corner + s.Along * (s.Length / 2) + s.Across * (s.Width / 2) + s.Normal * s.Thickness;
        return (J(at.X, at.Y, at.Z), J(s.Normal.X, s.Normal.Y, s.Normal.Z));
    }

    [Fact]
    public void A_click_turns_only_the_board_picked_and_the_part_list_follows()
    {
        var f = F();
        var part = Carcass(f);
        var c = Place(f, part);
        var before = Boards(f, c);
        Assert.Equal(("720", "560", "Longest side"), Of(before["Left side"]));

        // A click on the left side's face: its grain turns across it (horizontal on a standing board), the other boards stay.
        var (p, n) = OnFace(before["Left side"]);
        var r = f.Run("studio.rotateGrain", O(("ids", J(c)), ("point", p.DeepClone()), ("normal", n.DeepClone())))!;
        Assert.Equal("Left side", (string?)r["turned"]![0]!["board"]);
        var s = Boards(f, c);
        Assert.Equal(("560", "720", "Horizontal"), Of(s["Left side"]));
        Assert.Equal(("720", "560", "Longest side"), Of(s["Right side"]));
        Assert.Equal("\"horizontal\"", f.Model.Get(c)!.Attrs[StudioBoards.GrainsKey]!["Left side"]!.ToJsonString());
        // The grain goes to the 3D view on that board only.
        var g = f.Session.Geometry(c)!;
        Assert.Equal(1, Math.Abs(g.Parts.Single(x => x.Name == "Left side").Grain!.Value.Y), 6);
        Assert.Null(g.Parts.Single(x => x.Name == "Right side").Grain);
        // The part list measures it on the next ask: the side's row splits from the other.
        var grid = new PartListSchedule().Grid(f.Session.Reader);
        Assert.Contains(grid.Rows, row => row[2] == "Left side" && row[5] == "560" && row[6] == "720" && row[8] == "Horizontal");
        Assert.Contains(grid.Rows, row => row[2] == "Right side" && row[5] == "720" && row[8] == "Longest side");

        // Again: back to vertical (a quarter more), still along its height.
        f.Run("studio.rotateGrain", O(("ids", J(c)), ("point", p.DeepClone()), ("normal", n.DeepClone())));
        Assert.Equal(("720", "560", "Vertical"), Of(Boards(f, c)["Left side"]));
        // Undo, a click at a time.
        f.Session.Undo();
        Assert.Equal("Horizontal", Boards(f, c)["Left side"].Grain.Label);
        f.Session.Undo();
        Assert.Null(f.Model.Get(c)!.Attrs[StudioBoards.GrainsKey]);
        Assert.Equal(("720", "560", "Longest side"), Of(Boards(f, c)["Left side"]));
    }

    [Fact]
    public void Without_a_point_every_board_turns_and_a_grain_for_the_whole_part_clears_the_turns()
    {
        var f = F();
        var part = Carcass(f);
        var a = Place(f, part);
        var b = Place(f, part, 2);
        // Two placed parts selected: every board of both turns, one undo step.
        f.Run("studio.rotateGrain", O(("ids", J(a, b))));
        f.Session.Undo();
        Assert.All(new[] { a, b }, id => Assert.Null(f.Model.Get(id)!.Attrs[StudioBoards.GrainsKey]));
        f.Session.Redo();
        foreach (var id in new[] { a, b })
        {
            var s = Boards(f, id);
            Assert.Equal(("560", "720"), (Of(s["Left side"]).L, Of(s["Left side"]).W));
            // The bottom lies 564 across and 552 deep: along the longest side (across) turns to vertical (front to back).
            Assert.Equal(("552", "564", "Vertical"), Of(s["Bottom"]));
        }
        // Placed parts of the same turns still share one body; another grain does not share with them.
        var c = Place(f, part, 4);
        var snap = f.Session.Snapshot();
        string? Body(string id) => snap.Render.Single(x => x.NodeId == id).Instance?.Mesh;
        Assert.Equal(Body(a), Body(b));
        Assert.NotEqual(Body(a), Body(c));
        // A grain chosen for the whole part in Properties replaces the turns.
        f.Run("studio.setBoard", O(("ids", J(a)), ("grain", "vertical")));
        Assert.Null(f.Model.Get(a)!.Attrs[StudioBoards.GrainsKey]);
        Assert.Equal("Vertical", Boards(f, a)["Left side"].Grain.Label);
    }

    [Fact]
    public void A_solid_turns_its_own_grain_and_a_drawn_direction_turns_square_to_itself()
    {
        var f = F();
        f.Run("studio.primitive", O(("shape", "box"), ("storeyId", f.Storey), ("at", J(6, 0)), ("width", 0.8), ("length", 0.02), ("height", 0.4)));
        var box = f.Model.Entities.Single(e => e.Str("shape") == "box").Id;
        f.Run("studio.setBoard", O(("ids", J(box)), ("partType", "Panel")));
        Assert.Equal(("800", "400", "Longest side"), Of(Boards(f, box).Values.Single()));
        f.Run("studio.rotateGrain", O(("ids", J(box)), ("point", J(6, 0))));
        Assert.Equal("\"vertical\"", f.Model.Get(box)!.Attrs["grain"]!.ToJsonString());
        Assert.Equal(("400", "800", "Vertical"), Of(Boards(f, box).Values.Single()));
        f.Run("studio.rotateGrain", O(("ids", J(box))));
        Assert.Equal(("800", "400", "Horizontal"), Of(Boards(f, box).Values.Single()));
        // A drawn direction along X turns to the direction across it on the face (up).
        f.Run("studio.setBoard", O(("ids", J(box)), ("grain", J(1, 0, 0))));
        f.Run("studio.rotateGrain", O(("ids", J(box))));
        var g = Grain.Read(f.Model.Get(box)!.Attrs["grain"])!;
        Assert.Equal(Grain.Drawn, g.Mode);
        Assert.Equal(1, Math.Abs(g.Direction!.Value.Z), 6);
        Assert.Equal("400", Of(Boards(f, box).Values.Single()).L);
        // Anything else is refused.
        var wall = (string)f.Run("architecture.addWall", O(("storeyId", f.Storey), ("x1", 0), ("y1", 3), ("x2", 4), ("y2", 3)))!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("studio.rotateGrain", O(("ids", J(wall)))));
    }

    [Fact]
    public void The_hover_shows_the_board_its_grain_and_what_a_click_makes_of_it()
    {
        var f = F();
        var c = Place(f, Carcass(f));
        var (p, n) = OnFace(Boards(f, c)["Left side"]);
        var at = f.Session.Query("studio.grainAt", O(("id", c), ("point", p), ("normal", n)))!.AsObject();
        Assert.Equal("Left side", (string?)at["board"]);
        Assert.Equal("Left side: Longest side → Horizontal", (string?)at["label"]);
        // Its arrow: a shaft and a two-stroke head on the face, the shaft up the standing side (its grain now).
        var arrow = at["arrow"]!.AsArray();
        Assert.Equal(3, arrow.Count);
        var shaft = arrow[0]!.AsArray();
        Assert.True(Math.Abs((double)shaft[1]![2]! - (double)shaft[0]![2]!) > 0.1);
        Assert.True(at["outline"]!.AsArray().Count >= 4);
        // Nothing under the cursor that is a board: nothing shown.
        var wall = (string)f.Run("architecture.addWall", O(("storeyId", f.Storey), ("x1", 0), ("y1", 3), ("x2", 4), ("y2", 3)))!["id"]!;
        Assert.Null(f.Session.Query("studio.grainAt", O(("id", wall), ("point", J(1, 3, 1)), ("normal", J(0, 1, 0)))));
    }

    [Fact]
    public void A_material_says_which_way_the_grain_runs_in_its_own_image()
    {
        var f = F();
        var oak = (string)f.Run("material.create", O(("name", "Egger oak"), ("color", "#a07040")))!["id"]!;
        // Nothing stored: across the image's width, as before.
        Assert.Null(f.Model.Get(oak)!.Attrs[DraftingResources.ImageGrainKey]);
        f.Run("material.update", O(("id", oak), ("imageGrain", "vertical")));
        Assert.Equal("vertical", f.Model.Get(oak)!.Str(DraftingResources.ImageGrainKey));
        f.Session.Undo();
        Assert.Null(f.Model.Get(oak)!.Attrs[DraftingResources.ImageGrainKey]);
        f.Session.Redo();
        // Horizontal is the default: nothing stored again.
        f.Run("material.update", O(("id", oak), ("imageGrain", "horizontal")));
        Assert.Null(f.Model.Get(oak)!.Attrs[DraftingResources.ImageGrainKey]);
        Assert.Throws<CommandException>(() => f.Run("material.update", O(("id", oak), ("imageGrain", "diagonal"))));
    }
}
