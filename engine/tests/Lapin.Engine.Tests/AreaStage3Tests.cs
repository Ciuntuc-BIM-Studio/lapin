using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// Area plans, stage 3 (docs/plan-area-plans.md, forum topic 385 post 6, Leo9idas): walls measured by their role (the wall
/// holds the fact, the scheme the rule; a fence closes nothing), groups of areas (two buildings on one site, their totals in
/// formulas and the schedule, IFC), and adjustments over the automatic outline (regions added and taken out, reset).
/// </summary>
public sealed class AreaStage3Tests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-area-stage3").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    static Fixture New() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new Lapin.Civil.CivilModule());

    /// <summary>A 5 × 4 m box of 20 cm walls on their axes from (x, 0): its walls south, east, north, west.</summary>
    static string[] Box(Fixture f, string type, double x = 0) =>
        [f.Wall(x, 0, x + 5, 0, type), f.Wall(x + 5, 0, x + 5, 4, type), f.Wall(x + 5, 4, x, 4, type), f.Wall(x, 4, x, 0, type)];

    static string Brick(Fixture f) => f.Type("Core 20", ("Brick", 0.2, true));

    static string Area(Fixture f, string scheme, double x, double y, string face) =>
        (string)f.Run("architecture.addArea", new JsonObject { ["storeyId"] = f.Storey, ["scheme"] = scheme, ["x"] = x, ["y"] = y, ["face"] = face })!["id"]!;

    static double Measured(Fixture f, string id) => AreaPlans.Live(f.Model.Get(id)!, f.Model, f.Session.Catalog)!.NetArea;

    static void Role(Fixture f, string wall, string role) => f.Run("element.update", new JsonObject { ["id"] = wall, ["attrs"] = new JsonObject { [AreaPlans.RoleKey] = role } });

    static JsonArray Rect(double x0, double y0, double x1, double y1) => new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    static AreaPlans.Evaluation Values(Fixture f, string scheme) => AreaPlans.Evaluate(f.Model, f.Session.Catalog, AreaPlans.Find(f.Model, scheme)!);

    // ─── R1: walls by role ───────────────────────────────────────────────

    [Fact]
    public void By_the_scheme_each_wall_is_measured_to_the_face_its_role_maps_to()
    {
        var f = New();
        var walls = Box(f, Brick(f));
        // Every wall external: the outside face, as the outside face gives it.
        var id = Area(f, "gross", 1, 1, AreaPlans.SchemeFace);
        Assert.Equal(5.2 * 4.2, Measured(f, id), 6);
        // The west wall a party wall: to its centreline there (x = 0), to the outside face elsewhere.
        Role(f, walls[3], "party");
        Assert.Equal(5.1 * 4.2, Measured(f, id), 6);
        // The scheme's rule changed: external walls to their centreline too.
        f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = "gross", ["faces"] = new JsonObject { ["external"] = "centre" } });
        Assert.Equal(5.0 * 4.0, Measured(f, id), 6);
        f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = "gross", ["faces"] = new JsonObject { ["external"] = "inside", ["party"] = "outside" } });
        Assert.Equal(5.0 * 3.8, Measured(f, id), 6); // from the west wall's outside face (−0.1) to the east wall's inside face (4.9)
        // The three faces of before give what they gave.
        Assert.Equal(5.2 * 4.2, Measured(f, Area(f, "far", 1, 1, "outside")), 6);
        Assert.Equal(5.0 * 4.0, Measured(f, Area(f, "far", 1, 1, "centre")), 6);
        Assert.Throws<CommandException>(() => f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = "gross", ["faces"] = new JsonObject { ["party"] = "middle" } }));
    }

    [Fact]
    public void A_fence_between_two_buildings_closes_nothing_and_a_wall_set_to_site_is_left_out_of_every_search()
    {
        var f = New();
        var type = Brick(f);
        Box(f, type);
        Box(f, type, 8);
        var fence = f.Wall(5.1, 2, 7.9, 2, type);
        // Found by the outside face as before, the fence joins the two buildings into one outline.
        var old = Area(f, "gross", 1, 1, "outside");
        Assert.True(Measured(f, old) > 40);
        // By the scheme: the fence has open ground on both sides, so it is a site wall, which the scheme ignores.
        var (role, derived, _) = AreaPlans.RoleOf(f.Model, f.Session.Catalog, f.Model.Get(fence)!);
        Assert.Equal(("site", true), (role, derived));
        Assert.Equal(5.2 * 4.2, Measured(f, Area(f, "gross", 1, 1, AreaPlans.SchemeFace)), 6);
        // Set to site on the wall, it is left out of the outside face's search too (forum question: excluding a wall).
        Role(f, fence, "site");
        Assert.Equal(5.2 * 4.2, Measured(f, old), 6);
    }

    [Fact]
    public void A_walls_role_is_worked_out_from_its_place_and_a_wall_on_the_parcels_edge_is_a_party_wall()
    {
        var f = New();
        var type = Brick(f);
        var walls = Box(f, type);
        var partition = f.Wall(2.5, 0.1, 2.5, 3.9, type);
        string RoleOf(string id) => AreaPlans.RoleOf(f.Model, f.Session.Catalog, f.Model.Get(id)!).Role;
        Assert.Equal("external", RoleOf(walls[0]));
        Assert.Equal("internal", RoleOf(partition));
        var terrain = (string)f.Run("civil.addFlatTerrain", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = -10, ["y1"] = -10, ["x2"] = 30, ["y2"] = 30, ["elevation"] = 0 })!["id"]!;
        f.Run("civil.setParcel", new JsonObject { ["terrainId"] = terrain, ["points"] = Rect(0, -5, 20, 10) });
        Assert.Equal("party", RoleOf(walls[3]));
        Assert.Equal(5.1 * 4.2, Measured(f, Area(f, "gross", 1, 1, AreaPlans.SchemeFace)), 6);
        // The type's role over the place's, the wall's over the type's; the query says which.
        f.Run("element.update", new JsonObject { ["id"] = type, ["attrs"] = new JsonObject { [AreaPlans.RoleKey] = "external" } });
        Assert.Equal("external", RoleOf(walls[3]));
        Role(f, walls[3], "party");
        var q = f.Session.Query("architecture.wallAreaRole", new JsonObject { ["id"] = walls[3] })!;
        Assert.Equal(("party", false, "external"), ((string?)q["role"], (bool)q["derived"]!, (string?)q["typeRole"]));
    }

    // ─── R3: groups ──────────────────────────────────────────────────────

    [Fact]
    public void Two_buildings_on_one_site_are_two_groups_with_their_own_totals_footprints_and_formulas()
    {
        var f = New();
        var type = Brick(f);
        Box(f, type);
        Box(f, type, 10);
        var a = Area(f, "gross", 1, 1, "outside");
        var b = Area(f, "gross", 11, 1, "outside");
        var v = Values(f, "gross");
        Assert.Equal(["Building 1", "Building 2"], v.GroupList.Select(g => g.Name));
        Assert.All(v.GroupList, g => Assert.Equal((21.84, 21.84), (Math.Round(g.Counted, 6), Math.Round(g.Footprint, 6))));
        Assert.Equal(2 * 5.2 * 4.2, v.Footprint, 6);
        // Formulas read a group's totals beside the site's; a building not there yet reads 0; a target per building.
        f.Run("architecture.updateAreaScheme", new JsonObject
        {
            ["id"] = "gross",
            ["totals"] = new JsonArray(new JsonObject { ["name"] = "second", ["formula"] = "Building_2.counted + Building_3.counted" }),
            ["targets"] = new JsonArray(new JsonObject { ["name"] = "mainFootprint", ["label"] = "Max footprint, building 1", ["allowed"] = "20", ["used"] = "Building_1.footprint" }),
        });
        v = Values(f, "gross");
        Assert.Equal(5.2 * 4.2, v.Totals.Single().Value!.Value, 6);
        Assert.False(v.Targets.Single().Holds);
        Assert.Contains("Nowhere", Assert.Throws<CommandException>(() => f.Run("architecture.updateAreaScheme", new JsonObject
        {
            ["id"] = "gross", ["totals"] = new JsonArray(new JsonObject { ["name"] = "x", ["formula"] = "Nowhere.counted" }),
        })).Message);

        // The scheme names the building under a point; an area typed into a group of its own.
        f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = "gross", ["groups"] = new JsonArray(new JsonObject { ["name"] = "Main house", ["at"] = new JsonArray(1, 1) }), ["targets"] = new JsonArray(), ["totals"] = new JsonArray() });
        var garage = (string)f.Run("architecture.addArea", new JsonObject { ["storeyId"] = f.Storey, ["scheme"] = "gross", ["points"] = Rect(20, 0, 23, 6) })!["id"]!;
        f.Run("architecture.updateArea", new JsonObject { ["id"] = garage, ["group"] = "Garage" });
        f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = "gross", ["totals"] = new JsonArray(new JsonObject { ["name"] = "house", ["formula"] = "Main_house.counted" }, new JsonObject { ["name"] = "garage", ["formula"] = "Garage.counted" }) });
        v = Values(f, "gross");
        Assert.Equal(["Main house", "Building 2", "Garage"], v.GroupList.Select(g => g.Name));
        Assert.Equal([21.84, 18], v.Totals.Select(t => Math.Round(t.Value!.Value, 6)));
        Assert.Throws<CommandException>(() => f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = "gross", ["groups"] = new JsonArray(new JsonObject { ["name"] = "counted" }) }));
        Assert.Throws<CommandException>(() => f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = "gross", ["groups"] = new JsonArray(new JsonObject { ["name"] = "house" }) }));

        // The schedule: Group → storey → type, a subtotal per group, then the site's totals.
        var grid = AreaSchedule.Table(new Q(f), "gross");
        Assert.Equal("Group", grid.Columns[1]);
        Assert.Contains(grid.Rows, r => r[1] == "Main house" && r[5] == "Group total" && r[7] == "21.84");
        Assert.Contains(grid.Rows, r => r[1] == "Main house" && r[4] == f.Model.Get(a)!.Name && r[7] == "21.84");
        Assert.Contains(grid.Rows, r => r[1] == "Garage" && r[5] == "Group total" && r[7] == "18.00");
        Assert.Contains(grid.Rows, r => r[1] == "Site" && r[5] == "Counted" && r[7] == "61.68");
        // Typed in the schedule's Group column: the area's own group; emptied, its building's again.
        var schedule = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "areas", ["areaScheme"] = "gross" })!["id"]!;
        f.Run("architecture.scheduleCell", new JsonObject { ["id"] = schedule, ["entry"] = $"r:{b}#0", ["row"] = "c:Group", ["text"] = "Annex" });
        Assert.Equal("Annex", f.Model.Get(b)!.Str(AreaPlans.GroupKey));
        f.Run("architecture.scheduleCell", new JsonObject { ["id"] = schedule, ["entry"] = $"r:{b}#0", ["row"] = "c:Group", ["text"] = "" });
        Assert.Null(f.Model.Get(b)!.Str(AreaPlans.GroupKey));

        // IFC: the group in Lapin_Area and a zone per group inside the scheme's.
        var path = Path.Combine(_dir, "groups.ifc");
        IfcExport.Write(f.Session, path);
        var file = StepFile.Read(File.ReadAllBytes(path));
        var zones = file.OfType("IFCZONE").ToList();
        var house = Assert.Single(zones, z => (string?)z[2] == "Gross floor area – Main house");
        Assert.Equal("AreaGroup", (string?)house[4]);
        var scheme = Assert.Single(zones, z => (string?)z[2] == "Gross floor area");
        Assert.Contains(file.OfType("IFCRELASSIGNSTOGROUP"), r => ((StepRef)r[6]!).Id == scheme.Id && ((List<object?>)r[4]!).Contains(new StepRef(house.Id)));
        Assert.Contains(file.OfType("IFCPROPERTYSINGLEVALUE"), p => (string?)p[0] == "Group" && (string?)((StepTyped)p[2]!).Value == "Garage");
    }

    // ─── R4: adjustments ─────────────────────────────────────────────────

    [Fact]
    public void Regions_added_and_taken_out_over_the_automatic_outline_follow_it_and_a_reset_drops_them()
    {
        var f = New();
        var walls = Box(f, Brick(f));
        var id = Area(f, "gross", 1, 1, "outside");
        // A cantilever that counts (+8 m², against the east face) and a shaft taken out inside (−1.2 m², an island).
        f.Run("architecture.adjustArea", new JsonObject { ["id"] = id, ["op"] = "add", ["points"] = Rect(5.1, -0.1, 7.1, 3.9) });
        Assert.Equal(5.2 * 4.2 + 8, Measured(f, id), 6);
        f.Run("architecture.adjustArea", new JsonObject { ["id"] = id, ["op"] = "subtract", ["points"] = Rect(1, 1, 2, 2.2) });
        var shape = AreaPlans.ShapeOf(f.Model.Get(id)!, f.Model, f.Session.Catalog)!;
        Assert.Equal((21.84, 28.64, true, false), (Math.Round(shape.Automatic, 6), Math.Round(shape.Final.NetArea, 6), shape.Adjusted, shape.Flagged));
        Assert.Single(shape.Final.Islands);
        Assert.Equal(5.2 * 4.2 + 6.8, f.Session.Quantities(id).Single().Quantities.Single(q => q.Name == "GrossFloorArea").Value, 6);
        // The schedule says it: automatic, adjustment, final.
        var grid = AreaSchedule.Table(new Q(f), "gross");
        Assert.Equal(["Automatic", "Adjustment"], grid.Columns.TakeLast(2));
        var row = grid.Rows[grid.Keys!.ToList().IndexOf(id)];
        Assert.Equal(["28.64", "21.84", "+6.80"], new[] { row[6], row[^2], row[^1] });
        // Checks use the final: the totals are the final's.
        Assert.Equal(28.64, Values(f, "gross").Counted, 6);

        // The walls move: the outline follows, the regions stay; one that no longer touches it flags the area.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = walls[1], ["x1"] = 3, ["x2"] = 3 });
        shape = AreaPlans.ShapeOf(f.Model.Get(id)!, f.Model, f.Session.Catalog)!;
        Assert.True(shape.Flagged);
        Assert.Contains(AreaPlans.FlaggedNote, f.Session.Geometry(id)!.Diagnostics!);
        f.Session.Undo();
        Assert.False(AreaPlans.ShapeOf(f.Model.Get(id)!, f.Model, f.Session.Catalog)!.Flagged);

        // A region away from the area, or one that would leave nothing, is refused.
        Assert.Throws<CommandException>(() => f.Run("architecture.adjustArea", new JsonObject { ["id"] = id, ["op"] = "add", ["points"] = Rect(20, 20, 22, 22) }));
        Assert.Throws<CommandException>(() => f.Run("architecture.adjustArea", new JsonObject { ["id"] = id, ["op"] = "subtract", ["points"] = Rect(-5, -5, 20, 20) }));
        // Reset to automatic, one step.
        f.Run("architecture.resetArea", new JsonObject { ["id"] = id });
        Assert.Equal(5.2 * 4.2, Measured(f, id), 6);
        Assert.False(AreaPlans.ShapeOf(f.Model.Get(id)!, f.Model, f.Session.Catalog)!.Adjusted);
        f.Session.Undo();
        Assert.Equal(28.64, Measured(f, id), 6);
    }
}
