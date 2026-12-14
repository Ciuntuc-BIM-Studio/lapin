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
/// A timber-frame wall in the quantity takeoff (forum topic 512, decision 3460): by material its boards count under their layers'
/// material and the insulation between its studs under the core's, as a wall without a frame does; its members stay the Timber
/// schedule's; the Timber schedule adds up the members' exact lengths. The reporter's wall type (Norgips SD C70 dB+ 2/2 2xM70).
/// </summary>
public class FramedWallTakeoffTests
{
    const string Gypsum = "Gipsplate Norgips Standard 12,5";
    const string Wool = "Mineralull stålstenderplate 70 mm (M70)";

    static JsonObject Spec() => (JsonObject)JsonNode.Parse("""
        {"construction":"timberFrame","studSection":"45x70 mm","spacing":0.6,"grade":"Stål: Norgips C70 dB+ / U70","bottomPlates":1,"topPlates":1,"endStuds":1,
         "noggins":[],"layoutFrom":"start","loadBearing":false,"gapSide":0.01,"gapTop":0.01,"gapBottom":0.01,"minGap":0.05,"minPier":0.2,
         "openings":[{"maxWidth":1.0,"kings":1,"jacks":1,"sill":1,"header":{"kind":"solid","section":"45x70 mm","plies":1}},
                     {"maxWidth":1.8,"kings":1,"jacks":1,"sill":1,"header":{"kind":"solid","section":"45x70 mm","plies":1}},
                     {"maxWidth":99,"kings":2,"jacks":1,"sill":1,"header":{"kind":"solid","section":"45x70 mm","plies":1}}],
         "corner":"three","tee":"double",
         "boards":[{"layer":0,"width":1.2,"height":2.7},{"layer":1,"width":1.2,"height":2.7},{"layer":5,"width":1.2,"height":2.7},{"layer":6,"width":1.2,"height":2.7}],
         "panelMax":0,"panelMin":0.6}
        """)!;

    static (Fixture F, string Wall, string Type) Model(bool framed)
    {
        var f = new Fixture(new ArchitectureModule(), new StudioModule(), new WoodModule());
        var type = f.Type("TEST Norgips SD C70 dB+ 2/2 2xM70", (Gypsum, 0.0125, false), (Gypsum, 0.0125, false), (Wool, 0.07, true), ("Luftspalte", 0.04, false),
            ("Stålstender C70 + mineralull 70 (rekke 2)", 0.07, false), (Gypsum, 0.0125, false), (Gypsum, 0.0125, false));
        var wall = f.Wall(0, 0, 6, 0, type, height: 2.7);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 1.5, ["width"] = 0.9, ["height"] = 2.1, ["sill"] = 0 });
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 4.2, ["width"] = 1.2, ["height"] = 1.2, ["sill"] = 0.9 });
        if (framed) f.Run("wood.setWallFrame", new JsonObject { ["id"] = type, ["spec"] = Spec() });
        return (f, wall, type);
    }

    static ScheduleGrid ByMaterial(Fixture f)
    {
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "quantities" })!["id"]!;
        f.Run("architecture.updateSchedule", new JsonObject { ["id"] = id, ["groupBy"] = new JsonArray("material") });
        return new QuantityTakeoff().Grid(f.Session.Reader, f.Model.Get(id)!);
    }

    static string Cell(ScheduleGrid g, string material, string column) => g.Rows.Single(r => r[0] == material)[g.Columns.ToList().IndexOf(column)];
    static double Number(ScheduleGrid g, string material, string column) => double.Parse(Cell(g, material, column), CultureInfo.InvariantCulture);

    /// <summary>A polygon's area (shoelace), a member's face in the wall's elevation.</summary>
    static double Area(IReadOnlyList<(double U, double Z)> face) =>
        Math.Abs(face.Select((p, i) => p.U * face[(i + 1) % face.Count].Z - face[(i + 1) % face.Count].U * p.Z).Sum()) / 2;

    [Fact]
    public void By_material_a_framed_wall_counts_its_boards_and_the_insulation_between_its_studs_under_their_materials()
    {
        var (f, wall, _) = Model(framed: true);
        var g = ByMaterial(f);
        // Each gypsum layer as the wall without a frame has it: 6 × 2.7 = 16.2 m², less the door's hole 0.925 × 2.1125 and the window's
        // 1.225 × 1.2125 (each opening widened by the 12.5 mm the reveal's finish takes at its jambs and head) = 12.7606 m²; four layers.
        var layer = 16.2 - 0.925 * 2.1125 - 1.225 * 1.2125;
        Assert.Equal(12.7606, layer, 4);
        Assert.Equal((4 * layer).ToString("0.00", CultureInfo.InvariantCulture), Cell(g, Gypsum, "Net area (m²)"));
        Assert.Equal((4 * layer * 0.0125).ToString("0.000", CultureInfo.InvariantCulture), Cell(g, Gypsum, "Net volume (m³)"));
        // The same as the boards schedule's sheets, layer by layer.
        var boards = BoardSchedule.Rows(f.Session.Reader);
        Assert.Equal(4, boards.Count);
        Assert.All(boards, b => Assert.Equal(layer, b.NetArea, 2));
        // The insulation: the core's zone less the rough openings (the door's 0.92 × 2.11, the window's 1.22 × 1.22) and the members'
        // faces (studs, plates, kings, jacks, header, sill, cripples), 0.07 m thick. By hand: 16.2 − 1.9412 − 1.4884 − 2.3076 = 10.4628 m²,
        // 0.7324 m³ (the reporter's "about 10.5 m² / 0.73 m³").
        var frame = WoodModule.Of(f.Model, f.Model.Get(wall)!, f.Session.Geometry(wall), f.Session.Catalog)!;
        var members = frame.Result.Members.Sum(m => Area(m.Face));
        Assert.Equal(2.3076, members, 3);
        var insulation = 16.2 - 0.92 * 2.11 - 1.22 * 1.22 - members;
        Assert.Equal(10.4628, insulation, 3);
        Assert.Equal(insulation.ToString("0.00", CultureInfo.InvariantCulture), Cell(g, Wool, "Net area (m²)"));
        Assert.Equal((insulation * 0.07).ToString("0.000", CultureInfo.InvariantCulture), Cell(g, Wool, "Net volume (m³)"));
        // The unframed layers as before.
        Assert.Equal("12.87", Cell(g, "Luftspalte", "Net area (m²)"));
        // Nothing twice: the members are the Timber schedule's, not the takeoff's (no material row of theirs), so the materials' volume and
        // the timber's add up to the wall's net volume.
        var timber = TimberSchedule.Rows(f.Session.Reader).Sum(r => r.Volume);
        var net = f.Session.Quantities(wall).First(s => s.Part == null).Quantities.First(q => q.Name == "NetVolume").Value;
        var materials = g.Rows.Where(r => r[0] is not ("Total" or "—")).Sum(r => double.Parse(r[g.Columns.ToList().IndexOf("Net volume (m³)")], CultureInfo.InvariantCulture));
        Assert.Equal(net, materials + timber, 2);
        Assert.Equal(4, g.Rows.Count(r => r[0] is not ("Total" or "—")));
    }

    [Fact]
    public void A_wall_without_a_frame_is_taken_off_as_before()
    {
        var (f, _, _) = Model(framed: false);
        var g = ByMaterial(f);
        // The takeoff of the same wall before forum topic 512, cell for cell.
        string[][] before =
        [
            [Gypsum, "1", "", "51.04", "0.638"],
            ["Luftspalte", "1", "", "12.87", "0.515"],
            [Wool, "1", "", "12.00", "0.840"],
            ["Stålstender C70 + mineralull 70 (rekke 2)", "1", "", "12.80", "0.896"],
            ["—", "2", "3.33", "", ""],
            ["Total", "3", "3.33", "88.71", "2.889"],
        ];
        Assert.Equal(["Material", "Count", "Gross area (m²)", "Net area (m²)", "Net volume (m³)"], g.Columns);
        Assert.Equal(before.Length, g.Rows.Count);
        for (var i = 0; i < before.Length; i++) Assert.Equal(before[i], g.Rows[i]);
    }

    [Fact]
    public void The_timber_schedule_adds_up_the_exact_lengths_and_writes_each_to_10_mm()
    {
        var (f, wall, _) = Model(framed: true);
        var frame = WoodModule.Of(f.Model, f.Model.Get(wall)!, f.Session.Geometry(wall), f.Session.Catalog)!;
        // The jacks: from the bottom plate (45 mm) up to the rough openings' heads at 2.11 m, 2.065 m each, four of them.
        var jacks = frame.Result.Members.Where(m => m.Role == "jack").ToList();
        Assert.Equal(4, jacks.Count);
        Assert.All(jacks, j => Assert.Equal(2.065, j.Length, 6));
        var grid = new TimberSchedule().Grid(f.Session.Reader);
        var jack = grid.Rows.Single(r => r[1].StartsWith("Jack", StringComparison.Ordinal));
        // Written as it reads (2.065: 2.07), the total the exact lengths' 8.26 (not 4 × 2.06 = 8.24).
        Assert.Equal("2.07", jack[4]);
        Assert.Equal("4", jack[5]);
        Assert.Equal("8.26", jack[6]);
        var total = grid.Rows.Single(r => r[0] == "Total");
        Assert.Equal(frame.Result.Members.Sum(m => m.Length).ToString("0.00", CultureInfo.InvariantCulture), total[6]);
    }

}
