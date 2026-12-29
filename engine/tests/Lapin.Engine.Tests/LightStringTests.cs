using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Christmas model's gap 3: sphere and torus part bodies (by the chord rule, closed), and a light string, copies of a part
/// along a path (points, an element, a spiral), by spacing or count, sagging between supports, kept as one array that
/// regenerates with its copies' ids and GlobalIds.
/// </summary>
public sealed class LightStringTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonArray P(double x, double y, double z) => J(x, y, z);

    static string Part(Fixture f, string name, JsonObject body)
    {
        body["name"] = name;
        var def = new JsonObject { ["ifcClass"] = "IfcFurnishingElement", ["sketches"] = new JsonArray(), ["bodies"] = J(body) };
        return (string)f.Run("studio.createPart", new JsonObject { ["name"] = name, ["def"] = def })!["id"]!;
    }

    static string Bulb(Fixture f, string name = "Bulb", double r = 0.02) => Part(f, name, new JsonObject { ["op"] = "sphere", ["radius"] = r });

    static string Place(Fixture f, string part, double x, double y, double z) =>
        (string)f.Run("studio.placePart", new JsonObject { ["typeId"] = part, ["storeyId"] = f.Storey, ["at"] = J(x, y), ["z"] = z })!["id"]!;

    static Solid Body(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Single().Solid;

    static Vec3 Centre(Fixture f, string id)
    {
        var b = f.Bounds(id);
        return (b.Min + b.Max) * 0.5;
    }

    static List<string> Ids(JsonNode? r) => ((JsonArray)r!["ids"]!).Select(x => (string)x!).ToList();

    // ------------------------------------------------------------ sphere and torus

    [Theory]
    [InlineData(0.02)]
    [InlineData(1.0)]
    public void A_sphere_body_is_closed_and_as_fine_as_the_chord_rule(double r)
    {
        var f = F();
        var id = Place(f, Bulb(f, r: r), 0, 0, 1);
        var s = Body(f, id);
        Assert.Equal(0, Measure.OpenEdges(s));
        var n = Chords.Circle(r);
        var lat = Math.Max(4, n / 2);
        Assert.Equal(2 * n * (lat - 1), Measure.Triangles(s).Count());
        Assert.Equal(4.0 / 3 * Math.PI * r * r * r, Measure.Volume(s), 4.0 / 3 * Math.PI * r * r * r * 0.03);
        // Centred on the part's point, its z.
        var c = Centre(f, id);
        // Within the chord rule's millimetre (an odd count of sides leaves the box a hair off the centre).
        Assert.Equal(1.0, c.Z, 6);
        Assert.Equal(0.0, c.X, 0.001);
    }

    [Fact]
    public void A_torus_body_is_closed_lies_on_its_axis_and_follows_the_chord_rule()
    {
        var f = F();
        var ring = Part(f, "Wreath", new JsonObject { ["op"] = "torus", ["radius"] = 0.2, ["tube"] = 0.05, ["axis"] = "y" });
        var id = Place(f, ring, 0, 0, 1.5);
        var s = Body(f, id);
        Assert.Equal(0, Measure.OpenEdges(s));
        Assert.Equal(2 * Chords.Circle(0.25) * Chords.Circle(0.05), Measure.Triangles(s).Count());
        var (lo, hi) = f.Bounds(id);
        // About y: standing in the x-z plane, 0.5 across, 0.1 thick along y, centred at z 1.5.
        Assert.Equal(0.5, hi.X - lo.X, 3);
        Assert.Equal(0.5, hi.Z - lo.Z, 3);
        Assert.Equal(0.1, hi.Y - lo.Y, 3);
        Assert.Equal(1.5, (lo.Z + hi.Z) / 2, 6);
        Assert.Equal(2 * Math.PI * Math.PI * 0.2 * 0.05 * 0.05, Measure.Volume(s), 0.03 * 2 * Math.PI * Math.PI * 0.2 * 0.05 * 0.05);
    }

    [Fact]
    public void A_torus_wider_than_its_ring_is_refused()
    {
        var f = F();
        Assert.ThrowsAny<Exception>(() => Part(f, "Bad", new JsonObject { ["op"] = "torus", ["radius"] = 0.1, ["tube"] = 0.2 }));
    }

    [Fact]
    public void The_parts_editor_adds_a_sphere_by_a_formula_of_the_parameters()
    {
        var f = F();
        var part = Bulb(f);
        f.Run("studio.addPartParam", new JsonObject { ["partId"] = part, ["param"] = new JsonObject { ["key"] = "R", ["kind"] = "length", ["default"] = 0.05 } });
        var r = f.Run("studio.addPartPrimitive", new JsonObject { ["partId"] = part, ["shape"] = "sphere", ["radius"] = "=R", ["offset"] = J(0, 0, 0.2), ["mode"] = "join" });
        Assert.Equal("Body 2", (string?)r!["name"]);
        var id = Place(f, part, 0, 0, 0);
        var (lo, hi) = f.Bounds(id);
        Assert.Equal(0.25, hi.Z, 3);
        Assert.Equal(-0.02, lo.Z, 3);
    }

    // ------------------------------------------------------------ the light string

    static JsonObject Str(string part, params JsonArray[] points) => new() { ["typeId"] = part, ["points"] = J([.. points]) };

    [Fact]
    public void A_string_by_count_shares_the_path_out()
    {
        var f = F();
        var a = Str(Bulb(f), P(0, 0, 2), P(10, 0, 2));
        a["count"] = 11;
        var r = f.Run("studio.lightString", a);
        var ids = Ids(r);
        Assert.Equal(11, ids.Count);
        var xs = ids.Select(id => Centre(f, id)).OrderBy(p => p.X).ToList();
        for (var i = 0; i < 11; i++) { Assert.Equal(i, xs[i].X, 6); Assert.Equal(2, xs[i].Z, 6); }
    }

    [Fact]
    public void A_string_by_spacing_puts_as_many_as_fit()
    {
        var f = F();
        var a = Str(Bulb(f), P(0, 0, 2), P(3.2, 0, 2));
        a["spacing"] = 0.5;
        var ids = Ids(f.Run("studio.lightString", a));
        Assert.Equal(7, ids.Count);
        Assert.Equal(3.0, ids.Max(id => Centre(f, id).X), 6);
    }

    [Theory]
    [InlineData("catenary")]
    [InlineData("parabola")]
    public void A_sagging_string_hangs_its_depth_at_mid_span(string shape)
    {
        var f = F();
        var a = Str(Bulb(f), P(0, 0, 3), P(4, 0, 3));
        (a["count"], a["sag"], a["sagShape"]) = (41, 0.3, shape);
        var ids = Ids(f.Run("studio.lightString", a));
        var pts = ids.Select(id => Centre(f, id)).OrderBy(p => p.X).ToList();
        var low = pts.MinBy(p => p.Z);
        Assert.Equal(2.7, low.Z, 3);
        Assert.Equal(2.0, low.X, 3);
        Assert.Equal(3.0, pts[0].Z, 6);
        Assert.Equal(3.0, pts[^1].Z, 6);
    }

    [Fact]
    public void Scallops_hang_between_hooks_every_given_distance()
    {
        var f = F();
        var wall = f.Wall(0, 0, 10, 0, height: 1.2);
        Assert.Equal(1.2, f.Bounds(wall).Max.Z, 6);
        var a = Str(Bulb(f), P(0, -0.2, 1.2), P(10, -0.2, 1.2));
        (a["spacing"], a["sag"], a["sagEvery"], a["cable"]) = (0.125, 0.12, 2.5, 0.004);
        var ids = Ids(f.Run("studio.lightString", a));
        var pts = ids.Select(id => Centre(f, id)).ToList();
        // At each hook (every 2.5 m) a bulb at the top; between them one 12 cm down.
        Assert.True(pts.Count > 70);
        Assert.Equal(1.08, pts.Min(p => p.Z), 2);
        Assert.Equal(1.2, pts.Max(p => p.Z), 6);
        Assert.All(pts, p => Assert.Equal(-0.2, p.Y, 6));
        // The 3D view draws each copy by its instance's placement: where its own body is.
        foreach (var id in ids)
        {
            var xf = f.Session.Geometry(id)!.Instance!.Xf;
            var c = Centre(f, id);
            Assert.True(Math.Abs(xf[9] - c.X) + Math.Abs(xf[10] - c.Y) + Math.Abs(xf[11] - c.Z) < 1e-6, $"instance at {xf[9]}, {xf[10]}, {xf[11]}, body at {c}");
        }
        var lows = pts.Where(p => p.Z < 1.085).Select(p => p.X).ToList();
        Assert.Contains(lows, x => Math.Abs(x - 1.25) < 0.2);
        Assert.Contains(lows, x => Math.Abs(x - 8.75) < 0.2);
    }

    [Fact]
    public void A_spiral_turns_round_a_cone()
    {
        var f = F();
        var a = new JsonObject
        {
            ["typeId"] = Bulb(f), ["count"] = 200,
            ["spiral"] = new JsonObject { ["center"] = J(5, 5), ["z"] = 1, ["height"] = 4, ["turns"] = 7, ["radius"] = 1.2, ["radiusTop"] = 0.2 },
        };
        var ids = Ids(f.Run("studio.lightString", a));
        Assert.Equal(200, ids.Count);
        var pts = ids.Select(id => Centre(f, id)).OrderBy(p => p.Z).ToList();
        double R(Vec3 p) => Math.Sqrt((p.X - 5) * (p.X - 5) + (p.Y - 5) * (p.Y - 5));
        Assert.Equal(1.2, R(pts[0]), 3);
        Assert.Equal(0.2, R(pts[^1]), 3);
        Assert.Equal(1.0, pts[0].Z, 3);
        Assert.Equal(5.0, pts[^1].Z, 3);
        // Seven turns: the angle travelled from the bottom to the top.
        var turned = 0.0;
        for (var i = 1; i < pts.Count; i++)
        {
            var d = Math.Atan2(pts[i].Y - 5, pts[i].X - 5) - Math.Atan2(pts[i - 1].Y - 5, pts[i - 1].X - 5);
            turned += Math.IEEERemainder(d, 2 * Math.PI);
        }
        Assert.Equal(7.0, turned / (2 * Math.PI), 2);
    }

    [Fact]
    public void A_string_climbs_a_sloping_path()
    {
        var f = F();
        var a = Str(Bulb(f), P(0, 0, 2), P(0, 4, 6));
        a["count"] = 9;
        var pts = Ids(f.Run("studio.lightString", a)).Select(id => Centre(f, id)).OrderBy(p => p.Z).ToList();
        for (var i = 0; i < 9; i++) { Assert.Equal(0.5 * i, pts[i].Y, 6); Assert.Equal(2 + 0.5 * i, pts[i].Z, 6); }
    }

    [Fact]
    public void Changed_the_string_regenerates_keeping_its_copies_and_their_global_ids()
    {
        var f = F();
        var a = Str(Bulb(f), P(0, 0, 2), P(10, 0, 2));
        a["count"] = 11;
        var r = f.Run("studio.lightString", a)!;
        var ids = Ids(r);
        var gids = ids.ToDictionary(id => id, id => f.Model.Get(id)!.Str("globalId"));
        f.Run("studio.updateLightString", new JsonObject { ["id"] = ids[3], ["count"] = 15, ["sag"] = 0.4 });
        var now = Ids(f.Session.Query("array.of", new JsonObject { ["id"] = ids[0] }));
        Assert.Equal(15, now.Count);
        foreach (var id in ids) { Assert.Contains(id, now); Assert.Equal(gids[id], f.Model.Get(id)!.Str("globalId")); }
        Assert.Equal(1.6, now.Min(id => Centre(f, id).Z), 2);
        // Fewer again: the first eleven's ids kept, the rest gone.
        f.Run("studio.updateLightString", new JsonObject { ["id"] = ids[0], ["count"] = 11 });
        now = Ids(f.Session.Query("array.of", new JsonObject { ["id"] = ids[0] }));
        Assert.Equal(ids.Order(), now.Order());
    }

    [Fact]
    public void A_string_is_one_undo_step()
    {
        var f = F();
        var part = Bulb(f);
        var before = f.Model.Entities.Count();
        var a = Str(part, P(0, 0, 2), P(5, 0, 2));
        (a["spacing"], a["cable"]) = (0.25, 0.003);
        f.Run("studio.lightString", a);
        Assert.True(f.Model.Entities.Count() > before + 20);
        f.Session.Undo();
        Assert.Equal(before, f.Model.Entities.Count());
    }

    [Fact]
    public void Every_copy_is_an_instance_of_the_one_shared_body()
    {
        var f = F();
        var a = Str(Bulb(f), P(0, 0, 2), P(3, 0, 3), P(6, 0, 2));
        (a["spacing"], a["sag"]) = (0.2, 0.2);
        var ids = Ids(f.Run("studio.lightString", a));
        var body = f.Session.Geometry(ids[0])!.Instance!.Body;
        foreach (var id in ids)
        {
            var g = f.Session.Geometry(id)!;
            Assert.NotNull(g.Instance);
            Assert.Equal(body, g.Instance!.Body);
            Assert.Null(f.Model.Get(id)!.Attrs["features"]);
        }
    }

    [Fact]
    public void Several_parts_alternate_along_one_string()
    {
        var f = F();
        var (red, green) = (Bulb(f, "Red"), Bulb(f, "Green"));
        var a = new JsonObject { ["typeIds"] = J(red, green), ["points"] = J(P(0, 0, 2), P(9, 0, 2)), ["count"] = 10 };
        var r = f.Run("studio.lightString", a)!;
        Assert.Equal(2, ((JsonArray)r["arrays"]!).Count);
        var ids = Ids(r);
        Assert.Equal(10, ids.Count);
        var byX = ids.OrderBy(id => Centre(f, id).X).Select(id => f.Model.Get(id)!.Name).ToList();
        for (var i = 0; i < 10; i++) Assert.Equal(i % 2 == 0 ? "Red" : "Green", byX[i]);
        // Changed together: both colours take the new count.
        f.Run("studio.updateLightString", new JsonObject { ["id"] = ids[1], ["count"] = 20 });
        var all = ((JsonArray)r["arrays"]!).SelectMany(x => Ids(f.Session.Query("array.of", new JsonObject { ["id"] = (string)x! }))).ToList();
        Assert.Equal(20, all.Count);
    }

    [Fact]
    public void A_cable_is_a_closed_thin_body_along_the_string_that_follows_it()
    {
        var f = F();
        var a = Str(Bulb(f), P(0, 0, 2), P(4, 0, 2));
        (a["spacing"], a["sag"], a["cable"]) = (0.2, 0.25, 0.003);
        var r = f.Run("studio.lightString", a)!;
        var cable = (string)r["cable"]!;
        var s = Body(f, cable);
        Assert.Equal(0, Measure.OpenEdges(s));
        var (lo, hi) = f.Bounds(cable);
        Assert.Equal(1.75 - 0.003, lo.Z, 3);
        Assert.Equal(4.0, hi.X - lo.X, 0.01);
        f.Run("studio.updateLightString", new JsonObject { ["id"] = cable, ["sag"] = 0.5 });
        Assert.Equal(1.5 - 0.003, f.Bounds(cable).Min.Z, 3);
        f.Run("studio.updateLightString", new JsonObject { ["id"] = cable, ["cable"] = null });
        Assert.Null(f.Model.Get(cable));
    }

    [Fact]
    public void A_string_along_a_3d_path_follows_it_when_it_changes()
    {
        var f = F();
        var path = (string)f.Run("studio.path3d", new JsonObject { ["points"] = J(P(0, 0, 3), P(4, 0, 5)) })!["id"]!;
        var r = f.Run("studio.lightString", new JsonObject { ["typeId"] = Bulb(f), ["along"] = path, ["count"] = 5 })!;
        var ids = Ids(r);
        Assert.Equal(5, ids.Max(id => Centre(f, id).Z), 6);
        f.Run("studio.updatePath3d", new JsonObject { ["id"] = path, ["points"] = J(P(0, 0, 3), P(4, 0, 7)) });
        var now = Ids(f.Session.Query("array.of", new JsonObject { ["id"] = ids[0] }));
        Assert.Equal(ids.Order(), now.Order());
        Assert.Equal(7, now.Max(id => Centre(f, id).Z), 6);
        Assert.Equal(5, now.Select(id => Centre(f, id)).Single(p => Math.Abs(p.X - 2) < 1e-6).Z, 6);
    }

    [Fact]
    public void The_selected_part_is_the_first_copy()
    {
        var f = F();
        var first = Place(f, Bulb(f), 20, 20, 0.5);
        var r = f.Run("studio.lightString", new JsonObject { ["id"] = first, ["points"] = J(P(0, 0, 2), P(2, 0, 2)), ["count"] = 3 })!;
        var ids = Ids(r);
        Assert.Contains(first, ids);
        Assert.Equal(new Vec3(0, 0, 2).X, Centre(f, first).X, 6);
        Assert.Equal(2, Centre(f, first).Z, 6);
    }
}

/// <summary>A string of 500 bulbs, made and regenerated, timed (decision of the Christmas model's gap 3).</summary>
[Collection(Scaling.Serial)]
public sealed class LightStringCostTests
{
    static JsonArray J(params JsonNode?[] v) => new(v);

    [Fact]
    public void A_string_of_500_bulbs_is_made_quickly()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new StudioModule());
        var def = new JsonObject { ["ifcClass"] = "IfcFurnishingElement", ["sketches"] = new JsonArray(), ["bodies"] = J(new JsonObject { ["name"] = "Bulb", ["op"] = "sphere", ["radius"] = 0.02 }) };
        var bulb = (string)f.Run("studio.createPart", new JsonObject { ["name"] = "Bulb", ["def"] = def })!["id"]!;
        // Warm the path once.
        f.Run("studio.lightString", new JsonObject { ["typeId"] = bulb, ["points"] = J(J(0, -5, 1), J(1, -5, 1)), ["count"] = 5 });
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var r = f.Run("studio.lightString", new JsonObject
        {
            ["typeId"] = bulb, ["count"] = 500,
            ["spiral"] = new JsonObject { ["center"] = J(0, 0), ["z"] = 0.5, ["height"] = 4, ["turns"] = 7, ["radius"] = 1.1, ["radiusTop"] = 0.1 },
        })!;
        var made = clock.Elapsed.TotalMilliseconds;
        var ids = ((JsonArray)r["ids"]!).Select(x => (string)x!).ToList();
        Assert.Equal(500, ids.Count);
        clock.Restart();
        f.Run("studio.updateLightString", new JsonObject { ["id"] = ids[0], ["spiral"] = new JsonObject { ["center"] = J(0, 0), ["z"] = 0.5, ["height"] = 4.2, ["turns"] = 6, ["radius"] = 1.2, ["radiusTop"] = 0.1 } });
        var changed = clock.Elapsed.TotalMilliseconds;
        Console.WriteLine($"LIGHTSTRING 500 bulbs: made {made:0} ms, regenerated {changed:0} ms");
        Assert.True(made < 6000, $"500 bulbs took {made:0} ms");
        Assert.True(changed < 6000, $"regenerating 500 bulbs took {changed:0} ms");
        var body = f.Session.Geometry(ids[0])!.Instance!.Body;
        Assert.All(ids, id => Assert.Equal(body, f.Session.Geometry(id)!.Instance!.Body));
    }
}
