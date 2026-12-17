using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// The shell's source solid before it is cut (docs/plan-shell-volume.md §2.2, decision 3785): <c>architecture.shellBody</c> gives
/// the part's bodies as triangles with their edges, built by the part's own code; <c>readShell</c> carries only its key, which
/// changes when the solid does (a value, a draft, the project's part edited, a sloped top) and stays when it does not.
/// </summary>
public class ShellBodyTests
{
    static (Fixture F, string Shell) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        f.Run("storey.createMany", new JsonObject { ["heights"] = new JsonArray(3.0), ["name"] = "E{n}", ["start"] = 1 });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Body", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        return (f, id);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject Body(Fixture f, JsonObject args) => f.Session.Query("architecture.shellBody", args)!.AsObject();
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();

    static (double X0, double Y0, double Z0, double X1, double Y1, double Z1) Bounds(JsonObject body)
    {
        var p = body["bodies"]!.AsArray().SelectMany(b => b!["positions"]!.AsArray().Select(x => (double)x!)).ToList();
        var xs = p.Where((_, i) => i % 3 == 0).ToList(); var ys = p.Where((_, i) => i % 3 == 1).ToList(); var zs = p.Where((_, i) => i % 3 == 2).ToList();
        return (xs.Min(), ys.Min(), zs.Min(), xs.Max(), ys.Max(), zs.Max());
    }

    [Fact]
    public void The_source_solid_comes_as_triangles_and_edges_with_its_key_in_the_read()
    {
        var (f, id) = Project();
        var r = Read(f, id);
        var body = Body(f, new JsonObject { ["id"] = id });
        Assert.True((bool)body["ok"]!);
        Assert.Equal((string)r["bodyKey"]!, (string)body["key"]!);
        // A 12 × 9 box up to the top storey (6 m): 12 triangles, its 12 edges, 648 m³.
        var b = body["bodies"]!.AsArray().Single()!;
        Assert.Equal(36, b["indices"]!.AsArray().Count);
        Assert.Equal(12 * 6, b["edges"]!.AsArray().Count);
        Assert.Equal(648, (double)body["volume"]!, 6);
        Assert.Equal((0.0, 0.0, 0.0, 12.0, 9.0, 6.0), Bounds(body));
        // Read again with nothing changed: the same key, so the window keeps its mesh.
        Assert.Equal((string)r["bodyKey"]!, (string)Read(f, id)["bodyKey"]!);
        // An edit that does not touch the source (a knife): the same key.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 6, ["every"] = true });
        Assert.Equal((string)r["bodyKey"]!, (string)Read(f, id)["bodyKey"]!);
    }

    [Fact]
    public void A_value_set_or_a_draft_changes_the_key_and_the_solid()
    {
        var (f, id) = Project();
        var key = (string)Read(f, id)["bodyKey"]!;
        // A draft (edit mode's spec not applied): W 14, read as readShell reads it.
        var draft = (JsonObject)Read(f, id)["spec"]!.DeepClone();
        draft["source"]!["values"] = new JsonObject { ["W"] = 14.0 };
        var dr = f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id, ["spec"] = draft })!;
        var db = Body(f, new JsonObject { ["id"] = id, ["spec"] = draft.DeepClone() });
        Assert.NotEqual(key, (string)dr["bodyKey"]!);
        Assert.Equal((string)dr["bodyKey"]!, (string)db["key"]!);
        Assert.Equal(14, Bounds(db).X1, 6);
        // Applied as a value (one undo step): the stored shell's key follows.
        Op(f, id, new JsonObject { ["op"] = "values", ["values"] = new JsonObject { ["W"] = 14 } });
        Assert.Equal((string)dr["bodyKey"]!, (string)Read(f, id)["bodyKey"]!);
        // The project's part edited in the Parts editor (its default depth): the shell's body follows.
        var partId = (string)f.Run("architecture.shellSourceToPart", new JsonObject { ["id"] = id })!["partId"]!;
        var before = (string)Read(f, id)["bodyKey"]!;
        var def = (JsonObject)f.Model.Get(partId)!.Attrs["def"]!.DeepClone();
        foreach (var prm in def["params"]!.AsArray()) if ((string?)prm!["key"] == "D") prm["default"] = 11;
        f.Run("studio.updatePart", new JsonObject { ["id"] = partId, ["def"] = def });
        Assert.NotEqual(before, (string)Read(f, id)["bodyKey"]!);
        Assert.Equal(11, Bounds(Body(f, new JsonObject { ["id"] = id })).Y1, 6);
    }

    [Fact]
    public void A_gable_bodys_sloped_top_is_drawn_whole_above_the_storeys_cuts()
    {
        var (f, _) = Project();
        var def = new JsonObject
        {
            ["bodies"] = new JsonArray(
                new JsonObject { ["plane"] = "xy", ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(12, 0), new JsonArray(12, 9), new JsonArray(0, 9)), ["depth"] = 3 },
                new JsonObject { ["plane"] = "xz", ["points"] = new JsonArray(new JsonArray(0, 3), new JsonArray(12, 3), new JsonArray(6, 5.5)), ["depth"] = 9 }),
        };
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Attic", ["spec"] = new JsonObject { ["source"] = new JsonObject { ["def"] = def } } })!["id"]!;
        var body = Body(f, new JsonObject { ["id"] = id });
        Assert.Equal(2, body["bodies"]!.AsArray().Count);
        // The ridge at 5.5 m, above the upper storey's cut (4.20): the part as it is, not as cut.
        Assert.Equal(5.5, Bounds(body).Z1, 4);
        Assert.Equal(12 * 9 * 3 + 12 * 2.5 / 2 * 9, (double)body["volume"]!, 4);
    }

    [Fact]
    public void A_source_that_does_not_build_says_why_and_draws_nothing()
    {
        var (f, id) = Project();
        var draft = (JsonObject)Read(f, id)["spec"]!.DeepClone();
        draft["source"] = new JsonObject { ["def"] = new JsonObject { ["bodies"] = new JsonArray(new JsonObject
        {
            ["plane"] = "xy", ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray("Nowhere", 0), new JsonArray("Nowhere", 9), new JsonArray(0, 9)), ["depth"] = 3,
        }) } };
        var body = Body(f, new JsonObject { ["id"] = id, ["spec"] = draft });
        Assert.False((bool)body["ok"]!);
        Assert.Empty(body["bodies"]!.AsArray());
        Assert.Null(body["key"]);
        Assert.False(string.IsNullOrEmpty((string?)body["message"]));
    }
}
