using System.Text.Json.Nodes;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Garden.Tests;

/// <summary>A session of the modules given, as lapin-pro's tests' Fixture makes one (the part these tests use).</summary>
sealed class Fixture
{
    public Session Session { get; }

    public Fixture(params ILapinModule[] modules)
    {
        ILapinModule[] use = modules.Length == 0 ? [new GardenModule()] : modules;
        Session = new Session(ModuleCatalog.Create(use), new ProductManifest("test", "Test", ["core", .. use.Select(m => m.Id)]));
    }

    public IModelView Model => Session.Model;
    public JsonNode? Run(string command, JsonObject args) { Session.Execute(command, args, out var r); return r; }
    public JsonNode? Query(string name, JsonObject? args = null) => Session.Query(name, args ?? []);
    public Entity Get(string id) => Model.Get(id)!;

    public static JsonArray Pts(params (double X, double Y)[] pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y))]);

    /// <summary>A bed of <paramref name="crop"/>, its outline the rectangle (0, 0)–(w, h), rows along x, seed 7.</summary>
    public string Bed(double w, double h, string crop = "carrot", JsonObject? more = null)
    {
        var a = new JsonObject { ["points"] = Pts((0, 0), (w, 0), (w, h), (0, h)), ["crop"] = crop, ["angle"] = 0, ["seed"] = 7 };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)Run("garden.addBed", a)!["id"]!;
    }
}

public class CropLibraryTests
{
    [Fact]
    public void The_library_has_sixty_crops_or_more_each_complete_and_sound()
    {
        var all = Crops.Builtin;
        Assert.True(all.Count >= 60, $"{all.Count} crops");
        Assert.Equal(all.Count, all.Select(c => c.Key).Distinct().Count());
        foreach (var c in all)
        {
            Assert.Equal(Crops.KeyOf(c.Key), c.Key);
            Assert.False(string.IsNullOrWhiteSpace(c.Name), c.Key);
            Assert.False(string.IsNullOrWhiteSpace(c.Ro), c.Key);
            Assert.False(string.IsNullOrWhiteSpace(c.Latin), c.Key);
            Assert.EndsWith("aceae", c.Family);
            Assert.Contains(c.Group, Crops.Groups);
            Assert.Contains(c.Habit, Crops.Habits);
            Assert.Contains(c.From, Crops.Froms);
            Assert.Contains(c.Sun, Crops.Suns);
            Assert.Contains(c.Frost, Crops.Frosts);
            Assert.InRange(c.Height, 0.1, 3);
            Assert.InRange(c.Spread, 0.04, 3);
            Assert.InRange(c.InRow, 0.01, 2);
            Assert.InRange(c.Between, 0.1, 2);
            // Rows are never closer than the plants in them are wide spread across: in-row spacing at most the rows'.
            Assert.True(c.InRow <= c.Between + 1e-9, $"{c.Key}: in the row {c.InRow} > between rows {c.Between}");
            Assert.InRange(c.PhMin, 4.5, 7.5);
            Assert.InRange(c.PhMax, c.PhMin + 0.4, 8.5);
            // Days to the first harvest for every crop sown or planted; none for a perennial.
            if (c.From == "perennial") Assert.Null(c.Days); else Assert.InRange(c.Days ?? 0, 20, 300);
            Assert.Matches("^#[0-9a-f]{6}$", c.Color);
            if (c.Habit == "flower") Assert.Matches("^#[0-9a-f]{6}$", c.Bloom ?? "");
        }
    }

    [Fact]
    public void The_crops_the_user_asked_for_are_there_with_their_romanian_names()
    {
        var asked = new Dictionary<string, string>
        {
            ["maize"] = "Porumb", ["potato"] = "Cartof", ["tomato"] = "Roșie", ["pepper"] = "Ardei gras", ["cucumber"] = "Castravete", ["bush-bean"] = "Fasole pitică",
            ["onion"] = "Ceapă", ["garlic"] = "Usturoi", ["cabbage"] = "Varză albă", ["carrot"] = "Morcov", ["root-parsley"] = "Pătrunjel de rădăcină", ["dill"] = "Mărar",
            ["lettuce"] = "Salată", ["courgette"] = "Dovlecel", ["pumpkin"] = "Dovleac", ["sunflower"] = "Floarea-soarelui", ["eggplant"] = "Vânătă",
            ["marigold"] = "Crăițe", ["calendula"] = "Gălbenele", ["zinnia"] = "Cârciumărese", ["petunia"] = "Petunie", ["rose"] = "Trandafir", ["tulip"] = "Lalea", ["lavender"] = "Lavandă",
        };
        foreach (var (key, ro) in asked) Assert.Equal(ro, Crops.Shipped(key)?.Ro);
        // Maize is drawn as maize, the flowers as flowers, a grain as the app's grass.
        Assert.Equal("garden-maize", Crops.Shipped("maize")!.Kind);
        Assert.Equal("garden-flower", Crops.Shipped("tulip")!.Kind);
        Assert.Equal("ground", Crops.Shipped("winter-wheat")!.Kind);
        Assert.Equal("garden-vegetable", Crops.Shipped("cabbage")!.Kind);
    }

    [Fact]
    public void A_crop_read_from_json_keeps_its_basis_for_what_it_leaves_out_and_bounds_what_it_gives()
    {
        var tomato = Crops.Shipped("tomato")!;
        var c = Crops.Read(new JsonObject { ["inRow"] = 0.6, ["height"] = 99, ["phMin"] = 7.2, ["phMax"] = 6.1, ["color"] = "nope", ["habit"] = "tree" }, tomato)!;
        Assert.Equal("tomato", c.Key);
        Assert.Equal(0.6, c.InRow);
        Assert.Equal(30, c.Height);
        Assert.Equal((6.1, 7.2), (c.PhMin, c.PhMax));
        Assert.Equal(tomato.Color, c.Color);
        Assert.Equal("vegetable", c.Habit);
        Assert.Equal(tomato.Days, c.Days);
        Assert.Null(Crops.Read(new JsonObject()));
        Assert.Equal("ardei-capia", Crops.KeyOf("  Ardei Capia!"));
    }

    [Fact]
    public void The_project_changes_a_shipped_crop_adds_its_own_and_removes_them_each_in_one_undo_step()
    {
        var f = new Fixture();
        // Its own copy of carrots, closer in the row: the beds sown with carrots count more plants.
        var bed = f.Bed(10, 2);
        Assert.Equal(1200, Beds.LayoutOf(f.Model, f.Get(bed)).Plants);
        Assert.Equal("carrot", (string?)f.Run("garden.setCrop", new JsonObject { ["crop"] = new JsonObject { ["key"] = "carrot", ["inRow"] = 0.04 } })!["key"]);
        Assert.Equal(1500, Beds.LayoutOf(f.Model, f.Get(bed)).Plants);
        Assert.Equal(1500, f.Session.Quantities(bed).First().Quantities.Single(q => q.Name == "Count").Value);
        var crops = (JsonArray)f.Query("garden.crops")!["crops"]!;
        Assert.Equal("changed", (string?)crops.Single(c => (string?)c!["key"] == "carrot")!["source"]);
        Assert.Equal(Crops.Builtin.Count, crops.Count);

        // A crop of its own, then a bed of it; it cannot go while the bed grows it.
        Assert.Equal("ardei-capia", (string?)f.Run("garden.setCrop", new JsonObject { ["crop"] = new JsonObject { ["name"] = "Ardei capia", ["ro"] = "Ardei capia", ["family"] = "Solanaceae", ["inRow"] = 0.4, ["between"] = 0.7 } })!["key"]);
        Assert.Equal(Crops.Builtin.Count + 1, ((JsonArray)f.Query("garden.crops")!["crops"]!).Count);
        var capia = f.Bed(4, 1.4, "ardei-capia");
        Assert.Equal(20, Beds.LayoutOf(f.Model, f.Get(capia)).Plants);
        Assert.Throws<CommandException>(() => f.Run("garden.removeCrop", new JsonObject { ["key"] = "ardei-capia" }));

        // Carrots back to Lapin's values in one step; that step undone, the project's copy again.
        f.Run("garden.removeCrop", new JsonObject { ["key"] = "carrot" });
        Assert.Equal(1200, Beds.LayoutOf(f.Model, f.Get(bed)).Plants);
        f.Session.Undo();
        Assert.Equal(1500, Beds.LayoutOf(f.Model, f.Get(bed)).Plants);
        Assert.Throws<CommandException>(() => f.Run("garden.removeCrop", new JsonObject { ["key"] = "tomato" }));

        // Several at once: one step.
        f.Run("garden.importCrops", new JsonObject { ["crops"] = new JsonArray(new JsonObject { ["name"] = "Fasole grasă" }, new JsonObject { ["name"] = "Tomate de Buzău", ["habit"] = "vegetable" }) });
        Assert.Equal(Crops.Builtin.Count + 3, ((JsonArray)f.Query("garden.crops")!["crops"]!).Count);
        f.Session.Undo();
        Assert.Equal(Crops.Builtin.Count + 1, ((JsonArray)f.Query("garden.crops")!["crops"]!).Count);
    }
}

public class BedLayoutTests
{
    [Fact]
    public void A_bed_is_sown_in_rows_between_half_a_spacing_in_from_its_edges_with_the_plants_that_fit()
    {
        var f = new Fixture();
        var id = f.Bed(10, 2);
        var e = f.Get(id);
        var l = Beds.LayoutOf(f.Model, e);
        // Carrots 5 cm in the row, rows 30 cm apart: six rows of 200 across a 10 × 2 m bed; its area 20 m².
        var z = Assert.Single(l.Zones);
        Assert.Equal(6, z.Rows);
        Assert.Equal(1200, l.Plants);
        Assert.Equal(20, l.Area, 6);
        Assert.Equal(60, z.Length, 6);
        // The rows from 0.25 m (the 0.5 m left over split at both sides) every 0.3 m.
        Assert.Equal([0.25, 0.55, 0.85, 1.15, 1.45, 1.75], l.Pieces.Select(p => Math.Round(p.A.Y, 6)).ToArray());
        // The plants spread evenly along a row, the first half a spacing in, each nudged by at most 8 % of it.
        var first = Beds.Plants(e, l).Take(200).ToList();
        for (var k = 0; k < 200; k++) Assert.InRange(first[k].At.X, 0.025 + k * 0.05 - 0.004 - 1e-9, 0.025 + k * 0.05 + 0.004 + 1e-9);
        Assert.All(first, p => Assert.InRange(p.Scale, 0.85, 1.15));
    }

    [Fact]
    public void Zones_split_the_width_by_their_shares_each_with_its_crop_and_its_own_spacing()
    {
        var f = new Fixture();
        var id = f.Bed(10, 2, more: new JsonObject
        {
            ["zones"] = new JsonArray(new JsonObject { ["crop"] = "carrot", ["share"] = 1 }, new JsonObject { ["crop"] = "lettuce", ["share"] = 1, ["inRow"] = 0.5, ["between"] = 0.5 }),
        });
        var l = Beds.LayoutOf(f.Model, f.Get(id));
        Assert.Equal(2, l.Zones.Count);
        // Carrots on the first metre: three rows of 200; lettuce on the second at 0.5 × 0.5: two rows of 20.
        Assert.Equal((3, 600L), (l.Zones[0].Rows, l.Zones[0].Plants));
        Assert.Equal((2, 40L), (l.Zones[1].Rows, l.Zones[1].Plants));
        Assert.Equal(10, l.Zones[0].Area, 6);
        Assert.Equal(10, l.Zones[1].Area, 6);
        Assert.Equal(640, l.Plants);
        // Two crops, two parts of the body in their colours; a dashed line between the zones in plan.
        var g = f.Session.Geometry(id)!;
        Assert.Equal(["Carrot", "Lettuce"], g.Parts.Select(p => p.Name).Distinct().ToArray());
        Assert.Equal(["crop:0", "crop:1"], g.Parts.Select(p => p.Key!).Distinct().ToArray());
        Assert.Contains(g.Plan!, p => p.Kind == "dashed");
    }

    [Fact]
    public void The_rows_run_along_the_longest_edge_unless_told_and_only_inside_an_outline_with_a_notch()
    {
        var f = new Fixture();
        // An L: 6 × 4 with a 3 × 2 notch out of its top right; rows along x (its longest edge), onions 0.1 × 0.3.
        var id = (string)f.Run("garden.addBed", new JsonObject { ["points"] = Fixture.Pts((0, 0), (6, 0), (6, 2), (3, 2), (3, 4), (0, 4)), ["crop"] = "onion", ["seed"] = 3 })!["id"]!;
        var e = f.Get(id);
        var l = Beds.LayoutOf(f.Model, e);
        Assert.Equal(0, l.Angle, 9);
        // 13 rows (4 m / 0.3): those under y = 2 are 6 m long (60 plants), the others 3 m (30).
        Assert.Equal(13, l.Zones[0].Rows);
        var low = l.Pieces.Count(p => p.A.Y < 2);
        Assert.Equal(low * 60 + (13 - low) * 30, l.Plants);
        Assert.Equal(18, l.Area, 6);
        var outline = Beds.Contour(e);
        Assert.All(Beds.Plants(e, l), p => Assert.True(Polygon2.Contains(outline, p.At, 0.02), $"{p.At} outside"));

        // Told 90°: rows along y; a different count, the same area.
        f.Run("garden.updateBed", new JsonObject { ["id"] = id, ["angle"] = 90 });
        var turned = Beds.LayoutOf(f.Model, f.Get(id));
        Assert.Equal(Math.PI / 2, turned.Angle, 9);
        Assert.All(turned.Pieces, p => Assert.Equal(p.A.X, p.B.X, 6));
        Assert.Equal(18, turned.Area, 6);
        // Back to its longest edge (the angle cleared).
        f.Run("garden.updateBed", new JsonObject { ["id"] = id, ["angle"] = null });
        Assert.Equal(0, Beds.LayoutOf(f.Model, f.Get(id)).Angle, 9);
    }

    [Fact]
    public void A_row_lays_its_rows_side_by_side_along_its_path()
    {
        var f = new Fixture();
        var id = (string)f.Run("garden.addBed", new JsonObject { ["kind"] = "row", ["points"] = Fixture.Pts((0, 0), (6, 0)), ["crop"] = "tomato", ["rows"] = 2, ["seed"] = 1 })!["id"]!;
        var l = Beds.LayoutOf(f.Model, f.Get(id));
        // Tomatoes 0.5 m apart: twelve on each 6 m row, two rows 0.8 m apart (at y = ±0.4); area 6 × 2 × 0.8.
        Assert.Equal(24, l.Plants);
        Assert.Equal([-0.4, 0.4], l.Pieces.Select(p => Math.Round(p.A.Y, 6)).ToArray());
        Assert.Equal(9.6, l.Area, 6);
        Assert.Equal("Row 1", f.Get(id).Name);
        // Along a bent path, both legs count.
        f.Run("garden.updateBed", new JsonObject { ["id"] = id, ["points"] = Fixture.Pts((0, 0), (6, 0), (6, 3)), ["rows"] = 1 });
        Assert.Equal(12 + 6, Beds.LayoutOf(f.Model, f.Get(id)).Plants);
    }

    [Fact]
    public void The_same_seed_grows_the_same_bed_and_another_seed_moves_the_plants_not_their_count()
    {
        var f = new Fixture();
        var a = f.Bed(3, 1.2, "lettuce");
        var b = f.Bed(3, 1.2, "lettuce");
        var c = f.Bed(3, 1.2, "lettuce", new JsonObject { ["seed"] = 8 });
        var pa = Beds.Plants(f.Get(a), Beds.LayoutOf(f.Model, f.Get(a))).ToList();
        var pb = Beds.Plants(f.Get(b), Beds.LayoutOf(f.Model, f.Get(b))).ToList();
        var pc = Beds.Plants(f.Get(c), Beds.LayoutOf(f.Model, f.Get(c))).ToList();
        Assert.Equal(pa, pb);
        Assert.Equal(pa.Count, pc.Count);
        Assert.NotEqual(pa.Select(p => p.At), pc.Select(p => p.At));
        // A changed seed, the plants of the same bed move; its count stays.
        f.Run("garden.updateBed", new JsonObject { ["id"] = a, ["seed"] = 8 });
        Assert.Equal(pc.Select(p => p.At), Beds.Plants(f.Get(a), Beds.LayoutOf(f.Model, f.Get(a))).Select(p => p.At));
    }

    [Fact]
    public void A_field_of_maize_is_counted_whole_drawn_coarser_and_sent_to_the_realistic_view_thinned()
    {
        var f = new Fixture();
        // A plot of 100 × 50 m of maize at 0.2 × 0.7 m: 71 rows of 500, 35 500 plants.
        var id = (string)f.Run("garden.addBed", new JsonObject { ["kind"] = "plot", ["points"] = Fixture.Pts((0, 0), (100, 0), (100, 50), (0, 50)), ["seed"] = 2 })!["id"]!;
        Assert.Equal("Plot 1", f.Get(id).Name);
        var l = Beds.LayoutOf(f.Model, f.Get(id));
        Assert.Equal("maize", l.Zones[0].Crop.Key);
        Assert.Equal(71, l.Zones[0].Rows);
        Assert.Equal(71 * 500, l.Plants);
        // Its body row strips (not 35 500 plants), its plan the rows without a circle per plant.
        var g = f.Session.Geometry(id)!;
        Assert.Single(g.Parts);
        Assert.DoesNotContain(g.Plan!, p => p.Closed && p.Points.Count == 8);
        var inst = (JsonObject)((JsonArray)f.Query("garden.plantInstances", new JsonObject { ["ids"] = new JsonArray(id) })!["items"]!)[0]!;
        Assert.Equal(35500, (long)inst["count"]!);
        Assert.InRange((int)inst["drawn"]!, Beds.MaxDrawn / 2, Beds.MaxDrawn);
        Assert.Equal((int)inst["drawn"]! * 7, ((JsonArray)inst["plants"]!).Count);
        Assert.Equal("garden-maize", (string?)inst["species"]![0]!["kind"]);
    }

    [Fact]
    public void A_wheat_field_too_dense_for_strips_is_a_carpet_and_too_many_rows_are_refused()
    {
        var f = new Fixture();
        var id = (string)f.Run("garden.addBed", new JsonObject { ["kind"] = "plot", ["crop"] = "winter-wheat", ["points"] = Fixture.Pts((0, 0), (200, 0), (200, 100), (0, 100)), ["seed"] = 2 })!["id"]!;
        var l = Beds.LayoutOf(f.Model, f.Get(id));
        Assert.Equal(800, l.Zones[0].Rows);
        Assert.Equal(800L * 10000, l.Plants);
        var g = f.Session.Geometry(id)!;
        Assert.Single(g.Parts);
        Assert.Contains(g.Diagnostics!, d => d.Contains("one block"));
        Assert.Throws<CommandException>(() => f.Run("garden.addBed", new JsonObject { ["kind"] = "plot", ["crop"] = "winter-wheat", ["points"] = Fixture.Pts((0, 0), (5000, 0), (5000, 5000), (0, 5000)) }));
    }
}

public class BedCommandTests
{
    [Fact]
    public void Adding_a_bed_is_one_undo_step_and_its_options_are_checked()
    {
        var f = new Fixture();
        var id = f.Bed(4, 1.2, "lettuce", new JsonObject { ["planted"] = "2027-04-20", ["raised"] = 0.3 });
        var e = f.Get(id);
        Assert.Equal(Beds.Predefined, e.PredefinedType);
        Assert.Equal(IfcClass.GeographicElement, e.Str("exportAs"));
        Assert.Equal("Bed 1", e.Name);
        // Lettuce 50 days after 20 April: 9 June.
        var summary = f.Query("garden.bed", new JsonObject { ["id"] = id })!;
        Assert.Equal("2027-06-09", (string?)summary["zones"]![0]!["harvest"]);
        // A raised bed: its soil under the plants, which stand on its top.
        Assert.Contains(f.Session.Geometry(id)!.Parts, p => p.Name == "Soil");
        var inst = (JsonObject)((JsonArray)f.Query("garden.plantInstances")!["items"]!)[0]!;
        Assert.Equal(0.3, (double)inst["plants"]![3]!, 6);
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));

        Assert.Throws<CommandException>(() => f.Bed(4, 1.2, "lettuce", new JsonObject { ["planted"] = "20.04.2027" }));
        Assert.Throws<CommandException>(() => f.Bed(4, 1.2, "no-such-crop"));
        Assert.Throws<CommandException>(() => f.Bed(4, 1.2, "lettuce", new JsonObject { ["zones"] = new JsonArray(new JsonObject { ["crop"] = "lettuce", ["inRow"] = 0 }) }));
        Assert.Throws<CommandException>(() => f.Run("garden.addBed", new JsonObject { ["points"] = Fixture.Pts((0, 0), (2, 2), (2, 0), (0, 2)) }));
        Assert.Throws<CommandException>(() => f.Run("garden.addBed", new JsonObject { ["kind"] = "row", ["points"] = Fixture.Pts((1, 1), (1, 1)) }));
        Assert.Empty(f.Model.OfClass(Beds.Class));
    }

    [Fact]
    public void Beds_keep_their_ids_when_changed_and_their_plants_stand_on_the_terrain()
    {
        var f = new Fixture(new GardenModule(), new CivilModule());
        // A terrain rising 10 cm a metre along x.
        var pts = new JsonArray();
        for (var i = 0; i <= 10; i++) for (var j = 0; j <= 10; j++) pts.Add(new JsonArray(i * 2.0, j * 2.0, i * 0.2));
        f.Run("civil.addTerrain", new JsonObject { ["points"] = pts, ["datum"] = 0, ["interval"] = 0.5, ["majorEvery"] = 2, ["depth"] = 1 });
        var id = f.Bed(10, 2, "cabbage");
        var inst = (JsonArray)((JsonObject)((JsonArray)f.Query("garden.plantInstances")!["items"]!)[0]!)["plants"]!;
        for (var i = 0; i < inst.Count; i += 7) Assert.InRange((double)inst[i + 3]!, 0.1 * (double)inst[i + 1]! - 0.001, 0.1 * (double)inst[i + 1]! + 0.001);
        f.Run("garden.updateBed", new JsonObject { ["id"] = id, ["zones"] = new JsonArray(new JsonObject { ["crop"] = "kale" }) });
        Assert.Equal("kale", Beds.ZonesOf(f.Get(id))[0].Crop);
        Assert.Single(f.Model.OfClass(Beds.Class));
    }

    [Fact]
    public void The_schedule_lists_each_bed_and_crop_with_the_totals()
    {
        var f = new Fixture();
        f.Bed(10, 2, more: new JsonObject { ["planted"] = "2027-04-01" });
        f.Run("garden.addBed", new JsonObject { ["kind"] = "row", ["points"] = Fixture.Pts((0, 5), (6, 5)), ["crop"] = "tomato", ["seed"] = 1 });
        var grid = new GardenSchedule().Grid(new QueryOf(f.Model));
        Assert.Equal(3, grid.Rows.Count);
        Assert.Equal(["Bed 1", "Carrot", "Morcov", "Daucus carota subsp. sativus", "Apiaceae", "1200", "20", "60", "2027-04-01", "2027-06-15"], grid.Rows[0]);
        Assert.Equal("12", grid.Rows[1][5]);
        Assert.Equal(["Total", "", "", "", "", "1212", "24.8", "", "", ""], grid.Rows[2]);
    }

    [Fact]
    public void A_bed_is_written_to_ifc_as_vegetation()
    {
        var f = new Fixture();
        f.Bed(3, 1, "marigold");
        var path = Path.Combine(Path.GetTempPath(), $"lapin-garden-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path, new IfcExportOptions("IFC4X3"));
            var step = StepFile.Read(path);
            var g = Assert.Single(step.OfType("IFCGEOGRAPHICELEMENT"));
            Assert.Equal(new StepEnum("VEGETATION"), g[8]);
        }
        finally { File.Delete(path); }
    }
}

/// <summary>A query context over a model alone (what a schedule source reads).</summary>
sealed class QueryOf(IModelView model) : IQueryContext
{
    public IModelView Model => model;
    public IServices Services => throw new NotSupportedException();
    public ElementGeometry? Geometry(string entityId) => null;
}


/// <summary>
/// A bed in a plan (the tutorial's finding, 04.12.2026): site content drawn by its outline, rows and plants whatever its height
/// (lapin-pro's ClassDescriptor.PlanBySymbol, contract 1.3), so a raised bed on a slope standing over the ground floor plan's cut
/// still shows with its plants, as plantings and the terrain do.
/// </summary>
public class BedPlanTests
{
    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    /// <summary>The drawing's solid segments lying within the rectangle (x0, y0)–(x1, y1).</summary>
    static int Inside(Views.Rendered r, double x0, double y0, double x1, double y1)
    {
        bool In(Vec2 p) => p.X > x0 - 1e-6 && p.X < x1 + 1e-6 && p.Y > y0 - 1e-6 && p.Y < y1 + 1e-6;
        return r.Pens.Where(p => p.Dash == null).SelectMany(p => p.Segments).Count(s => In(s.A) && In(s.B));
    }

    [Fact]
    public void A_raised_bed_on_a_slope_over_the_plans_cut_shows_in_the_plan_with_its_rows_and_plants()
    {
        var f = new Fixture(new GardenModule(), new CivilModule());
        // A plot rising 9 % to the north, as the tutorial's.
        var pts = new JsonArray();
        for (var i = 0; i <= 10; i++) for (var j = 0; j <= 10; j++) pts.Add(new JsonArray(i * 2.0, j * 2.0, j * 2.0 * 0.09));
        f.Run("civil.addTerrain", new JsonObject { ["points"] = pts, ["datum"] = 0, ["interval"] = 0.5, ["majorEvery"] = 2, ["depth"] = 1 });
        // A bed of lettuce 4 × 1.2 m at y 14–15.2 (the ground 1.26–1.37 m), raised 0.3 m: its top at 1.67 m, over the 1.2 m cut.
        var bed = (string)f.Run("garden.addBed", new JsonObject
        {
            ["points"] = Fixture.Pts((2, 14), (6, 14), (6, 15.2), (2, 15.2)), ["crop"] = "lettuce", ["angle"] = 0, ["seed"] = 7, ["raised"] = 0.3,
        })!["id"]!;
        var body = f.Session.Geometry(bed)!.Parts.SelectMany(p => p.Solid.Vertices).Min(v => v.Z);
        Assert.True(body > 1.2, $"the bed's body starts at {body:0.00} m");

        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = Spatial.Storeys(f.Model).First().Id, ["cutHeight"] = 1.2, ["scale"] = 100 })!["id"]!;
        var r = Views.Render(new Q(f), Views.Find(f.Model, plan)!, print: true);
        var layout = Beds.LayoutOf(f.Model, f.Get(bed));
        // Its outline (4), its rows and its plants' circles (8 chords each, those of the plants at the edge partly outside it),
        // all drawn as seen; none before (its body over the cut, left out).
        var drawn = Inside(r, 2, 14, 6, 15.2);
        Assert.True(drawn >= 4 + layout.Pieces.Count + 6 * layout.Plants, $"{drawn} segments for {layout.Pieces.Count} rows and {layout.Plants} plants");
    }
}
