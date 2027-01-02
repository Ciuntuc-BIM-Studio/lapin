using System.Text.Json.Nodes;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>A survey over an older terrain (issue #293, step 4): it wins inside its outline, the older ground bends to meet it and stays whole under it.</summary>
public class SurveyMergeTests
{
    static Fixture F() => new(new Lapin.Architecture.ArchitectureModule(), new CivilModule());

    static string Grid(Fixture f, double x0, double y0, double x1, double y1, double step, Func<double, double, double> z, double datum = 100)
    {
        var lines = new List<string>();
        for (var x = x0; x <= x1 + 1e-9; x += step) for (var y = y0; y <= y1 + 1e-9; y += step) lines.Add(FormattableString.Invariant($"{x} {y} {z(x, y)}"));
        return (string)f.Run("civil.addTerrain", new JsonObject { ["text"] = string.Join("\n", lines), ["datum"] = datum })!["id"]!;
    }

    // Rolling ground, in surveyed heights, and a survey that finds it a metre higher with a slope of its own.
    static double Old(double x, double y) => 100 + 0.05 * x + 0.4 * Math.Sin(x / 6) * Math.Cos(y / 7);
    static double New(double x, double y) => 101.2 + 0.03 * y;

    static double? Z(Fixture f, string id, double x, double y) => Terrains.Of(f.Model.Get(id)!).ElevationAt(x, y);

    static JsonNode? Over(Fixture f, string survey, double band, params string[] over) =>
        f.Run("civil.surveyOver", new JsonObject { ["id"] = survey, ["over"] = new JsonArray([.. over.Select(x => (JsonNode)x)]), ["band"] = band });

    static double Area(Terrain t) => t.Tin.Triangles.Sum(x => Vec2.Cross(t.Tin.Points[x.B].Xy - t.Tin.Points[x.A].Xy, t.Tin.Points[x.C].Xy - t.Tin.Points[x.A].Xy) / 2);

    /// <summary>The older ground meets the survey all along its edge: no step, and no gap wherever it has ground of its own that no other survey took.</summary>
    static void Meets(Fixture f, string old, string survey, double tolerance = 1e-4)
    {
        var (o, s) = (Terrains.Of(f.Model.Get(old)!), Terrains.Of(f.Model.Get(survey)!));
        var whole = Terrains.Uncut(f.Model.Get(old)!);
        var others = SurveyMerge.Surveys(f.Model, old).Where(x => x.Id != survey).Select(Terrains.Of).ToList();
        var met = 0;
        foreach (var (a, b) in s.Boundary())
            for (var k = 1; k < 10; k++)
            {
                var p = s.Tin.Points[a] + (s.Tin.Points[b] - s.Tin.Points[a]) * (k / 10.0);
                var d = s.Tin.Points[b].Xy - s.Tin.Points[a].Xy;
                var q = p.Xy + new Vec2(d.Y, -d.X) * (1e-5 / d.Length);
                if (whole.ElevationAt(q.X, q.Y) == null || others.Any(x => x.ElevationAt(q.X, q.Y) != null)) continue;
                Assert.True(o.ElevationAt(q.X, q.Y) is { }, $"a gap at {q.X}, {q.Y}");
                Assert.Equal(p.Z, o.ElevationAt(q.X, q.Y)!.Value, tolerance);
                met++;
            }
        Assert.True(met > 0);
    }

    [Fact]
    public void The_survey_wins_inside_the_older_ground_bends_to_meet_it_and_comes_back_whole()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 3, Old);
        var before = Terrains.Of(f.Model.Get(old)!);
        var points = f.Model.Get(old)!.Attrs["points"]!.ToJsonString();
        var s = Grid(f, 20.5, 20.5, 35.5, 32.5, 3, New);
        Over(f, s, 6, old);
        Assert.Null(Z(f, old, 28, 26));
        Assert.Equal(New(28, 26) - 100, Z(f, s, 28, 26)!.Value, 6);
        Assert.Equal(s, Terrains.Under(f.Model, new Vec2(28, 26))!.Id);
        Meets(f, old, s);
        // Together they cover what the older one did, once.
        Assert.Equal(3600, Area(Terrains.Of(f.Model.Get(old)!)) + Area(Terrains.Of(f.Model.Get(s)!)), 4);
        // Past the band the ground is as it was; within it, between the two.
        foreach (var (x, y) in new[] { (5.0, 5.0), (50.0, 30.0), (28.0, 45.0), (10.0, 55.0) }) Assert.Equal(before.ElevationAt(x, y)!.Value, Z(f, old, x, y)!.Value, 2);
        var (edge, mid) = (New(35.5, 26) - 100 - before.ElevationAt(35.5, 26)!.Value, Z(f, old, 38.5, 26)!.Value - before.ElevationAt(38.5, 26)!.Value);
        Assert.InRange(mid, 0.05 * edge, 0.95 * edge);
        // Its own points are untouched, and no earthwork comes of ground better measured.
        Assert.Equal(points, f.Model.Get(old)!.Attrs["points"]!.ToJsonString());
        Assert.Null(Terrains.Existing(f.Model.Get(old)!).ElevationAt(28, 26));
        // The survey deleted: the old ground again, in the same step; undone, the survey over it again.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(s) });
        Assert.Null(f.Model.Get(old)!.Attrs[SurveyMerge.Derived]);
        Assert.Equal(before.ElevationAt(28, 26), Z(f, old, 28, 26));
        f.Session.Undo();
        Assert.Null(Z(f, old, 28, 26));
        // Its tie undone: two terrains as before.
        Over(f, s, 6);
        Assert.Equal(before.ElevationAt(28, 26), Z(f, old, 28, 26));
    }

    [Fact]
    public void A_survey_past_the_older_grounds_edge_or_corner_leaves_the_rest_as_it_was()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 3, Old);
        var s = Grid(f, 50.5, 47.5, 71.5, 74.5, 3, New);
        Over(f, s, 5, old);
        Meets(f, old, s);
        Assert.Equal(3600 - 9.5 * 12.5, Area(Terrains.Of(f.Model.Get(old)!)), 3);
        // One that covers it all: nothing of it shows, and it says so.
        var all = Grid(f, -5, -5, 65, 65, 5, New);
        Over(f, all, 5, old);
        Assert.Empty(Terrains.Of(f.Model.Get(old)!).Tin.Triangles);
        Assert.Contains(f.Session.Geometry(old)!.Diagnostics!, d => d.Contains("cover the whole terrain"));
    }

    [Fact]
    public void It_follows_the_survey_moved_edited_and_of_another_datum()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 3, Old);
        // ±0.00 at 101 there: the same place on the model is a metre less in its surveyed heights.
        var s = Grid(f, 20.5, 20.5, 32.5, 32.5, 3, (x, y) => New(x, y) + 1, datum: 101);
        Over(f, s, 6, old);
        Meets(f, old, s);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(s), ["op"] = "move", ["by"] = new JsonArray(10, 0) });
        Assert.NotNull(Z(f, old, 24, 26));
        Assert.Null(Z(f, old, 36, 26));
        Meets(f, old, s);
        f.Run("civil.moveTerrainPoint", new JsonObject { ["id"] = s, ["index"] = 0, ["dz"] = 0.7 });
        Meets(f, old, s);
    }

    [Fact]
    public void The_last_survey_wins_over_those_before_it_and_none_over_each_other()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 3, Old);
        var a = Grid(f, 15.5, 15.5, 30.5, 30.5, 3, New);
        var b = Grid(f, 25.2, 20.2, 43.2, 38.2, 3, (x, y) => New(x, y) + 0.3);
        Over(f, a, 5, old);
        Over(f, b, 5, old);
        Assert.Equal([old, a], SurveyMerge.OverOf(f.Model.Get(b)!));
        Assert.Null(Z(f, a, 28, 25));
        Assert.Null(Z(f, old, 28, 25));
        Meets(f, a, b);
        Meets(f, old, b);
        Meets(f, old, a);
        Assert.Equal(3600, new[] { old, a, b }.Sum(x => Area(Terrains.Of(f.Model.Get(x)!))), 3);
        Assert.Contains("already wins", Assert.Throws<CommandException>(() => Over(f, a, 5, b)).Message);
        Assert.Throws<CommandException>(() => Over(f, a, 5, a));
        Assert.Throws<CommandException>(() => Over(f, a, 0, old));
        var far = Grid(f, 200, 200, 220, 220, 5, New);
        Assert.Contains("does not lie over", Assert.Throws<CommandException>(() => Over(f, far, 5, old)).Message);
        // The second one gone, the first has its ground back, and the old one is cut by it alone.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(b) });
        Assert.Equal(New(28, 25) - 100, Z(f, a, 28, 25)!.Value, 6);
        Assert.Equal(3600, Area(Terrains.Of(f.Model.Get(old)!)) + Area(Terrains.Of(f.Model.Get(a)!)), 3);
    }

    [Fact]
    public void A_breakline_ends_at_the_survey_and_a_files_triangles_stay_past_its_reach()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 6, (x, y) => 100);
        f.Run("civil.setBreakline", new JsonObject { ["id"] = old, ["points"] = new JsonArray(new JsonArray(3, 27, 102), new JsonArray(57, 27, 102)) });
        Assert.Equal(2, Z(f, old, 50, 27)!.Value, 6);
        var s = Grid(f, 20.5, 20.5, 35.5, 35.5, 3, New);
        Over(f, s, 5, old);
        Meets(f, old, s);
        Assert.Equal(2, Z(f, old, 50, 27)!.Value, 6);
        Assert.Equal(2, Z(f, old, 8, 27)!.Value, 6);

        // Triangles a file gave, not Delaunay's: a long fold kept out of the survey's reach.
        var g = F();
        var t = Grid(g, 0, 0, 1, 1, 1, (x, y) => 100);
        var e = g.Model.Get(t)!;
        var attrs = new JsonObject
        {
            ["points"] = new JsonArray([.. new[] { (0, 0, 100), (40, 0, 100), (40, 4, 104), (0, 4, 100), (40, 40, 104), (0, 40, 100) }.Select(p => (JsonNode)new JsonArray(p.Item1, p.Item2, p.Item3))]),
            ["faces"] = new JsonArray(new JsonArray(0, 1, 2), new JsonArray(0, 2, 3), new JsonArray(3, 2, 4), new JsonArray(3, 4, 5)),
        };
        g.Session.Edit("t", x => { var n = e.CloneAttrs(); foreach (var (k, v) in attrs.ToList()) n[k] = v!.DeepClone(); x.Replace(e.With(attrs: n)); });
        var was = Terrains.Of(g.Model.Get(t)!);
        Over(g, Grid(g, 2, 30, 8, 36, 2, New), 2, t);
        foreach (var (x, y) in new[] { (20.0, 1.0), (30.0, 3.5), (10.0, 2.0), (38.0, 1.0) }) Assert.Equal(was.ElevationAt(x, y)!.Value, Z(g, t, x, y)!.Value, 9);
    }

    [Fact]
    public void A_gnss_job_comes_in_over_the_terrain_named_and_a_split_or_merge_keeps_the_tie()
    {
        var f = F();
        var old = Grid(f, 980, 4980, 1060, 5060, 5, (x, y) => 99);
        var text = "JB,NMover,DT10-14-2026,TM14:12:53\nMO,AD0,UN1.0,SF1.00000000,EC0,EO0.0,AU0\n" + string.Join("\n",
            new[] { (0, 0), (20, 0), (20, 20), (0, 20), (10, 10) }.Select((p, i) => FormattableString.Invariant($"--GS,PN{i + 1},N {5000 + p.Item2}.0000,E {1000 + p.Item1}.0000,EL100.0000,--spot")));
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text, ["over"] = old, ["band"] = 4, ["confirm"] = true })!;
        var s = (string)r["id"]!;
        Assert.Equal(old, (string)r["over"]!);
        // Over a terrain that lies elsewhere it comes in all the same, on its own.
        var away = Grid(f, 3000, 0, 3020, 20, 10, (x, y) => 99);
        var apart = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text, ["over"] = away, ["confirm"] = true })!;
        Assert.Equal(away, (string)apart["apart"]!);
        Assert.Null(f.Model.Get((string)apart["id"]!)!.Attrs[SurveyMerge.OverKey]);
        Assert.NotEqual(old, s);
        var edge = Terrains.Of(f.Model.Get(s)!).Bounds;
        var at = (edge.Min + edge.Max) * 0.5;
        Assert.Null(Z(f, old, at.X, at.Y));
        Meets(f, old, s);
        // The older one split across the survey: both halves give way to it.
        var halves = ((JsonObject)f.Run("civil.splitTerrain", new JsonObject { ["id"] = old, ["x1"] = at.X, ["y1"] = at.Y - 100, ["x2"] = at.X, ["y2"] = at.Y + 100 })!)["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal(halves, SurveyMerge.OverOf(f.Model.Get(s)!));
        Assert.All(halves, h => { Assert.Null(Z(f, h, at.X - 3, at.Y)); Assert.Null(Z(f, h, at.X + 3, at.Y)); });
        f.Run("civil.mergeTerrains", new JsonObject { ["ids"] = new JsonArray(halves[0], halves[1]) });
        Assert.Equal([halves[0]], SurveyMerge.OverOf(f.Model.Get(s)!));
        Assert.Null(Z(f, halves[0], at.X, at.Y));
        // A snapshot of the ground keeps it whole for when the survey goes.
        f.Run("civil.snapshotExisting", new JsonObject { ["id"] = halves[0] });
        Meets(f, halves[0], s);
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(s) });
        Assert.NotNull(Terrains.Existing(f.Model.Get(halves[0])!).ElevationAt(at.X, at.Y));
    }

    [Fact]
    public void A_merge_keeps_what_each_one_won_over_and_is_refused_when_one_left_out_lies_between()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 3, Old);
        var s = Grid(f, 20.5, 20.5, 35.5, 32.5, 3, New);
        var apart = Grid(f, 100, 0, 110, 10, 5, New);
        Over(f, s, 4, old);
        // The one merged into won over nothing: it takes what the other won over, whichever is named first.
        f.Run("civil.mergeTerrains", new JsonObject { ["ids"] = new JsonArray(apart, s) });
        Assert.Equal([old], SurveyMerge.OverOf(f.Model.Get(apart)!));
        Assert.Equal(4, f.Model.Get(apart)!.Num(SurveyMerge.BandKey));
        Assert.Null(Z(f, old, 28, 26));
        f.Session.Undo();

        var a = Grid(f, 24.2, 22.2, 33.2, 31.2, 3, (x, y) => New(x, y) + 0.2);
        Over(f, a, 2, s);
        Assert.Contains("already wins over", Assert.Throws<CommandException>(() => f.Run("civil.mergeTerrains", new JsonObject { ["ids"] = new JsonArray(a, old) })).Message);
        Assert.Equal([s], SurveyMerge.OverOf(f.Model.Get(a)!));
        // Merged with the one it won over, nothing is left to win over there.
        f.Run("civil.mergeTerrains", new JsonObject { ["ids"] = new JsonArray(s, old) });
        Assert.Empty(SurveyMerge.OverOf(f.Model.Get(s)!));
        Assert.Equal([s], SurveyMerge.OverOf(f.Model.Get(a)!));
    }

    [Fact]
    public void A_stroke_of_the_brush_counts_once_beside_a_survey_and_a_snapshot_has_no_earthwork_of_it()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 3, Old);
        f.Run("civil.sculpt", new JsonObject { ["id"] = old, ["kind"] = "raise", ["x"] = 39, ["y"] = 26, ["radius"] = 6, ["strength"] = 1 });
        Assert.True(Z(f, old, 39, 26) > Old(39, 26) - 100 + 0.3);
        f.Run("civil.snapshotExisting", new JsonObject { ["id"] = old });
        var s = Grid(f, 20.5, 20.5, 35.5, 32.5, 3, New);
        Over(f, s, 6, old);
        Meets(f, old, s);
        var (now, was) = (Terrains.Of(f.Model.Get(old)!), Terrains.Existing(f.Model.Get(old)!));
        for (var x = 35.7; x < 44; x += 0.7)
            for (var y = 21.0; y < 32; y += 0.9) Assert.Equal(was.ElevationAt(x, y)!.Value, now.ElevationAt(x, y)!.Value, 0.03);
    }

    [Fact]
    public void A_split_or_merge_under_a_survey_at_the_edge_keeps_the_whole_outline_for_when_it_goes()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 5, Old);
        var s = Grid(f, 40, -5, 70, 65, 5, New);
        Over(f, s, 4, old);
        Assert.Null(Z(f, old, 50, 20));
        // Split across the survey's strip, then the survey deleted: the halves make the whole terrain again.
        var halves = ((JsonObject)f.Run("civil.splitTerrain", new JsonObject { ["id"] = old, ["x1"] = -10, ["y1"] = 31, ["x2"] = 80, ["y2"] = 31 })!)["ids"]!.AsArray().Select(x => (string)x!).ToList();
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(s) });
        Assert.Equal(3600, halves.Sum(h => Area(Terrains.Of(f.Model.Get(h)!))), 3);
        f.Session.Undo();
        f.Session.Undo();
        // Merged with a bounded neighbour, the union takes the whole outline too.
        var west = Grid(f, -20, 0, 0, 60, 5, Old);
        f.Session.Edit("bound", x =>
        {
            var e = x.Model.Get(west)!;
            var n = e.CloneAttrs();
            n[Terrains.BoundaryKey] = new JsonArray(new JsonArray(-20, 0), new JsonArray(0, 0), new JsonArray(0, 60), new JsonArray(-20, 60));
            x.Replace(e.With(attrs: n));
        });
        f.Run("civil.mergeTerrains", new JsonObject { ["ids"] = new JsonArray(old, west) });
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(s) });
        Assert.Equal(4800, Area(Terrains.Of(f.Model.Get(old)!)), 3);
    }

    [Fact]
    public void A_stroke_between_sparse_points_beside_a_survey_does_not_read_the_surveys_heights()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 20, (x, y) => 100 + 0.1 * x);
        f.Run("civil.sculpt", new JsonObject { ["id"] = old, ["kind"] = "raise", ["x"] = 41, ["y"] = 30, ["radius"] = 5, ["strength"] = 1 });
        f.Run("civil.snapshotExisting", new JsonObject { ["id"] = old });
        var s = Grid(f, 15, 20, 35, 40, 10, (x, y) => 106);
        Over(f, s, 8, old);
        Meets(f, old, s);
        var e = f.Model.Get(old)!;
        var (now, was, whole) = (Terrains.Of(e), Terrains.Existing(e), Terrains.Uncut(e));
        for (var x = 35.6; x < 46; x += 0.6)
            for (var y = 25.0; y < 35; y += 0.7)
            {
                Assert.Equal(was.ElevationAt(x, y)!.Value, now.ElevationAt(x, y)!.Value, 0.02);
                // One bend: never more than the rise at the edge, and none past the band.
                var rise = now.ElevationAt(x, y)!.Value - whole.ElevationAt(x, y)!.Value;
                Assert.InRange(rise, -0.05, x > 43.2 ? 0.05 : 6 - 3.5 + 0.05);
            }
    }

    [Fact]
    public void A_split_keeps_the_survey_over_the_halves_it_lies_on_so_its_band_can_still_change()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 5, Old);
        var s = Grid(f, 5, 5, 15, 15, 5, New);
        Over(f, s, 4, old);
        var halves = ((JsonObject)f.Run("civil.splitTerrain", new JsonObject { ["id"] = old, ["x1"] = 31, ["y1"] = -10, ["x2"] = 31, ["y2"] = 70 })!)["ids"]!.AsArray().Select(x => (string)x!).ToList();
        var under = Assert.Single(SurveyMerge.OverOf(f.Model.Get(s)!));
        Assert.Contains(under, halves);
        f.Run("civil.surveyOver", new JsonObject { ["id"] = s, ["band"] = 3 });
        Assert.Equal(3, f.Model.Get(s)!.Num(SurveyMerge.BandKey));
        Assert.Null(Z(f, under, 10, 10));
        // A survey split itself: each part is over what it lies on.
        f.Session.Undo();
        f.Session.Undo();
        var wide = Grid(f, 50, 20, 100, 40, 5, New);
        Over(f, wide, 4, old);
        var parts = ((JsonObject)f.Run("civil.splitTerrain", new JsonObject { ["id"] = wide, ["x1"] = 75, ["y1"] = 0, ["x2"] = 75, ["y2"] = 60 })!)["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Equal([old], parts.SelectMany(p => SurveyMerge.OverOf(f.Model.Get(p)!)));
    }

    [Fact]
    public void A_terrain_with_strokes_and_section_line_changes_is_built_under_a_survey()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 10, Old);
        f.Run("civil.sculpt", new JsonObject { ["id"] = old, ["kind"] = "raise", ["x"] = 40, ["y"] = 30, ["radius"] = 6, ["strength"] = 1 });
        var s = Grid(f, 15, 20, 35, 40, 10, New);
        Over(f, s, 8, old);
        // As a section line leaves it: the change along the line, faded across its reach.
        var n = f.Model.Get(old)!.CloneAttrs();
        n[FeatureLines.Derived] = new JsonArray(new JsonObject { [FeatureLines.ShiftKey] = new JsonArray(new JsonArray(38, 5, 0.5), new JsonArray(38, 55, 0.5)), ["reach"] = 8, ["tol"] = 0.01 });
        var e = f.Model.Get(old)!.With(attrs: n);
        var bare = e.CloneAttrs();
        bare.Remove(SurveyMerge.Derived);
        var alone = Terrains.Of(e.With(attrs: bare));
        Assert.NotEmpty(Terrains.Base(e).Tin.Triangles);
        var (now, whole) = (Terrains.Of(e), Terrains.Uncut(e));
        Assert.Null(now.ElevationAt(25, 30));
        for (var x = 35.5; x < 55; x += 1.3)
            for (var y = 12.0; y < 50; y += 2.1) Assert.Equal(alone.ElevationAt(x, y)!.Value, whole.ElevationAt(x, y)!.Value, 6);
        foreach (var (x, y) in new[] { (50.0, 30.0), (55.0, 10.0), (5.0, 55.0) }) Assert.Equal(alone.ElevationAt(x, y)!.Value, now.ElevationAt(x, y)!.Value, 0.02);
    }

    [Fact]
    public void A_files_long_edges_far_from_a_narrow_band_cost_nothing()
    {
        var f = F();
        var t = Grid(f, 0, 0, 10000, 10000, 5000, (x, y) => 100);
        f.Session.Edit("t", x =>
        {
            var e = x.Model.Get(t)!;
            var n = e.CloneAttrs();
            n["faces"] = new JsonArray(new JsonArray(0, 6, 8), new JsonArray(0, 8, 2), new JsonArray(0, 3, 6), new JsonArray(0, 2, 1));
            x.Replace(e.With(attrs: n));
        });
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Over(f, Grid(f, 100, 9000, 110, 9010, 5, (x, y) => 101), 0.5, t);
        Assert.Null(Z(f, t, 105, 9005));
        Assert.Equal(0, Z(f, t, 7000, 2000)!.Value, 6);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"{clock.Elapsed}");
    }

    [Fact]
    public void A_large_survey_is_joined_in_the_band_alone_and_faces_go_by_their_own_points()
    {
        var f = F();
        var old = Grid(f, 0, 0, 1200, 1200, 60, Old);
        var s = Grid(f, 100.5, 100.5, 1100.5, 1100.5, 100, New);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Over(f, s, 5, old);
        Meets(f, old, s, 1e-3);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), $"{clock.Elapsed}");

        // A survey's faces beside a snapshot of fewer points, as a merge leaves them.
        var t = Grid(f, 2000, 0, 2040, 40, 20, (x, y) => 100);
        f.Session.Edit("t", x =>
        {
            var e = x.Model.Get(t)!;
            var n = e.CloneAttrs();
            n["faces"] = new JsonArray(new JsonArray(0, 3, 4), new JsonArray(0, 4, 1), new JsonArray(4, 7, 8), new JsonArray(4, 8, 5));
            n["existingPoints"] = new JsonArray(new JsonArray(2000, 0, 100), new JsonArray(2040, 0, 100), new JsonArray(2040, 40, 100), new JsonArray(2000, 40, 100));
            x.Replace(e.With(attrs: n));
        });
        Over(f, Grid(f, 2005, 5, 2010, 10, 2.5, New), 2, t);
        Assert.NotEmpty(Terrains.Existing(f.Model.Get(t)!).Tin.Triangles);
        Assert.NotNull(Z(f, t, 2030, 35));
    }
    static double Fill(Fixture f, string terrain, string pad) =>
        f.Session.Quantities(terrain).Where(q => q.Name == "Lapin_EarthworkQuantities" && q.Part == "pad:" + pad).Select(q => q.Quantities.Single(x => x.Name == "FillVolume").Value).Single();

    [Fact]
    public void A_platform_of_the_older_terrain_across_the_surveys_edge_brings_no_fill_onto_the_survey()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 2, (_, _) => 100);
        // Two metres above flat ground, half of it where the survey will be.
        var pad = (string)f.Run("civil.addPlatform", new JsonObject { ["terrainId"] = old, ["x1"] = 30, ["y1"] = 24, ["x2"] = 40, ["y2"] = 30, ["elevation"] = 2.0 })!["id"]!;
        var alone = Fill(f, old, pad);
        Assert.True(alone > 120 - 1e-6, $"{alone}");
        var s = Grid(f, 20, 20, 35, 40, 2.5, (_, _) => 100);
        Over(f, s, 2, old);
        // Only the half still on the older ground is filled, and nothing of the older body stands on the survey's.
        var over = Fill(f, old, pad);
        Assert.InRange(over, 60 - 1e-3, alone - 60 + 1e-3);
        foreach (var part in f.Session.Geometry(old)!.Parts)
            Assert.DoesNotContain(part.Solid.Vertices, v => v.X > 20.01 && v.X < 34.99 && v.Y > 20.01 && v.Y < 39.99);
    }

    [Fact]
    public void A_section_line_change_in_the_band_keeps_its_height_where_the_seams_points_fall_on_its_own()
    {
        var f = F();
        var old = Grid(f, 0, 0, 60, 60, 10, (_, _) => 100);
        var s = Grid(f, 15, 20, 35, 40, 5, (_, _) => 100);
        Over(f, s, 6, old);
        var n = f.Model.Get(old)!.CloneAttrs();
        n[FeatureLines.Derived] = new JsonArray(new JsonObject { [FeatureLines.ShiftKey] = new JsonArray(new JsonArray(38, 5, 0.5), new JsonArray(38, 55, 0.5)), ["reach"] = 6, ["tol"] = 0.01 });
        var e = f.Model.Get(old)!.With(attrs: n);
        // The survey is as high as the ground: the seam bends nothing, and the change is all there is beside it.
        var bare = e.CloneAttrs();
        bare.Remove(SurveyMerge.Derived);
        var (alone, now) = (Terrains.Of(e.With(attrs: bare)), Terrains.Of(e));
        foreach (var (x, y) in new[] { (40.0, 28.0), (39.0, 30.0), (37.0, 25.0), (40.0, 36.0) })
            Assert.Equal(alone.ElevationAt(x, y)!.Value, now.ElevationAt(x, y)!.Value, 3);
    }
}
