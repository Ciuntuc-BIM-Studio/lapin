using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// What GitHub #82 still asked after site grading T1–T7: contours made from drawn lines at exact elevations (Convert to → Contour,
/// decision 1342), a graded area at a numeric grade falling from one of its sides or a point (decision 1343), and a road graded
/// into its terrain on its own, its top laid in the ground and slopes from its edges to it (decision 1344).
/// </summary>
public sealed class TerrainFollowUpTests
{
    static Fixture F() => new(new ArchitectureModule(), new CivilModule(), new DraftingModule());
    static JsonArray P(params double[] v) => new([.. v.Select(x => (JsonNode)x)]);
    static JsonArray Pts(params double[][] pts) => new([.. pts.Select(p => (JsonNode)P(p))]);

    /// <summary>A 60 × 40 m terrain surveyed every 2 m, heights z(x, y), datum 0.</summary>
    static string Field(Fixture f, Func<double, double, double>? z = null)
    {
        z ??= (_, _) => 0;
        var pts = new JsonArray();
        for (var i = 0; i <= 30; i++) for (var j = 0; j <= 20; j++) pts.Add(P(i * 2.0, j * 2.0 - 20, z(i * 2.0, j * 2.0 - 20)));
        return (string)f.Run("civil.addTerrain", new JsonObject { ["storeyId"] = f.Storey, ["points"] = pts, ["datum"] = 0, ["interval"] = 0.5, ["depth"] = 2 })!["id"]!;
    }

    static double Ground(Fixture f, string t, double x, double y) => Terrains.Of(f.Model.Get(t)!).ElevationAt(x, y)!.Value;

    // ---- Contours from drawn lines ----

    [Fact]
    public void A_drawn_polyline_and_circle_become_contours_at_the_elevation_given_and_the_ground_passes_through_them()
    {
        var f = F();
        var t = Field(f);
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 100 })!["id"]!;
        var ids = f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan, ["layer"] = "0",
            ["shapes"] = new JsonArray(
                new JsonObject { ["type"] = "polyline", ["pts"] = Pts([10, -10], [20, -4], [30, -10]) },
                new JsonObject { ["type"] = "circle", ["c"] = P(45, 5), ["r"] = 4 }),
        })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        f.Run("drafting.convert", new JsonObject { ["viewId"] = plan, ["ids"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]), ["converter"] = "contour", ["options"] = new JsonObject { ["elevation"] = 1.5 } });
        var lines = f.Model.OfClass(FeatureLines.Class).ToList();
        Assert.Equal(2, lines.Count);
        Assert.All(lines, l => Assert.Equal(1.5, l.Num("elevation"), 9));
        // The ground on the lines is the contour's height exactly; a round contour stays round (its arcs, not chords).
        Assert.Equal(1.5, Ground(f, t, 15, -7), 6);
        Assert.Equal(1.5, Ground(f, t, 20, -4), 6);
        Assert.Equal(1.5, Ground(f, t, 45 + 4 * Math.Cos(0.7), 5 + 4 * Math.Sin(0.7)), 2);
        Assert.Contains(lines, l => l.Attrs["arcs"] is JsonArray { Count: 4 });
    }

    [Fact]
    public void A_DXF_contour_keeps_its_own_height_and_a_3D_polyline_becomes_a_feature_line_through_its_heights()
    {
        var f = F();
        var t = Field(f);
        var plan = f.Model.Get((string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 100 })!["id"]!)!;
        var flat = new LineworkShape("a", "polyline", new JsonObject(), [new(10, 0), new(30, 0)], false, "0", Heights: [2.25, 2.25]);
        var steps = Lapin.Civil.LineworkConverters.Contours.Steps(f.Session.Reader, plan, flat, new JsonObject());
        Assert.Equal(2.25, (double)steps.Single().Args["elevation"]!, 9);
        var rising = new LineworkShape("b", "polyline", new JsonObject(), [new(10, 10), new(20, 10), new(30, 10)], false, "0", Heights: [0.5, 1.0, 2.0]);
        var rs = Lapin.Civil.LineworkConverters.Contours.Steps(f.Session.Reader, plan, rising, new JsonObject()).Single();
        Assert.Null(rs.Args["elevation"]);
        f.Run(steps.Single().Command, steps.Single().Args);
        f.Run(rs.Command, rs.Args);
        Assert.Equal(2.25, Ground(f, t, 20, 0), 6);
        Assert.Equal(1.0, Ground(f, t, 20, 10), 6);
        Assert.Equal(1.5, Ground(f, t, 25, 10), 6);
        // No height at all, or no terrain under it: refused, saying why.
        var bare = new LineworkShape("c", "line", new JsonObject(), [new(1, 1), new(5, 5)], false, "0");
        Assert.Contains("height", Assert.Throws<CommandException>(() => Lapin.Civil.LineworkConverters.Contours.Steps(f.Session.Reader, plan, bare, new JsonObject())).Message);
        var off = new LineworkShape("d", "line", new JsonObject(), [new(500, 500), new(510, 500)], false, "0");
        Assert.Contains("terrain", Assert.Throws<CommandException>(() => Lapin.Civil.LineworkConverters.Contours.Steps(f.Session.Reader, plan, off, new JsonObject { ["elevation"] = 1 })).Message);
    }

    // ---- A graded area at a grade ----

    static string Area(Fixture f, JsonObject plane) => (string)f.Run("civil.addGrading", new JsonObject
    {
        ["kind"] = "patch", ["edges"] = new JsonArray(new JsonObject { ["points"] = Pts([10, -5], [20, -5], [20, 5], [10, 5]), ["closed"] = true }), ["plane"] = plane,
    })!["id"]!;

    [Fact]
    public void A_graded_area_falls_from_its_first_side_at_its_grade_and_its_grade_and_height_change_in_one_step()
    {
        var f = F();
        var t = Field(f);
        var id = Area(f, new JsonObject { ["grade"] = "2 %", ["edge"] = 0, ["z"] = 1.0 });
        Assert.StartsWith("Graded area", f.Model.Get(id)!.Name);
        // Held at 1.00 along its south side, falling 2 % northwards: 0.90 halfway, 0.80 at its north side, a plane in between.
        Assert.Equal(1.0, Ground(f, t, 15, -5), 6);
        Assert.Equal(0.9, Ground(f, t, 13, 0), 6);
        Assert.Equal(0.8, Ground(f, t, 18, 5), 6);
        Assert.Equal(0.84, Ground(f, t, 11, 3), 6);
        // Outside it the ground is as it was.
        Assert.Equal(0, Ground(f, t, 40, 0), 9);
        f.Run("civil.updateGrading", new JsonObject { ["id"] = id, ["plane"] = new JsonObject { ["grade"] = "1:20", ["edge"] = 1, ["z"] = 2.0 } });
        // From its east side (x = 20) westwards at 5 %.
        Assert.Equal(2.0, Ground(f, t, 20, 0), 6);
        Assert.Equal(1.5, Ground(f, t, 10, 0), 6);
        f.Session.Undo();
        Assert.Equal(0.9, Ground(f, t, 13, 0), 6);
        // Its corners' heights are its grade's: typed ones are refused.
        Assert.Contains("grade", Assert.Throws<CommandException>(() => f.Run("civil.setGradingPoints", new JsonObject { ["id"] = id, ["edge"] = 0, ["z"] = 3 })).Message);
        // Moved and raised, it keeps falling from the same side.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = P(10, 0), ["up"] = 0.5 });
        Assert.Equal(1.4, Ground(f, t, 23, 0), 6);
    }

    [Fact]
    public void A_graded_area_on_the_ground_falls_from_a_point_in_a_direction_and_counts_its_cut_and_fill()
    {
        var f = F();
        var t = Field(f, (x, _) => 0.05 * x);
        // From its middle at the ground's height there (0.75), falling 1 % towards +y.
        var id = Area(f, new JsonObject { ["grade"] = 0.01, ["at"] = P(15, 0), ["direction"] = 90 });
        Assert.Equal(0.75, Ground(f, t, 15, 0), 6);
        Assert.Equal(0.70, Ground(f, t, 12, 5), 6);
        Assert.Equal(0.80, Ground(f, t, 19, -5), 6);
        var cut = f.Session.Quantities(id).First(s => s.Name == "Lapin_EarthworkQuantities").Quantities;
        // The ground rises 0.05 per metre across it; the plane is level along x: as much cut as fill, about 100 m² × 0.0625 m each.
        Assert.InRange(cut.First(q => q.Name == "CutVolume").Value, 5.5, 7.5);
        Assert.InRange(cut.First(q => q.Name == "FillVolume").Value, 5.5, 7.5);
        Assert.Throws<CommandException>(() => f.Run("civil.addGrading", new JsonObject
        {
            ["kind"] = "patch", ["plane"] = new JsonObject { ["grade"] = 0.02 },
            ["edges"] = new JsonArray(new JsonObject { ["points"] = Pts([0, 0], [5, 0]) }),
        }));
    }

    // ---- A road graded on its own ----

    static string Road(Fixture f) => (string)f.Run("civil.addPath", new JsonObject
    {
        ["storeyId"] = f.Storey, ["points"] = Pts([10, 0], [50, 0]), ["template"] = "road", ["laneWidth"] = 3,
        ["left"] = new JsonObject { ["kerb"] = true, ["sidewalk"] = true },
    })!["id"]!;

    [Fact]
    public void A_road_graded_on_its_own_lays_its_top_in_the_ground_and_slopes_from_its_edges_at_their_grades()
    {
        var f = F();
        var t = Field(f, (x, _) => 0.02 * x);
        var road = Road(f);
        f.Run("civil.setCorridor", new JsonObject { ["id"] = road, ["profile"] = new JsonObject { ["mode"] = "design", ["pvis"] = new JsonArray(P(0, 2.0, 0), P(40, 2.0, 0)) } });
        var r = f.Run("civil.gradeRoad", new JsonObject { ["id"] = road, ["cutSlope"] = 2, ["fillSlope"] = 3 })!;
        var ids = r["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal(3, ids.Count);
        // The ground on the road's axis is its red line, its crown; at the carriageway's edge the crossfall's 2.5 % lower.
        Assert.Equal(2.0, Ground(f, t, 30, 0), 6);
        Assert.Equal(2.0 - 0.025 * 3, Ground(f, t, 30, -3), 6);
        Assert.Equal(2.0 - 0.025 * 3, Ground(f, t, 30, 2.999), 3);
        // The ground (0.02 x, at most 1.0 under the road) is under it all along: fill, 1:3 down from its right edge.
        var right = Corridors.TopLines(f.Model, f.Model.Get(road)!)![0];
        var edge = right.MinBy(p => Math.Abs(p.X - 30));
        Assert.Equal(edge.Z - 1.0 / 3, Ground(f, t, 30, edge.Y - 1), 3);
        // The slopes reach the ground and are fill.
        var slope = Gradings.ShapeOf(f.Model, f.Model.Get(ids[2])!);
        Assert.NotNull(slope.Surface);
        Assert.All(slope.Strips.SelectMany(s => s.Ends), p => Assert.Equal(0.02 * p.X, p.Z, 3));
        Assert.All(slope.Strips.SelectMany(s => s.Cut), c => Assert.False(c));
        // Graded once: asked again, refused; one undo step takes all three away.
        Assert.Throws<CommandException>(() => f.Run("civil.gradeRoad", new JsonObject { ["id"] = road }));
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(Gradings.Class));
        Assert.Equal(0.6, Ground(f, t, 30, 0), 6);
    }

    [Fact]
    public void A_road_that_follows_the_ground_graded_stays_where_it_was_and_its_slopes_follow_it_when_it_moves()
    {
        var f = F();
        var t = Field(f, (x, y) => 0.02 * x + 0.1 * Math.Abs(y));
        var road = Road(f);
        double Red() => Corridors.RedLine(f.Model, f.Model.Get(road)!, Corridors.ChainOf(f.Model.Get(road)!))(20);
        var before = Red();
        f.Run("civil.gradeRoad", new JsonObject { ["id"] = road });
        // Its red line reads the ground without its own grading: it does not sink by its crossfall each time the terrain is rebuilt.
        Assert.Equal(before, Red(), 9);
        f.Run("civil.updatePath", new JsonObject { ["id"] = road, ["points"] = Pts([10, 4], [50, 4]) });
        Assert.Equal(Red(), Ground(f, t, 30, 4), 3);
        Assert.Equal(Red(), Red(), 9);
        Assert.All(f.Model.OfClass(Gradings.Class), g => Assert.NotNull(Gradings.ShapeOf(f.Model, g).Surface));
    }
}
