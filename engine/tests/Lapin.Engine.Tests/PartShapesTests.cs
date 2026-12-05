using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Special shapes in the Parts editor (decision 1104): splines and ellipses in its sketches, extrusions that taper and twist, sweeps
/// that twist, grow and rise along paths in space, smooth lofts, and free-form (SubD) bodies following the part's parameters.
/// </summary>
public sealed class PartShapesTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }

    static double Volume(Fixture f, string id) => f.Session.Quantities(id).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value;
    static (Vec3 Min, Vec3 Max) Box(Fixture f, string id)
    {
        var v = f.Session.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices).ToList();
        return (new(v.Min(p => p.X), v.Min(p => p.Y), v.Min(p => p.Z)), new(v.Max(p => p.X), v.Max(p => p.Y), v.Max(p => p.Z)));
    }
    static JsonObject Def(Fixture f, string part) => f.Model.Get(part)!.Attrs["def"]!.AsObject();
    static void Set(Fixture f, string id, params (string, JsonNode?)[] values) => f.Run("studio.setPartValues", O(("ids", J(id)), ("values", O(values))));
    static void Watertight(Fixture f, string id)
    {
        foreach (var p in f.Session.Geometry(id)!.Parts)
        {
            var edges = new Dictionary<(int, int), int>();
            foreach (var face in p.Solid.Faces)
                foreach (var ring in face.Holes.Prepend(face.Outer))
                    for (var i = 0; i < ring.Length; i++) { var e = (ring[i], ring[(i + 1) % ring.Length]); edges[e] = edges.GetValueOrDefault(e) + 1; }
            Assert.All(edges, e => Assert.Equal(e.Value, edges.GetValueOrDefault((e.Key.Item2, e.Key.Item1))));
        }
    }

    /// <summary>A part with parameters W, D, H, A and one body pushed from a sketch of the shapes given; a placed part of it.</summary>
    static (string Part, string Id) New(Fixture f, JsonArray shapes, JsonObject? body = null, JsonArray? constraints = null)
    {
        var b = body ?? O(("depth", "H"));
        b["name"] = "Body"; b["sketch"] = "s1";
        var part = (string)f.Run("studio.createPart", O(("name", "Part"), ("def", O(
            ("params", J(O(("key", "W"), ("default", 1)), O(("key", "D"), ("default", 0.6)), O(("key", "H"), ("default", 1)), O(("key", "A"), ("kind", "angle"), ("default", 0)))),
            ("sketches", J(O(("id", "s1"), ("plane", "xy"), ("shapes", shapes), ("constraints", constraints ?? [])))),
            ("bodies", J(b))))))!["id"]!;
        return (part, (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!);
    }
    static string Sketch(Fixture f, string part, string plane, JsonArray shapes, JsonArray? offset = null)
    {
        var id = (string)f.Run("studio.addPartSketch", O(("partId", part), ("plane", plane), ("offset", offset)))!["id"]!;
        f.Run("studio.partSketchSetShapes", O(("partId", part), ("sketchId", id), ("shapes", shapes)));
        return id;
    }
    static JsonObject Rect(string id, double x0, double y0, double x1, double y1) => O(("id", id), ("type", "polyline"), ("closed", true), ("pts", J(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1))));
    static JsonObject Dim(string kind, string formula, params (string Shape, string Part)[] refs) =>
        O(("kind", kind), ("formula", formula), ("refs", J([.. refs.Select(r => (JsonNode)O(("shape", r.Shape), ("part", r.Part)))])));

    [Fact]
    public void A_smooth_curve_passes_its_points_with_its_curvature_unbroken()
    {
        // Eight points of a circle: closed, the curve is the circle within a thousandth of it.
        var ring = Enumerable.Range(0, 8).Select(i => new Vec2(Math.Cos(i * Math.PI / 4), Math.Sin(i * Math.PI / 4))).ToList();
        var c = new SmoothCurve(ring, true);
        Assert.All(c.Points(), p => Assert.InRange(p.Length, 0.998, 1.002));
        for (var i = 0; i < 8; i++)
        {
            Assert.True((c.Point(i) - ring[i]).Length < 1e-12);
            var (before, after) = (c.Tangent(i + 8 - 1e-9), c.Tangent(i));
            Assert.True((before - after).Length < 1e-6);
        }
        // Open: through its points; three in line stay straight.
        var line = new SmoothCurve([new(0, 0), new(1, 0), new(3, 0)], false);
        Assert.All(line.Points(), p => Assert.Equal(0, p.Y, 12));
        Assert.Equal(new Vec2(3, 0), line.Points()[^1]);
    }

    [Fact]
    public void A_spline_s_points_follow_the_parameters()
    {
        var f = F();
        var (part, id) = New(f, J(O(("id", "p1"), ("type", "spline"), ("closed", true), ("pts", J(J(1, 0), J(0, 0.5), J(-1, 0), J(0, -0.5))))), constraints: J(
            Dim("distanceX", "W", ("p1", "vertex:0")), Dim("distanceX", "-W", ("p1", "vertex:2"))));
        var was = Volume(f, id);
        Assert.InRange(was, Math.PI * 0.5 * 0.9, Math.PI * 0.5 * 1.15);
        Set(f, id, ("W", 2));
        Assert.Equal(2, Box(f, id).Max.X, 2);
        Assert.InRange(Volume(f, id) / was, 1.8, 2.2);
        Watertight(f, id);
        // Drawn on the sketch's board and back: its points keep their ids and their dimensions.
        var view = (string)f.Run("studio.editPartSketch", O(("partId", id), ("sketchId", "s1")))!["viewId"]!;
        f.Run("studio.finishPartSketch", O(("viewId", view)));
        Assert.Equal("spline", (string)Def(f, part)["sketches"]![0]!["shapes"]![0]!["type"]!);
        Assert.Equal(2, Def(f, part)["sketches"]![0]!["constraints"]!.AsArray().Count);
    }

    [Fact]
    public void Lines_and_a_spline_close_an_outline()
    {
        var f = F();
        var (_, id) = New(f, J(
            O(("type", "polyline"), ("pts", J(J(0, 1), J(0, 0), J(2, 0), J(2, 1)))),
            O(("type", "spline"), ("pts", J(J(2, 1), J(1, 1.3), J(0, 1))))));
        Assert.InRange(Volume(f, id), 2.35, 2.45);
    }

    [Fact]
    public void An_ellipse_s_half_axes_are_dimensions()
    {
        var f = F();
        var (_, id) = New(f, J(O(("id", "e"), ("type", "ellipse"), ("c", J(0, 0)), ("m", J(1, 0)), ("ratio", 0.5))), constraints: J(
            O(("kind", "fix"), ("refs", J(O(("shape", "e"), ("part", "center"))))),
            O(("kind", "horizontal"), ("refs", J(O(("shape", "e"), ("part", "axis:0"))))),
            Dim("distance", "W", ("e", "axis:0")), Dim("distance", "D", ("e", "axis:1"))));
        Assert.InRange(Volume(f, id), Math.PI * 0.6 * 0.985, Math.PI * 0.6);
        // The second longer than the first: still an ellipse.
        Set(f, id, ("D", 2));
        Assert.Equal(2, Box(f, id).Max.Y, 2);
        Assert.Equal(1, Box(f, id).Max.X, 2);
        Assert.Equal("solved", (string)f.Session.Query("studio.partTree", O(("id", id)))!["sketches"]![0]!["status"]!);
        Assert.Equal(0, (int)f.Session.Query("studio.partTree", O(("id", id)))!["sketches"]![0]!["dof"]!);
    }

    [Fact]
    public void An_extrusion_tapers_and_twists_by_formulas()
    {
        var f = F();
        var (part, id) = New(f, J(Rect("r", -0.5, -0.5, 0.5, 0.5)), O(("depth", "H"), ("taper", "A"), ("twist", 0)));
        Assert.Equal(1, Volume(f, id), 6);
        // A frustum: 1 × 1 below, 1 − 2·tan 10° above.
        Set(f, id, ("A", 10));
        var t = 1 - 2 * Math.Tan(10 * Math.PI / 180);
        Assert.Equal((1 + t + t * t) / 3, Volume(f, id), 4);
        Assert.Throws<CommandException>(() => Set(f, id, ("A", 40)));
        // Twisted a quarter turn: the same section all the way, its top back on itself.
        Set(f, id, ("A", 0));
        f.Run("studio.updatePartBody", O(("partId", id), ("name", "Body"), ("twist", "90 * H")));
        Assert.InRange(Volume(f, id), 0.99, 1.0001);
        Assert.Equal(Math.Sqrt(0.5), Box(f, id).Max.X, 2);
        Watertight(f, id);
        // H is used by it: it cannot go.
        Assert.Contains("twist", Assert.Throws<CommandException>(() => f.Run("studio.removePartParam", O(("partId", part), ("key", "H")))).Message);
        f.Run("studio.updatePartBody", O(("partId", id), ("name", "Body"), ("twist", null), ("taper", null)));
        Assert.Equal(1, Volume(f, id), 6);
    }

    [Fact]
    public void A_sweep_twists_grows_and_rises()
    {
        var f = F();
        var (part, id) = New(f, J(Rect("r", -0.1, -0.1, 0.1, 0.1)), O(("depth", 0.01)));
        var path = Sketch(f, part, "xz", J(O(("type", "line"), ("a", J(0, 0)), ("b", J(0, 2)))));
        f.Run("studio.updatePartBody", O(("partId", id), ("name", "Body"), ("op", "sweep"), ("path", O(("sketch", path)))));
        Assert.Equal(0.04 * 2, Volume(f, id), 6);
        f.Run("studio.updatePartBody", O(("partId", id), ("name", "Body"), ("scaleEnd", 2)));
        Assert.Equal(0.04 * 2 * (1 + 2 + 4) / 3, Volume(f, id), 3);
        f.Run("studio.updatePartBody", O(("partId", id), ("name", "Body"), ("scaleEnd", null), ("twist", 180)));
        Assert.InRange(Volume(f, id), 0.078, 0.0801);
        Watertight(f, id);

        // A circle raised is a helix: two turns, upright all the way, as long as a helix is.
        var bar = Sketch(f, part, "xz", J(Rect("b", 0.95, -0.02, 1.05, 0.02)));
        var ring = Sketch(f, part, "xy", J(O(("type", "circle"), ("c", J(0, 0)), ("r", 1))));
        f.Run("studio.updatePartBody", O(("partId", id), ("name", "Body"), ("sketchId", bar), ("path", O(("sketch", ring))), ("twist", null), ("rise", "H"), ("turns", 2)));
        Set(f, id, ("H", 1.5));
        var length = Math.Sqrt(Math.Pow(4 * Math.PI, 2) + 1.5 * 1.5);
        Assert.InRange(Volume(f, id) / (0.1 * 0.04 * length), 0.95, 1.01);
        var (lo, hi) = Box(f, id);
        Assert.Equal(1.05, hi.X, 2);
        Assert.Equal(1.5 + 0.04, hi.Z - lo.Z, 1);
        // Upright: no point of it leaves the 100 mm it is wide.
        Assert.All(f.Session.Geometry(id)!.Parts[0].Solid.Vertices, v => Assert.InRange(Math.Sqrt(v.X * v.X + v.Y * v.Y), 0.94, 1.06));
        Watertight(f, id);
    }

    [Fact]
    public void A_path_runs_in_space()
    {
        var f = F();
        var (part, id) = New(f, J(O(("type", "circle"), ("c", J(0, 0)), ("r", 0.02))), O(("depth", 0.01)));
        void Path(JsonObject p) => f.Run("studio.updatePartBody", O(("partId", id), ("name", "Body"), ("op", "sweep"), ("path", p)));
        var area = f.Session.Geometry(id)!.Parts[0].Solid is { } s ? Measure.Volume(s) / 0.01 : 0;
        // Points, two of them the part's parameters; corners rounded shorten it.
        Path(O(("points", J(J(0, 0, 0), J(0, 0, "H"), J("W", 0, "H"), J("W", 0.5, "H")))));
        Assert.Equal(area * 2.5, Volume(f, id), 4);
        Set(f, id, ("W", 2));
        Assert.Equal(area * 3.5, Volume(f, id), 4);
        Path(O(("points", J(J(0, 0, 0), J(0, 0, "H"), J("W", 0, "H"), J("W", 0.5, "H"))), ("radius", 0.1)));
        Assert.Equal(area * (3.5 - 4 * 0.1 + Math.PI * 0.1), Volume(f, id), 4);
        Watertight(f, id);
        Assert.Throws<CommandException>(() => Path(O(("points", J(J(0, 0, 0), J(0, 0, "H"), J("W", 0, "H"))), ("radius", 5))));
        Path(O(("points", J(J(0, 0, 0), J(0, 0.2, 0.5), J(0.5, 0.5, 1))), ("smooth", true)));
        Watertight(f, id);
        // Two sketches, one standing and one lying, met where they end.
        var up = Sketch(f, part, "xz", J(O(("type", "line"), ("a", J(0, 0)), ("b", J(0, 1)))));
        var over = Sketch(f, part, "xy", J(O(("type", "line"), ("a", J(0, 0)), ("b", J(0, 1)))), J(0, 0, 1));
        Path(O(("sketch", up), ("more", J(over))));
        Assert.Equal(area * 2, Volume(f, id), 4);
        Assert.Throws<CommandException>(() => f.Run("studio.removePartSketch", O(("partId", part), ("sketchId", over))));
    }

    [Fact]
    public void A_loft_goes_smoothly_through_its_profiles()
    {
        var f = F();
        var (part, id) = New(f, J(O(("type", "circle"), ("c", J(0, 0)), ("r", 0.2))), O(("depth", 0.01)));
        var mid = Sketch(f, part, "xy", J(O(("type", "circle"), ("c", J(0, 0)), ("r", 0.4))), J(0, 0, 0.5));
        var top = Sketch(f, part, "xy", J(O(("type", "circle"), ("c", J(0, 0)), ("r", 0.2))), J(0, 0, 1));
        f.Run("studio.updatePartBody", O(("partId", id), ("name", "Body"), ("op", "loft"), ("profiles", J(mid, top))));
        var straight = Volume(f, id);
        f.Run("studio.updatePartBody", O(("partId", id), ("name", "Body"), ("smooth", true)));
        Assert.True(Volume(f, id) > straight * 1.05);
        Watertight(f, id);
    }

    [Fact]
    public void A_free_form_body_is_as_big_as_the_parameters_say()
    {
        var f = F();
        var (part, id) = New(f, J(Rect("r", 5, 5, 5.1, 5.1)));
        var body = (string)f.Run("studio.addPartSubD", O(("partId", id), ("shape", "box"), ("width", "W"), ("depth", "D"), ("height", 0.4), ("segments", 2)))!["name"]!;
        f.Run("studio.removePartBody", O(("partId", id), ("name", "Body")));
        Vec3 Size() { var (lo, hi) = Box(f, id); return hi - lo; }
        Assert.True((Size() - new Vec3(1, 0.6, 0.4)).Length < 1e-6);
        Set(f, id, ("W", 2));
        Assert.True((Size() - new Vec3(2, 0.6, 0.4)).Length < 1e-6);
        Watertight(f, id);

        // A point of the cage pulled on this object, twice as wide as the part is: in the part, half as far; the others follow W as before.
        JsonObject Cage() => f.Session.Query("studio.subdCage", O(("id", id), ("body", body)))!.AsObject();
        Vec3 P(JsonNode? n) => new((double)n![0]!, (double)n[1]!, (double)n[2]!);
        var far = Enumerable.Range(0, Cage()["points"]!.AsArray().Count).MaxBy(i => P(Cage()["points"]![i]).X);
        var was = P(Cage()["points"]![far]);
        var cell = (double)Cage()["cells"]![far]![0]!;
        f.Run("studio.subdEdit", O(("id", id), ("body", body), ("vertices", J(far)), ("translate", J(0.2, 0, 0))));
        Assert.Equal(was.X + 0.2, P(Cage()["points"]![far]).X, 6);
        Assert.Equal(cell + 0.1, (double)Cage()["cells"]![far]![0]!, 6);
        f.Session.Undo();
        Assert.Equal(was.X, P(Cage()["points"]![far]).X, 6);

        // Held by a formula: it stands where H says, however the cage is stretched or pulled.
        f.Run("studio.partSubDPoints", O(("id", id), ("body", body), ("vertices", J(far)), ("x", "W + H")));
        Assert.Equal(3, P(Cage()["local"]![far]).X, 6);
        f.Run("studio.subdEdit", O(("id", id), ("body", body), ("vertices", J(far)), ("translate", J(0.2, 0, 0.1))));
        Assert.Equal(3, P(Cage()["local"]![far]).X, 6);
        // An edit that numbers the points anew keeps it too.
        var edge = Cage()["edges"]!.AsArray().First(e => (int)e![0]! != far && (int)e[1]! != far)!.DeepClone();
        f.Run("studio.subdOp", O(("id", id), ("body", body), ("op", "loop"), ("edge", edge)));
        Assert.Single(Cage()["cells"]!.AsArray(), c => c![0]!.GetValueKind() == System.Text.Json.JsonValueKind.String);
        Set(f, id, ("H", 2));
        Assert.Contains(Cage()["local"]!.AsArray(), p => Math.Abs((double)p![0]! - 4) < 1e-9);
        // W renamed reaches the cage and its size.
        f.Run("studio.updatePartParam", O(("partId", part), ("key", "W"), ("changes", O(("newKey", "Wide")))));
        var b = Def(f, part)["bodies"]![0]!;
        Assert.Equal("Wide", (string)b["stretch"]![0]!["by"]!);
        Assert.Contains(b["cage"]!["points"]!.AsArray(), p => p![0]!.ToString() == "Wide + H");
        // A size given as a number is its size now and follows nothing.
        f.Run("studio.partSubDSize", O(("id", id), ("body", body), ("depth", 0.9)));
        Assert.Null(Def(f, part)["bodies"]![0]!["stretch"]![1]);
    }

    [Fact]
    public void A_mirrored_cage_keeps_both_halves_on_their_formulas()
    {
        var f = F();
        var (part, id) = New(f, J(Rect("r", 5, 5, 5.1, 5.1)));
        var body = (string)f.Run("studio.addPartSubD", O(("partId", id), ("shape", "box"), ("width", 1), ("depth", 1), ("height", 1), ("segments", 2)))!["name"]!;
        f.Run("studio.subdSet", O(("id", id), ("body", body), ("symmetry", "x")));
        var cage = f.Session.Query("studio.subdCage", O(("id", id), ("body", body)))!.AsObject();
        var far = Enumerable.Range(0, cage["local"]!.AsArray().Count).MaxBy(i => (double)cage["local"]![i]![0]!);
        f.Run("studio.partSubDPoints", O(("id", id), ("body", body), ("vertices", J(far)), ("x", "W")));
        Set(f, id, ("W", 3));
        var now = f.Session.Query("studio.subdCage", O(("id", id), ("body", body)))!.AsObject();
        var other = (int)now["partners"]![far]!;
        Assert.Equal(3, (double)now["local"]![far]![0]!, 6);
        Assert.Equal(-3, (double)now["local"]![other]![0]!, 6);
        Assert.Throws<CommandException>(() => f.Run("studio.subdSet", O(("id", id), ("body", body), ("symmetry", O(("point", J(0, 0, 0)), ("normal", J(1, 1, 0)))))));
        _ = part;
    }

    [Fact]
    public void A_free_form_body_is_joined_cut_and_opened()
    {
        var f = F();
        var (_, id) = New(f, J(Rect("r", -1, -1, 1, 1)), O(("depth", 0.2)));
        var whole = Volume(f, id);
        var body = (string)f.Run("studio.addPartSubD", O(("partId", id), ("shape", "box"), ("width", 1), ("depth", 1), ("height", 0.2), ("offset", J(0, 0, 0.1)), ("mode", "cut")))!["name"]!;
        Assert.InRange(Volume(f, id), whole * 0.8, whole * 0.98);
        f.Run("studio.updatePartBody", O(("partId", id), ("name", body), ("mode", "join")));
        Assert.True(Volume(f, id) > whole);
        // Opened without a thickness there is no body: refused; with one it is a shell.
        Assert.Contains("thickness", Assert.Throws<CommandException>(() => f.Run("studio.subdOp", O(("id", id), ("body", body), ("op", "delete"), ("faces", J(0))))).Message);
        f.Run("studio.subdSet", O(("id", id), ("body", body), ("thickness", "H / 100")));
        f.Run("studio.updatePartBody", O(("partId", id), ("name", body), ("mode", "new")));
        f.Run("studio.subdOp", O(("id", id), ("body", body), ("op", "delete"), ("faces", J(0))));
        Assert.Equal("H / 100", (string)f.Session.Query("studio.subdCage", O(("id", id), ("body", body)))!["thicknessFormula"]!);
        // A plane is a seat: a surface with a thickness from the start.
        f.Run("studio.addPartSubD", O(("partId", id), ("shape", "plane"), ("width", 0.5), ("depth", 0.4), ("name", "Seat")));
    }

    /// <summary>
    /// Filming (decision 1154): a free-form body in a plan drew every fold between its flats, a black blob at 1:100. Its flats stand for
    /// a smooth surface: the plan draws its outline, as the free-form solid of the model does, and a box beside it keeps its edges.
    /// </summary>
    [Fact]
    public void A_free_form_body_draws_its_outline_in_a_plan_not_its_flats()
    {
        var f = F();
        var (_, id) = New(f, J(Rect("r", 5, 5, 5.1, 5.1)));
        f.Run("studio.addPartSubD", O(("partId", id), ("shape", "box"), ("width", 1), ("depth", 1), ("height", 0.4), ("segments", 2)));
        f.Run("studio.removePartBody", O(("partId", id), ("name", "Body")));
        var solid = (string)f.Run("studio.subdCreate", O(("shape", "box"), ("sizes", J(1, 1, 0.4)), ("segments", 2), ("at", J(3, 0)), ("storeyId", f.Storey)))!["id"]!;
        Assert.True(f.Session.Geometry(id)!.Parts.All(p => p.Smooth), "a part's free-form body is smooth");
        Assert.True(f.Session.Geometry(solid)!.Parts.All(p => p.Smooth), "a SubD solid is smooth");
        var faces = f.Session.Geometry(id)!.Parts.Sum(p => p.Solid.Faces.Length);
        var view = (string)f.Run("view.create", O(("kind", "plan"), ("storeyId", f.Storey), ("scale", 100)))!["id"]!;
        var plan = Views.Render(f.Session.Reader, Views.Find(f.Model, view)!);
        var lines = plan.Pens.Where(p => p.Layer is not ("DIMENSION" or "TEXT")).Sum(p => p.Segments.Count);
        // Two bodies of thousands of flats each (3,280 lines drawn before): their outlines, a ring round each, and no more.
        Assert.True(faces > 1000, $"{faces} flats");
        Assert.InRange(lines, 16, 600);
    }

    [Fact]
    public void A_subd_solid_becomes_a_part()
    {
        var f = F();
        var solid = (string)f.Run("studio.subdCreate", O(("shape", "box"), ("sizes", J(1, 1, 1)), ("segments", 2), ("at", J(3, 0)), ("storeyId", f.Storey)))!["id"]!;
        var part = (string)f.Run("studio.partFromSubD", O(("id", solid), ("name", "Pebble")))!["id"]!;
        var id = (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!;
        Assert.Equal(Volume(f, solid), Volume(f, id), 4);
        var h = Box(f, id).Max.Z - Box(f, id).Min.Z;
        Set(f, id, ("H", h * 2));
        Assert.Equal(Volume(f, solid) * 2, Volume(f, id), 3);
        // The same from a file.
        var text = (string)f.Session.Query("studio.exportPart", O(("id", part)))!["text"]!;
        Assert.NotNull(f.Run("studio.importPart", O(("text", text)))!["id"]);
    }

    [Fact]
    public void A_drafted_spline_is_offset_trimmed_and_mirrored()
    {
        var s = new Spline([new(0, 0), new(1, 1), new(2, 0)], false);
        Assert.Equal(s, Shape.From(s.ToJson()));
        var pieces = Ops.Trim(s, [new Line(new(1, -1), new(1, 3))], new Vec2(0.2, 0.3))!;
        Assert.Single(pieces);
        var left = Assert.IsType<Spline>(pieces[0]);
        Assert.All(left.Points(), p => Assert.True(Geo.Nearest(s, p).Dist < 2e-3));
        Assert.Equal(1, left.Pts[0].X, 3);
        var beside = Assert.IsType<Spline>(Ops.Offset(s, 0.1, new Vec2(1, 2)));
        Assert.All(beside.Points(), p => Assert.InRange(Geo.Nearest(s, p).Dist, 0.097, 0.103));
        Assert.Equal(new Vec2(0, 0), ((Spline)Geo.Mirror(s, new(0, 0), new(1, 0))).Pts[0]);
        Assert.True(Geo.Area(new Spline([new(1, 0), new(0, 1), new(-1, 0), new(0, -1)], true)) is > 2.9 and < 3.3);
    }
}
