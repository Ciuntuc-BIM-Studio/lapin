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
/// Twisted extrusions (the Sagrada Família stress test's findings 4, 5 and 11; decisions 4348-4350): a twist turns about a centre
/// given on the sketch (<c>twistAbout</c>), a Studio solid's extrusion twists and grows as a part's body does, by the same code, and
/// a twist's stations and pieces follow the one rule for curves (<see cref="Chords"/>) instead of a station every 5°.
/// </summary>
public sealed class TwistedExtrusionTests(ITestOutputHelper output)
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }
    static JsonArray Pts(IEnumerable<Vec2> pts) => new([.. pts.Select(p => (JsonNode)J(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]);

    static IEnumerable<Solid> Solids(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Select(p => p.Solid);
    static double Volume(Fixture f, string id) => Solids(f, id).Sum(Measure.Volume);
    static int Triangles(Fixture f, string id) => Solids(f, id).Sum(s => Tessellator.Tessellate(s).Indices.Length / 3);
    static int Open(Fixture f, string id) => Solids(f, id).Sum(Measure.OpenEdges);
    static (Vec3 Min, Vec3 Max) Box(Fixture f, string id)
    {
        var v = Solids(f, id).SelectMany(s => s.Vertices).ToList();
        return (new(v.Min(p => p.X), v.Min(p => p.Y), v.Min(p => p.Z)), new(v.Max(p => p.X), v.Max(p => p.Y), v.Max(p => p.Z)));
    }

    /// <summary>A part of the bodies given (each on its own inline outline in the xy plane), placed at the origin.</summary>
    static string Part(Fixture f, params JsonObject[] bodies)
    {
        var part = (string)f.Run("studio.createPart", O(("name", "Part"), ("def", O(("bodies", new JsonArray([.. bodies]))))))!["id"]!;
        return (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!;
    }

    static string Plan(Fixture f) => (string)f.Run("view.create", O(("kind", "plan"), ("storeyId", f.Storey)))!["id"]!;
    static string Draw(Fixture f, string view, IEnumerable<Vec2> ring) =>
        (string)f.Run("drafting.draw", O(("viewId", view), ("shape", O(("type", "polyline"), ("pts", Pts(ring)), ("closed", true)))))!["ids"]![0]!;

    static List<Vec2> Square(double cx, double cy, double half) => [new(cx - half, cy - half), new(cx + half, cy - half), new(cx + half, cy + half), new(cx - half, cy + half)];
    static double Area(IReadOnlyList<Vec2> r) => Math.Abs(Polygon2.SignedArea(r));

    // The Sagrada notebook's helicoid stair: a ramp 1.1 m wide round a core of 0.35 m, 3.2 m a turn, six turns, 0.2 m thick.
    const double CoreR = 0.35, BandW = 1.1, BandT = 0.2, Pitch = 3.2, Turns = 6;
    static readonly double Ri = CoreR - 0.05, Ro = CoreR + BandW, Hw = BandT / 2 * 2 * Math.PI / Pitch;
    static List<Vec2> Wedge() => [new(Ri * Math.Cos(Hw), -Ri * Math.Sin(Hw)), new(Ro * Math.Cos(Hw), -Ro * Math.Sin(Hw)), new(Ro * Math.Cos(Hw), Ro * Math.Sin(Hw)), new(Ri * Math.Cos(Hw), Ri * Math.Sin(Hw))];
    /// <summary>The notebook's workaround: the wedge and its opposite joined by a strip through the core, one outline whose middle is on the axis.</summary>
    static List<Vec2> DoubleWedge()
    {
        var a = Wedge();
        var (xi, w) = (Ri * Math.Cos(Hw), Ri * Math.Sin(Hw) / 2);
        return [.. a, new(xi, w), new(-xi, w), .. a.Select(p => new Vec2(-p.X, -p.Y)), new(-xi, -w), new(xi, -w)];
    }

    // The notebook's granite column (8 points, Ø 1.40 m): its star, and its first shaft section, the star twisted +11.25° and −11.25° over 6.387 m, intersected.
    static readonly double[] GraniteStar =
    [
        0.49497, 0.29781, 0.49497, 0.40219, 0.48338, 0.44858, 0.44858, 0.48338, 0.40219, 0.49497, 0.29781, 0.49497, 0.24322, 0.50318, 0.18382, 0.52778, 0.13942, 0.56058,
        0.06561, 0.63439, 0.0246, 0.65899, -0.0246, 0.65899, -0.06561, 0.63439, -0.13942, 0.56058, -0.18382, 0.52778, -0.24322, 0.50318, -0.29781, 0.49497, -0.40219, 0.49497,
        -0.44858, 0.48338, -0.48338, 0.44858, -0.49497, 0.40219, -0.49497, 0.29781, -0.50318, 0.24322, -0.52778, 0.18382, -0.56058, 0.13942, -0.63439, 0.06561, -0.65899, 0.0246,
        -0.65899, -0.0246, -0.63439, -0.06561, -0.56058, -0.13942, -0.52778, -0.18382, -0.50318, -0.24322, -0.49497, -0.29781, -0.49497, -0.40219, -0.48338, -0.44858,
        -0.44858, -0.48338, -0.40219, -0.49497, -0.29781, -0.49497, -0.24322, -0.50318, -0.18382, -0.52778, -0.13942, -0.56058, -0.06561, -0.63439, -0.0246, -0.65899,
        0.0246, -0.65899, 0.06561, -0.63439, 0.13942, -0.56058, 0.18382, -0.52778, 0.24322, -0.50318, 0.29781, -0.49497, 0.40219, -0.49497, 0.44858, -0.48338, 0.48338, -0.44858,
        0.49497, -0.40219, 0.49497, -0.29781, 0.50318, -0.24322, 0.52778, -0.18382, 0.56058, -0.13942, 0.63439, -0.06561, 0.65899, -0.0246, 0.65899, 0.0246, 0.63439, 0.06561,
        0.56058, 0.13942, 0.52778, 0.18382, 0.50318, 0.24322,
    ];
    internal static List<Vec2> Star() => [.. Enumerable.Range(0, GraniteStar.Length / 2).Select(i => new Vec2(GraniteStar[2 * i], GraniteStar[2 * i + 1]))];
    const double GraniteH1 = 6.38713, GraniteTwist = 11.25;

    [Fact]
    public void A_twist_turns_about_the_centre_given()
    {
        // A single wedge of the helicoid standing off the axis, twisted about the axis: a helicoid ramp winding round it.
        var f = F();
        var depth = Pitch * Turns;
        var id = Part(f, O(("name", "Ramp"), ("points", Pts(Wedge())), ("depth", depth), ("twist", 360 * Turns), ("twistAbout", J(0, 0))));
        var (min, max) = Box(f, id);
        // Round the axis: the box is the outer circle's (the outer corners at Ro from it), not the wedge's own turned about its middle.
        Assert.InRange(max.X, Ro * 0.995, Ro + 1e-6);
        Assert.InRange(-min.X, Ro * 0.995, Ro + 1e-6);
        Assert.InRange(max.Y, Ro * 0.995, Ro + 1e-6);
        Assert.InRange(-min.Y, Ro * 0.995, Ro + 1e-6);
        // Each slice is the wedge turned: its volume the wedge's area times the depth (Cavalieri), within 0.5 %; closed.
        var exact = Area(Wedge()) * depth;
        Assert.InRange(Volume(f, id) / exact, 0.995, 1.0001);
        Assert.Equal(0, Open(f, id));
        // The default stays: about the middle of the outline's box, the wedge turns on its own (its box far smaller).
        var own = Part(f, O(("name", "Ramp"), ("points", Pts(Wedge())), ("depth", depth), ("twist", 360 * Turns)));
        var mid = (Wedge().Min(p => p.X) + Wedge().Max(p => p.X)) / 2;
        Assert.True(Box(f, own).Max.X < mid + (Ro - Ri) / 2 + 0.2);
        Assert.True(Box(f, own).Min.X > 0);
        // A centre given by formulas, and refused when it is not a point.
        Assert.Throws<CommandException>(() => Part(f, O(("name", "Ramp"), ("points", Pts(Wedge())), ("depth", 1), ("twist", 90), ("twistAbout", 0))));
        output.WriteLine($"single wedge about the axis: {Triangles(f, id):N0} triangles, volume {Volume(f, id) / exact:P3} of exact");
    }

    [Fact]
    public void A_studio_extrusion_twists_and_grows_as_a_part_s_body()
    {
        var f = F();
        var plan = Plan(f);
        var sq = Square(3, 0, 0.5);
        var profile = Draw(f, plan, sq);
        var solid = (string)f.Run("studio.extrude", O(("profileId", profile), ("depth", 3.5), ("twist", 90)))!["id"]!;
        // Twisted, not a straight prism: half way up the square stands at 45°, its corner √½ from its middle.
        var (min, max) = Box(f, solid);
        Assert.Equal(3 + Math.Sqrt(0.5), max.X, 2);
        Assert.InRange(Volume(f, solid) / 3.5, 0.995, 1.0001);
        Assert.Equal(0, Open(f, solid));
        Assert.True(Solids(f, solid).Single().Faces.Length > 6);
        // The same body as a part's twisted extrusion of the same outline, built by the same code.
        var part = Part(f, O(("name", "Body"), ("points", Pts(sq)), ("depth", 3.5), ("twist", 90)));
        Assert.Equal(Volume(f, part), Volume(f, solid), 9);
        Assert.Equal(Triangles(f, part), Triangles(f, solid));
        // Grown to half its size by the top, about the centre given (its corner at the origin stays there all the way up).
        var grown = (string)f.Run("studio.extrude", O(("profileId", Draw(f, plan, Square(0.5, 0.5, 0.5))), ("depth", 2), ("scaleEnd", 0.5), ("twistAbout", J(0, 0))))!["id"]!;
        Assert.Equal((1 + 0.5 + 0.25) / 3 * 2, Volume(f, grown), 6);
        Assert.Equal(0, Box(f, grown).Min.X, 6);
        Assert.Equal(0, Box(f, grown).Min.Y, 6);
        var grownPart = Part(f, O(("name", "Body"), ("points", Pts(Square(0.5, 0.5, 0.5))), ("depth", 2), ("scaleEnd", 0.5), ("twistAbout", J(0, 0))));
        Assert.Equal(Volume(f, grownPart), Volume(f, grown), 9);
        // What an extrusion cannot take is refused, saying why.
        var other = Draw(f, plan, Square(6, 0, 0.5));
        Assert.Contains("sweep", Assert.Throws<CommandException>(() => f.Run("studio.extrude", O(("profileId", other), ("depth", 1), ("rise", 1)))).Message);
        Assert.Contains("sweep", Assert.Throws<CommandException>(() => f.Run("studio.extrude", O(("profileId", other), ("depth", 1), ("turns", 2)))).Message);
        Assert.Throws<CommandException>(() => f.Run("studio.extrude", O(("profileId", other), ("depth", 1), ("scaleEnd", 0))));
        // Twisted with a taper: still one code (the part's).
        var tapered = (string)f.Run("studio.extrude", O(("profileId", other), ("depth", 1), ("twist", 45), ("taper", 5)))!["id"]!;
        var taperedPart = Part(f, O(("name", "Body"), ("points", Pts(Square(6, 0, 0.5))), ("depth", 1), ("twist", 45), ("taper", 5)));
        Assert.Equal(Volume(f, taperedPart), Volume(f, tapered), 9);
        Assert.Equal(0, Open(f, tapered));
    }

    [Fact]
    public void A_twisted_studio_solid_saved_as_a_part_keeps_its_twist()
    {
        var f = F();
        var plan = Plan(f);
        var profile = Draw(f, plan, Square(2, 1, 0.5));
        var solid = (string)f.Run("studio.extrude", O(("profileId", profile), ("depth", 2), ("twist", 60), ("scaleEnd", 0.8)))!["id"]!;
        var was = Volume(f, solid);
        var r = (JsonObject)f.Run("studio.partFromSelection", O(("ids", J(solid)), ("name", "Twisted")))!;
        var placed = (string)r["id"]!;
        Assert.Null(r["fixed"]);
        // Its recipe, not its triangles: twisted about the solid's own middle, given (a turned outline's box is another).
        var body = Parts.DefOf(Parts.TypeOf(f.Model, f.Model.Get(placed)!))!["bodies"]!.AsArray().OfType<JsonObject>().Single();
        Assert.NotNull(body["sketch"]);
        Assert.Equal(60, Math.Abs(Json.Number(body["twist"]) ?? 0), 6);
        Assert.Equal(0.8, Json.Number(body["scaleEnd"]) ?? 0, 6);
        Assert.NotNull(body["twistAbout"]);
        Assert.Equal(was, Volume(f, placed), 6);
    }

    [Fact]
    public void A_twist_s_density_follows_the_chord_rule()
    {
        var f = F();
        // The double helicoid (2,160° over 19.2 m) and the single wedge about the axis that replaces it.
        var depth = Pitch * Turns;
        var dw = Part(f, O(("name", "Helicoids"), ("points", Pts(DoubleWedge())), ("depth", depth), ("twist", 360 * Turns)));
        var exactDw = Area(DoubleWedge()) * depth;
        var single = Part(f, O(("name", "Ramp"), ("points", Pts(Wedge())), ("depth", depth), ("twist", 360 * Turns), ("twistAbout", J(0, 0))));
        // The granite column's first shaft section: the star turned one way and the other, intersected; and one of the two alone.
        var star = Star();
        var one = Part(f, O(("name", "Section 1 +"), ("points", Pts(star)), ("depth", GraniteH1), ("twist", GraniteTwist)));
        var pair = Part(f,
            O(("name", "Section 1 +"), ("points", Pts(star)), ("depth", GraniteH1), ("twist", GraniteTwist)),
            O(("name", "Section 1 -"), ("points", Pts(star)), ("depth", GraniteH1), ("twist", -GraniteTwist), ("mode", "intersect")));
        foreach (var (name, id, exact) in new[] { ("double helicoid", dw, exactDw), ("single wedge about the axis", single, Area(Wedge()) * depth), ("granite star, one twisted section", one, Area(star) * GraniteH1), ("granite shaft section (+/- intersected)", pair, double.NaN) })
        {
            var v = Volume(f, id);
            output.WriteLine($"{name}: {Triangles(f, id):N0} triangles, volume {v:F4} m³{(double.IsNaN(exact) ? "" : $" ({v / exact:P3} of exact)")}, open edges {Open(f, id)}");
            Assert.Equal(0, Open(f, id));
            if (!double.IsNaN(exact)) Assert.InRange(v / exact, 0.995, 1.0001);
        }
        // Lighter than a station every 5° with up to 48 pieces a side (144,992 triangles for the double helicoid).
        Assert.True(Triangles(f, dw) < 100_000, $"{Triangles(f, dw)} triangles");
        // Twisted about a centre far off: its corners run on larger circles, so the stations come closer (the rule by radius and turn).
        Assert.True(Studio.Solids.TwistStations(90, 10) > Studio.Solids.TwistStations(90, 0.5));
        Assert.Equal(Chords.Count(1.45, 2160 * Math.PI / 180), Studio.Solids.TwistStations(2160, 1.45));
        // The user's own count overrides the rule.
        var coarse = Part(f, O(("name", "Helicoids"), ("points", Pts(DoubleWedge())), ("depth", depth), ("twist", 360 * Turns), ("twistSteps", 216)));
        Assert.True(Triangles(f, coarse) < Triangles(f, dw));
        Assert.Equal(0, Open(f, coarse));
        output.WriteLine($"double helicoid at twistSteps 216: {Triangles(f, coarse):N0} triangles, volume {Volume(f, coarse) / exactDw:P3} of exact");
    }

    [Fact]
    public void The_surface_stays_within_the_chord_tolerance_of_the_true_twist()
    {
        // Points of the true twisted surface (each side of the outline turned and raised) lie near the body's faces: within 2 mm for the
        // double helicoid's wedge, the one rule's 1 mm at each corner's helix plus 1 mm across a warped face at most.
        var f = F();
        var sq = Square(0, 0, 0.5);
        var id = Part(f, O(("name", "Body"), ("points", Pts(sq)), ("depth", 3), ("twist", 90)));
        var solid = Solids(f, id).Single();
        var mesh = Tessellator.Tessellate(solid);
        var tris = Enumerable.Range(0, mesh.Indices.Length / 3).Select(t => Enumerable.Range(0, 3).Select(k => { var i = mesh.Indices[3 * t + k]; return new Vec3(mesh.Positions[3 * i], mesh.Positions[3 * i + 1], mesh.Positions[3 * i + 2]); }).ToArray()).ToList();
        var worst = 0.0;
        for (var side = 0; side < 4; side++)
            for (var t = 0.05; t < 1; t += 0.1)
                for (var z = 0.05; z < 3; z += 0.137)
                {
                    var q = sq[side] + (sq[(side + 1) % 4] - sq[side]) * t;
                    var a = Math.PI / 2 * z / 3;
                    var p = new Vec3(q.X * Math.Cos(a) - q.Y * Math.Sin(a), q.X * Math.Sin(a) + q.Y * Math.Cos(a), z);
                    worst = Math.Max(worst, tris.Min(tr => ToTriangle(p, tr[0], tr[1], tr[2])));
                }
        output.WriteLine($"square twisted 90° over 3 m: {tris.Count:N0} triangles, the true surface at most {worst * 1000:F2} mm from them");
        Assert.True(worst < 2 * Chords.Tolerance + 1e-4, $"{worst * 1000:F2} mm");
    }

    /// <summary>The distance from a point to a triangle.</summary>
    static double ToTriangle(Vec3 p, Vec3 a, Vec3 b, Vec3 c)
    {
        Vec3 ab = b - a, ac = c - a, ap = p - a;
        double d1 = Vec3.Dot(ab, ap), d2 = Vec3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return (p - a).Length;
        var bp = p - b; double d3 = Vec3.Dot(ab, bp), d4 = Vec3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return (p - b).Length;
        var vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return (p - (a + ab * (d1 / (d1 - d3)))).Length;
        var cp = p - c; double d5 = Vec3.Dot(ab, cp), d6 = Vec3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return (p - c).Length;
        var vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return (p - (a + ac * (d2 / (d2 - d6)))).Length;
        var va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return (p - (b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6))))).Length;
        var den = 1 / (va + vb + vc);
        return (p - (a + ab * (vb * den) + ac * (vc * den))).Length;
    }
}
