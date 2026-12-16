using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// What the shell's edit mode needs of the engine beyond stages 1–7 (docs/plan-shell-volume.md, decisions 3749, 3751, 3752): the
/// segment brush's roles (a piece of a line, or the whole boundary between two spaces) read back per storey; part of a side
/// pushed (a step in the footprint); the body moved into a project part for the Parts editor.
/// </summary>
public class ShellEditingTests
{
    /// <summary>One storey P (3 m), a 12 × 9 shell from the origin, a knife across x at 6 and one across y at 4.5: four cells.</summary>
    static (Fixture F, string Shell, string Storey) Project(bool knives = true)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Body", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        if (knives)
        {
            Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 6, ["every"] = true });
            Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 4.5, ["every"] = true });
        }
        return (f, id, first.Id);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject Storey(JsonObject read, int i = 0) => read["storeys"]!.AsArray()[i]!.AsObject();
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static string Text(Fixture f, string id) => (string)f.Session.Query("architecture.shellLayout", new JsonObject { ["id"] = id })!["text"]!;

    static readonly string Out = Lapin.Architecture.SpaceLayout.LayoutText.Outside;
    static IEnumerable<JsonObject> Roles(JsonObject storey) => storey["roles"]!.AsArray().Select(x => x!.AsObject());
    static bool OnX(JsonObject p, double x, double y0, double y1) =>
        Math.Abs((double)p["a"]![0]! - x) < 1e-6 && Math.Abs((double)p["b"]![0]! - x) < 1e-6
        && Math.Min((double)p["a"]![1]!, (double)p["b"]![1]!) >= y0 - 1e-6 && Math.Max((double)p["a"]![1]!, (double)p["b"]![1]!) <= y1 + 1e-6;

    [Fact]
    public void The_brush_gives_a_piece_of_a_line_or_a_whole_boundary_a_role_read_back_with_the_storey()
    {
        var (f, id, st) = Project();
        // Without a programme: the four cells are rooms of their own; the boundaries come by code (shell outside, partitions inside).
        var roles = Roles(Storey(Read(f, id))).ToList();
        Assert.Contains(roles, p => (string?)p["role"] == "shell" && ((string?)p["high"] == Out || (string?)p["low"] == Out));
        var inner = roles.Where(p => OnX(p, 6, 0, 4.5)).ToList();
        Assert.NotEmpty(inner);
        Assert.All(inner, p => { Assert.Equal("partition", (string?)p["role"]); Assert.False((bool)p["override"]!); });

        // A piece: the knife at x 6 between y 0 and 4.5, glazed.
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = st, ["dir"] = "x", ["at"] = 6, ["from"] = 4.5, ["to"] = 0, ["role"] = "glazed" });
        Assert.Contains("L1 edge x=6.0 0.0..4.5: glazed", Text(f, id));
        var after = Roles(Storey(Read(f, id))).ToList();
        Assert.All(after.Where(p => OnX(p, 6, 0, 4.5)), p => { Assert.Equal("glazed", (string?)p["role"]); Assert.True((bool)p["override"]!); });
        Assert.All(after.Where(p => OnX(p, 6, 4.5, 9)), p => Assert.Equal("partition", (string?)p["role"]));
        // The same piece again replaces it; a null role takes it away (back to the role from code).
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = st, ["dir"] = "x", ["at"] = 6, ["from"] = 0, ["to"] = 4.5, ["role"] = "open" });
        Assert.Single(Read(f, id)["spec"]!["edges"]!.AsArray());
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = st, ["dir"] = "x", ["at"] = 6, ["from"] = 0, ["to"] = 4.5, ["role"] = null });
        Assert.Null(Read(f, id)["spec"]!["edges"]);

        // Shift: the whole boundary between two spaces, by their ids, the north pair across the knife at 6.
        var north = Roles(Storey(Read(f, id))).First(p => OnX(p, 6, 4.5, 9));
        var (a, b) = ((string)north["low"]!, (string)north["high"]!);
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = st, ["a"] = a, ["b"] = b, ["role"] = "railing" });
        Assert.Contains($"L1 edge {a}|{b}: railing", Text(f, id));
        Assert.All(Roles(Storey(Read(f, id))).Where(p => OnX(p, 6, 4.5, 9)), p => Assert.Equal("railing", (string?)p["role"]));
        // Built: the glazed and railing boundaries are what the space layout builds of them (no wall on the railing's line).
        Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = st, ["dir"] = "x", ["at"] = 6, ["from"] = 0, ["to"] = 4.5, ["role"] = "glazed" });
        var applied = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True(f.Model.OfClass("IfcCurtainWall").Any(), applied.ToJsonString());
        Assert.NotEmpty(f.Model.OfClass(Lapin.Architecture.Stairs.Railings.Class));

        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = st, ["dir"] = "x", ["at"] = 6, ["from"] = 1, ["to"] = 1, ["role"] = "open" }));
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "edge", ["storeyId"] = st, ["role"] = "open" }));
    }

    [Fact]
    public void Part_of_a_side_pushed_makes_a_step_kept_by_the_storey_above_unless_shift()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        f.Run("storey.createMany", new JsonObject { ["heights"] = new JsonArray(3.0), ["name"] = "E{n}", ["start"] = 1 });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Body", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        var p = Storey(Read(f, id));
        var south = p["segments"]!.AsArray().Single(s => (string?)s!["facing"] == "S")!;
        // The south side's middle third pushed in by 2 m: 108 − 8 = 100 m², eight corners.
        Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = (string)p["storeyId"]!, ["segment"] = (string)south["id"]!, ["by"] = -2, ["from"] = 4, ["to"] = 8 });
        var r = Read(f, id);
        Assert.Equal(100, (double)Storey(r)["area"]!, 6);
        Assert.Equal(8, Storey(r)["rings"]![0]!["points"]!.AsArray().Count);
        var edit = Storey(r)["edits"]!.AsArray().Single()!;
        Assert.Equal(4, (double)edit["from"]!);
        Assert.Equal(8, (double)edit["to"]!);
        // The storey above keeps the rectangle (it was "as below").
        Assert.Equal(108, (double)Storey(r, 1)["area"]!, 6);

        // At a corner, out by 1 m with Shift: a step from the corner, on this storey and the one above.
        var east = Storey(r)["segments"]!.AsArray().Where(s => (string?)s!["facing"] == "E").MaxBy(s => (double)s!["a"]![0]!)!;
        Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = (string)p["storeyId"]!, ["segment"] = (string)east["id"]!, ["by"] = 1, ["from"] = 0, ["to"] = 3, ["above"] = true });
        r = Read(f, id);
        Assert.Equal(103, (double)Storey(r)["area"]!, 6);
        Assert.Equal(111, (double)Storey(r, 1)["area"]!, 6);
        // The whole side given is the ordinary push.
        var north = Storey(r)["segments"]!.AsArray().Where(s => (string?)s!["facing"] == "N").MaxBy(s => (double)s!["a"]![1]!)!;
        Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = (string)p["storeyId"]!, ["segment"] = (string)north["id"]!, ["by"] = 1, ["from"] = -5, ["to"] = 50 });
        Assert.Equal(115, (double)Storey(Read(f, id))["area"]!, 6);
        // Off the side, or too far in: refused, saying why.
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = (string)p["storeyId"]!, ["segment"] = (string)north["id"]!, ["by"] = 1, ["from"] = 40, ["to"] = 50 }));
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = (string)p["storeyId"]!, ["segment"] = (string)north["id"]!, ["by"] = -20, ["from"] = 1, ["to"] = 2 }));
        // Built: the step's walls.
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        Assert.True(f.Model.OfClass(IfcClass.Wall).Count() >= 8 + 6);
    }

    [Fact]
    public void The_body_moves_into_a_project_part_for_the_parts_editor_in_one_undo_step()
    {
        var (f, id, _) = Project(knives: false);
        var before = Read(f, id);
        var spec = before["spec"]!.AsObject();
        // The draft (W 14) written with it.
        var draft = (JsonObject)spec.DeepClone();
        draft["source"]!["values"] = new JsonObject { ["W"] = 14.0 };
        var r = f.Run("architecture.shellSourceToPart", new JsonObject { ["id"] = id, ["spec"] = draft })!;
        Assert.True((bool)r["made"]!);
        var partId = (string)r["partId"]!;
        var part = f.Model.Get(partId)!;
        Assert.Equal("Body body", part.Name);
        Assert.NotNull(part.Attrs["def"]);
        var after = Read(f, id);
        Assert.Equal(partId, (string)after["spec"]!["source"]!["partId"]!);
        Assert.Null(after["spec"]!["source"]!["def"]);
        Assert.Equal(14 * 9, (double)Storey(after)["area"]!, 6);
        Assert.Contains(after["params"]!.AsArray(), p => (string?)p!["key"] == "W");
        // Again: the part stays, nothing made.
        Assert.False((bool)f.Run("architecture.shellSourceToPart", new JsonObject { ["id"] = id })!["made"]!);
        // The part edited (its default width) and the shell follows it; the shell's own value still wins.
        var def = (JsonObject)part.Attrs["def"]!.DeepClone();
        Op(f, id, new JsonObject { ["op"] = "values", ["values"] = new JsonObject { ["W"] = null } });
        foreach (var prm in def["params"]!.AsArray()) if ((string?)prm!["key"] == "W") prm["default"] = 10;
        f.Run("studio.updatePart", new JsonObject { ["id"] = partId, ["def"] = def });
        Assert.Equal(90, (double)Storey(Read(f, id))["area"]!, 6);
        // Undone: the part edit, the value, then the move: the shell holds its own source again and the part is gone.
        f.Session.Undo(); f.Session.Undo(); f.Session.Undo();
        Assert.Null(f.Model.Get(partId));
        Assert.NotNull(Read(f, id)["spec"]!["source"]!["def"]);
        Assert.Equal(108, (double)Storey(Read(f, id))["area"]!, 6);
    }
}
