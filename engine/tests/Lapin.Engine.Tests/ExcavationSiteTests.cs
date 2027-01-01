using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Phases;
using Lapin.Planning;
using Lapin.Platform;
using Lapin.SiteWorks;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// The excavations on the site (decision 5289): dug out of the terrain while they are shown and filled back where they are not,
/// their top following a sloped ground, their backfill less all that stands in them, written to IFC as their body is now, on the
/// work schedule before their footings and filled back after; and curved walls' foundations met at their corners. The numbers
/// are worked out by hand: the standard strip foundation is a 0,60 × 0,40 m footing under a 1,40 m stem 0,425 m thick, its
/// bottom 1,80 m under its storey's level; dug shored with 0,30 m of working space, a 6 m strip's trench is 6,60 × 1,20 m.
/// </summary>
public class ExcavationSiteTests
{
    static Fixture Site(params ILapinModule[] more)
    {
        var f = new Fixture([new ArchitectureModule(), new StructureModule(), new PhasesModule(), new CivilModule(), new SiteWorksModule(), .. more]);
        f.Run("storey.update", new JsonObject { ["id"] = f.Storey, ["name"] = "Ground floor", ["elevation"] = 0, ["height"] = 3 });
        return f;
    }

    static IReadOnlyDictionary<string, double> Q(Fixture f, string id) =>
        f.Session.Quantities(id).SelectMany(s => s.Quantities).GroupBy(q => q.Name).ToDictionary(g => g.Key, g => g.First().Value);

    static string[] Ids(JsonNode? r, string key = "ids") => ((JsonArray)r![key]!).Select(x => (string)x!).ToArray();

    static string Strip(Fixture f, double x1, double y1, double x2, double y2, string? storey = null) =>
        (string)f.Run("structure.addStripFooting", new JsonObject { ["storeyId"] = storey ?? f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2 })!["id"]!;

    static string Dig(Fixture f, params string[] footings) =>
        Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(footings.Select(x => (JsonNode)x).ToArray()), ["shoring"] = true }))[0];

    static string FlatTerrain(Fixture f, double z) =>
        (string)f.Run("civil.addFlatTerrain", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = -30, ["y1"] = -30, ["x2"] = 30, ["y2"] = 30, ["elevation"] = z })!["id"]!;

    static GeometryPart Part(Fixture f, string id, string key) => f.Session.Geometry(id)!.Parts.Single(p => p.Key == key);

    /// <summary>A view of the project on a phase, everything in it shown.</summary>
    static Entity ViewOn(Fixture f, string phase)
    {
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        f.Run("phases.viewPhase", new JsonObject { ["id"] = plan, ["phase"] = phase, ["filter"] = "show-all" });
        return f.Model.Get(plan)!;
    }

    [Fact]
    public void On_a_terrain_the_dig_is_cut_out_of_the_ground_and_the_earth_it_took_shows_only_where_the_view_does_not_show_the_excavation()
    {
        var f = Site();
        var terrain = FlatTerrain(f, 0);
        var whole = Measure.Volume(Part(f, terrain, "ground").Solid);
        var id = Dig(f, Strip(f, 0, 0, 6, 0));
        var cut = 6.6 * 1.2 * 1.8;
        Assert.Equal(cut, Q(f, id)["CutVolume"], 4);
        // The ground less the trench, and the earth the trench took a part of its own, as much.
        Assert.Equal(whole - cut, Measure.Volume(Part(f, terrain, "ground").Solid), 3);
        var backfill = Part(f, terrain, GroundCut.Key(id));
        Assert.Equal(cut, Measure.Volume(backfill.Solid), 3);
        // A view on the execution phase shows the trench: the earth it took is left out (the hole). A view on the new
        // construction, before it, does not show it: the ground is whole there.
        var execution = f.Model.Get(id)!.Str("phaseCreated")!;
        var filter = new ExcavationBackfill();
        var t = f.Model.Get(terrain)!;
        Assert.True(filter.Hides(f.Session.Reader, ViewOn(f, execution), t, backfill.Key));
        Assert.False(filter.Hides(f.Session.Reader, ViewOn(f, "new-construction"), t, backfill.Key));
        // The ground's own part is never left out.
        Assert.False(filter.Hides(f.Session.Reader, ViewOn(f, execution), t, "ground"));
        // The trench hidden by name in the view: the ground whole again.
        var shown = ViewOn(f, execution);
        Assert.False(filter.Hides(f.Session.Reader, shown.With(attrs: new JsonObject { ["phaseId"] = execution, ["phaseFilterId"] = "show-all", ["hiddenElements"] = new JsonArray(id) }), t, backfill.Key));
        // The trench gone: so is its hole.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(id) });
        Assert.DoesNotContain(f.Session.Geometry(terrain)!.Parts, p => p.Key == GroundCut.Key(id));
        Assert.Equal(whole, Measure.Volume(Part(f, terrain, "ground").Solid), 3);
    }

    [Fact]
    public void On_a_sloped_site_the_top_follows_the_ground_facet_by_facet_and_the_cut_is_exact()
    {
        var f = Site();
        // A plane rising 1 in 10 eastward: z = 0,1 x.
        var ground = new JsonArray(new JsonArray(-20, -20, -2), new JsonArray(20, -20, 2), new JsonArray(20, 20, 2), new JsonArray(-20, 20, -2), new JsonArray(0, 0, 0));
        f.Run("civil.addTerrain", new JsonObject { ["storeyId"] = f.Storey, ["points"] = ground, ["datum"] = 0, ["depth"] = 2 });
        var id = Dig(f, Strip(f, 0, 0, 6, 0));
        // Shored, from −1,80 up to the ground: 1,20 × ∫ from −0,30 to 6,30 of (0,1 x + 1,80) dx = 1,20 × (0,05 × (6,3² − 0,3²) + 1,80 × 6,60).
        var exact = 1.2 * (0.05 * (6.3 * 6.3 - 0.3 * 0.3) + 1.8 * 6.6);
        Assert.Equal(exact, Q(f, id)["CutVolume"], 4);
        // Every corner of its top lies on the ground.
        var body = f.Session.Geometry(id)!.Parts[0].Solid;
        var tops = body.Faces.Where(x => x.Normal.Z > 1e-3).SelectMany(x => x.Outer).Select(k => body.Vertices[k]).ToList();
        Assert.NotEmpty(tops);
        Assert.All(tops, p => Assert.Equal(0.1 * p.X, p.Z, 6));
        var dig = Excavations.DigOf(f.Session.Geometry(id))!;
        Assert.Equal(-0.03, dig.TopMin, 6);
        Assert.Equal(0.63, dig.TopMax, 6);
        // Battered 0,5, the sides go on up until they meet the ground: still every corner of the top on it.
        f.Run("sitework.updateExcavation", new JsonObject { ["id"] = id, ["shoring"] = false, ["slope"] = 0.5 });
        body = f.Session.Geometry(id)!.Parts[0].Solid;
        Assert.All(body.Faces.Where(x => x.Normal.Z > 1e-3).SelectMany(x => x.Outer).Select(k => body.Vertices[k]), p => Assert.Equal(0.1 * p.X, p.Z, 6));
        // Its plan outline: one dashed loop round the top.
        Assert.Single(f.Session.Geometry(id)!.Plan!, p => p.Kind == "dashed");
    }

    [Fact]
    public void The_backfill_is_less_all_that_stands_in_the_dig_a_basement_floor_too()
    {
        var f = Site();
        var groundFloor = f.Storey;
        var basement = (string)f.Run("storey.create", new JsonObject { ["name"] = "Basement", ["elevation"] = -1.0, ["height"] = 1 })!["id"]!;
        var strip = Strip(f, 0, 0, 6, 0, groundFloor);
        // A floor beside the stem (clear of it), reaching over the trench's side from y = 0,25 to 1.
        var slab = (string)f.Run("architecture.addSlab", new JsonObject
        {
            ["storeyId"] = basement, ["points"] = new JsonArray(new JsonArray(-1, 0.25), new JsonArray(7, 0.25), new JsonArray(7, 1), new JsonArray(-1, 1)),
        })!["id"]!;
        var id = Dig(f, strip);
        var (lo, hi) = f.Bounds(slab);
        // Its part in the trench: 6,60 × 0,35 across its depth within the dig (−1,80 to ±0,00), less where the floor stops round
        // the footing it reaches over (y 0,25 to 0,30 along the 6 m).
        var inDig = (6.6 * 0.35 - 6 * 0.05) * (Math.Min(0, hi.Z) - Math.Max(-1.8, lo.Z));
        Assert.True(inDig > 0);
        var footing = 6 * 0.6 * 0.4 + 6 * 0.425 * 1.4;
        var q = Q(f, id);
        Assert.Equal(footing + inDig, q["OccupiedVolume"], 4);
        Assert.Equal(6.6 * 1.2 * 1.8 - footing - inDig, q["BackfillVolume"], 4);
        Assert.Contains(slab, Excavations.DigOf(f.Session.Geometry(id))!.Occupiers);
        // The floor moved away: it takes nothing of the dig any more.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(slab), ["op"] = "move", ["by"] = new JsonArray(0, 20) });
        Assert.Equal(footing, Q(f, id)["OccupiedVolume"], 4);
    }

    [Fact]
    public void Its_IFC_type_is_what_its_body_is_now_a_pit_become_trenches_when_its_footings_move_apart()
    {
        var f = Site();
        var a = Strip(f, 0, 0, 6, 0);
        var b = Strip(f, 0, 1.5, 6, 1.5);
        var id = Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["footingIds"] = new JsonArray(a, b), ["slope"] = 0.5 }))[0];
        Assert.Equal("EXCAVATION", f.Model.Get(id)!.PredefinedType);
        string Written()
        {
            using var ms = new MemoryStream();
            IfcExport.Write(f.Session, ms, "x.ifc", new IfcExportOptions { Schema = "IFC4X3_ADD2" });
            return Encoding.UTF8.GetString(ms.ToArray()).Split('\n').Single(l => l.Contains("IFCEARTHWORKSCUT("));
        }
        Assert.Contains(".EXCAVATION.", Written());
        // The second strip moved 10 m off: the ground between is wide, the body two trenches; the file says so, not the type it was dug as.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(b), ["op"] = "move", ["by"] = new JsonArray(0, 10) });
        Assert.Equal("trench", Excavations.DigOf(f.Session.Geometry(id))!.Kind);
        Assert.Contains(".TRENCH.", Written());
    }

    [Fact]
    public void On_the_schedule_the_trench_is_dug_before_its_footings_are_cast_and_filled_back_after_and_the_4D_shows_the_hole_only_then()
    {
        var f = Site(new PlanningModule());
        f.Run("planning.createSchedule", new JsonObject { ["start"] = "2027-03-01" });
        var terrain = FlatTerrain(f, 0);
        var strip = Strip(f, 0, 0, 6, 0);
        var id = Dig(f, strip);
        f.Run("planning.generate", new JsonObject());
        var schedule = (JsonObject)f.Session.Query("planning.schedule", new JsonObject())!;
        var footingTask = schedule["tasks"]!.AsArray().OfType<JsonObject>().Single(t => t["elements"]?.AsArray().Any(x => (string?)x == strip) == true);
        // The excavation is no task's: it lives by its footings'.
        Assert.DoesNotContain(schedule["tasks"]!.AsArray().OfType<JsonObject>(), t => t["elements"]?.AsArray().Any(x => (string?)x == id) == true);
        var life = schedule["temporaries"]!.AsArray().OfType<JsonObject>().Single(t => (string)t["id"]! == id);
        Assert.Equal("excavation", (string)life["kind"]!);
        var cal = Plan.Read(f.Model).Calendar;
        var start = DateOnly.Parse((string)footingTask["start"]!);
        var finish = DateOnly.Parse((string)footingTask["finish"]!);
        // Dug 2 working days before the casting starts, filled back the working day after it finishes (the samples).
        var dug = cal.Offset(start, -ExcavationLives.DigDays);
        var filled = cal.Offset(finish.AddDays(1), ExcavationLives.BackfillDays).AddDays(-1);
        Assert.Equal(WorkCalendar.Date(dug), (string)life["from"]!);
        Assert.Equal(WorkCalendar.Date(filled), (string)life["to"]!);

        // A view at a date: before the dig and after the backfill the ground is whole, while it is open the hole shows.
        var view = f.Model.Get((string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!)!;
        Entity At(DateOnly d) => view.With(attrs: new JsonObject { ["stateDate"] = WorkCalendar.Date(d) });
        var filter = new ExcavationBackfill();
        var t = f.Model.Get(terrain)!;
        var key = GroundCut.Key(id);
        Assert.False(filter.Hides(f.Session.Reader, At(dug.AddDays(-1)), t, key));
        Assert.True(filter.Hides(f.Session.Reader, At(dug), t, key));
        Assert.True(filter.Hides(f.Session.Reader, At(finish), t, key));
        Assert.False(filter.Hides(f.Session.Reader, At(filled.AddDays(1)), t, key));

        // Its own days, set on it.
        f.Run("sitework.updateExcavation", new JsonObject { ["id"] = id, ["digDays"] = 4, ["backfillDays"] = 3 });
        life = ((JsonObject)f.Session.Query("planning.schedule", new JsonObject())!)["temporaries"]!.AsArray().OfType<JsonObject>().Single(x => (string)x["id"]! == id);
        Assert.Equal(WorkCalendar.Date(cal.Offset(start, -4)), (string)life["from"]!);
        Assert.Equal(WorkCalendar.Date(cal.Offset(finish.AddDays(1), 3).AddDays(-1)), (string)life["to"]!);
    }

    [Fact]
    public void A_curved_walls_foundation_meets_the_straight_ones_at_the_corners_on_its_own_circle()
    {
        var f = Site();
        var type = f.Type("Brick 300", ("Brick", 0.30, true));
        // A house 10 × 6 m drawn anticlockwise, its north wall an arc bulging out 2 m drawn 0,10 m short of the side walls' axes at
        // each end, 5 cm over their ends: the cores' lines do not meet there until the foundations are met.
        var (south, eastWall, westWall) = (f.Wall(0, 0, 10, 0, type), f.Wall(10, 0, 10, 6, type), f.Wall(0, 6, 0, 0, type));
        var arcWall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 9.9, ["y1"] = 6.05, ["x2"] = 0.1, ["y2"] = 6.05, ["arc"] = -2, ["typeId"] = type, ["join"] = false })!["id"]!;
        var walls = new[] { south, eastWall, arcWall, westWall };
        Assert.Equal(9.9, Joins.Start(f.Model.Get(arcWall)!).X, 9);
        var ids = Ids(f.Run("structure.footingsUnderWalls", new JsonObject()));
        Assert.Equal(4, ids.Length);
        var m = f.Model;
        Entity Under(int k) => m.OfClass(IfcClass.Footing).Single(x => x.Str(FootingsUnderWalls.Key) == walls[k]);
        var (east, arc, west) = (Under(1), Under(2), Under(3));
        // The arc's foundation starts where the east one ends and ends where the west one starts: the corners met.
        Assert.True((Joins.End(east) - Joins.Start(arc)).Length < 1e-6, $"east corner {(Joins.End(east) - Joins.Start(arc)).Length}");
        Assert.True((Joins.End(arc) - Joins.Start(west)).Length < 1e-6, $"west corner {(Joins.End(arc) - Joins.Start(west)).Length}");
        // The corners on the side walls' lines (x = 10 and x = 0), the arc's ends moved round its circle to them.
        Assert.Equal(10, Joins.Start(arc).X, 6);
        Assert.Equal(0, Joins.End(arc).X, 6);
        var (wc, fc) = (PathCurve.Of(m.Get(arcWall)!), PathCurve.Of(arc));
        Assert.True((wc.Centre - fc.Centre).Length < 1e-6, $"centre off by {(wc.Centre - fc.Centre).Length}");
        Assert.Equal(wc.Radius, fc.Radius, 6);
        Assert.Equal(wc.Radius, (Joins.Start(arc) - wc.Centre).Length, 6);
        Assert.True(fc.Rise < 0 && Math.Abs(fc.Rise - wc.Rise) > 1e-3);
        // The side walls' foundations stretched to the crossings too.
        Assert.Equal(Joins.Start(arc).Y, Joins.End(east).Y, 9);
        // Joined at the corners as walls are, and dug for as one trench round the house.
        Assert.True(Joins.Of(m, arc.Id).Count() >= 2);
        var dig = Ids(f.Run("sitework.excavationFromFoundations", new JsonObject { ["shoring"] = true }));
        Assert.Single(dig);
        Assert.True(Q(f, dig[0])["CutVolume"] > 0);
    }
}
