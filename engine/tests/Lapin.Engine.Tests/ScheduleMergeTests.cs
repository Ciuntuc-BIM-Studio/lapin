using System.IO.Compression;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Drawing.Export;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A field schedule's columns that merge repeated values (forum topic 121, Rychlas's right-hand table): consecutive rows with the
/// same value in such a column show it once, in one cell spanning those rows, nested within the merged columns to its left (a
/// storey's apartment 1 and the next storey's apartment 1 stay two cells); totals, subtotals and the schedule's own rows break a
/// merge, an empty cell never merges. The same in the table editor's grid, on sheets (the engine's drawing) and in the XLSX
/// (merged cells); the CSV keeps the value on every row. And schedules duplicated (one undo step, a new id, a free name).
/// </summary>
public class ScheduleMergeTests
{
    static JsonArray A(params JsonNode[] items) => new(items);
    static IReadOnlyList<string> R(params string[] cells) => cells;

    // ------------------------------------------------------------ the rule, on plain rows

    [Fact]
    public void A_merge_nests_within_the_merged_columns_to_its_left_and_never_takes_an_empty_cell()
    {
        // Empty cells are never one merged cell, but a run of them is one group for the columns to their right (Beta, Beta merge).
        var rows = new List<IReadOnlyList<string>>
        {
            R("K1", "1", "Alpha"), R("K1", "1", "Beta"), R("K1", "3", "Gamma"),
            R("K2", "3", "Alpha"), R("K2", "3", "Alpha"), R("K2", "", "Beta"), R("K2", "", "Beta"),
        };
        var all = ScheduleMerge.Spans(rows, [0, 1, 2], _ => true);
        Assert.Equal([new CellSpan(0, 0, 3), new CellSpan(3, 0, 4), new CellSpan(0, 1, 2), new CellSpan(3, 1, 2), new CellSpan(3, 2, 2), new CellSpan(5, 2, 2)], all);
        // Apartment 3 of K1 and of K2 are two cells: the storey's merge breaks it. Without the storey merged, one cell.
        Assert.Contains(new CellSpan(2, 1, 3), ScheduleMerge.Spans(rows, [1], _ => true));
        // A row that is not the model's (a totals line) breaks every merge.
        Assert.Equal([new CellSpan(0, 0, 2), new CellSpan(3, 0, 4)], ScheduleMerge.Spans(rows, [0], r => r != 2));
        Assert.Empty(ScheduleMerge.Spans(rows, [], _ => true));
    }

    // ------------------------------------------------------------ a field schedule

    /// <summary>Rychlas's rooms (forum topic 121) as walls with the parameters Storey, Apartment, Room, RoomName and Area.</summary>
    static Fixture Rooms()
    {
        var f = new Fixture(new ArchitectureModule());
        (string Storey, int Apt, int Room, string Name, double Area)[] rooms =
        [
            ("K1", 1, 1, "Alpha", 5), ("K1", 1, 2, "Beta", 10), ("K1", 1, 3, "Gamma", 12), ("K1", 2, 1, "Alpha", 7), ("K1", 2, 2, "Beta", 12),
            ("K2", 1, 1, "Alpha", 5), ("K2", 1, 2, "Beta", 10),
        ];
        var y = 0.0;
        foreach (var r in rooms)
        {
            var w = f.Wall(0, y, 2, y);
            y += 3;
            void Set(string name, string kind, JsonNode value) => f.Run("element.setParam", new JsonObject { ["id"] = w, ["name"] = name, ["kind"] = kind, ["value"] = value });
            Set("Storey", "text", r.Storey);
            Set("Apartment", "number", r.Apt);
            Set("Room", "number", r.Room);
            Set("RoomName", "text", r.Name);
            Set("Area", "number", r.Area);
        }
        return f;
    }

    static JsonObject Options(bool merge = true) => new()
    {
        ["filter"] = new JsonObject { ["classes"] = A("IfcWall") },
        ["columns"] = A(
            new JsonObject { ["field"] = "Storey", ["merge"] = merge },
            // Numbers that are names, not quantities: "first", so the totals line does not add them up.
            new JsonObject { ["field"] = "Apartment", ["merge"] = merge, ["aggregate"] = "first" },
            new JsonObject { ["field"] = "Room", ["aggregate"] = "first" },
            new JsonObject { ["field"] = "RoomName", ["heading"] = "Room name" },
            new JsonObject { ["field"] = "Area", ["decimals"] = 0 }),
        ["sort"] = A("Storey", "Apartment", "Room"),
    };

    static string Create(Fixture f, JsonObject fields, string name = "Rooms") =>
        (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "fields", ["name"] = name, ["fields"] = fields })!["id"]!;

    static EditableGrid Grid(Fixture f, string id) => ScheduleEntity.SourceGrid(f.Session.Reader, f.Model.Get(id)!, new FieldSchedule());

    [Fact]
    public void Merged_columns_span_their_repeated_values_in_the_order_the_rows_are_sorted()
    {
        var f = Rooms();
        var id = Create(f, Options());
        var g = Grid(f, id);
        Assert.Equal(["Storey", "Apartment", "Room", "Room name", "Area"], g.Columns.Select(c => c.Label));
        Assert.Equal(["K1", "1", "1", "Alpha", "5"], g.Rows[0].Cells);
        Assert.Equal(["Total", "", "", "", "61"], g.Rows[^1].Cells);
        // K1 over its five rooms, K2 over its two; each storey's apartments their own cells; the totals line alone.
        Assert.Equal([new CellSpan(0, 0, 5), new CellSpan(5, 0, 2), new CellSpan(0, 1, 3), new CellSpan(3, 1, 2), new CellSpan(5, 1, 2)], g.Spans());

        // The table editor gets them with the grid.
        var layout = (JsonObject)f.Session.Query("schedule.layout", new JsonObject { ["id"] = id })!;
        var merges = ((JsonArray)layout["grid"]!["merges"]!).Select(m => ((int)m!["row"]!, (int)m["column"]!, (int)m["rows"]!)).ToList();
        Assert.Equal([(0, 0, 5), (5, 0, 2), (0, 1, 3), (3, 1, 2), (5, 1, 2)], merges);

        // A sort by a column in the table editor sorts first, then merges: by room name, K1 and K2 alternate and nothing merges in the storey.
        f.Run("architecture.updateSchedule", new JsonObject { ["id"] = id, ["sortBy"] = "c:Room name" });
        Assert.DoesNotContain(Grid(f, id).Spans(), s => s.Column == 0 && s.Rows > 2);

        // A schedule without merged columns (one made by an older build) has none.
        Assert.Empty(Grid(f, Create(f, Options(merge: false), "Plain")).Spans());
    }

    [Fact]
    public void The_grouping_columns_merge_when_asked_and_typed_values_count_as_shown()
    {
        var f = Rooms();
        var o = Options(merge: false);
        o["groupBy"] = A("Storey", "Apartment");
        o["mergeGroups"] = true;
        o["columns"] = A(new JsonObject { ["field"] = "Area", ["decimals"] = 0 });
        o.Remove("sort");
        var id = Create(f, o);
        var g = Grid(f, id);
        Assert.Equal(["Storey", "Apartment", "Count", "Area"], g.Columns.Select(c => c.Label));
        Assert.Equal(["K1", "1", "3", "27"], g.Rows[0].Cells);
        Assert.Equal([new CellSpan(0, 0, 2)], g.Spans());
        // A value typed over the model's merges as it is shown: K2 typed as K1 joins the run.
        f.Run("architecture.scheduleCell", new JsonObject { ["id"] = id, ["entry"] = g.Rows[2].Key, ["row"] = "c:Storey", ["text"] = "K1" });
        Assert.Equal([new CellSpan(0, 0, 3)], Grid(f, id).Spans());
        // The options keep the flag (and templates carry it).
        var template = (JsonObject)f.Session.Query("schedule.exportTemplate", new JsonObject { ["id"] = id })!;
        Assert.True((bool)template["template"]!["fields"]!["mergeGroups"]!);
    }

    [Fact]
    public void A_merged_cell_typed_in_the_editor_writes_every_row_it_spans_in_one_step()
    {
        var f = Rooms();
        var id = Create(f, Options());
        var g = Grid(f, id);
        f.Run("architecture.scheduleCell", new JsonObject { ["id"] = id, ["entries"] = A([.. g.Rows.Take(5).Select(r => (JsonNode)r.Key)]), ["row"] = "c:Storey", ["text"] = "Ground" });
        var after = Grid(f, id);
        Assert.All(after.Rows.Take(5), r => Assert.Equal("Ground", r.Cells[0]));
        Assert.Contains(new CellSpan(0, 0, 5), after.Spans());
        f.Session.Undo();
        Assert.All(Grid(f, id).Rows.Take(5), r => Assert.Equal("K1", r.Cells[0]));
    }

    [Fact]
    public void The_drawing_writes_a_merged_value_once_in_the_middle_of_its_rows_with_no_lines_across_it()
    {
        var f = Rooms();
        var g = Grid(f, Create(f, Options()));
        var plain = ScheduleLayout.Table(g.ToGrid())[0];
        var merged = ScheduleLayout.Table(g.ToGrid(), spans: g.Spans())[0];
        var texts = merged.Pens.SelectMany(p => p.Texts).ToList();
        Assert.Single(texts, t => t.Text == "K1");
        Assert.Single(texts, t => t.Text == "K2");
        Assert.Equal(7, plain.Pens.SelectMany(p => p.Texts).Count(t => t.Text is "K1" or "K2"));
        // K1 spans rows 0–4: written on the middle one's line, as Gamma (row 2) is.
        Assert.Equal(texts.Single(t => t.Text == "Gamma").At.Y, texts.Single(t => t.Text == "K1").At.Y, 6);
        // The row lines that cross the first column: the frame, the header's, K1|K2 and the totals' stay; rows 1–4 and 6 do not.
        static int Crossing(ScheduleBand b) => b.Pens.SelectMany(p => p.Segments).Count(s => Math.Abs(s.A.Y - s.B.Y) < 1e-9 && Math.Min(s.A.X, s.B.X) < 1 && Math.Max(s.A.X, s.B.X) > 1);
        Assert.Equal(Crossing(plain) - 5, Crossing(merged));
        // A sheet's pages are drawn so.
        var s = f.Model.OfClass(ScheduleEntity.Class).Single();
        var pages = new ScheduleEntity().Pages(f.Session.Reader, s, 380, null);
        Assert.Single(pages[0].Pens.SelectMany(p => p.Texts), t => t.Text == "K1");
    }

    [Fact]
    public void The_xlsx_merges_the_cells_and_the_csv_keeps_every_value()
    {
        var f = Rooms();
        var id = Create(f, Options());
        var csv = (string)f.Session.Query("schedule.csv", new JsonObject { ["id"] = id })!;
        Assert.Equal(5, csv.Split('\n').Count(l => l.StartsWith("K1,", StringComparison.Ordinal)));
        using var zip = new ZipArchive(new MemoryStream(Convert.FromBase64String((string)f.Session.Query("schedule.xlsx", new JsonObject { ["id"] = id })!)));
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var xml = reader.ReadToEnd();
        // The header is row 1: K1 over A2:A6, K2 over A7:A8, the apartments B2:B4, B5:B6, B7:B8; the covered cells left empty.
        Assert.Contains("<mergeCells count=\"5\"><mergeCell ref=\"A2:A6\"/><mergeCell ref=\"A7:A8\"/><mergeCell ref=\"B2:B4\"/><mergeCell ref=\"B5:B6\"/><mergeCell ref=\"B7:B8\"/></mergeCells>", xml);
        Assert.Contains("<c r=\"A2\" s=\"2\" t=\"inlineStr\"><is><t xml:space=\"preserve\">K1</t></is></c>", xml);
        Assert.DoesNotContain("r=\"A3\"", xml);
        // The writer without merges writes as before.
        var plain = XlsxWriter.Write([("T", [R("a"), R("1")])]);
        using var z2 = new ZipArchive(new MemoryStream(plain));
        using var r2 = new StreamReader(z2.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        Assert.DoesNotContain("mergeCells", r2.ReadToEnd());
    }

    // ------------------------------------------------------------ duplicating a schedule

    [Fact]
    public void A_schedule_duplicated_is_a_copy_of_its_setup_under_a_free_name_in_one_undo_step()
    {
        var f = Rooms();
        var id = Create(f, Options());
        f.Run("architecture.scheduleCell", new JsonObject { ["id"] = id, ["entry"] = Grid(f, id).Rows[0].Key, ["row"] = "c:Room name", ["text"] = "Hall" });
        f.Run("architecture.addScheduleColumn", new JsonObject { ["id"] = id, ["label"] = "Notes" });
        var copy = (string)f.Run("architecture.duplicateSchedule", new JsonObject { ["id"] = id })!["id"]!;
        Assert.NotEqual(id, copy);
        var (a, b) = (f.Model.Get(id)!, f.Model.Get(copy)!);
        Assert.Equal("Rooms copy", b.Name);
        Assert.Equal(ScheduleEntity.Class, b.Class);
        Assert.Equal(a.Attrs.ToJsonString(), b.Attrs.ToJsonString());
        Assert.Equal(Grid(f, id).Rows.Select(r => string.Join("|", r.Cells)), Grid(f, copy).Rows.Select(r => string.Join("|", r.Cells)));
        // Changing the copy leaves the first as it was (a K1 table and a K2 table from one).
        var k2 = Options();
        k2["filter"]!["conditions"] = A(new JsonObject { ["field"] = "Storey", ["op"] = "=", ["value"] = "K2" });
        f.Run("architecture.updateSchedule", new JsonObject { ["id"] = copy, ["fields"] = k2, ["name"] = "Rooms K2" });
        Assert.Equal(3, Grid(f, copy).Rows.Count);
        Assert.Equal(8, Grid(f, id).Rows.Count);
        // Again: the next free name; a joinery schedule too; with a name given, that one.
        Assert.Equal("Rooms copy", f.Model.Get((string)f.Run("architecture.duplicateSchedule", new JsonObject { ["id"] = id })!["id"]!)!.Name);
        Assert.Equal("Rooms copy 2", f.Model.Get((string)f.Run("architecture.duplicateSchedule", new JsonObject { ["id"] = id })!["id"]!)!.Name);
        var joinery = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "door" })!["id"]!;
        var jc = (string)f.Run("architecture.duplicateSchedule", new JsonObject { ["id"] = joinery, ["name"] = "Doors, ground floor" })!["id"]!;
        Assert.Equal("Doors, ground floor", f.Model.Get(jc)!.Name);
        Assert.Equal("door", f.Model.Get(jc)!.Str("kind"));
        // One undo step takes the copy away.
        var before = f.Model.OfClass(ScheduleEntity.Class).Count();
        f.Session.Undo();
        Assert.Equal(before - 1, f.Model.OfClass(ScheduleEntity.Class).Count());
        Assert.Null(f.Model.Get(jc));
        Assert.Throws<CommandException>(() => f.Run("architecture.duplicateSchedule", new JsonObject { ["id"] = f.Storey }));
    }
}
