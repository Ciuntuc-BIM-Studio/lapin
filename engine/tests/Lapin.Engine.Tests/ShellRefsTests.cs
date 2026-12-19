using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Shell;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// References between the shell's lines (docs/plan-shell-engine.md §2.3, S1, decision 3827; built as docs/plan-shell-simple.md
/// item 4, decision 3848): a knife placed from another knife or from a side of the body, a directed graph evaluated in closed
/// form on each storey, loops refused naming them, a parent deleted leaving its children measured from its own parent, Adjust
/// holding what the padlock keeps, and projects saved before reading, laying out and building as they did.
/// </summary>
public class ShellRefsTests
{
    /// <summary>Two storeys of 3 m and a grid of axes at x = 0, 6, 12 and y = 0, 9; a 12 × 9 shell over it.</summary>
    static (Fixture F, string Shell, string[] Storeys, string[] Ax, string[] Ay) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        f.Run("storey.createMany", new JsonObject { ["heights"] = new JsonArray(3.0), ["name"] = "E{n}", ["start"] = 1 });
        f.Run("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(6, 6), ["y"] = new JsonArray(9) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Body", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        var axes = Read(f, id)["axes"]!;
        return (f, id, [.. Spatial.Storeys(f.Model).Select(s => s.Id)],
            [.. axes["x"]!.AsArray().Select(a => (string)a!["name"]!)], [.. axes["y"]!.AsArray().Select(a => (string)a!["name"]!)]);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject StoreyOf(JsonObject read, string storeyId) => read["storeys"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["storeyId"] == storeyId);
    static JsonObject Knife(JsonObject read, string storeyId, string id) => StoreyOf(read, storeyId)["knives"]!.AsArray().Single(k => (string?)k!["id"] == id)!.AsObject();
    static double At(Fixture f, string shell, string storey, string knife) => (double)Knife(Read(f, shell), storey, knife)["at"]!;
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static JsonObject Spec(Fixture f, string id, string knife) => ShellModel.SpecOf(f.Model.Get(id)!)["knives"]!.AsArray().Single(k => (string?)k!["id"] == knife)!.AsObject();

    [Fact]
    public void A_knife_1_50_from_another_follows_it_when_it_moves()
    {
        var (f, id, st, ax, _) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 2.0, ["every"] = true });                          // k1, the hall's line
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["ref"] = "k1", ["offset"] = 1.5, ["every"] = true });      // k2, 1.50 from it
        var k2 = Knife(Read(f, id), st[0], "k2");
        Assert.Equal(3.5, (double)k2["at"]!, 6);
        Assert.Equal("ref", (string)k2["kind"]!);
        Assert.Equal("k1 + 1.50", (string)k2["label"]!);
        Assert.Equal("k1", (string?)k2["parent"]);
        Assert.Equal(2.0, (double)k2["parentAt"]!, 6);
        Assert.True((bool)k2["locked"]!);
        // k1 moved 0.30: k2 moves with it and keeps its 1.50.
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = 2.3 });
        Assert.Equal(3.8, At(f, id, st[0], "k2"), 6);
        Assert.Equal(3.8, At(f, id, st[1], "k2"), 6);
        // Dragged itself, its offset changes and k1 stays.
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k2", ["to"] = 4.3 });
        Assert.Equal(2.0, (double)Spec(f, id, "k2")["offset"]!, 6);
        Assert.Equal(2.3, At(f, id, st[0], "k1"), 6);
        // A chain: k3 0.80 from k2, so from k1 through it; k1 moved carries both.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["ref"] = "k2", ["offset"] = 0.8, ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = 2.0 });
        Assert.Equal(4.0, At(f, id, st[0], "k2"), 6);
        Assert.Equal(4.8, At(f, id, st[0], "k3"), 6);
        // A knife cannot follow one that runs the other way: said, and left out.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["ref"] = "k1", ["offset"] = 1, ["every"] = true });
        var r = Read(f, id);
        Assert.DoesNotContain(StoreyOf(r, st[0])["knives"]!.AsArray(), k => (string?)k!["id"] == "k4");
        Assert.Contains(StoreyOf(r, st[0])["problems"]!.AsArray(), p => ((string)p!).Contains("does not run the same way"));
        _ = ax;
    }

    [Fact]
    public void A_knife_0_90_from_the_north_face_follows_each_storeys_own_face()
    {
        var (f, id, st, _, _) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["ref"] = "face:N", ["offset"] = -0.9, ["every"] = true });
        Assert.Equal(8.1, At(f, id, st[0], "k1"), 6);
        Assert.Equal(8.1, At(f, id, st[1], "k1"), 6);
        Assert.Equal("N face − 0.90", (string)Knife(Read(f, id), st[0], "k1")["label"]!);
        // The upper storey steps back 1.00 on the north: its knife follows its own face; the ground floor's stays.
        var north = StoreyOf(Read(f, id), st[1])["segments"]!.AsArray().Single(s => (string?)s!["facing"] == "N")!;
        Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = st[1], ["segment"] = (string)north["id"]!, ["by"] = -1.0 });
        Assert.Equal(8.1, At(f, id, st[0], "k1"), 6);
        Assert.Equal(7.1, At(f, id, st[1], "k1"), 6);
        // The body's width changed by its parameter: the face moves on every storey, and the knife with it.
        Op(f, id, new JsonObject { ["op"] = "values", ["values"] = new JsonObject { ["D"] = 10.0 } });
        Assert.Equal(9.1, At(f, id, st[0], "k1"), 6);
        // A face that runs the other way is no reference for a knife across x.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["ref"] = "face:N", ["offset"] = 1, ["every"] = true });
        Assert.Contains(StoreyOf(Read(f, id), st[0])["problems"]!.AsArray(), p => ((string)p!).Contains("N face"));
    }

    [Fact]
    public void A_reference_that_closes_a_loop_is_refused_naming_it()
    {
        var (f, id, _, _, _) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 2.0, ["every"] = true });                          // k1
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["ref"] = "k1", ["offset"] = 1.5, ["every"] = true });      // k2
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["ref"] = "k2", ["offset"] = 1.0, ["every"] = true });      // k3
        var before = ShellModel.SpecOf(f.Model.Get(id)!);
        var e = Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "setKnife", ["id"] = "k1", ["ref"] = "k3" }));
        Assert.Contains("k1 → k3 → k2 → k1", e.Message);
        Assert.Contains("cannot follow what follows it", e.Message);
        // The padlock on a dimension to a knife that follows it: the same answer.
        var e2 = Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "lock", ["id"] = "k1", ["to"] = "k3" }));
        Assert.Contains("k1 → k2 → k3 → k1", e2.Message);
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "setKnife", ["id"] = "k1", ["ref"] = "k1" }));
        Assert.True(JsonNode.DeepEquals(before, ShellModel.SpecOf(f.Model.Get(id)!)));
    }

    [Fact]
    public void A_parent_deleted_leaves_its_child_where_it_is_measured_from_the_grandparent()
    {
        var (f, id, st, ax, _) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["axis"] = ax[0], ["offset"] = 1.2, ["every"] = true });   // k1: A + 1.20
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["ref"] = "k1", ["offset"] = 1.5, ["every"] = true });      // k2: 1.50 from k1
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 9.0, ["every"] = true });                          // k3: free
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["ref"] = "k3", ["offset"] = 1.25, ["every"] = true });     // k4: 1.25 from k3
        Op(f, id, new JsonObject { ["op"] = "deleteKnife", ["id"] = "k1" });
        var k2 = Knife(Read(f, id), st[0], "k2");
        Assert.Equal(2.7, (double)k2["at"]!, 6);
        Assert.Equal($"{ax[0]} + 2.70", (string)k2["label"]!);
        Assert.Equal(ax[0], (string?)Spec(f, id, "k2")["axis"]);
        // A free parent deleted: its child is free where it was, exact (off the module).
        Op(f, id, new JsonObject { ["op"] = "deleteKnife", ["id"] = "k3" });
        var k4 = Spec(f, id, "k4");
        Assert.Equal(10.25, (double)k4["at"]!, 6);
        Assert.True((bool)k4["exact"]!);
        Assert.Null(k4["ref"]);
        Assert.Equal(10.25, At(f, id, st[0], "k4"), 6);
    }

    [Fact]
    public void Adjust_moves_an_adjustable_offset_and_holds_a_locked_one()
    {
        var (f, id, _, ax, _) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 1.0, ["every"] = true });                                         // k1: free, a room 1 m deep
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["axis"] = ax[1], ["offset"] = 0.5, ["every"] = true });                    // k2: adjustable
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 8.5, ["every"] = true });                                         // k3
        Op(f, id, new JsonObject { ["op"] = "lock", ["id"] = "k3", ["to"] = "face:N" });                                                       // k3 kept 0.50 from the north face
        Assert.Equal("face:N", (string?)Spec(f, id, "k3")["ref"]);
        Assert.Equal(-0.5, (double)Spec(f, id, "k3")["offset"]!, 6);
        var r = f.Session.Query("architecture.adjustShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)r["ok"]!, r.ToJsonString());
        var moved = r["knives"]!.AsArray().Select(x => (string)x!["id"]!).ToList();
        Assert.Contains("k1", moved);
        Assert.DoesNotContain("k3", moved);
        // The layout's text names the locked line among those Adjust keeps.
        var read = ShellModel.Read(f.Model, f.Session.Catalog, f.Model.Get(id)!, null);
        Assert.Contains(ShellLayout.Text(read).Fixed, x => x.Dir == 'y' && Math.Abs(x.At - 8.5) < 1e-6);
    }

    [Fact]
    public void A_project_saved_before_reads_lays_out_and_builds_as_it_did()
    {
        // Every kind of knife written before references existed: on an axis, at an offset, at a value, free, exact, a T, a diagonal.
        var (f, id, st, ax, ay) = Project();
        var old = ShellModel.SpecOf(f.Model.Get(id)!);
        old["knives"] = JsonNode.Parse($$"""
            [{"id":"k1","dir":"x","axis":"{{ax[1]}}","offset":1.2,"storeys":"all"},
             {"id":"k2","dir":"y","at":4.2,"storeys":"all"},
             {"id":"k3","dir":"x","axis":"{{ax[0]}}","value":"hall_w","storeys":["{{st[0]}}"],"to":"k2"},
             {"id":"k4","dir":"y","exact":true,"at":6.357,"storeys":["{{st[1]}}"]},
             {"id":"k5","dir":"x","axis":"{{ax[1]}}","storeys":"all"}]
            """);
        old["inputs"] = new JsonObject { ["hall_w"] = 1.5 };
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = old.DeepClone() });
        // Stored exactly as given: no key added, removed or reordered.
        var stored = ShellModel.SpecOf(f.Model.Get(id)!);
        Assert.Equal(old["knives"]!.ToJsonString(), stored["knives"]!.ToJsonString());
        var r = Read(f, id);
        Assert.Equal("offset", (string)Knife(r, st[0], "k1")["kind"]!);
        Assert.Equal(7.2, (double)Knife(r, st[0], "k1")["at"]!, 6);
        Assert.Equal("value", (string)Knife(r, st[0], "k3")["kind"]!);
        Assert.Equal(1.5, (double)Knife(r, st[0], "k3")["at"]!, 6);
        Assert.Equal(4.2, (double)Knife(r, st[0], "k3")["to"]!, 6);
        Assert.Equal(6.357, (double)Knife(r, st[1], "k4")["at"]!, 6);
        Assert.False((bool)Knife(r, st[0], "k1")["locked"]!);
        // The layout's text as it was written before (its cut trees on the references).
        var text = (string)f.Session.Query("architecture.shellLayout", new JsonObject { ["id"] = id })!["text"]!;
        Assert.Contains($"L1 ({ax[0]}..{ax[2]}, {ay[0]}..{ay[1]}): ", text);
        Assert.Contains($"{ax[0]}+hall_w", text);
        Assert.Contains($"{ax[1]}+1.2", text);
        Assert.True(text.Contains("6.357"), text);
        // Built twice: the second build changes nothing and every GlobalId stays.
        var ids = f.Model.Entities.Where(e => e.Attrs["spaceLayout"] is JsonObject o && (string?)o["layout"] == "shell:" + id).Select(e => e.Id).Order().ToList();
        Assert.NotEmpty(ids);
        var again = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = stored.DeepClone() })!;
        Assert.False((bool)again["changed"]!);
        Assert.Equal(ids, f.Model.Entities.Where(e => e.Attrs["spaceLayout"] is JsonObject o && (string?)o["layout"] == "shell:" + id).Select(e => e.Id).Order().ToList());
        // Its checks list no line off the module (only a reference's positions are listed so).
        Assert.DoesNotContain(r["checks"]!.AsArray(), c => (string?)c!["kind"] == "offModule");
    }
}
