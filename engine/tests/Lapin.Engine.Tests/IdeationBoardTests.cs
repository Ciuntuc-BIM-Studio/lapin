using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Shell;
using Lapin.Drafting;
using Lapin.Ideation;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// The ideation board (the open module <c>ideation</c>, rebuilt from PR #278): cells drawn as polygons, notes and connectors on
/// a board; the cells read as a cell complex (touching found with a 1 mm tolerance, T-junctions split); Build shell feeding
/// the one Shell (rooms first) in one undo step; deletions that cascade; the author from the session and the log off by default.
/// </summary>
public sealed class IdeationBoardTests
{
    static Fixture Project() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule(), new IdeationModule());

    static JsonArray Rect(double x1, double y1, double x2, double y2) =>
        new(new JsonArray(x1, y1), new JsonArray(x2, y1), new JsonArray(x2, y2), new JsonArray(x1, y2));

    static string Board(Fixture f, bool log = false, string name = "Ground floor concept") =>
        (string)f.Run("ideation.create", new JsonObject { ["name"] = name, ["storeyId"] = f.Storey, ["log"] = log })!["id"]!;

    static string Cell(Fixture f, string board, string name, JsonArray polygon, string? function = null, JsonObject? roomConfig = null)
    {
        var a = new JsonObject { ["ideationId"] = board, ["name"] = name, ["polygon"] = polygon };
        if (function != null) a["function"] = function;
        if (roomConfig != null) a["roomConfig"] = roomConfig;
        return (string)f.Run("ideation.addCell", a)!["id"]!;
    }

    static JsonObject Analyze(Fixture f, string board) => f.Session.Query("ideation.analyze", new JsonObject { ["id"] = board })!.AsObject();
    static JsonArray Log(Fixture f, string board, JsonObject? filter = null)
    {
        var a = filter ?? new JsonObject();
        a["id"] = board;
        return f.Session.Query("ideation.log", a)!["entries"]!.AsArray();
    }

    [Fact]
    public void Cells_notes_and_connectors_read_as_a_complex_and_a_context_with_the_log_when_asked()
    {
        var f = Project();
        f.Session.Author = "ionut";
        var board = Board(f, log: true);
        var living = Cell(f, board, "Living", Rect(0, 0, 5, 4), "Living", new JsonObject { ["finishes"] = new JsonObject { ["floor"] = "Oak parquet" } });
        f.Session.Author = "ana";
        var kitchen = Cell(f, board, "Kitchen", Rect(5, 0, 8, 4), "Kitchen");
        f.Session.Author = "radu";
        f.Run("ideation.updateCell", new JsonObject { ["id"] = living, ["status"] = "approved", ["decision"] = "Client approved the living area" });
        f.Session.Author = "ana";
        var note = (string)f.Run("ideation.addNote", new JsonObject
        {
            ["ideationId"] = board, ["kind"] = "decision", ["title"] = "Open kitchen", ["text"] = "Keep 2.4 m open between living and kitchen",
            ["at"] = new JsonArray(2, 6), ["linkedCellIds"] = new JsonArray(living, kitchen),
        })!["id"]!;
        f.Run("ideation.connect", new JsonObject { ["fromId"] = living, ["toId"] = kitchen, ["kind"] = "adjacency", ["label"] = "Direct access" });

        var c = Analyze(f, board);
        Assert.Equal(2, (int)c["cellCount"]!);
        Assert.Equal(32.0, (double)c["totalArea"]!, 6);
        Assert.Equal(6, c["outline"]!.AsArray().Count);
        Assert.Single(c["partitions"]!.AsArray());
        var adj = Assert.Single(c["adjacencies"]!.AsArray())!;
        Assert.Equal(4.0, (double)adj["sharedLength"]!, 6);

        var ctx = f.Session.Query("ideation.context", new JsonObject { ["id"] = board })!.AsObject();
        var md = (string)ctx["markdown"]!;
        Assert.Contains("# Ideation board: Ground floor concept", md);
        Assert.Contains("**Living**", md);
        Assert.Contains("Living ↔ Kitchen", md);
        Assert.Contains("Client approved the living area", md);
        Assert.Single(ctx["decisions"]!.AsArray());

        // The log by author: the session's, not an argument.
        Assert.Single(Log(f, board, new JsonObject { ["author"] = "radu" }));
        Assert.All(Log(f, board), e => Assert.Contains((string)e!["author"]!, new[] { "ionut", "ana", "radu" }));
        Assert.Single(Log(f, board, new JsonObject { ["onlyDecisions"] = true }));

        // Turned off: nothing more is written.
        f.Run("ideation.setLog", new JsonObject { ["id"] = board, ["on"] = false });
        var before = Log(f, board).Count;
        f.Run("ideation.updateCell", new JsonObject { ["id"] = kitchen, ["status"] = "locked" });
        Assert.Equal(before, Log(f, board).Count);

        f.Run("ideation.removeItem", new JsonObject { ["id"] = note });
        Assert.Null(f.Model.Get(note));
    }

    [Fact]
    public void The_log_is_off_by_default_and_the_author_comes_from_the_session()
    {
        var f = Project();
        var board = Board(f);
        Cell(f, board, "Living", Rect(0, 0, 5, 4));
        Assert.Empty(Log(f, board));
        Assert.False((bool)f.Session.Query("ideation.list", new JsonObject())!["ideations"]![0]!["log"]!);

        f.Run("ideation.setLog", new JsonObject { ["id"] = board, ["on"] = true });
        f.Session.Author = "guest-7";
        // An author given as an argument is not taken: the log says who ran the command.
        f.Run("ideation.addCell", new JsonObject { ["ideationId"] = board, ["name"] = "Hall", ["polygon"] = Rect(5, 0, 7, 4), ["author"] = "someone else" });
        var last = Log(f, board).Last()!;
        Assert.Equal("guest-7", (string)last["author"]!);
        Assert.Equal("addCell", (string)last["action"]!);
        Assert.NotNull((string?)last["at"]);
    }

    [Fact]
    public void The_log_is_bounded_prunable_and_keeps_a_removed_cells_entries()
    {
        var f = Project();
        var board = Board(f, log: true);
        f.Run("ideation.setLog", new JsonObject { ["id"] = board, ["on"] = true, ["limit"] = 5 });
        var cell = Cell(f, board, "Living", Rect(0, 0, 5, 4));
        for (var i = 0; i < 8; i++) f.Run("ideation.updateCell", new JsonObject { ["id"] = cell, ["name"] = $"Living {i}" });
        Assert.Equal(5, Log(f, board).Count);
        f.Run("ideation.removeItem", new JsonObject { ["id"] = cell });
        var entries = Log(f, board, new JsonObject { ["itemId"] = cell });
        Assert.Contains(entries, e => (string?)e!["action"] == "removeItem");
        Assert.Contains(entries, e => (string?)e!["action"] == "updateCell");
        f.Run("ideation.clearLog", new JsonObject { ["id"] = board, ["keep"] = 2 });
        Assert.Equal(2, Log(f, board).Count);
        f.Run("ideation.clearLog", new JsonObject { ["id"] = board });
        Assert.Empty(Log(f, board));
    }

    [Fact]
    public void A_T_junction_gives_the_shared_partition_and_the_adjacency_within_a_millimetre()
    {
        var f = Project();
        var board = Board(f);
        var wide = Cell(f, board, "Living", Rect(0, 0, 8, 4));
        // Not quite on y = 4: half a millimetre off still touches.
        var small = Cell(f, board, "Bedroom", Rect(0, 4.0005, 4, 8));
        var c = Analyze(f, board);
        var part = Assert.Single(c["partitions"]!.AsArray())!;
        Assert.Equal(4.0, (double)part["length"]!, 3);
        var adj = Assert.Single(c["adjacencies"]!.AsArray())!;
        Assert.Equal(new[] { wide, small }.Order(), new[] { (string)adj["a"]!, (string)adj["b"]! }.Order());
        Assert.Equal(4.0, (double)adj["sharedLength"]!, 3);
        // The outline: the L's six sides, the 8 m side split where the bedroom stops (8 + 4 + 4 + 4 + 4 + 8 = 32 m).
        Assert.Equal(32.0, c["outline"]!.AsArray().Sum(s => (double)s!["length"]!), 2);

        // Two millimetres apart: not touching.
        var g = Project();
        var b2 = Board(g);
        Cell(g, b2, "A", Rect(0, 0, 8, 4));
        Cell(g, b2, "B", Rect(0, 4.002, 4, 8));
        Assert.Empty(Analyze(g, b2)["adjacencies"]!.AsArray());
    }

    [Fact]
    public void Removing_an_item_takes_its_connectors_and_deleting_a_board_takes_everything_on_it()
    {
        var f = Project();
        var board = Board(f);
        var a = Cell(f, board, "A", Rect(0, 0, 4, 4));
        var b = Cell(f, board, "B", Rect(4, 0, 8, 4));
        var n = (string)f.Run("ideation.addNote", new JsonObject { ["ideationId"] = board, ["text"] = "South", ["at"] = new JsonArray(2, 6) })!["id"]!;
        var ab = (string)f.Run("ideation.connect", new JsonObject { ["fromId"] = a, ["toId"] = b })!["id"]!;
        var nb = (string)f.Run("ideation.connect", new JsonObject { ["fromId"] = n, ["toId"] = b })!["id"]!;

        f.Run("ideation.removeItem", new JsonObject { ["id"] = b });
        Assert.Null(f.Model.Get(b));
        Assert.Null(f.Model.Get(ab));
        Assert.Null(f.Model.Get(nb));
        // One undo step brings the cell and its connectors back.
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(b));
        Assert.NotNull(f.Model.Get(ab));

        // element.delete on a cell takes its connectors too.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(a) });
        Assert.Null(f.Model.Get(ab));
        Assert.NotNull(f.Model.Get(nb));
        f.Session.Undo();

        f.Run("ideation.delete", new JsonObject { ["id"] = board });
        foreach (var id in new[] { board, a, b, n, ab, nb }) Assert.Null(f.Model.Get(id));
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(nb));

        // element.delete on the board cascades as ideation.delete does.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(board) });
        foreach (var id in new[] { board, a, b, n, ab, nb }) Assert.Null(f.Model.Get(id));
    }

    [Fact]
    public void A_connector_joins_two_items_of_the_same_board_only()
    {
        var f = Project();
        var one = Board(f, name: "One");
        var two = Board(f, name: "Two");
        var a = Cell(f, one, "A", Rect(0, 0, 4, 4));
        var b = Cell(f, two, "B", Rect(4, 0, 8, 4));
        Assert.Throws<CommandException>(() => f.Run("ideation.connect", new JsonObject { ["fromId"] = a, ["toId"] = b }));
        Assert.Throws<CommandException>(() => f.Run("ideation.connect", new JsonObject { ["ideationId"] = two, ["fromId"] = a, ["toId"] = a }));
        // A storey is no board item.
        Assert.Throws<CommandException>(() => f.Run("ideation.connect", new JsonObject { ["fromId"] = a, ["toId"] = f.Storey }));
    }

    [Fact]
    public void Build_shell_makes_the_shells_rooms_and_walls_from_the_cells_in_one_undo_step()
    {
        var f = Project();
        var board = Board(f);
        var living = Cell(f, board, "Living", Rect(0, 0, 8, 4), "Living", new JsonObject { ["target"] = 30, ["minWidth"] = 3.5 });
        var bed = Cell(f, board, "Bedroom", Rect(0, 4, 4, 8), "Bedroom");
        Cell(f, board, "Terrace", Rect(4, 4, 8, 8), "terrace");
        // A connector of kind adjacency between two cells becomes a need of the shell's.
        f.Run("ideation.connect", new JsonObject { ["fromId"] = living, ["toId"] = bed, ["kind"] = "adjacency" });

        var spacesBefore = f.Model.OfClass(IfcClass.Space).Count();
        var r = f.Run("ideation.buildShell", new JsonObject { ["id"] = board })!.AsObject();
        var shellId = (string)r["shellId"]!;
        var shell = f.Model.Get(shellId)!;
        Assert.Equal(ShellModel.Class, shell.Class);
        Assert.True(ShellGroups.Guarded(shell));
        // The rooms are the shell's programme, each cell's room, with what the cell carries that the shell knows.
        var programme = shell.Attrs["programme"]!.AsArray();
        Assert.Equal(3, programme.Count);
        var lp = programme.Single(p => (string?)p!["name"] == "Living")!;
        Assert.Equal(30.0, (double)lp["target"]!);
        Assert.Equal(3.5, (double)lp["width"]!);
        Assert.Equal("outdoor", (string)programme.Single(p => (string?)p!["name"] == "Terrace")!["kind"]!);
        Assert.Contains(shell.Attrs["needs"]!.AsArray(), n => ((string?)n)!.Contains('~'));
        // Built: two rooms (the terrace is an outdoor space) with walls round them.
        var spaces = f.Model.OfClass(IfcClass.Space).ToList();
        Assert.Contains(spaces, s => s.Name == "Living");
        Assert.Contains(spaces, s => s.Name == "Bedroom");
        Assert.True(f.Model.OfClass(IfcClass.Wall).Count() >= 4);
        Assert.Equal(shellId, f.Model.Get(board)!.Str("shellId"));

        // One undo step takes the shell and all it built away.
        f.Session.Undo();
        Assert.Null(f.Model.Get(shellId));
        Assert.Equal(spacesBefore, f.Model.OfClass(IfcClass.Space).Count());
        Assert.Empty(f.Model.OfClass(IfcClass.Wall));
        f.Session.Redo();

        // Built again after a cell moved: the same shell, its rooms keeping their ids.
        var livingSpace = f.Model.OfClass(IfcClass.Space).Single(s => s.Name == "Living").Id;
        f.Run("ideation.updateCell", new JsonObject { ["id"] = living, ["polygon"] = Rect(0, -1, 8, 4) });
        var again = f.Run("ideation.buildShell", new JsonObject { ["id"] = board })!.AsObject();
        Assert.Equal(shellId, (string)again["shellId"]!);
        Assert.False((bool)again["made"]!);
        Assert.NotNull(f.Model.Get(livingSpace));
    }

    [Fact]
    public void Build_shell_takes_an_L_of_cells_meeting_in_a_T_and_a_leaning_partition()
    {
        var f = Project();
        var board = Board(f);
        Cell(f, board, "Living", Rect(0, 0, 8, 4));
        Cell(f, board, "Bedroom", Rect(0, 4.0005, 4, 8));
        f.Run("ideation.buildShell", new JsonObject { ["id"] = board });
        var spaces = f.Model.OfClass(IfcClass.Space).Select(s => s.Name).Order().ToArray();
        Assert.Equal(new[] { "Bedroom", "Living" }, spaces);

        // Two triangles of a 6 × 4 rectangle: the diagonal between them is a leaning knife.
        var g = Project();
        var b2 = Board(g);
        Cell(g, b2, "Hall", new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 4)));
        Cell(g, b2, "Study", new JsonArray(new JsonArray(0, 0), new JsonArray(6, 4), new JsonArray(0, 4)));
        var r = g.Run("ideation.buildShell", new JsonObject { ["id"] = b2 })!;
        Assert.Equal(1, (int)r["knives"]!);
        Assert.Equal(new[] { "Hall", "Study" }, g.Model.OfClass(IfcClass.Space).Select(s => s.Name).Order().ToArray());
    }

    [Fact]
    public void Build_shell_refuses_cells_that_do_not_make_one_outline()
    {
        var f = Project();
        var board = Board(f);
        Assert.Throws<CommandException>(() => f.Run("ideation.buildShell", new JsonObject { ["id"] = board }));
        Cell(f, board, "A", Rect(0, 0, 4, 4));
        Cell(f, board, "B", Rect(10, 0, 14, 4));
        var ex = Assert.Throws<CommandException>(() => f.Run("ideation.buildShell", new JsonObject { ["id"] = board }));
        Assert.Contains("touch", ex.Message);
    }
}
