using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Architecture.Roofs;

/// <summary>
/// Falls on a flat roof (decision 1153; the roof side of Q12 in docs/plan-floor-slopes.md): one of its own layers, the screed to
/// falls or the tapered insulation, is laid to a grade so the water runs off, and the layers over it ride on it at their own
/// thickness; the layers under it stay level. One rule, kept on the roof and worked out on every ask:
/// <list type="bullet">
/// <item><c>falls</c>: <c>edges</c> (to every edge of the roof, the falls meeting in ridges, as a hip roof's planes do),
/// <c>middle</c> (from every edge towards the middle, meeting in valleys where the outlets go), <c>edge</c> (one plane, to the
/// edge <c>fallsEdge</c>), or none (absent or <c>none</c>).</item>
/// <item><c>fallsGrade</c>: the grade in percent (2 when not said).</item>
/// <item><c>fallsLayer</c>: which layer takes the falls (from 0, bottom up); when not said, the first whose name or material says
/// falls, screed or tapered.</item>
/// </list>
/// The layer's thickness is its least, where the falls are lowest (at the edges, or along the valleys); it grows from there at the
/// grade. The planes are the roof solver's own (a weighted straight skeleton, so an L-shaped roof falls right too) solved at 45°
/// and scaled to the grade, so every crease is an edge of the bodies and their volumes are exact. Bodies, sections, the cut
/// envelope, the configurator's section and the quantities read the same surface. A roof without <c>falls</c> is built as before.
/// </summary>
public static class RoofFalls
{
    public const string Key = "falls", GradeKey = "fallsGrade", LayerKey = "fallsLayer", EdgeKey = "fallsEdge";
    public const string Edges = "edges", Middle = "middle", Edge = "edge", None = "none";
    public static readonly string[] Ways = [None, Edges, Middle, Edge];
    /// <summary>The grade (percent) a roof's falls take when it says none.</summary>
    public const double DefaultGrade = 2;
    /// <summary>The fields the falls are kept in (a project style, a roof type and a template carry them with the layers).</summary>
    public static readonly string[] Fields = [Key, GradeKey, LayerKey, EdgeKey];

    /// <summary>A roof's falls: which way, the grade (a ratio: 0.02 for 2 %), the layer that takes them, the edge for one plane.</summary>
    public sealed record Spec(string To, double Grade, int Layer, int Edge);

    /// <summary>The layer a roof's falls go in when it does not say: the first whose name or material says falls, screed or tapered; -1 when none.</summary>
    public static int DefaultLayer(IReadOnlyList<RoofLayer> layers)
    {
        for (var i = 0; i < layers.Count; i++)
        {
            var text = $"{layers[i].Name} {layers[i].Material}";
            if (text.Contains("falls", StringComparison.OrdinalIgnoreCase) || text.Contains("screed", StringComparison.OrdinalIgnoreCase)
                || text.Contains("tapered", StringComparison.OrdinalIgnoreCase) || text.Contains("pant", StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    /// <summary>Whether a roof asks for falls (whether or not they can be built).</summary>
    public static bool Asked(Entity roof) => roof.Str(Key) is Edges or Middle or Edge;

    /// <summary>The roof's falls when it has them and they can be laid: a flat roof of its own layers, one of them taking the falls.</summary>
    public static Spec? Of(Roof.Resolved r)
    {
        if (!r.Flat || !r.HasLayers || !Asked(r.Roof)) return null;
        var grade = (r.Roof.NumOrNull(GradeKey) ?? DefaultGrade) / 100;
        if (!(grade > 0) || !double.IsFinite(grade)) return null;
        var layer = r.Roof.NumOrNull(LayerKey) is { } l ? (int)Math.Round(l) : DefaultLayer(r.Layers);
        if (layer < 0 || layer >= r.Layers.Count) return null;
        return new Spec(r.Roof.Str(Key)!, grade, layer, (int)Math.Round(r.Roof.NumOrNull(EdgeKey) ?? 0));
    }

    /// <summary>Why a roof's falls are not built when it asks for them (a flat roof without its own layers, a layer it has not), or null.</summary>
    public static string? Problem(Roof.Resolved r)
    {
        if (!Asked(r.Roof) || !r.Flat) return null;
        if (!r.HasLayers) return "Falls need the roof's own layers (Layers in the configurator): the roof is laid level.";
        if (Of(r) == null) return "The falls' layer is not one of the roof's layers: the roof is laid level.";
        return null;
    }

    /// <summary>
    /// The falls worked out: their planes (in plan, each corner's Z its height over the falls layer's least thickness, 0 the
    /// lowest), their creases, and the fall (the highest point over the lowest).
    /// </summary>
    public sealed record Surface(Spec Spec, IReadOnlyList<RoofPlane> Planes, IReadOnlyList<RoofLine> Lines, IReadOnlyList<Vec2> Eaves, double Fall)
    {
        /// <summary>
        /// The falls' height at a point in plan: on the plane over it (the lowest where planes meet), past the roof's outline (a
        /// layer reaching further) the nearest plane's carried on, never below the lowest.
        /// </summary>
        public double At(Vec2 p)
        {
            double? best = null;
            foreach (var pl in Planes)
            {
                var plan = pl.Points.Select(q => q.Xy).ToList();
                if (!Polygon2.Contains(plan, p) && Distance(plan, p) > 1e-6) continue;
                var z = RoofSolver.PlaneZ(pl.Points)(p);
                if (best == null || z < best) best = z;
            }
            if (best is { } b) return Math.Max(0, b);
            var near = Planes.MinBy(pl => Distance([.. pl.Points.Select(q => q.Xy)], p));
            return near == null ? 0 : Math.Clamp(RoofSolver.PlaneZ(near.Points)(p), 0, Fall);
        }

        /// <summary>
        /// The mesh of a layer's footprint the falls are laid over: the creases taken in as its edges (and the roof's outline, for
        /// a layer reaching past it), channel 0 the falls' height at each point.
        /// </summary>
        public PlanMesh? Mesh(IReadOnlyList<Vec2> footprint)
        {
            if (PlanMesh.Of(footprint, null) is not { } m) return null;
            foreach (var l in Lines) m.InsertSegment(l.A.Xy, l.B.Xy);
            for (var i = 0; i < Eaves.Count; i++) m.InsertSegment(Eaves[i], Eaves[(i + 1) % Eaves.Count]);
            for (var i = 0; i < m.Points.Count; i++) m.Values[i][0] = At(m.Points[i]);
            return m;
        }

        /// <summary>How far layer <paramref name="layer"/>'s bottom or top is raised at a point by the falls of height <paramref name="h"/>.</summary>
        public double Shift(int layer, bool top, double h) => layer < Spec.Layer ? 0 : layer == Spec.Layer ? (top ? h : 0) : h;
    }

    static double Distance(IReadOnlyList<Vec2> loop, Vec2 p)
    {
        var d = double.PositiveInfinity;
        for (var i = 0; i < loop.Count; i++) d = Math.Min(d, Polyline2.SegmentDistance(p, loop[i], loop[(i + 1) % loop.Count]));
        return d;
    }

    /// <summary>The roof's falls over its outline (where it stops in plan), or null when it has none or they do not solve (said in <paramref name="diags"/>).</summary>
    public static Surface? Solve(Roof.Resolved r, List<string>? diags = null)
    {
        if (Problem(r) is { } why) { diags?.Add(why); return null; }
        if (Of(r) is not { } spec) return null;
        // Every edge an eave at 45° (a gable but one, for one plane), on the outline as built (each edge at its overhang).
        var logical = r.EdgeOf != null ? Roof.Contour(r.Roof).Count : r.Outline.Count;
        var edge = Math.Clamp(spec.Edge, 0, Math.Max(0, logical - 1));
        var rules = Enumerable.Range(0, r.Outline.Count).Select(k =>
            new EdgeRule(spec.To == Edge && r.LogicalEdge(k) != edge ? EdgeKind.Gable : EdgeKind.Eave, 45, k < r.Rules.Count ? r.Rules[k].Overhang : 0)).ToList();
        var (pts, rs) = RoofSolver.Orient(r.Outline, rules);
        var eaves = RoofSolver.OffsetEdges(pts, [.. rs.Select(x => x.Overhang)]);
        RoofShape shape;
        try { shape = RoofSolver.Solve(eaves, [.. rs.Select(x => x with { Overhang = 0 })]); }
        catch (ArgumentException) { diags?.Add("The falls do not build over this outline: the roof is laid level."); return null; }
        if (shape.Planes.Count == 0) { diags?.Add("The falls do not build over this outline: the roof is laid level."); return null; }
        var top = shape.Height;
        // 45° gives each point its distance in from its edge; the grade scales it. To the middle, the same turned upside down.
        Vec3 Scale(Vec3 p) => p with { Z = spec.To == Middle ? spec.Grade * (top - p.Z) : spec.Grade * p.Z };
        var planes = shape.Planes.Select(p => p with { Points = [.. p.Points.Select(Scale)], Pitch = Math.Atan(spec.Grade) * 180 / Math.PI }).ToList();
        var lines = shape.Lines.Select(l => l with { A = Scale(l.A), B = Scale(l.B) }).ToList();
        return new Surface(spec, planes, lines, eaves, spec.Grade * top);
    }

    /// <summary>A grade's words as a plan or a note writes it: 2 %, 1.5 %.</summary>
    public static string GradeText(double grade) => FloorSlopes.GradeText(grade);

    /// <summary>What the falls are, in words (the layer's note in IFC, the configurator's summary).</summary>
    public static string Describe(Spec s) => $"{GradeText(s.Grade)} " + s.To switch
    {
        Middle => "towards the middle",
        Edge => $"to edge {s.Edge + 1}",
        _ => "to the edges",
    };
}
