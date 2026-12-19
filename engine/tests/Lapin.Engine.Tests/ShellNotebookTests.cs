using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// The shell in the notebook (docs/plan-shell-volume.md §2.5, decision 3672; stage 5): a <c>[layout]</c> text that says
/// <c>shell: Body</c> drawn from the project's shell with what it adds (programme lines, assign lines, needs, edges), built as
/// the shell is; layout styles kept in the project and named by a build, a shell or a space.
/// </summary>
public class ShellNotebookTests
{
    /// <summary>One storey P, a 12 × 9 shell „Body” cut at x = 6 and y = 4.5 (cells l0s3.l0s0, k1.l0s0, l0s3.k2, k1.k2).</summary>
    static (Fixture F, string Shell, string Storey) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Body", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["value"] = "hall_x", ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "inputs", ["inputs"] = new JsonObject { ["hall_x"] = 6 } });
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 4.5, ["every"] = true });
        return (f, id, first.Id);
    }

    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static JsonObject ReadLayout(Fixture f, string text, JsonObject? inputs = null) =>
        f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = text, ["inputs"] = inputs })!.AsObject();
    static string[] Cells(Fixture f, string id) =>
        [.. f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!["storeys"]![0]!["cells"]!.AsArray().OrderBy(c => (double)c!["seed"]![0]!).ThenBy(c => (double)c!["seed"]![1]!).Select(c => (string)c!["id"]!)];

    const string Cell = """
        shell: Body
        living  = room Living 50 "Living room"
        kitchen = room Kitchen 25
        need kitchen ~ living
        """;

    [Fact]
    public void A_layout_cell_drawn_from_the_shell_takes_its_outline_and_adds_rooms_needs_and_values()
    {
        var (f, id, _) = Project();
        var c = Cells(f, id); // west-south, west-north, east-south, east-north
        var text = Cell + $"\nassign P living: {c[0]}, {c[1]}\nassign L1 kitchen: {c[2]}\n";
        var r = ReadLayout(f, text);
        Assert.True((bool)r["ok"]!, r.ToJsonString());
        Assert.Equal(id, (string)r["shell"]!["id"]!);
        var spaces = r["storeys"]![0]!["spaces"]!.AsArray();
        Assert.Equal(54, (double)spaces.Single(s => (string?)s!["id"] == "living")!["area"]!, 6);
        Assert.Equal("Living room", (string)spaces.Single(s => (string?)s!["id"] == "living")!["name"]!);
        // The unassigned cell is a room of its own; the need is checked.
        Assert.Equal(3, spaces.Count);
        Assert.Contains(r["checks"]!.AsArray(), x => (string?)x!["level"] == "need" && (bool)x["ok"]!);
        // The notebook's value moves the knife it names (the shell keeps its own until then).
        var moved = ReadLayout(f, text, new JsonObject { ["hall_x"] = 7 });
        Assert.Equal(63, (double)moved["storeys"]![0]!["spaces"]!.AsArray().Single(s => (string?)s!["id"] == "living")!["area"]!, 6);
        // Nothing in the project changed: reading composes, it does not write.
        Assert.Null(f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!["spec"]!["programme"]);
        // What is wrong is said: a shell the project does not have, a cell it does not have, a tree in a shell's layout.
        Assert.False((bool)ReadLayout(f, "shell: Nope\n")["ok"]!);
        Assert.Contains("no cell", (string)ReadLayout(f, Cell + "\nassign P living: Z.9\n")["errors"]![0]!["message"]!);
        Assert.False((bool)ReadLayout(f, Cell + "\nP: x@6 [living, kitchen]\n")["ok"]!);
        Assert.False((bool)ReadLayout(f, "assign P living: A.1\n")["ok"]!);
        // The text writes back the same lines (the shell's line, the assignments).
        var back = (string)f.Session.Query("architecture.layoutText", new JsonObject { ["text"] = text })!["text"]!;
        Assert.Equal(text, back);
        var parsed = LayoutText.Write(LayoutText.Parse(text));
        Assert.Contains("shell: Body", parsed);
        Assert.Contains($"assign P living: {c[0]}, {c[1]}", parsed);
    }

    [Fact]
    public void Built_from_the_notebook_the_shell_takes_the_cells_additions_and_builds_as_it_does()
    {
        var (f, id, _) = Project();
        var c = Cells(f, id);
        var text = Cell + $"\nassign P living: {c[0]}, {c[1]}\nassign P kitchen: {c[2]}\n";
        var b = f.Run("buildLayout", text);
        Assert.True((bool)b["built"]!);
        // The additions are the shell's now, and what was built is the shell's (Tab enters its edit mode).
        var read = f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!;
        Assert.Equal(2, read["programme"]!.AsArray().Count);
        Assert.True((bool)read["upToDate"]!);
        var made = f.Model.Entities.Where(e => e.Attrs["spaceLayout"] is JsonObject o && (string?)o["layout"] == "shell:" + id).Select(e => e.Id).Order().ToList();
        Assert.NotEmpty(made);
        // Run all again, with a value that moves the knife: the same elements.
        f.Run("architecture.buildLayout", new JsonObject { ["text"] = text, ["inputs"] = new JsonObject { ["hall_x"] = 6.5 } });
        var again = f.Model.Entities.Where(e => e.Attrs["spaceLayout"] is JsonObject o && (string?)o["layout"] == "shell:" + id).Select(e => e.Id).Order().ToList();
        Assert.Equal(made, again);
        Assert.Equal(6.5, (double)f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!["spec"]!["inputs"]!["hall_x"]!, 6);
    }

    [Fact]
    public void Styles_kept_in_the_project_give_their_rules_under_a_builds_own_and_a_spaces_openings()
    {
        var (f, id, st) = Project();
        var style = (string)f.Run("architecture.saveLayoutStyle", new JsonObject
        {
            ["name"] = "Bare",
            ["rules"] = new JsonObject
            {
                ["openingDefaults"] = false,
                ["openings"] = new JsonObject { ["Living"] = new JsonArray(new JsonObject { ["kind"] = "window", ["facade"] = "S", ["count"] = 2 }) },
            },
        })!["id"]!;
        Assert.Single(f.Session.Query("architecture.layoutStyles", new JsonObject())!["styles"]!.AsArray(), x => x!["builtIn"] == null);
        Assert.Throws<CommandException>(() => f.Run("architecture.saveLayoutStyle", new JsonObject { ["name"] = "bare", ["rules"] = new JsonObject() }));
        // Resolved: the build's own rules over the style's, a space's style giving its openings by function.
        var layout = LayoutText.Parse("living = room Living 30 style=Bare\nP: living\n");
        var rules = LayoutStyles.Resolve(f.Model, new JsonObject { ["style"] = "Bare", ["openingDefaults"] = true }, layout);
        Assert.True((bool)rules["openingDefaults"]!);
        Assert.Equal(2, (int)rules["openings"]!["living"]![0]!["count"]!);
        Assert.Throws<CommandException>(() => LayoutStyles.Resolve(f.Model, new JsonObject { ["style"] = "Nope" }, layout));
        // The shell carries a style: a programme room built without doors or windows by default.
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "hall", ["function"] = "Circulation" });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "bed", ["function"] = "Bedroom" });
        var c = Cells(f, id);
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = st, ["space"] = "hall", ["cells"] = new JsonArray(c[0], c[1]) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = st, ["space"] = "bed", ["cells"] = new JsonArray(c[2], c[3]) });
        Op(f, id, new JsonObject { ["op"] = "style", ["style"] = "Bare" });
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        Assert.Empty(f.Model.OfClass(IfcClass.Door));
        // The style changed in the project: the shell is out of date, built again its doors come.
        f.Run("architecture.saveLayoutStyle", new JsonObject { ["id"] = style, ["name"] = "Bare", ["rules"] = new JsonObject { ["openingDefaults"] = true } });
        Assert.False((bool)f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!["upToDate"]!);
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        Assert.NotEmpty(f.Model.OfClass(IfcClass.Door));
    }
}

static class ShellNotebookFixture
{
    public static JsonObject Run(this Fixture f, string command, string text) => f.Run("architecture." + command, new JsonObject { ["text"] = text })!.AsObject();
}
