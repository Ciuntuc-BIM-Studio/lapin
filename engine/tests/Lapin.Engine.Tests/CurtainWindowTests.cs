using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 380 (post #5): a window in a curtain wall's cell, the curtain wall door's twin (report #133, decisions 451, 459, 1184)
/// by the same code: a real IfcWindow of a window type, part of its wall, filling its cell or at its type's size aligned in it at its own
/// sill over the cell's bottom, a transom and the cell's panel under it as over it and mullions beside it; under a drawn boundary where
/// its rectangle fits, refused with why; marked in elevations; moved and copied to another cell, going with its wall, waiting while its
/// cell is gone; scheduled, exported and imported as a window.
/// </summary>
public class CurtainWindowTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-cw-windows").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    /// <summary>A type of bays at most 1.5 m wide and one transom at 2.6 m.</summary>
    static string Shopfront(Fixture f) =>
        (string)f.Run("architecture.createCurtainWallType", new JsonObject
        {
            ["name"] = "Shopfront",
            ["spec"] = new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"max","spacing":1.5}"""), ["v"] = JsonNode.Parse("""{"mode":"offsets","offsets":[2.6]}""") },
        })!["id"]!;

    /// <summary>A 6 m curtain wall, 3 m high: four bays of 1.5 m; the bottom cells 0.05–2.575 between the members' faces, 1.525–2.975 the second.</summary>
    static string Curtain(Fixture f, string type, double y = 0) =>
        (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = y, ["x2"] = 6, ["y2"] = y, ["height"] = 3, ["typeId"] = type })!["id"]!;

    static (Vec3 A, Vec3 B) Part(Fixture f, string id, string key) => Measure.Bounds(f.Session.Geometry(id)!.Parts.Single(p => p.Key == key).Solid)!.Value;
    static HashSet<string> Keys(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Select(p => p.Key!).ToHashSet();
    static JsonArray Arr(params string[] keys) => new(keys.Select(k => (JsonNode)k).ToArray());

    static string Window(Fixture f, string id, string key, JsonObject? more = null)
    {
        var a = new JsonObject { ["id"] = id, ["keys"] = Arr(key) };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("architecture.addCurtainWindow", a)!["ids"]![0]!;
    }

    /// <summary>A window type 1000 × 1200 from the curtain wall window's terms.</summary>
    static string Type(Fixture f, double width = 1.0, double height = 1.2) =>
        (string)f.Run("architecture.createCurtainWindowType", new JsonObject { ["width"] = width, ["height"] = height })!["id"]!;

    static void Same(double a, double b, double e, double f, (Vec3 A, Vec3 B) box) =>
        Assert.Equal((a, b, e, f), (Math.Round(box.A.X, 6), Math.Round(box.B.X, 6), Math.Round(box.A.Z, 6), Math.Round(box.B.Z, 6)));

    [Fact]
    public void A_window_fills_its_cell_on_the_bottom_member_and_is_a_real_window_part_of_its_wall()
    {
        var f = F();
        var id = Curtain(f, Shopfront(f));
        var window = Window(f, id, "panel:1:0");
        var w = f.Model.Get(window)!;
        Assert.Equal(IfcClass.Window, w.Class);
        Assert.Equal("WINDOW", w.PredefinedType);
        Assert.Equal(id, f.Model.RelatingOf(window, IfcClass.RelAggregates)!.Id);
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, window)!.Id);
        var type = f.Model.RelatingOf(window, IfcClass.RelDefinesByType)!;
        Assert.Equal(IfcClass.WindowType, type.Class);
        Assert.True(type.Bool("curtainWindow"));
        // Its cell's panel goes; the member under it stays (a window never stands on the floor).
        var keys = Keys(f, id);
        Assert.DoesNotContain("panel:1:0", keys);
        Assert.Contains("transom:1:0", keys);
        Same(1.525, 2.975, 0.05, 2.575, f.Bounds(window));
        var spec = Openings.SpecOf(f.Model, window)!;
        Assert.Equal(1.45, spec.Width, 6);
        Assert.Equal(2.525, spec.Height, 6);
        Assert.Contains(f.Session.Geometry(window)!.Plan!, p => p.Kind == "hit");
        // The project's window type is made once; one undo step takes the window and the type it made.
        Window(f, id, "panel:2:0");
        Assert.Single(f.Model.OfClass(IfcClass.WindowType), t => t.Bool("curtainWindow"));
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(f.Model.Get(window));
        Assert.DoesNotContain(f.Model.OfClass(IfcClass.WindowType), t => t.Bool("curtainWindow"));
        Assert.Contains("panel:1:0", Keys(f, id));
    }

    [Fact]
    public void A_window_at_its_own_size_and_sill_has_a_transom_and_glass_under_and_over_it_and_mullions_beside_it()
    {
        var f = F();
        var id = Curtain(f, Shopfront(f));
        var window = Window(f, id, "panel:1:0", new JsonObject { ["typeId"] = Type(f), ["fit"] = false, ["sill"] = 0.9 });
        // 1000 wide, centred in the cell (2.25), 1200 high from 900 over the cell's bottom (0.05).
        Same(1.75, 2.75, 0.95, 2.15, f.Bounds(window));
        Assert.Equal(0.9, f.Model.Get(window)!.Num(CurtainCells.SillKey), 9);
        Same(1.525, 2.975, 0.9, 0.95, Part(f, id, "transom:1:0:sill"));
        Same(1.525, 2.975, 0.05, 0.9, Part(f, id, "panel:1:0:sill"));
        Same(1.525, 2.975, 2.15, 2.2, Part(f, id, "transom:1:0:head"));
        Same(1.525, 2.975, 2.2, 2.575, Part(f, id, "panel:1:0:head"));
        Same(1.7, 1.75, 0.95, 2.15, Part(f, id, "mullion:1:0:left"));
        Same(1.525, 1.7, 0.95, 2.15, Part(f, id, "panel:1:0:left"));
        Same(2.8, 2.975, 0.95, 2.15, Part(f, id, "panel:1:0:right"));
        // The bottom member stays whole under it.
        Assert.Contains("transom:1:0", Keys(f, id));
        Assert.DoesNotContain("transom:1:0:left", Keys(f, id));
        // On the cell's bottom (sill 0): nothing under it; to its left edge: nothing on that side.
        f.Run("architecture.updateCurtainWindow", new JsonObject { ["id"] = window, ["sill"] = 0, ["align"] = "left" });
        Assert.Null(f.Model.Get(window)!.Attrs[CurtainCells.SillKey]);
        var keys = Keys(f, id);
        Assert.DoesNotContain("transom:1:0:sill", keys);
        Assert.DoesNotContain("mullion:1:0:left", keys);
        Same(1.525, 2.525, 0.05, 1.25, f.Bounds(window));
        Assert.Equal(0.05, Part(f, id, "panel:1:0:right").A.Z, 6);
        // A strip under it too narrow for glass, a window higher than its cell leaves over its sill, a negative sill: refused.
        Assert.Contains("under it", Assert.Throws<CommandException>(() => f.Run("architecture.updateCurtainWindow", new JsonObject { ["id"] = window, ["sill"] = 0.03 })).Message);
        Assert.Contains("taller than its cell", Assert.Throws<CommandException>(() => f.Run("architecture.updateCurtainWindow", new JsonObject { ["id"] = window, ["sill"] = 1.5 })).Message);
        Assert.ThrowsAny<Exception>(() => f.Run("architecture.updateCurtainWindow", new JsonObject { ["id"] = window, ["sill"] = -0.1 }));
        // The door's own setting is no window's: onSill is left alone.
        f.Run("architecture.updateCurtainWindow", new JsonObject { ["id"] = window, ["onSill"] = true });
        Assert.Null(f.Model.Get(window)!.Attrs["onSill"]);
        // A cell holds one door or window.
        Assert.Contains("already has a window", Assert.Throws<CommandException>(() => f.Run("architecture.addCurtainDoor", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:1:0") })).Message);
        f.Run("architecture.addCurtainDoor", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:2:0") });
        Assert.Contains("already has a door", Assert.Throws<CommandException>(() => Window(f, id, "panel:2:0")).Message);
        // A door type is no window's.
        var doorType = (string)f.Run("architecture.createCurtainDoorType", new JsonObject())!["id"]!;
        Assert.ThrowsAny<Exception>(() => Window(f, id, "panel:3:0", new JsonObject { ["typeId"] = doorType }));
    }

    [Fact]
    public void A_new_window_type_comes_with_its_window_in_one_step()
    {
        var f = F();
        var id = Curtain(f, Shopfront(f));
        var types = f.Model.OfClass(IfcClass.WindowType).Count();
        var made = Window(f, id, "panel:0:0", new JsonObject { ["window"] = new JsonObject { ["lights"] = 2, ["operation"] = "side-left", ["width"] = 1.2, ["height"] = 1.0 }, ["fit"] = false, ["sill"] = 0.5 });
        Assert.Equal(types + 1, f.Model.OfClass(IfcClass.WindowType).Count());
        var spec = JoinerySpec.From(f.Model.RelatingOf(made, IfcClass.RelDefinesByType)!.Attrs["spec"])!;
        Assert.Equal(["side-left", "side-right"], spec.Panels.Select(p => p.Operation));
        // The end cell (0.05–1.475 between the edge mullion and the next) centres it at 0.7625.
        Same(0.1625, 1.3625, 0.55, 1.55, f.Bounds(made));
        f.Session.Undo();
        Assert.Equal(types, f.Model.OfClass(IfcClass.WindowType).Count());
        // A door's leaf is no window's light.
        Assert.ThrowsAny<Exception>(() => Window(f, id, "panel:1:0", new JsonObject { ["window"] = new JsonObject { ["operation"] = "swing-left" } }));
    }

    [Fact]
    public void A_window_moves_and_copies_to_another_cell_goes_with_its_wall_and_flips_with_it()
    {
        var f = F();
        var id = Curtain(f, Shopfront(f));
        var window = Window(f, id, "panel:1:0", new JsonObject { ["typeId"] = Type(f), ["fit"] = false, ["sill"] = 0.9 });
        f.Run("element.transform", new JsonObject { ["ids"] = Arr(window), ["op"] = "move", ["by"] = new JsonArray(1.5, 0) });
        Assert.Equal("panel:2:0", f.Model.Get(window)!.Str("cell"));
        Assert.Contains("panel:1:0", Keys(f, id));
        Assert.Equal(0.95, f.Bounds(window).Min.Z, 6);
        f.Run("element.transform", new JsonObject { ["ids"] = Arr(window), ["op"] = "copy", ["by"] = new JsonArray(1.5, 0) });
        var windows = f.Model.RelatedOf(id, IfcClass.RelAggregates).Where(e => e.Class == IfcClass.Window).ToList();
        Assert.Equal(2, windows.Count);
        Assert.Contains(windows, w => w.Str("cell") == "panel:3:0" && Math.Abs(w.Num(CurtainCells.SillKey) - 0.9) < 1e-9);
        Assert.Throws<CommandException>(() => f.Run("element.transform", new JsonObject { ["ids"] = Arr(window), ["op"] = "move", ["by"] = new JsonArray(1.5, 0) }));
        // The wall moved: its windows follow; copied: with them; flipped: they open to the other face.
        var before = f.Bounds(window).Min.Y;
        f.Run("element.transform", new JsonObject { ["ids"] = Arr(id), ["op"] = "move", ["by"] = new JsonArray(0, 2) });
        Assert.Equal(before + 2, f.Bounds(window).Min.Y, 6);
        var copy = (string)f.Run("element.transform", new JsonObject { ["ids"] = Arr(id), ["op"] = "copy", ["by"] = new JsonArray(0, 5) })!["ids"]![0]!;
        Assert.Equal(2, f.Model.RelatedOf(copy, IfcClass.RelAggregates).Count(e => e.Class == IfcClass.Window));
        f.Run("architecture.flipCurtainWall", new JsonObject { ["ids"] = Arr(id) });
        Assert.True(f.Model.Get(window)!.Bool("flipSide"));
        // Deleted: its windows with it, and undo brings them back; the window deleted alone: the cell glazed again.
        f.Run("element.delete", new JsonObject { ["ids"] = Arr(id) });
        Assert.Null(f.Model.Get(window));
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(window));
        f.Run("element.delete", new JsonObject { ["ids"] = Arr(window) });
        Assert.Contains("panel:2:0", Keys(f, id));
    }

    [Fact]
    public void A_window_keeps_its_cell_when_the_grid_changes_waits_while_its_cell_is_gone_and_fills_a_merged_cell()
    {
        var f = F();
        var cwType = Shopfront(f);
        var id = Curtain(f, cwType);
        var window = Window(f, id, "panel:1:0");
        void Bays(int n) => f.Run("architecture.updateCurtainWallType", new JsonObject { ["id"] = cwType, ["spec"] = new JsonObject { ["u"] = new JsonObject { ["mode"] = "count", ["count"] = n }, ["v"] = JsonNode.Parse("""{"mode":"offsets","offsets":[2.6]}""") } });
        Bays(3);
        Same(2.025, 3.975, 0.05, 2.575, f.Bounds(window));
        Bays(1);
        Assert.Contains(f.Session.Geometry(window)!.Diagnostics!, d => d.Contains("no longer"));
        Assert.Empty(f.Session.Geometry(window)!.Parts);
        Bays(4);
        Assert.Equal(1.525, f.Bounds(window).Min.X, 6);
        // Unlocked, two cells merged: the window fills both.
        f.Run("architecture.setCurtainGridLock", new JsonObject { ["id"] = id });
        f.Run("architecture.mergeCurtainCells", new JsonObject { ["id"] = id, ["keys"] = Arr("panel:1:0", "panel:2:0") });
        Same(1.525, 4.475, 0.05, 2.575, f.Bounds(window));
        Assert.Null(f.Session.Geometry(id)!.Diagnostics);
    }

    /// <summary>The gable of <see cref="CurtainCellBoundaryTests"/>: bays of 1.5 m, no transom, 3.6 m at the ends and 4.2 m in the middle.</summary>
    static string Gable(Fixture f)
    {
        var type = (string)f.Run("architecture.createCurtainWallType", new JsonObject
        {
            ["name"] = "Gable front",
            ["spec"] = new JsonObject { ["u"] = JsonNode.Parse("""{"mode":"max","spacing":1.5}"""), ["v"] = JsonNode.Parse("""{"mode":"count","count":1}""") },
        })!["id"]!;
        var id = (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["height"] = 3, ["typeId"] = type })!["id"]!;
        f.Run("architecture.setCurtainWallProfile", new JsonObject { ["ids"] = new JsonArray(id), ["top"] = JsonNode.Parse("[[0,3.6],[3,4.2],[6,3.6]]") });
        return id;
    }

    static double Top(double u) => 3.6 + 0.2 * u - 0.05;

    [Fact]
    public void A_window_under_a_drawn_boundary_goes_where_it_fits_and_is_refused_by_how_many_mm_where_not()
    {
        var f = F();
        var id = Gable(f);
        var window = Window(f, id, "panel:0:top", new JsonObject { ["typeId"] = Type(f), ["fit"] = false, ["sill"] = 2.0 });
        // Centred in the end cell (0.05–1.475): 0.2625–1.2625 along, 2.05–3.25 up; the boundary over it 3.6 at its lower side, room for the transom.
        Same(0.2625, 1.2625, 2.05, 3.25, f.Bounds(window));
        var (la, lb) = Part(f, id, "mullion:0:top:left");
        Assert.Equal(2.05, la.Z, 6);
        Assert.Equal(Top(0.2625), lb.Z, 6);
        Same(0.05, 1.475, 2.0, 2.05, Part(f, id, "transom:0:top:sill"));
        Same(0.05, 1.475, 0.05, 2.0, Part(f, id, "panel:0:top:sill"));
        Assert.Equal(3.25, Part(f, id, "transom:0:top:head").A.Z, 6);
        // Higher, it reaches over the boundary: refused, saying by how many millimetres it is short.
        var e = Assert.Throws<CommandException>(() => f.Run("architecture.updateCurtainWindow", new JsonObject { ["id"] = window, ["sill"] = 2.5 }));
        Assert.Contains("boundary", e.Message);
        Assert.Contains($"{Lapin.Model.Numbers.Mm(Top(0.2625) - 2.55)} mm over its sill", e.Message);
        // Filling the trimmed cell: as wide as it, under a transom at the boundary's lower side.
        f.Run("architecture.updateCurtainWindow", new JsonObject { ["id"] = window, ["fit"] = true });
        Same(0.05, 1.475, 0.05, Math.Round(Top(0.05) - 0.05, 6), f.Bounds(window));
    }

    static List<(double X0, double Y0, double X1, double Y1)> Joinery(JsonObject d) =>
        d["pens"]!.AsArray().OfType<JsonObject>().Where(p => (string)p["layer"]! == "JOINERY" && p["segments"] is JsonArray)
            .SelectMany(p => { var a = (JsonArray)p["segments"]!; return Enumerable.Range(0, a.Count / 4).Select(i => ((double)a[4 * i]!, (double)a[4 * i + 1]!, (double)a[4 * i + 2]!, (double)a[4 * i + 3]!)); }).ToList();

    [Fact]
    public void A_curtain_wall_window_is_marked_in_the_elevation_its_exterior_faces_as_a_window_in_a_wall()
    {
        var f = F();
        var id = Curtain(f, Shopfront(f));
        var window = Window(f, id, "panel:1:0", new JsonObject { ["typeId"] = Type(f), ["fit"] = false, ["sill"] = 0.9 });
        var south = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!;
        var north = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "north" })!["id"]!;
        var marks = Joinery((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = south })!);
        Assert.NotEmpty(marks);
        Assert.All(marks, s => Assert.True(Math.Min(s.Y0, s.Y1) >= 0.95 - 1e-6 && Math.Max(s.Y0, s.Y1) <= 2.15 + 1e-6, $"a mark at {s.Y0}..{s.Y1}"));
        Assert.Empty(Joinery((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = north })!));
        f.Run("architecture.flipJoinery", new JsonObject { ["ids"] = Arr(window), ["axis"] = "y" });
        Assert.NotEmpty(Joinery((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = north })!));
    }

    [Fact]
    public void A_curtain_wall_window_is_scheduled_at_its_size_measured_and_exported_as_an_ifc_window_part_of_its_wall()
    {
        var f = F();
        var id = Curtain(f, Shopfront(f));
        var window = Window(f, id, "panel:1:0");
        var entry = Lapin.Architecture.Schedules.Schedules.Joinery(f.Model, "window").Entries.Single(e => e.Occurrences.Any(o => o.Id == window));
        Assert.Equal(1.45, entry.Width, 6);
        Assert.Equal(2.525, entry.Height, 6);
        Assert.NotEmpty(f.Session.Quantities(window));
        var path = Path.Combine(_dir, "cw-window.ifc");
        IfcExport.Write(f.Session, path);
        var file = StepFile.Read(path);
        var ifcWindow = Assert.Single(file.OfType("IFCWINDOW"));
        var cw = Assert.Single(file.OfType("IFCCURTAINWALL"));
        static List<object?> Items(object? o) => o as List<object?> ?? [];
        var wholes = file.OfType("IFCRELAGGREGATES").Where(r => Items(r[5]).Contains(new StepRef(ifcWindow.Id))).ToList();
        Assert.Equal(new StepRef(cw.Id), Assert.Single(wholes)[4]);
        Assert.Equal(2.525, Convert.ToDouble(ifcWindow[8]), 6);
        Assert.Equal(1.45, Convert.ToDouble(ifcWindow[9]), 6);
        Assert.Single(file.OfType("IFCWINDOWTYPE"));
    }
}
