using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Lapin.Wood;

namespace Lapin.Engine.Tests;

/// <summary>
/// A timber frame over more than one layer (forum topic 519, decision 3740): a double stud wall's second row of studs in its own
/// layer, through the same openings, with its own section, spacing, grade and module offset; its insulation in its layer's
/// material; its members in the Timber schedule by row and in IFC under the wall. The reporter's wall type (Norgips SD C70 dB+ 2/2
/// 2xM70: two rows of C70 studs, 40 mm apart), 6 m with a door and a window. A type of one row builds and saves as before.
/// </summary>
public class WoodDoubleStudTests
{
    const string Gypsum = "Gipsplate Norgips Standard 12,5";
    const string Wool = "Mineralull stålstenderplate 70 mm (M70)";
    const string Row2 = "Stålstender C70 + mineralull 70 (rekke 2)";

    static JsonObject Spec(string? rows = null) => (JsonObject)JsonNode.Parse("""
        {"construction":"timberFrame","studSection":"45x70 mm","spacing":0.6,"grade":"C24","bottomPlates":1,"topPlates":1,"endStuds":1,
         "noggins":[],"layoutFrom":"start","loadBearing":false,"gapSide":0.01,"gapTop":0.01,"gapBottom":0.01,"minGap":0.05,"minPier":0.2,
         "openings":[{"maxWidth":99,"kings":1,"jacks":1,"sill":1,"header":{"kind":"solid","section":"45x70 mm","plies":1}}],
         "corner":"three","tee":"double",
         "boards":[{"layer":0,"width":1.2,"height":2.7},{"layer":1,"width":1.2,"height":2.7},{"layer":5,"width":1.2,"height":2.7},{"layer":6,"width":1.2,"height":2.7}],
         "panelMax":0,"panelMin":0.6 ROWS}
        """.Replace(" ROWS", rows == null ? "" : ",\"rows\":" + rows))!;

    static (Fixture F, string Wall, string Type) Model(string? rows)
    {
        var f = new Fixture(new ArchitectureModule(), new StudioModule(), new WoodModule());
        var type = f.Type("TEST Norgips SD C70 dB+ 2/2 2xM70", (Gypsum, 0.0125, false), (Gypsum, 0.0125, false), (Wool, 0.07, true), ("Luftspalte", 0.04, false),
            (Row2, 0.07, false), (Gypsum, 0.0125, false), (Gypsum, 0.0125, false));
        var wall = f.Wall(0, 0, 6, 0, type, height: 2.7);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 1.5, ["width"] = 0.9, ["height"] = 2.1, ["sill"] = 0 });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 4.2, ["width"] = 1.2, ["height"] = 1.2, ["sill"] = 0.9 });
        f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = Spec(rows) });
        return (f, wall, type);
    }

    static WoodModule.WallFrame Frame(Fixture f, string wall) => WoodModule.Of(f.Model, f.Model.Get(wall)!, f.Session.Geometry(wall), f.Session.Catalog)!;

    static Dictionary<string, int> Counts(Framing.Result r) => r.Members.GroupBy(m => m.Role).ToDictionary(g => g.Key, g => g.Count());

    [Fact]
    public void A_type_of_one_row_saves_and_builds_as_before()
    {
        var (f, wall, type) = Model(null);
        // Saved without a rows key, read back without rows.
        Assert.Null(((JsonObject)f.Model.Get(type)!.Attrs[FrameSpec.Key]!)["rows"]);
        Assert.Null(FrameSpec.From(FrameSpec.Default.ToJson()).Rows);
        var frame = Frame(f, wall);
        Assert.Null(frame.Rows);
        // The second row's layer stays a plain layer; no member says a row.
        var g = f.Session.Geometry(wall)!;
        Assert.Contains(g.Parts, p => p.Key == "layer:4");
        Assert.DoesNotContain(g.Parts, p => p.Key?.StartsWith("wood-insulation:", StringComparison.Ordinal) == true);
        Assert.All(g.Parts.Where(p => p.Key?.StartsWith("wood:", StringComparison.Ordinal) == true), p => Assert.DoesNotContain(p.Properties ?? [], x => x.Name == "Row"));
        Assert.DoesNotContain(TimberSchedule.Rows(f.Session.Reader), r => r.Role.Contains("(row", StringComparison.Ordinal));
    }

    [Fact]
    public void A_second_row_frames_its_layer_through_the_same_openings()
    {
        var (f, wall, type) = Model("[{\"layer\":4}]");
        Assert.Equal(4, (int)((JsonObject)f.Model.Get(type)!.Attrs[FrameSpec.Key]!)["rows"]![0]!["layer"]!);
        var frame = Frame(f, wall);
        var row = Assert.Single(frame.Rows!);
        Assert.Equal(2, row.Number);
        // The same section and spacing in a layer as thick as the core, along the same run: the same members, role by role.
        Assert.Equal(Counts(frame.Result), Counts(row.Result));
        Assert.Equal(4, row.Result.Members.Count(m => m.Role == "king"));
        Assert.Equal(2, row.Result.Members.Count(m => m.Role == "header"));
        Assert.Single(row.Result.Members, m => m.Role == "sill");
        // Each member stands across the second row's layer, not the core.
        var bands = Walls.Section(f.Model, f.Model.Get(wall)!);
        var band = bands.Single(b => b.Index == 4);
        Assert.All(row.Result.Members, m => { Assert.Equal(band.From, m.Y0, 6); Assert.Equal(band.To, m.Y1, 6); });
        // In the body: its layer gives way to its members (keys of their own) and its insulation in the layer's material.
        var g = f.Session.Geometry(wall)!;
        Assert.DoesNotContain(g.Parts, p => p.Key == "layer:4");
        Assert.Equal(row.Result.Members.Count, g.Parts.Count(p => p.Key?.StartsWith("wood:", StringComparison.Ordinal) == true && p.Key.Contains(":r2:", StringComparison.Ordinal)));
        Assert.All(g.Parts.Where(p => p.Key?.Contains(":r2:", StringComparison.Ordinal) == true), p => Assert.Contains(p.Properties!, x => x.Name == "Row" && x.Value == "2"));
        // The first row keeps its keys.
        Assert.Equal(frame.Result.Members.Count, g.Parts.Count(p => p.Key?.StartsWith("wood:", StringComparison.Ordinal) == true && !p.Key.Contains(":r", StringComparison.Ordinal)));
        var fill = Assert.Single(g.Parts, p => p.Key == "wood-insulation:4");
        Assert.Equal(f.Model.OfClass(IfcClass.Material).Single(m => m.Name == Row2).Id, fill.Material);
        Assert.Empty(frame.Result.Warnings);
    }

    [Fact]
    public void The_timber_schedule_lists_each_row_and_the_takeoff_counts_its_insulation_under_its_layer()
    {
        var (f, wall, _) = Model("[{\"layer\":4}]");
        var frame = Frame(f, wall);
        var rows = TimberSchedule.Rows(f.Session.Reader);
        Assert.Contains(rows, r => r.Role == "Stud (row 1)");
        Assert.Contains(rows, r => r.Role == "Stud (row 2)");
        Assert.Equal(4, rows.Where(r => r.Role == "Jack stud (row 2)").Sum(r => r.Count));
        // Both rows' timber: twice the one row's.
        Assert.Equal(2 * frame.Result.Members.Sum(m => m.Volume), rows.Sum(r => r.Volume), 6);
        // The field schedule's parts say their row.
        var source = f.Session.Catalog.All<IPartSource>().Single(s => s.Source == "timber");
        var parts = source.PartsOf(f.Session.Reader, f.Model.Get(wall)!).ToList();
        Assert.Contains(source.Fields, x => x.Key == TimberSchedule.RowField);
        Assert.Equal(frame.Result.Members.Count, parts.Count(p => p.Fields[TimberSchedule.RowField].Shown == "2"));
        // By material, the second row's layer is its insulation less its members and the rough openings, like the core's; the
        // materials and the timber add up to the wall's net volume.
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "quantities" })!["id"]!;
        f.Run("architecture.updateSchedule", new JsonObject { ["id"] = id, ["groupBy"] = new JsonArray("material") });
        var g = new QuantityTakeoff().Grid(f.Session.Reader, f.Model.Get(id)!);
        double Cell(string material, string column) => double.Parse(g.Rows.Single(r => r[0] == material)[g.Columns.ToList().IndexOf(column)], CultureInfo.InvariantCulture);
        Assert.Equal(Cell(Wool, "Net volume (m³)"), Cell(Row2, "Net volume (m³)"), 3);
        var net = f.Session.Quantities(wall).First(s => s.Part == null).Quantities.First(q => q.Name == "NetVolume").Value;
        var materials = g.Rows.Where(r => r[0] is not ("Total" or "—")).Sum(r => double.Parse(r[g.Columns.ToList().IndexOf("Net volume (m³)")], CultureInfo.InvariantCulture));
        Assert.Equal(net, materials + rows.Sum(r => r.Volume), 2);
    }

    [Fact]
    public void A_row_takes_its_own_section_spacing_grade_and_offset()
    {
        var (f, wall, _) = Model("[{\"layer\":4,\"studSection\":\"45x70 mm\",\"spacing\":0.4,\"grade\":\"C18\",\"offset\":0.2}]");
        var frame = Frame(f, wall);
        var row = Assert.Single(frame.Rows!);
        Assert.Equal("C18", row.Spec.Grade);
        // Its module: every 400 mm from 200 mm (the offset) where nothing else stands.
        var centres = row.Result.Members.Where(m => m.Role == "stud").Select(m => Math.Round((m.U0 + m.U1) / 2, 4)).ToList();
        Assert.NotEmpty(centres);
        Assert.All(centres, u => Assert.Equal(0, Math.Round((u - 0.2) / 0.4 - Math.Round((u - 0.2) / 0.4), 6)));
        Assert.Contains(5.0, centres);
        Assert.Contains(TimberSchedule.Rows(f.Session.Reader), r => r.Role == "Stud (row 2)" && r.Grade == "C18");
        Assert.DoesNotContain(TimberSchedule.Rows(f.Session.Reader), r => r.Role == "Stud (row 1)" && r.Grade == "C18");
    }

    [Fact]
    public void A_row_deeper_than_its_layer_is_said()
    {
        var (f, wall, _) = Model("[{\"layer\":4,\"studSection\":\"45x95 mm\"}]");
        Assert.Contains(Frame(f, wall).Result.Warnings, w => w == $"Row 2 ({Row2}) is 70 mm thick and its studs 95 mm deep.");
    }

    [Fact]
    public void A_row_is_refused_on_the_core_a_board_layer_a_missing_layer_or_twice()
    {
        var f = new Fixture(new ArchitectureModule(), new StudioModule(), new WoodModule());
        var type = f.Type("Double", (Gypsum, 0.0125, false), (Wool, 0.07, true), ("Gap", 0.04, false), (Row2, 0.07, false), (Gypsum, 0.0125, false));
        JsonObject With(string rows) { var o = Spec(rows); o["boards"] = new JsonArray(new JsonObject { ["layer"] = 0, ["width"] = 1.2, ["height"] = 2.7 }); return o; }
        Assert.Throws<CommandException>(() => f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = With("[{\"layer\":1}]") }));
        Assert.Throws<CommandException>(() => f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = With("[{\"layer\":0}]") }));
        Assert.Throws<CommandException>(() => f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = With("[{\"layer\":9}]") }));
        Assert.Throws<CommandException>(() => f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = With("[{\"layer\":3},{\"layer\":3}]") }));
        Assert.Throws<CommandException>(() => f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = With("[{\"layer\":3,\"offset\":0.6}]") }));
        Assert.Throws<CommandException>(() => f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = With("[{\"layer\":3,\"studSection\":\"abc\"}]") }));
        f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = With("[{\"layer\":3,\"offset\":0.3,\"insulation\":false}]") });
        var saved = FrameSpec.Of(f.Model.Get(type))!;
        Assert.Equal(new FrameRow(3, null, null, null, 0.3, false), Assert.Single(saved.Rows!));
    }

    [Fact]
    public void A_row_left_empty_has_no_insulation_and_its_layer_is_bridged_by_its_studs()
    {
        var (f, wall, type) = Model("[{\"layer\":4,\"insulation\":false}]");
        Assert.DoesNotContain(f.Session.Geometry(wall)!.Parts, p => p.Key == "wood-insulation:4");
        var t = Thermal.Of(f.Model, f.Model.Get(type)!)!;
        Assert.NotNull(t.Layers[4].Bridge);
        Assert.NotNull(t.Layers[2].Bridge);
        Assert.Null(t.Layers[3].Bridge);
    }

    [Fact]
    public void The_preview_frames_each_row()
    {
        var f = new Fixture(new ArchitectureModule(), new StudioModule(), new WoodModule());
        var p = f.Session.Query("wood.preview", new JsonObject { ["spec"] = Spec("[{\"layer\":4,\"offset\":0.3}]") })!;
        var rows = (JsonArray)p["rows"]!;
        var row = (JsonObject)Assert.Single(rows)!;
        Assert.Equal(2, (int)row["row"]!);
        Assert.Equal(4, (int)row["layer"]!);
        Assert.True((int)row["counts"]!["stud"]! > 0);
    }
}

