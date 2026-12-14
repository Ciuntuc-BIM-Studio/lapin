using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Civil;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A terrain from flat contour lines (GitHub #208): a CAD drawing whose contours lie at z = 0, their elevations given by a line
/// drawn across them (the first one it crosses at Start, each next one an Interval further) or by the number in each layer's
/// name; contours simplified within a tolerance; the largest closed shape chosen its boundary; the contours held as the
/// terrain's breaklines (the ground passes through each exactly); converting the same contours again rebuilds the same
/// terrain (its id kept); one undo step.
/// </summary>
public sealed class TerrainFromFlatContoursTests
{
    static Fixture F() => new(new CivilModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 100 })!["id"]!;
    static List<string> Draw(Fixture f, string view, string layer, params JsonObject[] shapes)
    {
        if (layer != "0" && Drafts.Layers(f.Model).All(l => l.Name != layer)) f.Run("drafting.setLayer", new JsonObject { ["name"] = layer });
        return f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["layer"] = layer, ["shapes"] = new JsonArray(shapes) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
    }
    static JsonObject Poly(bool closed, params (double X, double Y)[] pts) => new() { ["type"] = "polyline", ["pts"] = new JsonArray([.. pts.Select(p => (JsonNode)J(p.X, p.Y))]), ["closed"] = closed };
    static JsonObject Line(double x0, double y0, double x1, double y1) => new() { ["type"] = "line", ["a"] = J(x0, y0), ["b"] = J(x1, y1) };
    static JsonObject Circle(double x, double y, double r) => new() { ["type"] = "circle", ["c"] = J(x, y), ["r"] = r };
    static JsonObject Convert(string view, IEnumerable<string> ids, JsonObject options, bool keep = false) =>
        new() { ["viewId"] = view, ["ids"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]), ["converter"] = "terrain", ["options"] = options.DeepClone(), ["keep"] = keep };
    static JsonObject Preview(Fixture f, JsonObject args) => (JsonObject)f.Session.Query("drafting.convertPreview", args)!;

    static Entity TheTerrain(Fixture f) => Assert.Single(f.Model.OfClass(IfcClass.GeographicElement), Terrains.IsTerrain);
    /// <summary>The ground's elevation (absolute: the datum added back) at a point in plan.</summary>
    static double Ground(Entity t, double x, double y) => Terrains.Of(t).ElevationAt(x, y)!.Value + t.Num("datum");
    static void Near(double expected, double actual, double within) => Assert.InRange(actual, expected - within, expected + within);

    /// <summary>Five flat contours across a 50 m strip, 10 m apart, each with a kink (a DXF's contour is never one straight line).</summary>
    static List<string> Ramp(Fixture f, string plan, Func<int, string>? layer = null)
    {
        var ids = new List<string>();
        for (var i = 0; i < 5; i++)
            ids.AddRange(Draw(f, plan, layer?.Invoke(i) ?? "CONTOURS", Poly(false, (0, i * 10), (25, i * 10 + 1e-9), (50, i * 10))));
        return ids;
    }

    // ---- the pieces ----

    [Fact]
    public void Elevations_along_a_line_follow_the_order_it_crosses_the_contours_not_the_order_they_were_drawn()
    {
        IReadOnlyList<Vec2> H(double y) => [new(0, y), new(50, y)];
        var contours = new[] { H(20), H(0), H(40), H(10), H(30) };
        var z = FlatContours.AlongLine(contours, [false, false, false, false, false], new Vec2(5, -5), new Vec2(5, 45), 1048, 0.5);
        Assert.Equal(new double?[] { 1049, 1048, 1050, 1048.5, 1049.5 }, z);
        // Drawn the other way, from the top down: the first crossed is the start, and a negative interval falls.
        var down = FlatContours.AlongLine(contours, [false, false, false, false, false], new Vec2(5, 45), new Vec2(5, -5), 1050, -0.5);
        Assert.Equal(new double?[] { 1049, 1048, 1050, 1048.5, 1049.5 }, down);
    }

    [Fact]
    public void A_contour_the_line_does_not_reach_has_no_elevation_and_one_crossed_twice_counts_at_its_first_crossing()
    {
        IReadOnlyList<Vec2> Ring(double r) => [.. Enumerable.Range(0, 64).Select(i => new Vec2(r * Math.Cos(i * Math.PI / 32), r * Math.Sin(i * Math.PI / 32)))];
        var rings = new[] { Ring(10), Ring(20), Ring(30), Ring(40) };
        // Through the whole hill: each ring crossed twice, its first crossing gives the order.
        var z = FlatContours.AlongLine(rings, [true, true, true, true], new Vec2(-45, 0.3), new Vec2(45, 0.3), 100, 2);
        Assert.Equal(new double?[] { 106, 104, 102, 100 }, z);
        // A short line reaching only the two outer rings.
        var part = FlatContours.AlongLine(rings, [true, true, true, true], new Vec2(-45, 0.3), new Vec2(-25, 0.3), 100, 2);
        Assert.Equal(new double?[] { null, null, 102, 100 }, part);
    }

    [Theory]
    [InlineData("CONTOUR_125.5", 125.5)]
    [InlineData("CURVA-1050", 1050)]
    [InlineData("CN_-2,5", -2.5)]
    [InlineData("-3 contour", -3)]
    [InlineData("1048.5", 1048.5)]
    [InlineData("NIVEL 3 COTA 102", 102)]
    public void A_layer_name_gives_its_last_number(string layer, double z) => Assert.Equal(z, FlatContours.LayerElevation(layer)!.Value, 9);

    [Fact]
    public void A_layer_name_without_a_number_gives_none() => Assert.Null(FlatContours.LayerElevation("CONTOURS"));

    [Fact]
    public void Simplifying_drops_the_points_within_the_tolerance_and_keeps_the_ends_and_the_corners()
    {
        var straight = Enumerable.Range(0, 101).Select(i => new Vec2(i * 0.5, 0.001 * Math.Sin(i))).ToList();
        Assert.Equal([straight[0], straight[^1]], FlatContours.Simplify(straight, false, 0.01));
        var corner = new List<Vec2> { new(0, 0), new(5, 0.001), new(10, 0), new(10, 10) };
        Assert.Equal([new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10)], FlatContours.Simplify(corner, false, 0.01));
        // No tolerance: as drawn.
        Assert.Equal(corner, FlatContours.Simplify(corner, false, 0));
        // A closed ring keeps a shape (three points at least).
        var ring = Enumerable.Range(0, 64).Select(i => new Vec2(10 * Math.Cos(i * Math.PI / 32), 10 * Math.Sin(i * Math.PI / 32))).ToList();
        var kept = FlatContours.Simplify(ring, true, 0.2);
        Assert.InRange(kept.Count, 3, 63);
        Assert.Equal(ring[0], kept[0]);
    }

    // ---- Convert to… → Terrain ----

    [Fact]
    public void A_ramp_of_flat_contours_and_a_line_across_them_make_a_terrain_rising_by_the_interval()
    {
        var f = F();
        var plan = Plan(f);
        var contours = Ramp(f, plan);
        var across = Draw(f, plan, "0", Line(30, -3, 30, 45));
        var all = contours.Concat(across).ToList();
        var options = new JsonObject { ["heights"] = "line", ["start"] = 100, ["interval"] = 1 };
        var preview = Preview(f, Convert(plan, all, options));
        Assert.Equal(6, (int)preview["ok"]!);
        Assert.Equal(1, (int)preview["steps"]!);

        f.Run("drafting.convert", Convert(plan, all, options));
        var t = TheTerrain(f);
        Assert.Equal(100, Ground(t, 10, 0), 6);
        Assert.Equal(101.5, Ground(t, 10, 15), 6);
        Assert.Equal(103.25, Ground(t, 40, 32.5), 6);
        Assert.Equal(104, Ground(t, 45, 40), 6);
        // The contours are the terrain's breaklines; the drafting (contours and line) went with the conversion.
        Assert.Equal(5, Terrains.Breaklines(t).Count);
        Assert.All(all, id => Assert.Null(f.Model.Get(id)));
        // One undo step.
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(IfcClass.GeographicElement));
        Assert.All(all, id => Assert.NotNull(f.Model.Get(id)));
    }

    [Fact]
    public void A_cone_of_circles_from_its_top_outwards_falls_by_a_negative_interval()
    {
        var f = F();
        var plan = Plan(f);
        var rings = Draw(f, plan, "CN", Circle(0, 0, 10), Circle(0, 0, 20), Circle(0, 0, 30), Circle(0, 0, 40));
        var across = Draw(f, plan, "0", Line(0, 0, 45, 0));
        f.Run("drafting.convert", Convert(plan, rings.Concat(across), new JsonObject { ["heights"] = "line", ["start"] = 110, ["interval"] = -2.5 }));
        var t = TheTerrain(f);
        Assert.Equal(110, Ground(t, 0, 0), 6);
        Near(110, Ground(t, 10, 0), 0.01);
        Near(108.75, Ground(t, 15, 0), 0.05);
        Near(106.25, Ground(t, 0, -25), 0.05);
        Near(102.625, Ground(t, -39.5, 0), 0.03);
    }

    [Fact]
    public void A_hill_of_rings_crossed_right_through_rises_to_its_middle_on_both_sides()
    {
        var f = F();
        var plan = Plan(f);
        IEnumerable<(double, double)> Ring(double r, int n) => Enumerable.Range(0, n).Select(i => (r * Math.Cos(i * 2 * Math.PI / n), 0.8 * r * Math.Sin(i * 2 * Math.PI / n)));
        var rings = Draw(f, plan, "CN", Poly(true, [.. Ring(10, 24)]), Poly(true, [.. Ring(20, 40)]), Poly(true, [.. Ring(30, 56)]), Poly(true, [.. Ring(40, 72)]));
        var across = Draw(f, plan, "0", Line(-45, 0.5, 45, 0.5));
        f.Run("drafting.convert", Convert(plan, rings.Concat(across), new JsonObject { ["heights"] = "line", ["start"] = 100, ["interval"] = 2 }));
        var t = TheTerrain(f);
        Near(103, Ground(t, -25, 0), 0.05);
        Near(103, Ground(t, 25, 0), 0.05);
        Assert.Equal(106, Ground(t, 0, 0), 6);
        Near(101, Ground(t, 0, 0.8 * 35), 0.1);
    }

    [Fact]
    public void The_number_in_each_layer_s_name_gives_its_contour_s_elevation()
    {
        var f = F();
        var plan = Plan(f);
        var contours = Ramp(f, plan, i => $"CURVA_{1050 + i * 0.5:0.0}".Replace(',', '.'));
        var unnamed = Draw(f, plan, "CONTOURS", Poly(false, (0, 50), (50, 50)));
        var preview = Preview(f, Convert(plan, contours.Concat(unnamed), new JsonObject { ["heights"] = "layer" }));
        Assert.Equal(5, (int)preview["ok"]!);
        Assert.Contains("no number", (string)preview["shapes"]!.AsArray().Single(s => s!["error"] != null)!["error"]!);
        f.Run("drafting.convert", Convert(plan, contours.Concat(unnamed), new JsonObject { ["heights"] = "layer" }));
        var t = TheTerrain(f);
        Assert.Equal(1050.75, Ground(t, 20, 15), 6);
        Assert.NotNull(f.Model.Get(unnamed[0]));
    }

    [Fact]
    public void A_contour_the_line_misses_is_left_as_drawn_saying_why_and_the_others_make_the_terrain()
    {
        var f = F();
        var plan = Plan(f);
        var contours = Ramp(f, plan);
        var apart = Draw(f, plan, "CONTOURS", Poly(false, (100, 0), (150, 0)));
        var across = Draw(f, plan, "0", Line(30, -3, 30, 45));
        var preview = Preview(f, Convert(plan, contours.Concat(apart).Concat(across), new JsonObject { ["heights"] = "line", ["start"] = 0, ["interval"] = 1 }));
        var left = preview["shapes"]!.AsArray().Single(s => s!["error"] != null)!;
        Assert.Equal(apart[0], (string)left["id"]!);
        Assert.Contains("does not cross", (string)left["error"]!);
        Assert.Equal(6, (int)preview["ok"]!);
    }

    [Fact]
    public void Without_a_line_across_them_the_heights_along_a_line_are_refused_with_what_to_draw()
    {
        var f = F();
        var plan = Plan(f);
        var contours = Ramp(f, plan);
        var preview = Preview(f, Convert(plan, contours, new JsonObject { ["heights"] = "line", ["start"] = 0, ["interval"] = 1 }));
        Assert.Equal(0, (int)preview["ok"]!);
        Assert.Contains("line across", (string)preview["shapes"]![0]!["error"]!);
    }

    [Fact]
    public void The_largest_closed_shape_chosen_is_the_boundary_not_a_contour()
    {
        var f = F();
        var plan = Plan(f);
        var contours = Ramp(f, plan);
        var across = Draw(f, plan, "0", Line(30, -3, 30, 45));
        var boundary = Draw(f, plan, "LIMIT", Poly(true, (5, -2), (45, -2), (45, 42), (5, 42)));
        f.Run("drafting.convert", Convert(plan, contours.Concat(across).Concat(boundary), new JsonObject { ["heights"] = "line", ["start"] = 100, ["interval"] = 1, ["boundary"] = "largest" }));
        var t = TheTerrain(f);
        Assert.Equal(4, Terrains.BoundaryOutline(t).Count);
        Assert.Null(Terrains.Of(t).ElevationAt(2, 20));
        Assert.Equal(102, Ground(t, 20, 20), 6);
        Assert.Equal(5, Terrains.Breaklines(t).Count);
    }

    [Fact]
    public void Simplified_contours_hold_fewer_points_and_the_same_ground()
    {
        var f = F();
        var plan = Plan(f);
        // Dense contours: 201 points each along a gentle wave.
        var ids = new List<string>();
        for (var i = 0; i < 5; i++)
            ids.AddRange(Draw(f, plan, "CN", Poly(false, [.. Enumerable.Range(0, 201).Select(k => (k * 0.25, i * 10 + 0.5 * Math.Sin(k * 0.25 / 8)))])));
        var across = Draw(f, plan, "0", Line(25, -3, 25, 45));
        f.Run("drafting.convert", Convert(plan, ids.Concat(across), new JsonObject { ["heights"] = "line", ["start"] = 0, ["interval"] = 1, ["simplify"] = 0.05 }));
        var t = TheTerrain(f);
        Assert.InRange(Terrains.Points(t).Count, 10, 5 * 201 / 3);
        Near(1.5, Ground(t, 25, 15 + 0.5 * Math.Sin(25.0 / 8)), 0.1);
    }

    [Fact]
    public void Converting_the_same_contours_again_rebuilds_the_same_terrain()
    {
        var f = F();
        var plan = Plan(f);
        var contours = Ramp(f, plan);
        var across = Draw(f, plan, "0", Line(30, -3, 30, 45));
        var all = contours.Concat(across).ToList();
        f.Run("drafting.convert", Convert(plan, all, new JsonObject { ["heights"] = "line", ["start"] = 100, ["interval"] = 1 }, keep: true));
        var first = TheTerrain(f);
        f.Run("drafting.convert", Convert(plan, all, new JsonObject { ["heights"] = "line", ["start"] = 100, ["interval"] = 2 }, keep: true));
        var again = TheTerrain(f);
        Assert.Equal(first.Id, again.Id);
        Assert.Equal(105, Ground(again, 10, 25), 6);
        // Its own undo step: back to the first interval.
        f.Session.Undo();
        Assert.Equal(102.5, Ground(TheTerrain(f), 10, 25), 6);
    }

    [Fact]
    public void A_survey_of_thousands_of_contour_points_converts_in_seconds()
    {
        var f = F();
        var plan = Plan(f);
        // 40 contours of 250 points (10 000), spaced unevenly along each as a digitised survey's are.
        var shapes = new List<JsonObject>();
        for (var i = 0; i < 40; i++)
            shapes.Add(Poly(false, [.. Enumerable.Range(0, 250).Select(k => { var x = k * 0.8 + 0.3 * Math.Sin(k * 1.7 + i); return (x, i * 3 + 1.2 * Math.Sin(x / 12 + i * 0.1)); })]));
        var contours = Draw(f, plan, "CN", [.. shapes]);
        var across = Draw(f, plan, "0", Line(100, -2, 100, 122));
        var clock = Stopwatch.StartNew();
        f.Run("drafting.convert", Convert(plan, contours.Concat(across), new JsonObject { ["heights"] = "line", ["start"] = 0, ["interval"] = 0.5 }));
        var t = TheTerrain(f);
        Near(10, Ground(t, 100, 60 + 1.2 * Math.Sin(100.0 / 12 + 2)), 0.05);
        Assert.True(clock.Elapsed.TotalSeconds < 30, $"{clock.Elapsed.TotalSeconds:0.0} s");
    }

    // ---- Moved, turned, copied (GitHub #208: moving the terrain stretched a border) ----

    /// <summary>A terrain of contours with a boundary: the ramp, the line across it, a closed boundary inside the contours.</summary>
    static Entity Bounded(Fixture f)
    {
        var plan = Plan(f);
        var contours = Ramp(f, plan);
        var across = Draw(f, plan, "0", Line(30, -3, 30, 45));
        var boundary = Draw(f, plan, "LIMIT", Poly(true, (5, -2), (45, -2), (45, 42), (5, 42)));
        f.Run("drafting.convert", Convert(plan, contours.Concat(across).Concat(boundary), new JsonObject { ["heights"] = "line", ["start"] = 100, ["interval"] = 1, ["boundary"] = "largest" }));
        return TheTerrain(f);
    }

    static void SameXyz(IEnumerable<Vec3> expected, IEnumerable<Vec3> actual)
    {
        static List<(long, long, long)> Keys(IEnumerable<Vec3> v) => [.. v.Select(p => ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6), (long)Math.Round(p.Z * 1e6))).Order()];
        Assert.Equal(Keys(expected), Keys(actual));
    }

    [Fact]
    public void Moved_a_terrain_of_contours_takes_its_contours_and_its_boundary_with_it_and_no_border_stretches()
    {
        var f = F();
        var before = Bounded(f);
        var d = new Vec3(-12.5, 3, 0);
        var tin0 = Terrains.Of(before).Tin;
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(before.Id), ["op"] = "move", ["by"] = J(d.X, d.Y) });
        var after = TheTerrain(f);
        // The same element (its GlobalId kept).
        Assert.Equal(before.Id, after.Id);
        // Its points, its breaklines (the contours) and its boundary all moved by the same displacement.
        SameXyz(Terrains.Points(before).Select(p => p + d), Terrains.Points(after));
        var lines0 = Terrains.Breaklines(before);
        var lines1 = Terrains.Breaklines(after);
        Assert.Equal(lines0.Count, lines1.Count);
        for (var k = 0; k < lines0.Count; k++) SameXyz(lines0[k].Select(p => p + d), lines1[k]);
        Assert.Equal(Terrains.BoundaryOutline(before).Select(p => p + d.Xy), Terrains.BoundaryOutline(after));
        // The surface: every vertex where it was plus the move, none left behind (a stretched border), the same triangles' count.
        var tin1 = Terrains.Of(after).Tin;
        SameXyz(tin0.Points.Select(p => p + d), tin1.Points);
        Assert.Equal(tin0.Triangles.Count, tin1.Triangles.Count);
        foreach (var (x, y) in new[] { (10.0, 0.0), (10.0, 15.0), (40.0, 32.5), (44.0, 40.0), (6.0, -1.0) })
            Assert.Equal(Ground(before, x, y), Ground(after, x + d.X, y + d.Y), 6);
        Assert.Null(Terrains.Of(after).ElevationAt(2 + d.X, 20 + d.Y));
        // One undo step back.
        f.Session.Undo();
        SameXyz(tin0.Points, Terrains.Of(TheTerrain(f)).Tin.Points);
    }

    [Fact]
    public void Turned_or_copied_a_terrain_of_contours_keeps_its_ground_and_its_copy_is_not_tied_to_the_contours()
    {
        var f = F();
        var before = Bounded(f);
        // A quarter turn about (0, 0): the ground at (x, y) is now at (-y, x).
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(before.Id), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        var turned = TheTerrain(f);
        foreach (var (x, y) in new[] { (10.0, 0.0), (10.0, 15.0), (40.0, 32.5), (6.0, -1.0) })
            Assert.Equal(Ground(before, x, y), Ground(turned, -y, x), 6);
        Assert.All(Terrains.Breaklines(turned).SelectMany(l => l), p => Assert.InRange(p.X, -50.001, 3.001));
        f.Session.Undo();
        // Mirrored across x = 60: the ground at (x, y) is now at (120 - x, y).
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(before.Id), ["op"] = "mirror", ["a"] = J(60, 0), ["b"] = J(60, 10) });
        var mirrored = TheTerrain(f);
        foreach (var (x, y) in new[] { (10.0, 0.0), (10.0, 15.0), (40.0, 32.5), (6.0, -1.0) })
            Assert.Equal(Ground(before, x, y), Ground(mirrored, 120 - x, y), 6);
        f.Session.Undo();
        // Copied 100 m east: the copy's contours and boundary are there, the original stays, and only the original is
        // the contours' terrain (converting them again rebuilds that one).
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(before.Id), ["op"] = "copy", ["by"] = J(100, 0) });
        var terrains = f.Model.OfClass(IfcClass.GeographicElement).Where(Terrains.IsTerrain).ToList();
        Assert.Equal(2, terrains.Count);
        var copy = terrains.Single(t => t.Id != before.Id);
        Assert.True(ModelCompare.Same(before, f.Model.Get(before.Id)!));
        Assert.All(Terrains.Breaklines(copy).SelectMany(l => l), p => Assert.InRange(p.X, 100 - 1e-9, 150 + 1e-9));
        Assert.Equal(Terrains.BoundaryOutline(before).Select(p => p + new Vec2(100, 0)), Terrains.BoundaryOutline(copy));
        Assert.Equal(Ground(before, 40, 32.5), Ground(copy, 140, 32.5), 6);
        Assert.Null(copy.Attrs[TerrainFromContours.FromKey]);
    }
}
