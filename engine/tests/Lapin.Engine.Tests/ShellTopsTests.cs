using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// Sloped tops and double heights (docs/plan-shell-volume.md §2.7, decision 3674; stage 7): an attic's clear heights read from
/// the body with its areas counted by band (Lapin's indicative 1.80 and 2.20 m, the user's own over them), the roof the body's
/// sloped faces propose, and a cell left open to the room below (a void in the floor, a railing round it).
/// </summary>
public class ShellTopsTests
{
    static (Fixture F, string P, string E) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        f.Run("storey.createMany", new JsonObject { ["heights"] = new JsonArray(3.0), ["name"] = "E{n}", ["start"] = 1 });
        var st = Spatial.Storeys(f.Model).ToList();
        return (f, st[0].Id, st[1].Id);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject StoreyOf(JsonObject r, string sid) => r["storeys"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["storeyId"] == sid);
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();

    /// <summary>A ground floor box 12 × 9 × 3 and over it a gable prism from 3 to 5.5 m, its ridge along y at x = 6.</summary>
    static string Gable(Fixture f)
    {
        var def = new JsonObject
        {
            ["bodies"] = new JsonArray(
                new JsonObject { ["plane"] = "xy", ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(12, 0), new JsonArray(12, 9), new JsonArray(0, 9)), ["depth"] = 3 },
                new JsonObject { ["plane"] = "xz", ["points"] = new JsonArray(new JsonArray(0, 3), new JsonArray(12, 3), new JsonArray(6, 5.5)), ["depth"] = 9 }),
        };
        return (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Attic", ["spec"] = new JsonObject { ["source"] = new JsonObject { ["def"] = def } } })!["id"]!;
    }

    [Fact]
    public void An_attics_clear_heights_are_read_from_the_body_and_its_areas_counted_by_band()
    {
        var (f, p, e) = Project();
        var id = Gable(f);
        var r = Read(f, id);
        // The ground floor is at its full height under the box: nothing said.
        Assert.Null(StoreyOf(r, p)["attic"]);
        // The upper floor is read at its plan cut (4.20 m): 6.24 m wide; its heights from 1.20 at the eaves' cut to 2.50 at the ridge.
        var attic = StoreyOf(r, e)["attic"]!;
        var cell = StoreyOf(r, e)["cells"]!.AsArray().Single()!;
        Assert.Equal(1.2, (double)cell["height"]!["min"]!, 1);
        Assert.Equal(2.5, (double)cell["height"]!["max"]!, 1);
        // Sampled every 10 cm: within a square metre (2 % of the storey) of the exact 12.96, 17.28 and 25.92, adding up to the whole.
        Assert.InRange((double)attic["full"]!, 11.96, 13.96);
        Assert.InRange((double)attic["reduced"]!, 16.28, 18.28);
        Assert.InRange((double)attic["low"]!, 24.92, 26.92);
        Assert.Equal(56.16, (double)attic["full"]! + (double)attic["reduced"]! + (double)attic["low"]!, 2);
        Assert.Contains(r["checks"]!.AsArray(), c => (string?)c!["kind"] == "height" && ((string)c["why"]!).Contains("indicative"));
        // The user's own limits: 1.50 and 2.00.
        Op(f, id, new JsonObject { ["op"] = "attic", ["low"] = 1.5, ["high"] = 2.0 });
        var mine = StoreyOf(Read(f, id), e)["attic"]!;
        Assert.True((double)mine["full"]! > 12.96 + 2 && (double)mine["low"]! < 25.92 - 2);
        Assert.Contains(Read(f, id)["checks"]!.AsArray(), c => (string?)c!["kind"] == "height" && ((string)c["why"]!).Contains("your limits"));
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "attic", ["low"] = 2.5 }));
    }

    [Fact]
    public void The_bodys_sloped_faces_propose_the_roof()
    {
        var (f, _, _) = Project();
        var id = Gable(f);
        var roof = Read(f, id)["roof"]!;
        Assert.Equal("gable", (string)roof["kind"]!);
        Assert.Equal(22.6, (double)roof["pitch"]!, 1);
        Op(f, id, new JsonObject { ["op"] = "roofFromBody" });
        var rules = f.Model.Get(id)!.Attrs["rules"]!;
        Assert.Equal("gable", (string)rules["roof"]!["kind"]!);
        // A flat box proposes none.
        var flat = (string)f.Run("architecture.createShell", new JsonObject { ["rectangle"] = new JsonArray(20, 0, 30, 8) })!["id"]!;
        Assert.Null(Read(f, flat)["roof"]);
        Assert.Throws<CommandException>(() => Op(f, flat, new JsonObject { ["op"] = "roofFromBody" }));
    }

    [Fact]
    public void A_double_height_leaves_a_void_in_the_floor_with_a_railing_round_it()
    {
        var (f, p, e) = Project();
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 6, ["every"] = true });
        var west = (string)StoreyOf(Read(f, id), e)["cells"]!.AsArray().Single(c => (double)c!["seed"]![0]! < 6)!["id"]!;
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "void", ["storeyId"] = p, ["cells"] = new JsonArray(west) }));
        Op(f, id, new JsonObject { ["op"] = "void", ["storeyId"] = e, ["cells"] = new JsonArray(west) });
        Assert.True((bool)StoreyOf(Read(f, id), e)["cells"]!.AsArray().Single(c => (string?)c!["id"] == west)!["void"]!);
        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)b["built"]!, b.ToJsonString());
        Assert.Equal(1, (int)b["counts"]!["voids"]!);
        Assert.True((int?)b["counts"]!["railings"] >= 1);
        var text = (string)f.Session.Query("architecture.shellLayout", new JsonObject { ["id"] = id })!["text"]!;
        Assert.Contains(": railing", text);
        // Off again: no void when built again.
        Op(f, id, new JsonObject { ["op"] = "void", ["storeyId"] = e, ["cells"] = new JsonArray(west), ["on"] = false });
        var b2 = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.Null(b2["counts"]!["voids"]);
    }
}
