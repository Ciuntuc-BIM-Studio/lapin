using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// Area plans (docs/plan-area-plans.md, forum topic 385, decision 1192): area schemes independent of each other and of the
/// rooms; areas drawn or found from the walls to their outside face, centreline or inside face, following them; areas of two
/// schemes overlapping; an area plan per scheme and storey filled by type, tagged, with a legend; the area schedule's totals
/// per storey, type and category and the scheme's checks; IFC: IfcSpace GFA or USERDEFINED, an IfcZone per scheme.
/// </summary>
public sealed class AreaPlanTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-areas").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    static Fixture New() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());

    /// <summary>A 5 × 4 m box of 20 cm walls on their axes, a partition across it at x = 2.5.</summary>
    static (Fixture F, string[] Walls) Box(bool partition = true)
    {
        var f = New();
        var type = f.Type("Core 20", ("Brick", 0.2, true));
        string[] walls = [f.Wall(0, 0, 5, 0, type), f.Wall(5, 0, 5, 4, type), f.Wall(5, 4, 0, 4, type), f.Wall(0, 4, 0, 0, type)];
        if (partition) f.Wall(2.5, 0, 2.5, 4, type);
        return (f, walls);
    }

    static string Area(Fixture f, string scheme, JsonObject more)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["scheme"] = scheme };
        foreach (var (k, v) in more) a[k] = v?.DeepClone();
        return (string)f.Run("architecture.addArea", a)!["id"]!;
    }

    static double Measured(Fixture f, string id) => AreaPlans.Live(f.Model.Get(id)!, f.Model, f.Session.Catalog)!.GrossArea;

    static JsonArray Rect(double x0, double y0, double x1, double y1) => new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    static Views.Rendered Render(Fixture f, string view) => Views.Render(new Q(f), Views.Find(f.Model, view)!);

    [Theory]
    [InlineData("outside", 5.2 * 4.2)]
    [InlineData("centre", 5.0 * 4.0)]
    [InlineData("inside", 4.8 * 3.8)]
    public void An_area_from_walls_follows_the_face_chosen_whatever_the_partitions(string face, double expected)
    {
        var (f, _) = Box();
        var id = Area(f, "gross", new JsonObject { ["x"] = 1, ["y"] = 1, ["face"] = face });
        // The partition at x = 2.5 does not split it: only the outer walls bound an area.
        Assert.Equal(expected, Measured(f, id), 6);
        var area = f.Model.Get(id)!;
        Assert.Equal("gross", area.Str("scheme"));
        Assert.Equal("Gross", area.Str("areaType"));
        Assert.Equal(face, area.Str("face"));
        Assert.Equal(expected, f.Session.Quantities(id).Single().Quantities.Single(q => q.Name == "GrossFloorArea").Value, 6);
    }

    [Fact]
    public void An_area_from_walls_stays_on_them_when_they_move_and_keeps_its_outline_when_they_open()
    {
        var (f, walls) = Box(partition: false);
        var outside = Area(f, "gross", new JsonObject { ["x"] = 1, ["y"] = 1, ["face"] = "outside" });
        var centre = Area(f, "far", new JsonObject { ["x"] = 1, ["y"] = 1, ["face"] = "centre" });
        f.Run("architecture.updateWall", new JsonObject { ["id"] = walls[1], ["x1"] = 6, ["x2"] = 6 });
        Assert.Equal(6.2 * 4.2, Measured(f, outside), 6);
        Assert.Equal(6.0 * 4.0, Measured(f, centre), 6);
        // The other face, one step.
        f.Run("architecture.updateArea", new JsonObject { ["id"] = centre, ["face"] = "inside" });
        Assert.Equal(5.8 * 3.8, Measured(f, centre), 6);
        // A wall taken away: it keeps the outline it stored, and says so.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(walls[3]) });
        var lost = AreaPlans.Live(f.Model.Get(outside)!, f.Model, f.Session.Catalog)!;
        Assert.True(lost.Lost);
        Assert.Contains(f.Session.Geometry(outside)!.Diagnostics!, d => d.Contains("keeps the outline"));
    }

    [Fact]
    public void A_point_no_walls_close_round_is_refused_and_a_drawn_area_keeps_its_outline()
    {
        var f = New();
        f.Wall(0, 0, 5, 0); f.Wall(5, 0, 5, 4); f.Wall(5, 4, 0, 4); // open on the left
        Assert.Throws<CommandException>(() => Area(f, "gross", new JsonObject { ["x"] = 2, ["y"] = 2, ["face"] = "inside" }));
        Assert.Empty(f.Model.OfClass(AreaPlans.Class));
        var drawn = Area(f, "gross", new JsonObject { ["points"] = Rect(0, 0, 3, 2), ["areaType"] = "Open", ["name"] = "Terrace" });
        Assert.Equal(6, Measured(f, drawn), 9);
        Assert.Equal("Terrace", f.Model.Get(drawn)!.Name);
        // A move carries its outline.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(drawn), ["op"] = "move", ["by"] = new JsonArray(10, 0) });
        Assert.Equal(10, AreaPlans.Stored(f.Model.Get(drawn)!)!.Min(p => p.X), 9);
    }

    [Fact]
    public void Areas_of_two_schemes_overlap_and_each_area_plan_shows_its_own_without_the_rooms()
    {
        var (f, _) = Box();
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1, ["y"] = 1, ["name"] = "Kitchen" })!["id"]!;
        var gross = Area(f, "gross", new JsonObject { ["x"] = 1, ["y"] = 1, ["face"] = "outside" });
        var far = Area(f, "far", new JsonObject { ["points"] = Rect(0, 0, 2.5, 4) });
        var stair = Area(f, "far", new JsonObject { ["points"] = Rect(2.5, 0, 5, 4), ["areaType"] = "Exempt: stair" });
        var grossPlan = (string)f.Run("architecture.createAreaPlan", new JsonObject { ["schemeId"] = "gross", ["storeyId"] = f.Storey })!["id"]!;
        var farPlan = (string)f.Run("architecture.createAreaPlan", new JsonObject { ["schemeId"] = "far", ["storeyId"] = f.Storey })!["id"]!;
        Assert.EndsWith("– FAR area", f.Model.Get(farPlan)!.Name);

        var g = Render(f, grossPlan);
        Assert.Contains(g.Marks, m => m.Owner == gross && m.Under && m.Fills.Any(x => x.Color == "#f7e1a0"));
        Assert.DoesNotContain(g.Marks, m => m.Owner == far || m.Owner == stair);
        Assert.Contains(g.Marks, m => m.Owner == gross && m.Lines.Any(l => l.Layer == AreaPlans.Boundary));
        // The rooms are left out of an area plan (its stamp, its fill).
        Assert.DoesNotContain(g.Marks, m => m.Owner == room);

        var r = Render(f, farPlan);
        Assert.Contains(r.Marks, m => m.Owner == far && m.Fills.Any(x => x.Color == "#f4c7a1"));
        Assert.Contains(r.Marks, m => m.Owner == stair && m.Fills.Any(x => x.Color == "#c7ceea"));
        Assert.Contains(r.Marks, m => m.Owner == stair && m.Texts.Any(t => t.Text.Text == "Exempt: stair"));
        Assert.Contains(r.Marks, m => m.Owner == stair && m.Texts.Any(t => t.Text.Text == "10.00 m²"));

        // An ordinary plan draws no area, and its rooms as before.
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var p = Render(f, plan);
        Assert.DoesNotContain(p.Marks, m => m.Owner == gross || m.Owner == far);
        Assert.Contains(p.Marks, m => m.Owner == room);
    }

    [Fact]
    public void A_legend_and_the_schedule_total_the_scheme_by_type_and_category_and_work_out_its_checks()
    {
        var (f, _) = Box();
        Area(f, "far", new JsonObject { ["points"] = Rect(0, 0, 4, 5) }); // 20 m² counted
        Area(f, "far", new JsonObject { ["points"] = Rect(4, 0, 6, 3.5), ["areaType"] = "Exempt: stair" }); // 7 m² exempt: 35 %
        Area(f, "far", new JsonObject { ["points"] = Rect(6, 0, 7, 1), ["areaType"] = "Void" }); // 1 m² excluded
        var plan = (string)f.Run("architecture.createAreaPlan", new JsonObject { ["schemeId"] = "far", ["storeyId"] = f.Storey })!["id"]!;
        var legend = (string)f.Run("architecture.addAreaLegend", new JsonObject { ["viewId"] = plan, ["x"] = 10, ["y"] = 4 })!["id"]!;
        var texts = Assert.Single(Render(f, plan).Marks, m => m.Owner == legend).Texts.Select(t => t.Text.Text).ToList();
        Assert.Equal("FAR area", texts[0]);
        Assert.Contains("Counted   20.00 m²", texts);
        Assert.Contains("Exempt: stair   7.00 m²", texts);
        Assert.Contains("Counted: 20.00 m²", texts);
        Assert.Contains("Exempt: 7.00 m² (35.0 % of counted)", texts);
        Assert.Contains("✗ Exempt areas up to 30 % of the counted area", texts);

        var grid = AreaSchedule.Table(new Q(f), "far");
        Assert.Equal("Area schedule – FAR area", grid.Title);
        Assert.Equal(3, grid.Keys!.Count(k => k != null));
        Assert.Contains(grid.Rows, r => r[4] == "Storey total" && r[6] == "28.00");
        Assert.Contains(grid.Rows, r => r[4] == "Total Exempt: stair" && r[6] == "7.00");
        Assert.Contains(grid.Rows, r => r[4] == "Exempt" && r[6] == "7.00");
        Assert.Contains(grid.Rows, r => r[4] == "Excluded" && r[6] == "1.00");
        Assert.Contains(grid.Rows, r => r[4] == "Exempt / counted" && r[6] == "35.0 %");
        Assert.Contains(grid.Rows, r => r[4] == "Exempt areas up to 30 % of the counted area" && r[6] == "NOT MET");

        // The cap raised to 40 %: met. A check that does not read is refused.
        f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = "far", ["checks"] = new JsonArray(new JsonObject { ["name"] = "Cap 40 %", ["formula"] = "exempt <= 0.4 * counted" }) });
        Assert.Contains(AreaSchedule.Table(new Q(f), "far").Rows, r => r[4] == "Cap 40 %" && r[6] == "OK");
        Assert.Throws<CommandException>(() => f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = "far", ["checks"] = new JsonArray(new JsonObject { ["formula"] = "exempt <= (" }) }));

        // A schedule entity of the areas, for one scheme.
        var s = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "areas", ["areaScheme"] = "far" })!["id"]!;
        Assert.Equal("far", f.Model.Get(s)!.Str(AreaPlans.ViewKey));
    }

    [Fact]
    public void A_type_renamed_takes_its_areas_with_it_in_one_step_and_a_scheme_deleted_takes_its_areas()
    {
        var (f, _) = Box();
        var id = Area(f, "far", new JsonObject { ["points"] = Rect(0, 0, 2, 2), ["areaType"] = "Exempt: stair" });
        var plan = (string)f.Run("architecture.createAreaPlan", new JsonObject { ["schemeId"] = "far", ["storeyId"] = f.Storey })!["id"]!;
        f.Run("architecture.setAreaType", new JsonObject { ["id"] = "far", ["name"] = "Exempt: stair", ["rename"] = "Exempt: staircase", ["color"] = "#123456" });
        var area = f.Model.Get(id)!;
        Assert.Equal("Exempt: staircase", area.Str("areaType"));
        Assert.Equal("Exempt: staircase", area.Name);
        Assert.Equal("#123456", AreaPlans.Find(f.Model, "far")!.Type("Exempt: staircase")!.Color);
        f.Session.Undo();
        Assert.Equal("Exempt: stair", f.Model.Get(id)!.Str("areaType"));
        Assert.NotNull(AreaPlans.Find(f.Model, "far")!.Type("Exempt: stair"));

        // A new scheme of one's own; then FAR deleted with its areas, its plan an ordinary plan again.
        var rentable = (string)f.Run("architecture.createAreaScheme", new JsonObject { ["name"] = "Rentable" })!["id"]!;
        Assert.Equal(3, AreaPlans.Of(f.Model).Count);
        Assert.Equal("Area", AreaPlans.Find(f.Model, rentable)!.Types.Single().Name);
        f.Run("architecture.deleteAreaScheme", new JsonObject { ["id"] = "far" });
        Assert.Null(f.Model.Get(id));
        Assert.Null(f.Model.Get(plan)!.Str(AreaPlans.ViewKey));
    }

    [Fact]
    public void Areas_export_as_ifcspace_gfa_or_userdefined_grouped_in_a_zone_per_scheme_with_their_globalids()
    {
        var (f, _) = Box();
        var gross = Area(f, "gross", new JsonObject { ["x"] = 1, ["y"] = 1, ["face"] = "outside", ["number"] = "G1" });
        var stair = Area(f, "far", new JsonObject { ["points"] = Rect(2.5, 0, 5, 4), ["areaType"] = "Exempt: stair" });
        var path = Path.Combine(_dir, "areas.ifc");
        IfcExport.Write(f.Session, path);
        var file = StepFile.Read(File.ReadAllBytes(path));
        var spaces = file.OfType("IFCSPACE").ToList();
        var g = Assert.Single(spaces, s => (string?)s[0] == gross);
        Assert.Equal("G1", (string?)g[2]);
        Assert.Equal("Gross", (string?)g[4]);
        Assert.Equal("GFA", ((StepEnum)g[9]!).Value);
        var st = Assert.Single(spaces, s => (string?)s[0] == stair);
        Assert.Equal("USERDEFINED", ((StepEnum)st[9]!).Value);
        Assert.Equal("Exempt: stair", (string?)st[4]);
        // A zone per scheme, its areas assigned to it.
        var zones = file.OfType("IFCZONE").ToList();
        Assert.Equal(["FAR area", "Gross floor area"], zones.Select(z => (string?)z[2]).Order());
        var farZone = zones.Single(z => (string?)z[2] == "FAR area");
        Assert.Contains(file.OfType("IFCRELASSIGNSTOGROUP"), r => ((StepRef)r[6]!).Id == farZone.Id && ((List<object?>)r[4]!).Contains(new StepRef(st.Id)));
        // Lapin's own set (no Pset_ prefix) and the base quantities.
        Assert.Contains(file.OfType("IFCPROPERTYSET"), p => (string?)p[2] == "Lapin_Area");
        var qto = file.OfType("IFCELEMENTQUANTITY").Single(q => (string?)q[2] == "Qto_SpaceBaseQuantities" && file.OfType("IFCRELDEFINESBYPROPERTIES").Any(r => ((List<object?>)r[4]!).Contains(new StepRef(g.Id)) && ((StepRef)r[5]!).Id == q.Id));
        var area = ((List<object?>)qto[5]!).Select(x => file.Get(x)!).Single(x => (string?)x[0] == "GrossFloorArea");
        Assert.Equal(5.2 * 4.2, IfcModel.Num(area[3]), 6);
        // The zone's GlobalId the same in the next export.
        var again = Path.Combine(_dir, "again.ifc");
        IfcExport.Write(f.Session, again);
        Assert.Equal(zones.Select(z => (string?)z[0]).Order(), StepFile.Read(File.ReadAllBytes(again)).OfType("IFCZONE").Select(z => (string?)z[0]).Order());
    }
}
