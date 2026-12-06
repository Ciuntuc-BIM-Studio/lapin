using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Views;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// Area plans, stage 2 (docs/plan-area-plans.md, forum topic 385 post 4, decision 1205): nothing hard-coded, the scheme's
/// formulas decide. A cap (pool) on one status with its overflow, the scheme's own totals, the site area (typed or a
/// parcel's), coefficients of the user's, targets worked out from them (allowed, used, remaining, OK / NOT MET) from the
/// first day of a project, the footprint for the coverage ratio, checks reading all of these; the schedule, the legend and
/// IFC (Lapin_AreaScheme on the IfcZone) show them. The Turkish rule ferduman gave is the indicative preset.
/// </summary>
public sealed class AreaTargetTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-area-targets").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    static Fixture New() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new Lapin.Civil.CivilModule());

    static JsonArray Rect(double x0, double y0, double x1, double y1) => new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    static string Area(Fixture f, string scheme, JsonArray points, string? type = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["scheme"] = scheme, ["points"] = points.DeepClone() };
        if (type != null) a["areaType"] = type;
        return (string)f.Run("architecture.addArea", a)!["id"]!;
    }

    static string Preset(Fixture f) => (string)f.Run("architecture.createAreaScheme", new JsonObject { ["preset"] = "far-pool" })!["id"]!;

    static AreaPlans.Evaluation Values(Fixture f, string scheme) => AreaPlans.Evaluate(f.Model, f.Session.Catalog, AreaPlans.Find(f.Model, scheme)!);

    static IReadOnlyList<string> Row(ScheduleGrid g, string name) => g.Rows.Single(r => r[3] == name);

    [Fact]
    public void The_turkish_rule_exempt_areas_up_to_a_pool_of_the_permitted_far_area_the_overflow_counted()
    {
        var f = New();
        var id = Preset(f);
        var scheme = AreaPlans.Find(f.Model, id)!;
        Assert.Contains("indicative", scheme.Name);
        Assert.Equal(["counted", "exempt", "excluded"], scheme.Types.Select(t => t.Category).Distinct());
        f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = id, ["site"] = new JsonObject { ["area"] = 1000 } });
        Area(f, id, Rect(0, 0, 20, 60)); // 1200 counted
        Area(f, id, Rect(20, 0, 30, 50), "Exempt: balcony"); // 500 exempt
        Area(f, id, Rect(30, 0, 40, 10), "Excluded: basement use"); // 100 in neither

        var v = Values(f, id);
        Assert.Equal(1000, v.Site, 6);
        Assert.Equal("typed", v.SiteSource);
        // The pool: 0.30 × the permitted FAR area (1.50 × 1000); what goes over it counts towards FAR.
        Assert.Equal(450, v.Pool!.Value, 6);
        Assert.Equal(50, v.Overflow!.Value, 6);
        Assert.Equal(1250, v.Totals.Single(t => t.Total.Name == "far").Value!.Value, 6);
        var far = v.Targets.Single(t => t.Target.Name == "farArea");
        Assert.Equal((1500.0, 1250.0, 250.0, true), (far.Allowed!.Value, far.Used!.Value, far.Remaining!.Value, far.Holds!.Value));
        var pool = v.Targets.Single(t => t.Target.Name == "exemptPool");
        Assert.Equal((450.0, 450.0, 0.0, true), (pool.Allowed!.Value, pool.Used!.Value, pool.Remaining!.Value, pool.Holds!.Value));

        // More counted area: the FAR target is not met, the schedule says so with what is left (negative).
        Area(f, id, Rect(0, 60, 10, 90)); // 300 more counted
        var grid = AreaSchedule.Table(new Q(f), id);
        Assert.Equal(["Allowed", "Remaining", "Status"], grid.Columns.Skip(8));
        var row = Row(grid, "Max FAR area");
        // Used: 1500 counted + 50 overflow, of 1500 allowed.
        Assert.Equal(["Target", "1550.00", "1500.00", "-50.00", "NOT MET"], new[] { row[4], row[6], row[8], row[9], row[10] });
        Assert.Contains(grid.Rows, r => r[4] == "Site area" && r[6] == "1000.00");
        Assert.Contains(grid.Rows, r => r[4] == "Coefficient" && r[5] == "maxFar" && r[6] == "1.5");
        Assert.Contains(grid.Rows, r => r[4] == "Pool" && r[6] == "450.00");
        Assert.Contains(grid.Rows, r => r[4] == "Overflow" && r[6] == "50.00");
    }

    [Fact]
    public void Targets_are_there_before_any_area_from_a_typed_site_or_a_parcel_and_checks_read_them()
    {
        var f = New();
        var id = Preset(f);
        // No site yet: the targets allow nothing and use nothing.
        Assert.Equal(0, Values(f, id).Targets.Single(t => t.Target.Name == "farArea").Allowed!.Value, 9);
        // The parcel's area (30 × 20 = 600), linked: it follows the parcel.
        var terrain = (string)f.Run("civil.addFlatTerrain", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = -10, ["y1"] = -10, ["x2"] = 50, ["y2"] = 40, ["elevation"] = 0 })!["id"]!;
        f.Run("civil.setParcel", new JsonObject { ["terrainId"] = terrain, ["points"] = Rect(0, 0, 30, 20) });
        f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = id, ["site"] = new JsonObject { ["parcel"] = terrain } });
        var v = Values(f, id);
        Assert.Equal(600, v.Site, 6);
        Assert.Equal("parcel", v.SiteSource);
        Assert.Equal(900, v.Targets.Single(t => t.Target.Name == "farArea").Allowed!.Value, 6);
        Assert.Equal(240, v.Targets.Single(t => t.Target.Name == "footprintArea").Allowed!.Value, 6);
        f.Run("civil.setParcel", new JsonObject { ["terrainId"] = terrain, ["points"] = Rect(0, 0, 40, 20) });
        Assert.Equal(800, Values(f, id).Site, 6);
        // The schedule shows the targets with no area at all.
        var grid = AreaSchedule.Table(new Q(f), id);
        Assert.Equal(["1200.00", "0.00", "1200.00", "OK"], new[] { Row(grid, "Max FAR area")[8], Row(grid, "Max FAR area")[6], Row(grid, "Max FAR area")[9], Row(grid, "Max FAR area")[10] });

        // The coefficients are the user's: changed, the targets follow; a check reads a target by its name.
        f.Run("architecture.updateAreaScheme", new JsonObject
        {
            ["id"] = id,
            ["coefficients"] = new JsonArray(new JsonObject { ["name"] = "maxFar", ["label"] = "Max FAR (emsal)", ["value"] = 2 }, new JsonObject { ["name"] = "exemptCap", ["value"] = 0.3 }, new JsonObject { ["name"] = "maxCoverage", ["value"] = 0.4 }),
            ["checks"] = new JsonArray(new JsonObject { ["name"] = "FAR within the permitted", ["formula"] = "{= far <= farArea}" }),
        });
        v = Values(f, id);
        Assert.Equal(1600, v.Targets.Single(t => t.Target.Name == "farArea").Allowed!.Value, 6);
        Assert.True(Assert.Single(v.Checks).Holds);
        Area(f, id, Rect(0, 0, 40, 41)); // 1640 counted
        Assert.False(Assert.Single(Values(f, id).Checks).Holds);
    }

    [Fact]
    public void The_footprint_is_the_ground_storeys_walls_outline_unless_areas_of_a_footprint_type_say_otherwise()
    {
        var f = New();
        var type = f.Type("Core 20", ("Brick", 0.2, true));
        f.Wall(0, 0, 5, 0, type); f.Wall(5, 0, 5, 4, type); f.Wall(5, 4, 0, 4, type); f.Wall(0, 4, 0, 0, type);
        f.Wall(2.5, 0, 2.5, 4, type); // a partition does not change it
        var id = Preset(f);
        var v = Values(f, id);
        Assert.Equal(5.2 * 4.2, v.Footprint, 6);
        Assert.Equal("walls", v.FootprintSource);
        // An area type marked footprint (a cantilever over the ground floor drawn as one): its areas are the footprint.
        f.Run("architecture.setAreaType", new JsonObject { ["id"] = "gross", ["name"] = "Footprint", ["category"] = "excluded", ["footprint"] = true });
        Area(f, "gross", Rect(0, -1, 6, 5), "Footprint");
        v = Values(f, id);
        Assert.Equal(36, v.Footprint, 6);
        Assert.Equal("areas", v.FootprintSource);
    }

    [Fact]
    public void Formulas_that_do_not_read_name_nothing_known_or_go_round_are_refused_and_each_change_is_one_step()
    {
        var f = New();
        var id = Preset(f);
        CommandException Refused(JsonObject change) { change["id"] = id; return Assert.Throws<CommandException>(() => f.Run("architecture.updateAreaScheme", change)); }
        Assert.Contains("nothing", Refused(new JsonObject { ["totals"] = new JsonArray(new JsonObject { ["name"] = "x", ["formula"] = "counted + nothing" }) }).Message);
        Assert.Contains("itself", Refused(new JsonObject { ["totals"] = new JsonArray(new JsonObject { ["name"] = "a", ["formula"] = "b + 1" }, new JsonObject { ["name"] = "b", ["formula"] = "a * 2" }) }).Message);
        Refused(new JsonObject { ["coefficients"] = new JsonArray(new JsonObject { ["name"] = "counted", ["value"] = 1 }) });
        Refused(new JsonObject { ["coefficients"] = new JsonArray(new JsonObject { ["name"] = "max FAR", ["value"] = 1 }) });
        Refused(new JsonObject { ["cap"] = new JsonObject { ["category"] = "nowhere", ["formula"] = "100" } });
        Refused(new JsonObject { ["site"] = new JsonObject { ["area"] = -5 } });

        // A per-type sum by its name (letters and digits, the rest an underscore); one change, one undo step.
        f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = id, ["totals"] = new JsonArray(new JsonObject { ["name"] = "far", ["formula"] = "counted + overflow" }, new JsonObject { ["name"] = "balconies", ["formula"] = "type.Exempt_balcony * 2" }) });
        Area(f, id, Rect(0, 0, 2, 2), "Exempt: balcony");
        Assert.Equal(8, Values(f, id).Totals.Single(t => t.Total.Name == "balconies").Value!.Value, 6);
        f.Session.Undo(); // the area
        // Taking away a total a target reads is refused.
        Assert.Contains("far", Refused(new JsonObject { ["totals"] = new JsonArray() }).Message);
        f.Session.Undo(); // the totals
        Assert.Equal("far", AreaPlans.Find(f.Model, id)!.TotalList.Single().Name);
    }

    [Fact]
    public void A_legend_on_the_area_plan_shows_the_targets_and_ifc_writes_them_on_the_schemes_zone()
    {
        var f = New();
        var id = Preset(f);
        f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = id, ["site"] = new JsonObject { ["area"] = 1000 } });
        var plan = (string)f.Run("architecture.createAreaPlan", new JsonObject { ["schemeId"] = id, ["storeyId"] = f.Storey })!["id"]!;
        var legend = (string)f.Run("architecture.addAreaLegend", new JsonObject { ["viewId"] = plan, ["x"] = 0, ["y"] = 0 })!["id"]!;
        var texts = Assert.Single(Views.Render(new Q(f), Views.Find(f.Model, plan)!).Marks, m => m.Owner == legend).Texts.Select(t => t.Text.Text).ToList();
        Assert.Contains("Site area: 1000.00 m²", texts);
        Assert.Contains("✓ Max FAR area: 0.00 m² of 1500.00 m² (1500.00 m² left)", texts);

        // No area yet, the zone is written all the same, with its targets.
        var path = Path.Combine(_dir, "targets.ifc");
        IfcExport.Write(f.Session, path);
        var file = StepFile.Read(File.ReadAllBytes(path));
        var zone = Assert.Single(file.OfType("IFCZONE"), z => (string?)z[2] == AreaPlans.Find(f.Model, id)!.Name);
        var set = file.OfType("IFCPROPERTYSET").Single(p => (string?)p[2] == "Lapin_AreaScheme" && file.OfType("IFCRELDEFINESBYPROPERTIES").Any(r => ((List<object?>)r[4]!).Contains(new StepRef(zone.Id)) && ((StepRef)r[5]!).Id == p.Id));
        var props = ((List<object?>)set[4]!).Select(x => file.Get(x)!).ToDictionary(p => (string)p[0]!, p => p[2]);
        Assert.Equal(1000, IfcModel.Num(props["SiteArea"]), 6);
        Assert.Equal(1500, IfcModel.Num(props["farArea.Allowed"]), 6);
        Assert.Equal("OK", (string?)((StepTyped)props["farArea.Status"]!).Value);
        Assert.DoesNotContain(file.OfType("IFCPROPERTYSET"), p => ((string?)p[2])!.StartsWith("Pset_Lapin", StringComparison.Ordinal));
    }
}
