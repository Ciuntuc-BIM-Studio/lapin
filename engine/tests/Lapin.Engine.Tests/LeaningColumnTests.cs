using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;
using Lapin.Rebar;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Leaning columns (docs/plan-slanted-members.md S3, decisions 3779–3784, 4080–4081, forum topic 544): `lean` degrees from
/// vertical towards `leanToward` from its base point, its section square to its axis, its height vertical, its ends level or
/// square or attached on the tilted axis; beams stopping at its face; true-length quantities; IFC Curve3D axis and a clipped
/// sweep; Convert to… columns from steep lines. A column without the new attributes builds exactly as before.
/// </summary>
public sealed class LeaningColumnTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-leaning-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { /* left for the system */ } }

    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new RebarModule(), new DraftingModule(), new StudioModule(), new LeanBodies());
    static JsonArray J(double x, double y) => [x, y];
    static Entity E(Fixture f, string id) => f.Model.Get(id)!;
    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static List<Vec3> Vertices(Fixture f, string id) => [.. f.Session.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices)];
    static Dictionary<string, double> Q(Fixture f, string id) =>
        f.Session.Quantities(id).Single(q => q.Name == "Qto_ColumnBaseQuantities").Quantities.ToDictionary(q => q.Name, q => q.Value);

    /// <summary>A 0.40 × 0.40 column type (its own height when given).</summary>
    static string Type(Fixture f, double? height = null)
    {
        var a = new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 } };
        if (height != null) a["height"] = height;
        return (string)f.Run("structure.createColumnType", a)!["id"]!;
    }

    static string Column(Fixture f, string type, double x, double y, double? lean = null, double? toward = null, string? baseCut = null, string? topCut = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = y, ["typeId"] = type };
        if (lean != null) a["lean"] = lean;
        if (toward != null) a["leanToward"] = toward;
        if (baseCut != null) a["baseCut"] = baseCut;
        if (topCut != null) a["topCut"] = topCut;
        return (string)f.Run("structure.addColumn", a)!["id"]!;
    }

    static readonly double Cos10 = Math.Cos(10 * Math.PI / 180), Sin10 = Math.Sin(10 * Math.PI / 180), Tan10 = Math.Tan(10 * Math.PI / 180);

    // ---------------------------------------------------------------- a plumb column stays as it was

    [Fact]
    public void A_column_without_a_lean_builds_exactly_as_before_and_a_lean_of_0_stores_nothing()
    {
        var f = F();
        var t = Type(f);
        var plain = Column(f, t, 1, 2);
        var zero = Column(f, t, 5, 2, lean: 0, toward: 45);
        Assert.Null(E(f, plain).Attrs[ColumnLean.Key]);
        Assert.Null(E(f, zero).Attrs[ColumnLean.Key]);
        Assert.Null(E(f, zero).Attrs[ColumnLean.TowardKey]);
        Assert.Null(ColumnLean.Of(f.Model, E(f, plain)));
        // Today's body: the section's prism from the level up the storey's 3 m.
        var expected = Prism.ExtrudeFootprint([new Vec2(0.8, 1.8), new Vec2(1.2, 1.8), new Vec2(1.2, 2.2), new Vec2(0.8, 2.2)], 0, 3, "column")!;
        var body = f.Session.Geometry(plain)!.Parts.Single().Solid;
        Assert.Equal(expected.Vertices.Length, body.Vertices.Length);
        Assert.All(expected.Vertices, v => Assert.Contains(body.Vertices, w => (w - v).Length < 1e-12));
        Assert.Equal(3, Q(f, plain)["Length"], 12);
        // A lean outside 0..60 is refused.
        Assert.Throws<CommandException>(() => Column(f, t, 9, 9, lean: 61));
    }

    // ---------------------------------------------------------------- the leaning body

    [Fact]
    public void A_column_leaning_10_degrees_towards_90_3_m_high_has_its_top_0_529_off_in_y_its_true_length_and_level_ends()
    {
        var f = F();
        var id = Column(f, Type(f), 0, 0, lean: 10, toward: 90);
        var e = E(f, id);
        Assert.Equal((10.0, 90.0), (e.Num(ColumnLean.Key), e.Num(ColumnLean.TowardKey)));
        var tilt = ColumnLean.Of(f.Model, e)!;
        // Its axis from (0, 0, 0) to (0, 3 · tan 10° = 0.52898, 3).
        var top = tilt.AxisAt(3);
        Assert.Equal(0, top.X, 9);
        Assert.Equal(0.528981, top.Y, 6);
        Assert.Equal(3, top.Z, 12);
        // Level ends: every vertex at 0 or at 3; at the top the level cut is the section stretched across y by 1 / cos 10°, moved 0.529.
        var vs = Vertices(f, id);
        Assert.All(vs, v => Assert.True(Math.Abs(v.Z) < 1e-9 || Math.Abs(v.Z - 3) < 1e-9));
        var half = 0.2 / Cos10;
        Assert.Equal(0.528981 + half, vs.Where(v => v.Z > 1).Max(v => v.Y), 6);
        Assert.Equal(-half, vs.Where(v => v.Z < 1).Min(v => v.Y), 9);
        Assert.Equal((-0.2, 0.2), (Math.Round(vs.Min(v => v.X), 9), Math.Round(vs.Max(v => v.X), 9)));
        // True length 3 / cos 10° = 3.04628 m; the body holds its section's area times it.
        var trueLength = 3 / Cos10;
        Assert.Equal(3.04628, trueLength, 5);
        Assert.Equal(0.16 * trueLength, Volume(f, id), 9);
        var q = Q(f, id);
        Assert.Equal(3.046280, q["Length"], 6);
        Assert.Equal(0.16 * trueLength, q["GrossVolume"], 9);
        // The envelope it cuts with is the same leaning body.
        Assert.Equal(Volume(f, id), Measure.Volume(Columns.Envelope(e, f.Model)!), 9);
        // In plan: its level cut at its base and a lean arrow from its point towards its top's.
        var plan = f.Session.Geometry(id)!.Plan!;
        Assert.Equal(-half, plan.Single(p => p.Kind == "cut").Points.Min(p => p.Y), 9);
        Assert.Contains(plan, p => p.Kind == "symbol" && p.Points.Count == 2 && (p.Points[1] - new Vec2(0, 0.528981)).Length < 1e-5);
    }

    [Fact]
    public void Square_ends_are_cut_square_to_the_axis_through_its_points_and_hold_the_same_volume()
    {
        var f = F();
        var id = Column(f, Type(f), 0, 0, lean: 10, toward: 90, baseCut: "square", topCut: "square");
        Assert.Equal(("square", "square"), (E(f, id).Str(ColumnLean.BaseCutKey), E(f, id).Str(ColumnLean.TopCutKey)));
        var vs = Vertices(f, id);
        // The base square to the axis through (0, 0, 0): its corners 0.2 · sin 10° = 0.0347 under and over the level.
        Assert.Equal(-0.2 * Sin10, vs.Min(v => v.Z), 9);
        Assert.Equal(3 + 0.2 * Sin10, vs.Max(v => v.Z), 9);
        var axis = new Vec3(0, Sin10, Cos10);
        Assert.All(vs, v => Assert.True(Math.Abs(Vec3.Dot(v, axis)) < 1e-9 || Math.Abs(Vec3.Dot(v - new Vec3(0, 3 * Tan10, 3), axis)) < 1e-9));
        // Its section square: 0.40 × 0.40 between the planes, the true length apart.
        Assert.Equal(0.16 * 3 / Cos10, Volume(f, id), 9);
        Assert.Equal(3 / Cos10, Q(f, id)["Length"], 9);
        Assert.Throws<CommandException>(() => Column(f, Type(f), 4, 0, lean: 5, baseCut: "plumb"));
    }

    [Fact]
    public void The_top_point_gives_the_lean_and_its_direction_from_the_columns_height()
    {
        var f = F();
        var id = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1, ["y"] = 1, ["typeId"] = Type(f), ["topX"] = 1, ["topY"] = 1 + 3 * Tan10 })!["id"]!;
        Assert.Equal(10, E(f, id).Num(ColumnLean.Key), 9);
        Assert.Equal(90, E(f, id).Num(ColumnLean.TowardKey), 9);
        // Its own height: the top's point over a 4 m column.
        var own = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["typeId"] = Type(f), ["height"] = 4, ["topX"] = -4, ["topY"] = 0 })!["id"]!;
        Assert.Equal((4.0, 45.0, 180.0), (E(f, own).Num("height"), Math.Round(E(f, own).Num(ColumnLean.Key), 9), Math.Round(E(f, own).Num(ColumnLean.TowardKey), 9)));
    }

    [Fact]
    public void Turning_or_mirroring_a_leaning_column_turns_its_lean_with_it_and_a_move_up_keeps_it()
    {
        var f = F();
        var id = Column(f, Type(f), 2, 0, lean: 10, toward: 0);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "rotate", ["center"] = J(0, 0), ["angle"] = 90 });
        Assert.Equal(90, E(f, id).Num(ColumnLean.TowardKey), 9);
        Assert.Equal(10, E(f, id).Num(ColumnLean.Key), 9);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "mirror", ["a"] = J(0, 0), ["b"] = J(1, 0) });
        Assert.Equal(-90, E(f, id).Num(ColumnLean.TowardKey), 9);
        Assert.True(f.Bounds(id).Min.Y < -0.5);
    }

    [Fact]
    public void A_lean_this_stage_cannot_build_stands_plumb_with_a_problem()
    {
        var f = F();
        // A type with a plaster finish layer round its core.
        var type = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.4 },
            [ColumnLayers.Key] = new JsonArray(new JsonObject { ["material"] = "Plaster", ["thickness"] = 0.02 }),
        })!["id"]!;
        var id = Column(f, type, 0, 0, lean: 10, toward: 0);
        Assert.Null(ColumnLean.Of(f.Model, E(f, id)));
        Assert.Contains(f.Session.Geometry(id)!.Diagnostics ?? [], d => d.Contains("cannot lean yet"));
        Assert.Equal((-0.22, 0.22), (Math.Round(f.Bounds(id).Min.X, 9), Math.Round(f.Bounds(id).Max.X, 9)));
        Assert.Equal(10, E(f, id).Num(ColumnLean.Key));
    }

    // ---------------------------------------------------------------- what meets it

    [Fact]
    public void A_beam_stops_at_a_leaning_columns_face_at_its_height_and_a_column_far_off_its_point_is_still_found()
    {
        var f = F();
        Column(f, Type(f), 0, 0, lean: 10, toward: 0);
        // Drawn from the column's axis where the beam's centre line meets it, at 2.80: 2.80 · tan 10° = 0.4937 off its base point.
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 2.8 * Tan10, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 })!["id"]!;
        // Its body starts at the column's level cut there, 0.2 / cos 10° from the axis.
        var span = Beams.SpanOf(f.Model, E(f, beam));
        Assert.Equal(0.2 / Cos10, span.S0, 9);
        Assert.Equal(6 - 2.8 * Tan10, span.S1, 9);
        // A column leaning 40° from 3 m away reaches the beam's end (its top 2.52 m over): found, the beam stops at it.
        var g = F();
        Column(g, Type(g), 9, 0, lean: 40, toward: 180);
        var b2 = (string)g.Run("structure.addBeam", new JsonObject { ["storeyId"] = g.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6.6, ["y2"] = 0 })!["id"]!;
        Assert.True(Beams.SpanOf(g.Model, E(g, b2)).TrimmedEnd);
    }

    [Fact]
    public void A_leaning_columns_top_attached_under_a_sloped_body_ends_on_it_along_its_tilted_axis()
    {
        var f = F();
        // The sloped body's underside z = 3 + 0.2 · x over x 0..6, y −1..1.
        var body = (string)f.Run("bodies.add", new JsonObject
        {
            ["y0"] = -1, ["y1"] = 1, ["parts"] = new JsonArray((JsonNode)new JsonArray(J(0, 3), J(6, 4.2), J(6, 6), J(0, 6))),
        })!["id"]!;
        var c = Column(f, Type(f), 2, 0, lean: 10, toward: 0);
        f.Run("element.attachTo", new JsonObject { ["ids"] = new JsonArray(c), ["end"] = "top", ["targets"] = new JsonArray(body), ["mode"] = "both" });
        // The axis x = 2 + z · tan 10° meets z = 3 + 0.2 · x at z = 3.4 / (1 − 0.2 · tan 10°) = 3.52429.
        var z = 3.4 / (1 - 0.2 * Tan10);
        Assert.Equal(3.524285, z, 6);
        var built = Columns.Built(f.Model, E(f, c), (IServices)f.Session.Catalog);
        Assert.Equal(z, built.Top.Axis, 6);
        // Every vertex of its top lies on the body's underside; its length is the axis's, z / cos 10°.
        var vs = Vertices(f, c).Where(v => v.Z > 1).ToList();
        Assert.All(vs, v => Assert.Equal(3 + 0.2 * v.X, v.Z, 6));
        Assert.Equal(z / Cos10, Q(f, c)["Length"], 6);
        Assert.Equal(0.16 * z / Cos10, Volume(f, c), 6);
    }

    [Fact]
    public void A_portal_frame_of_two_leaning_columns_gives_the_analysis_their_tilted_axes()
    {
        var f = F();
        var t = Type(f);
        var left = Column(f, t, 0, 0, lean: 10, toward: 0);
        var right = Column(f, t, 6, 0, lean: 10, toward: 180);
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 3 * Tan10, ["y1"] = 0, ["x2"] = 6 - 3 * Tan10, ["y2"] = 0 });
        var into = new AnalyticalContribution { Services = (IServices)f.Session.Catalog };
        new StructureAnalytical().Contribute(f.Model, into);
        var l = into.Frames.Single(x => x.SourceId == left);
        Assert.Equal(new Vec3(0, 0, 0), l.Points[0]);
        Assert.Equal(3 * Tan10, l.Points[1].X, 9);
        Assert.Equal(3, l.Points[1].Z, 9);
        var r = into.Frames.Single(x => x.SourceId == right);
        Assert.Equal(6 - 3 * Tan10, r.Points[1].X, 9);
        // Its faces lean with it: the sides' normals tilted, the top's up.
        var sides = ((IElementFaces)new StructureFaces()).FacesOf(E(f, left), f.Model, (IServices)f.Session.Catalog);
        Assert.Contains(sides, s => s.Normal.Z < -0.1 && s.Role.StartsWith("Side"));
        Assert.Contains(sides, s => s.Role == "Top" && s.Normal.Z > 0.99);
    }

    // ---------------------------------------------------------------- IFC

    [Fact]
    public void IFC_writes_a_leaning_column_with_a_Curve3D_axis_a_clipped_sweep_of_its_true_section_and_reads_it_back()
    {
        var f = F();
        var id = Column(f, Type(f), 0, 0, lean: 10, toward: 90);
        var volume = Volume(f, id);
        var path = Path.Combine(_dir, "leaning.ifc");
        IfcExport.Write(f.Session, path, null);
        var text = File.ReadAllText(path);
        var lines = text.Split('\n');
        Assert.Contains("'Curve3D'", text);
        Assert.Contains(lines, l => l.Contains("IFCCARTESIANPOINT((0.,0.52898") && l.Contains(",3.))"));
        // The rectangle 400 × 400 swept along the tilted axis (0, sin 10°, cos 10°), clipped level at both ends.
        Assert.Contains(lines, l => l.Contains("IFCRECTANGLEPROFILEDEF") && l.Contains("0.4"));
        Assert.Contains(lines, l => l.Contains("IFCDIRECTION((0.,0.173648") && l.Contains("0.984807"));
        Assert.Equal(2, lines.Count(l => l.Contains("IFCBOOLEANCLIPPINGRESULT")));
        Assert.Contains("'leanToward'", text);
        var g = F();
        IfcImport.Run(g.Session, path, null, out _);
        var back = g.Model.Get(id)!;
        Assert.False(StoredBodies.Has(back));
        Assert.Equal(10, back.Num(ColumnLean.Key), 9);
        Assert.Equal(90, back.Num(ColumnLean.TowardKey), 9);
        Assert.Equal(volume, Volume(g, id), 6);
    }

    // ---------------------------------------------------------------- Convert to… columns in a section

    [Fact]
    public void Steep_lines_on_a_section_convert_to_leaning_columns_standing_on_their_lower_ends_and_a_flat_one_is_left()
    {
        var f = F();
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = J(-1, -2), ["end"] = J(12, -2) })!["id"]!;
        var plane = Views.PlaneOf(f.Model, f.Session.Catalog, Views.Find(f.Model, view)!)!;
        Vec2 P(double x, double z) => plane.Local(new Vec3(x, -2, z)).At;
        // A post drawn from its top down (1.5, 3) → (1, 0), one plumb within 1°, and a flat line.
        var (a, b) = (P(1.5, 3), P(1, 0));
        var (c, d) = (P(5, 0), P(5.02, 3));
        var (u, v) = (P(7, 1), P(10, 2));
        var drawn = f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = view, ["shapes"] = new JsonArray(
                new JsonObject { ["type"] = "line", ["a"] = J(a.X, a.Y), ["b"] = J(b.X, b.Y) },
                new JsonObject { ["type"] = "line", ["a"] = J(c.X, c.Y), ["b"] = J(d.X, d.Y) },
                new JsonObject { ["type"] = "line", ["a"] = J(u.X, u.Y), ["b"] = J(v.X, v.Y) }),
        })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        var result = f.Run("drafting.convert", new JsonObject { ["viewId"] = view, ["converter"] = "columns", ["ids"] = new JsonArray(drawn[0], drawn[1], drawn[2]) })!;
        var cols = f.Model.OfClass(IfcClass.Column).OrderBy(x => Args.PointOf(x.Attrs["at"]).X).ToList();
        Assert.Equal(2, cols.Count);
        Assert.Equal(new Vec2(1, -2), Args.PointOf(cols[0].Attrs["at"]));
        Assert.Equal(3, cols[0].Num("height"), 9);
        Assert.Equal(Math.Atan2(0.5, 3) * 180 / Math.PI, cols[0].Num(ColumnLean.Key), 9);
        Assert.Equal(0, cols[0].Num(ColumnLean.TowardKey), 9);
        Assert.Null(cols[1].Attrs[ColumnLean.Key]);
        Assert.Equal(1, (int)result["left"]!);
        Assert.Contains("section", Lapin.Structure.LineworkConverters.Columns.Views);
    }

    /// <summary>A body of profiles in the x–z plane swept from <c>y0</c> to <c>y1</c> (AttachColumnTests' test bodies, under a class of its own).</summary>
    sealed class LeanBodies : ILapinModule
    {
        const string Class = "LapinTestLeanBody";
        public string Id => "bodies";
        public string Name => "Bodies";

        public void Register(IModuleRegistry r)
        {
            r.Class(new(Class, "Body", [], "#888888"));
            r.Command("add", "Add body", (ctx, a) =>
            {
                var e = new Entity(ctx.NewId(), Class, "Body", new JsonObject { ["y0"] = Json.Number(a["y0"]) ?? 0, ["y1"] = Json.Number(a["y1"]) ?? 1, ["parts"] = a["parts"]!.DeepClone() });
                ctx.Add(e);
                Spatial.Contain(ctx, Spatial.Storeys(ctx.Model).First().Id, e.Id);
                return new JsonObject { ["id"] = e.Id };
            });
            r.Geometry(Class, (e, m, s) =>
            {
                var (y0, y1) = (e.Num("y0"), e.Num("y1"));
                var parts = new List<GeometryPart>();
                foreach (var p in (JsonArray)e.Attrs["parts"]!)
                {
                    var ring = ((JsonArray)p!).Select(q => new Vec3((double)q![0]!, y0, (double)q[1]!)).ToList();
                    if (Prism.ExtrudeOriented(ring, new Vec3(0, y1 - y0, 0)) is { } solid) parts.Add(new GeometryPart(e.Name, "#888888", solid));
                }
                return new ElementGeometry(parts);
            });
        }
    }
}
