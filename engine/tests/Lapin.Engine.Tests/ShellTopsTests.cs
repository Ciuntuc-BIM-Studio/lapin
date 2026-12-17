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
        // Exact (decision 3755: the cell clipped by the faces and their iso-height lines): 12.96, 17.28 and 25.92, adding up to the whole;
        // the rooms' net areas count the full and reduced bands (Lapin's indicative rule).
        Assert.Equal(12.96, (double)attic["full"]!, 3);
        Assert.Equal(17.28, (double)attic["reduced"]!, 3);
        Assert.Equal(25.92, (double)attic["low"]!, 3);
        Assert.Equal(30.24, (double)attic["counted"]!, 3);
        Assert.Equal(56.16, (double)attic["full"]! + (double)attic["reduced"]! + (double)attic["low"]!, 3);
        Assert.Contains(r["checks"]!.AsArray(), c => (string?)c!["kind"] == "height" && ((string)c["why"]!).Contains("indicative"));
        // The user's own limits: 1.50 and 2.00.
        Op(f, id, new JsonObject { ["op"] = "attic", ["low"] = 1.5, ["high"] = 2.0 });
        var mine = StoreyOf(Read(f, id), e)["attic"]!;
        // At 1.50 and 2.00: x = 3.6 and 4.8 from each eave's cut at 2.88.
        Assert.Equal(2 * 1.2 * 9, (double)mine["full"]!, 3);
        Assert.Equal(2 * 0.72 * 9, (double)mine["low"]!, 3);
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

    [Fact]
    public void An_attic_rooms_net_area_leaves_out_the_low_band_and_its_quantities_say_so()
    {
        var (f, _, e) = Project();
        var id = Gable(f);
        var b = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!;
        Assert.True((bool)b["built"]!, b.ToJsonString());
        var room = f.Model.OfClass(IfcClass.Space).Single(r => Spatial.StoreyOf(f.Model, r.Id)?.Id == e);
        Assert.NotNull(room.Attrs[ClearHeights.Key]);
        Assert.True((bool)room.Attrs[ClearHeights.Key]!["indicative"]!);
        var o = Rooms.Live(room, f.Model, f.Session.Catalog)!;
        var x = Rooms.MeasuresOf(room, o, f.Model);
        // Inside the walls: the low band is where x < 4.32 or x > 7.68, from the outline's west and east faces.
        var (x0, x1) = (o.Outer.Min(p => p.X), o.Outer.Max(p => p.X));
        var depth = o.Outer.Max(p => p.Y) - o.Outer.Min(p => p.Y);
        var low = ((4.32 - x0) + (x1 - 7.68)) * depth;
        Assert.Equal(low, x.Bands!.Low, 3);
        Assert.Equal(low, x.Excluded, 3);
        Assert.Equal(o.NetArea - low, x.NetArea, 3);
        // The build's result and IFC's quantities read the same number.
        var reported = b["areas"]?.AsArray().FirstOrDefault(a => (string?)a!["id"] == room.Id);
        if (reported != null) Assert.Equal(Math.Round(x.NetArea, 3), (double)reported["net"]!, 3);
        var q = Rooms.Quantities(room, null, f.Model).ToList();
        Assert.Equal(x.NetArea, q.Single(s => s.Name == "Qto_SpaceBaseQuantities").Quantities.Single(v => v.Name == "NetFloorArea").Value, 3);
        Assert.Equal(low, q.Single(s => s.Name == "Lapin_SpaceClearHeightQuantities").Quantities.Single(v => v.Name == "ExcludedArea").Value, 3);
        // The user's rule: the reduced band counts half, the low band a quarter; built again, the room says so.
        Op(f, id, new JsonObject { ["op"] = "attic", ["count"] = new JsonObject { ["low"] = 0.25, ["reduced"] = 0.5 } });
        Assert.Equal(12.96 + 17.28 * 0.5 + 25.92 * 0.25, (double)StoreyOf(Read(f, id), e)["attic"]!["counted"]!, 3);
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        room = f.Model.Get(room.Id)!;
        Assert.False((bool)room.Attrs[ClearHeights.Key]!["indicative"]!);
        var y = Rooms.MeasuresOf(room, Rooms.Live(room, f.Model, f.Session.Catalog)!, f.Model);
        Assert.Equal(y.Bands!.Low * 0.75 + y.Bands.Reduced * 0.5, y.Excluded, 3);
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "attic", ["count"] = new JsonObject { ["low"] = 2 } }));
    }
    [Fact]
    public void A_programme_entrys_cells_are_given_by_band_on_an_attic_storey()
    {
        var (f, p, e) = Project();
        var id = Gable(f);
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "bed", ["function"] = "Bedroom" });
        var cell = (string)StoreyOf(Read(f, id), e)["cells"]!.AsArray().Single()!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = e, ["space"] = "bed", ["cells"] = new JsonArray(cell) });
        var bed = Read(f, id)["programme"]!.AsArray().Single(x => (string?)x!["id"] == "bed")!;
        var b = bed["bands"]![e]!;
        Assert.Equal(12.96, (double)b["full"]!, 3);
        Assert.Equal(17.28, (double)b["reduced"]!, 3);
        Assert.Equal(25.92, (double)b["low"]!, 3);
        Assert.Equal(30.24, (double)b["counted"]!, 3);
        Assert.Null(bed["bands"]![p]);
    }

    [Fact]
    public void A_room_drawn_by_hand_under_the_body_is_measured_under_its_top()
    {
        var (f, p, e) = Project();
        var id = Gable(f);
        Assert.True((bool)f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!["built"]!);
        var built = f.Model.OfClass(IfcClass.Space).Single(r => Spatial.StoreyOf(f.Model, r.Id)?.Id == e);
        var was = Rooms.MeasuresOf(built, Rooms.Live(built, f.Model, f.Session.Catalog)!, f.Model);
        // The shell's room taken away and one drawn by hand in the same walls: no top of its own, measured under the shell's.
        ShellLegacy.ByHand(f, "element.delete", new JsonObject { ["ids"] = new JsonArray(built.Id) });
        var mine = f.Model.Get((string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = e, ["x"] = 6, ["y"] = 4.5, ["name"] = "Mine" })!["id"]!)!;
        Assert.Null(mine.Attrs[ClearHeights.Key]);
        var x = Rooms.MeasuresOf(mine, Rooms.Live(mine, f.Model, f.Session.Catalog)!, f.Model);
        Assert.NotNull(x.Bands);
        Assert.Equal(was.Bands!.Low, x.Bands!.Low, 3);
        Assert.Equal(was.NetArea, x.NetArea, 3);
        Assert.Contains(Rooms.Quantities(mine, null, f.Model), q => q.Name == "Lapin_SpaceClearHeightQuantities");
        // A room on the ground floor (under no sloped top) is measured as any room.
        var ground = f.Model.OfClass(IfcClass.Space).First(r => Spatial.StoreyOf(f.Model, r.Id)?.Id == p);
        Assert.Null(Rooms.MeasuresOf(ground, Rooms.Live(ground, f.Model, f.Session.Catalog)!, f.Model).Bands);
    }
}
