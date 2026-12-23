using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Straight lofts (the Sagrada Família stress test's findings 6, 7 and 8; decisions 4351-4354): a straight loft is a ruled surface,
/// its warped sides laid in pieces by the one rule for curves (<see cref="Chords"/>) as a twisted extrusion's are; <c>match: "index"</c>
/// keeps the profiles' corners as given (a ruled hyperboloid); a loft whose profiles cross or fold back is refused, and one that
/// comes out open is never kept silently.
/// </summary>
public sealed class LoftRuledTests(ITestOutputHelper output)
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }
    static JsonArray Pts(IEnumerable<Vec2> pts) => new([.. pts.Select(p => (JsonNode)J(Math.Round(p.X, 9), Math.Round(p.Y, 9)))]);

    static IEnumerable<Solid> Solids(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Select(p => p.Solid);
    static double Volume(Fixture f, string id) => Solids(f, id).Sum(Measure.Volume);
    static int Triangles(Fixture f, string id) => Solids(f, id).Sum(s => Tessellator.Tessellate(s).Indices.Length / 3);
    static int Open(Fixture f, string id) => Solids(f, id).Sum(Measure.OpenEdges);

    static string Part(Fixture f, params JsonObject[] bodies)
    {
        var part = (string)f.Run("studio.createPart", O(("name", "Part"), ("def", O(("bodies", new JsonArray([.. bodies]))))))!["id"]!;
        return (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!;
    }

    /// <summary>The triangles of the solids' tessellation, in metres.</summary>
    static List<(Vec3 A, Vec3 B, Vec3 C)> Tris(Fixture f, string id)
    {
        var o = new List<(Vec3, Vec3, Vec3)>();
        foreach (var s in Solids(f, id))
        {
            var m = Tessellator.Tessellate(s);
            Vec3 P(int i) => new(m.Positions[3 * i], m.Positions[3 * i + 1], m.Positions[3 * i + 2]);
            for (var t = 0; t + 2 < m.Indices.Length; t += 3) o.Add((P(m.Indices[t]), P(m.Indices[t + 1]), P(m.Indices[t + 2])));
        }
        return o;
    }

    /// <summary>The highest point of the mesh straight above (x, y).</summary>
    static double TopAt(Fixture f, string id, double x, double y)
    {
        var best = double.NegativeInfinity;
        foreach (var (a, b, c) in Tris(f, id))
        {
            var d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (Math.Abs(d) < 1e-12) continue;
            var l1 = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d;
            var l2 = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d;
            var l3 = 1 - l1 - l2;
            if (l1 < -1e-9 || l2 < -1e-9 || l3 < -1e-9) continue;
            best = Math.Max(best, l1 * a.Z + l2 * b.Z + l3 * c.Z);
        }
        return best;
    }

    /// <summary>The farthest the mesh's cut by the level plane at <paramref name="z"/> reaches from the z axis.</summary>
    static double RadiusAt(Fixture f, string id, double z)
    {
        var best = 0.0;
        foreach (var (a, b, c) in Tris(f, id))
            foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
            {
                if ((p.Z - z) * (q.Z - z) > 0 || Math.Abs(q.Z - p.Z) < 1e-12) continue;
                var t = (z - p.Z) / (q.Z - p.Z);
                var at = p + (q - p) * t;
                best = Math.Max(best, Math.Sqrt(at.X * at.X + at.Y * at.Y));
            }
        return best;
    }

    // Finding 6's hypar z = 3·(x/3.75)·(y/3.75): a thin band at x = 0 lofted to one leaning across at x = 3.75.
    // Its two bands lined up corner to corner (match "index"): the default lines each up from where the ray east of its middle
    // crosses it, the near end of the first and the middle of the leaning one's long side, a quarter of the way round apart.
    static JsonObject Hypar(string? match = "index") => O(("name", "Hypar"), ("op", "loft"), ("plane", "yz"), ("match", match),
        ("points", Pts([new(-3.75, -0.25), new(3.75, -0.25), new(3.75, 0), new(-3.75, 0)])),
        ("profiles", J(O(("plane", "yz"), ("points", Pts([new(-3.75, -3.25), new(3.75, 2.75), new(3.75, 3), new(-3.75, -3)])), ("offset", J(3.75, 0, 0))))));

    [Fact]
    public void A_straight_loft_is_a_ruled_surface()
    {
        var f = F();
        var id = Part(f, Hypar());
        static double Saddle(double x, double y) => 3 * (x / 3.75) * (y / 3.75);
        foreach (var (x, y) in new[] { (1.875, 1.875), (0.9375, 0.9375), (2.8125, -1.875), (1.875, -3) })
        {
            var top = TopAt(f, id, x, y);
            output.WriteLine($"top at ({x}, {y}): {top:0.0000} m, the saddle {Saddle(x, y):0.0000} m, off by {Math.Abs(top - Saddle(x, y)) * 1000:0.0} mm");
            Assert.InRange(Math.Abs(top - Saddle(x, y)), 0, 2 * Chords.Tolerance);
        }
        Assert.Equal(0, Open(f, id));
        // Its volume is the band's area times its length: every slice across x is the same thin band, sheared (Cavalieri).
        Assert.InRange(Volume(f, id) / (7.5 * 0.25 * 3.75), 0.999, 1.001);
        var byLength = Part(f, Hypar("length"));
        output.WriteLine($"hypar: {Triangles(f, id):N0} triangles; matched by length {Math.Abs(TopAt(f, byLength, 1.875, 1.875) - 0.75) * 1000:0.0} mm off, {Triangles(f, byLength):N0} triangles");
    }

    [Fact]
    public void A_prism_like_loft_keeps_its_triangles()
    {
        // A loft whose sides are flat (a square to a smaller one above, a frustum; the same square, a prism) matched by length is laid
        // as before: 188 triangles, its outlines matched at 48 shares and its corners (the count before the ruled laying, decision 4351),
        // as an older project's lofts keep (decision 4354). Left to its default it is matched corner to corner, its four corners each
        // having one to go to: the same solid in its 12 triangles.
        var f = F();
        List<Vec2> Sq(double h) => [new(-h, -h), new(h, -h), new(h, h), new(-h, h)];
        JsonObject Body(string name, double top, string? match) => O(("name", name), ("op", "loft"), ("match", match), ("points", Pts(Sq(1))), ("profiles", J(O(("points", Pts(Sq(top))), ("offset", J(0, 0, 2))))));
        var frustum = Part(f, Body("F", 0.5, "length"));
        var prism = Part(f, Body("P", 1, "length"));
        output.WriteLine($"frustum {Triangles(f, frustum)} triangles, prism {Triangles(f, prism)}");
        Assert.Equal(188, Triangles(f, frustum));
        Assert.Equal(188, Triangles(f, prism));
        var byIndex = Part(f, Body("I", 0.5, "index"));
        Assert.Equal(12, Triangles(f, byIndex));
        Assert.Equal(0, Open(f, frustum) + Open(f, prism));
        foreach (var (top, byLength) in new[] { (0.5, frustum), (1.0, prism) })
        {
            var auto = Part(f, Body("A", top, null));
            Assert.Equal(12, Triangles(f, auto));
            Assert.Equal(Volume(f, byLength), Volume(f, auto), 9);
            Assert.Equal(0, Open(f, auto));
        }
    }

    static List<Vec2> Ring(int n, double r, double turnDeg) =>
        [.. Enumerable.Range(0, n).Select(k => { var a = 2 * Math.PI * k / n + turnDeg * Math.PI / 180; return new Vec2(r * Math.Cos(a), r * Math.Sin(a)); })];

    [Theory]
    [InlineData(7.5)]
    [InlineData(37.5)]
    [InlineData(67.5)]
    public void A_loft_matched_by_index_is_a_ruled_hyperboloid(double theta)
    {
        // Finding 7: two 24-gons of 3 m, 6 m apart, the top one turned θ: its rulings join corner i to corner i, the waist R·cos(θ/2).
        var f = F();
        JsonObject Body(string? match) => O(("name", "H"), ("op", "loft"), ("points", Pts(Ring(24, 3, 0))), ("match", match),
            ("profiles", J(O(("plane", "xy"), ("points", Pts(Ring(24, 3, theta))), ("offset", J(0, 0, 6))))));
        var byIndex = Part(f, Body("index"));
        var waist = RadiusAt(f, byIndex, 3);
        var want = 3 * Math.Cos(theta / 2 * Math.PI / 180);
        var matched = Part(f, Body("length"));
        output.WriteLine($"θ {theta}°: waist by index {waist:0.0000} m, R·cos(θ/2) {want:0.0000} m; matched by length {RadiusAt(f, matched, 3):0.0000} m; {Triangles(f, byIndex):N0} triangles");
        Assert.InRange(Math.Abs(waist - want), 0, 2 * Chords.Tolerance);
        Assert.Equal(0, Open(f, byIndex));
    }

    [Fact]
    public void A_loft_by_index_needs_as_many_corners_on_every_profile()
    {
        var f = F();
        var e = Assert.Throws<CommandException>(() => Part(f, O(("name", "H"), ("op", "loft"), ("points", Pts(Ring(24, 3, 0))), ("match", "index"),
            ("profiles", J(O(("points", Pts(Ring(12, 3, 0))), ("offset", J(0, 0, 6))))))));
        Assert.Contains("corners", e.Message);
        Assert.Throws<CommandException>(() => Part(f, O(("name", "H"), ("op", "loft"), ("points", Pts(Ring(4, 3, 0))), ("match", "nearest"),
            ("profiles", J(O(("points", Pts(Ring(4, 3, 0))), ("offset", J(0, 0, 6))))))));
    }

    [Fact]
    public void A_studio_loft_takes_match_by_index()
    {
        var f = F();
        // Two storeys 3 m apart, a ring on each, the top one turned 37.5°.
        var (s1, s2) = ((string)f.Run("storey.create", [])!["id"]!, (string)f.Run("storey.create", [])!["id"]!);
        string Draw(string storey, double turn) => (string)f.Run("drafting.draw", O(("viewId", (string)f.Run("view.create", O(("kind", "plan"), ("storeyId", storey)))!["id"]!),
            ("shape", O(("type", "polyline"), ("pts", Pts(Ring(24, 3, turn))), ("closed", true)))))!["ids"]![0]!;
        var (low, high) = (Draw(s1, 0), Draw(s2, 37.5));
        var id = (string)f.Run("studio.loft", O(("profileId", low), ("profileIds", J(low, high)), ("match", "index")))!["id"]!;
        var z0 = Solids(f, id).SelectMany(s => s.Vertices).Min(p => p.Z);
        Assert.Equal(3 * Math.Cos(37.5 / 2 * Math.PI / 180), RadiusAt(f, id, z0 + 1.5), 2);
        Assert.Equal("index", (string?)f.Model.Get(id)!.Attrs["match"]);
    }

    [Fact]
    public void A_loft_whose_profiles_fold_back_is_refused()
    {
        // Finding 8: the Schools' roof, its profiles placed at the body's offset and their own again, went back over itself and came out open.
        var f = F();
        List<Vec2> Band() => [new(-2, 0), new(2, 0), new(2, 0.2), new(-2, 0.2)];
        JsonObject At(double x) => O(("plane", "yz"), ("points", Pts(Band())), ("offset", J(x, 0, 0)));
        var e = Assert.Throws<CommandException>(() => Part(f, O(("name", "Roof"), ("op", "loft"), ("plane", "yz"), ("points", Pts(Band())), ("profiles", J(At(2), At(1), At(3))))));
        output.WriteLine(e.Message);
        Assert.Contains("folds back", e.Message);
        // Two profiles that cross each other (a fan through its own axis) are refused as well.
        var c = Assert.Throws<CommandException>(() => Part(f, O(("name", "Fan"), ("op", "loft"), ("plane", "yz"), ("points", Pts([new(-1, 0), new(3, 0), new(3, 1), new(-1, 1)])),
            ("profiles", J(O(("plane", "xz"), ("points", Pts([new(-1, 0), new(3, 0), new(3, 1), new(-1, 1)]))))))));
        output.WriteLine(c.Message);
        Assert.Contains("cross", c.Message);
        // Going on the same way, it is built, closed.
        var ok = Part(f, O(("name", "Roof"), ("op", "loft"), ("plane", "yz"), ("points", Pts(Band())), ("profiles", J(At(1), At(2), At(3)))));
        Assert.Equal(0, Open(f, ok));
    }

    [Fact]
    public void An_inline_profile_s_offset_is_from_the_body_s()
    {
        var f = F();
        List<Vec2> Sq(double h) => [new(-h, -h), new(h, -h), new(h, h), new(-h, h)];
        var id = Part(f, O(("name", "B"), ("op", "loft"), ("offset", J(0, 0, 1)), ("points", Pts(Sq(1))), ("profiles", J(O(("points", Pts(Sq(0.5))), ("offset", J(0, 0, 2)))))));
        var zs = Solids(f, id).SelectMany(s => s.Vertices).Select(p => p.Z).ToList();
        Assert.Equal(1, zs.Min(), 6);
        Assert.Equal(3, zs.Max(), 6);
    }

    [Fact]
    public void A_many_profile_loft_stays_light()
    {
        // A roof like the Schools' (Gaudí's conoid): 25 straight bands across, each tilted by a sine wave along the roof.
        var f = F();
        var profiles = new JsonArray();
        for (var i = 1; i < 25; i++)
        {
            var x = i * 0.5;
            var tilt = 0.6 * Math.Sin(x / 12 * 4 * Math.PI);
            profiles.Add(O(("plane", "yz"), ("points", Pts([new(-5, -tilt), new(5, tilt), new(5, tilt + 0.1), new(-5, -tilt + 0.1)])), ("offset", J(x, 0, 0))));
        }
        JsonObject Roof(string? match) => O(("name", "Roof"), ("op", "loft"), ("plane", "yz"), ("match", match), ("points", Pts([new(-5, 0), new(5, 0), new(5, 0.1), new(-5, 0.1)])), ("profiles", profiles.DeepClone()));
        var id = Part(f, Roof("index"));
        var byLength = Part(f, Roof("length"));
        output.WriteLine($"Schools-like roof (25 profiles): by index {Triangles(f, id):N0} triangles, {Open(f, id)} open edges; by length {Triangles(f, byLength):N0} triangles, {Open(f, byLength)} open edges");
        Assert.Equal(0, Open(f, id));
        // Each band is a ruled surface through two lines: the top's middle between two profiles is the saddle's.
        var (x0, x1) = (6.0, 6.5);
        var (t0, t1) = (0.6 * Math.Sin(x0 / 12 * 4 * Math.PI), 0.6 * Math.Sin(x1 / 12 * 4 * Math.PI));
        var y = 2.5;
        var want = 0.1 + (t0 + t1) / 2 * y / 5;
        Assert.InRange(Math.Abs(TopAt(f, id, (x0 + x1) / 2, y) - want), 0, 2 * Chords.Tolerance);
        output.WriteLine($"its top between two profiles off the ruled surface by {Math.Abs(TopAt(f, id, (x0 + x1) / 2, y) - want) * 1000:0.0} mm by index, {Math.Abs(TopAt(f, byLength, (x0 + x1) / 2, y) - want) * 1000:0.0} mm by length");
        Assert.True(Triangles(f, id) < 20_000, $"{Triangles(f, id)} triangles");
    }

    // Decision 4354, the user's option B: a loft left to its default matches its profiles corner to corner when every one has as many
    // corners drawn the same way round, else by length as before; an older project's lofts are written by length when it opens.

    [Fact]
    public void A_hypar_with_no_match_is_built_corner_to_corner()
    {
        var f = F();
        var (auto, byIndex, byLength) = (Part(f, Hypar(null)), Part(f, Hypar("index")), Part(f, Hypar("length")));
        output.WriteLine($"hypar left to its default: {Triangles(f, auto):N0} triangles, {Math.Abs(TopAt(f, auto, 1.875, 1.875) - 0.75) * 1000:0.0} mm off; by index {Triangles(f, byIndex):N0}; by length {Triangles(f, byLength):N0}, {Math.Abs(TopAt(f, byLength, 1.875, 1.875) - 0.75) * 1000:0.0} mm off");
        Assert.Equal(Tris(f, byIndex), Tris(f, auto));
        Assert.InRange(Math.Abs(TopAt(f, auto, 1.875, 1.875) - 0.75), 0, 2 * Chords.Tolerance);
        Assert.NotEqual(Triangles(f, byLength), Triangles(f, auto));
    }

    [Fact]
    public void A_many_band_roof_with_no_match_is_built_corner_to_corner()
    {
        var f = F();
        var profiles = new JsonArray();
        for (var i = 1; i < 25; i++)
        {
            var x = i * 0.5;
            var tilt = 0.6 * Math.Sin(x / 12 * 4 * Math.PI);
            profiles.Add(O(("plane", "yz"), ("points", Pts([new(-5, -tilt), new(5, tilt), new(5, tilt + 0.1), new(-5, -tilt + 0.1)])), ("offset", J(x, 0, 0))));
        }
        JsonObject Roof(string? match) => O(("name", "Roof"), ("op", "loft"), ("plane", "yz"), ("match", match), ("points", Pts([new(-5, 0), new(5, 0), new(5, 0.1), new(-5, 0.1)])), ("profiles", profiles.DeepClone()));
        var (auto, byIndex, byLength) = (Part(f, Roof(null)), Part(f, Roof("index")), Part(f, Roof("length")));
        output.WriteLine($"Schools-like roof left to its default: {Triangles(f, auto):N0} triangles (by index {Triangles(f, byIndex):N0}, by length {Triangles(f, byLength):N0})");
        Assert.Equal(Tris(f, byIndex), Tris(f, auto));
        Assert.Equal(0, Open(f, auto));
        Assert.True(Triangles(f, auto) < 20_000, $"{Triangles(f, auto)} triangles");
    }

    [Fact]
    public void A_loft_of_different_corners_is_matched_by_length_as_before()
    {
        var f = F();
        JsonObject Body(string? match) => O(("name", "H"), ("op", "loft"), ("points", Pts(Ring(24, 3, 0))), ("match", match),
            ("profiles", J(O(("points", Pts(Ring(12, 2, 10))), ("offset", J(0, 0, 6))))));
        var (auto, byLength) = (Part(f, Body(null)), Part(f, Body("length")));
        Assert.Equal(Tris(f, byLength), Tris(f, auto));
    }

    [Fact]
    public void A_loft_of_as_many_corners_drawn_opposite_ways_is_matched_by_length()
    {
        // Corner to corner would need one of them turned over, and which of its corners comes first is a guess: by length, as before.
        var f = F();
        var top = Ring(4, 0.5, 0);
        top.Reverse();
        JsonObject Body(string? match) => O(("name", "R"), ("op", "loft"), ("points", Pts(Ring(4, 1, 0))), ("match", match),
            ("profiles", J(O(("points", Pts(top)), ("offset", J(0, 0, 2))))));
        var (auto, byLength) = (Part(f, Body(null)), Part(f, Body("length")));
        Assert.Equal(Tris(f, byLength), Tris(f, auto));
        Assert.Throws<CommandException>(() => Part(f, Body("index")));
    }

    [Fact]
    public void An_older_project_keeps_its_lofts_shapes()
    {
        // A project saved before decision 4354: a part's loft body and a Studio solid lofted between two rings, neither with a match.
        var f = F();
        var (s1, s2) = ((string)f.Run("storey.create", [])!["id"]!, (string)f.Run("storey.create", [])!["id"]!);
        string Draw(string storey, double turn) => (string)f.Run("drafting.draw", O(("viewId", (string)f.Run("view.create", O(("kind", "plan"), ("storeyId", storey)))!["id"]!),
            ("shape", O(("type", "polyline"), ("pts", Pts(Ring(24, 3, turn))), ("closed", true)))))!["ids"]![0]!;
        var (low, high) = (Draw(s1, 0), Draw(s2, 37.5));
        var solid = (string)f.Run("studio.loft", O(("profileId", low), ("profileIds", J(low, high))))!["id"]!;
        var part = Part(f, Hypar(null));
        Assert.Null(f.Model.Get(solid)!.Attrs["match"]);
        // As the older build made them: by length.
        var g = F();
        var content = (f.Model.Entities.ToList(), f.Model.Relations.ToList());
        var project = Spatial.Project(f.Model)!;
        Assert.Equal(ProjectRevs.LoftMatch, (int)Json.Number(project.Attrs[ProjectRevs.LoftMatchKey])!);
        var unmarked = project.CloneAttrs();
        unmarked.Remove(ProjectRevs.LoftMatchKey);
        var old = content.Item1.Select(e => e.Id == project.Id ? e.With(attrs: unmarked) : e).ToList();
        // The same lofts asked by length, as the older build made them.
        var h = F();
        h.Session.Load(content.Item1.Select(e => e.Id == project.Id ? e : Lengthwise(e)).ToList(), content.Item2, null);
        g.Session.Load(old, content.Item2, null);
        Assert.Equal("length", (string?)g.Model.Get(solid)!.Attrs["match"]);
        var type = Parts.TypeOf(g.Model, g.Model.Get(part)!)!;
        Assert.Equal("length", (string?)((JsonArray)Parts.DefOf(type)!["bodies"]!)[0]!["match"]);
        Assert.Equal(ProjectRevs.LoftMatch, (int)Json.Number(Spatial.Project(g.Model)!.Attrs[ProjectRevs.LoftMatchKey])!);
        // Every GlobalId kept, and each mesh as the older build drew it.
        Assert.Equal(content.Item1.Select(e => e.Id).Order(), g.Model.Entities.Select(e => e.Id).Order());
        foreach (var id in new[] { solid, part })
        {
            Assert.Equal(Tris(h, id), Tris(g, id));
            Assert.NotEqual(Tris(f, id), Tris(g, id));
        }
        // A project made by this build opens as it is, its lofts left to their default.
        var n = F();
        n.Session.Load(content.Item1, content.Item2, null);
        Assert.Null(n.Model.Get(solid)!.Attrs["match"]);
        Assert.Equal(Tris(f, solid), Tris(n, solid));
    }

    /// <summary>A loft written by length, a Studio solid's or a part's bodies'.</summary>
    static Entity Lengthwise(Entity e)
    {
        if (e.Str("operation") == "loft") { var a = e.CloneAttrs(); a["match"] = "length"; return e.With(attrs: a); }
        if (Parts.DefOf(e) is { } def && e.Class == Parts.TypeClass)
        {
            var d = (JsonObject)def.DeepClone();
            foreach (var b in ((JsonArray)d["bodies"]!).OfType<JsonObject>()) if ((string?)b["op"] == "loft") b["match"] = "length";
            var a = e.CloneAttrs();
            a["def"] = d;
            return e.With(attrs: a);
        }
        return e;
    }
}
