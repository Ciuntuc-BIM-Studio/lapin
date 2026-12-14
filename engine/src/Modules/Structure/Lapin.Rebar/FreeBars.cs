using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Rebar;

/// <summary>A piece of a free bar's centreline in space (world metres): a straight piece or an arc.</summary>
public abstract record Piece3
{
    public abstract double Length { get; }
    public abstract Vec3 Start { get; }
    public abstract Vec3 End { get; }
    public abstract Piece3 Reversed();
    public abstract Piece3 Moved(Vec3 by);
}

public sealed record Line3(Vec3 A, Vec3 B) : Piece3
{
    public override double Length => (B - A).Length;
    public override Vec3 Start => A;
    public override Vec3 End => B;
    public override Piece3 Reversed() => new Line3(B, A);
    public override Piece3 Moved(Vec3 by) => new Line3(A + by, B + by);
}

/// <summary>An arc about <see cref="C"/> of radius <see cref="R"/>: at angle t the point C + R (cos t U + sin t V), from 0 to <see cref="Sweep"/> (positive).</summary>
public sealed record Arc3(Vec3 C, double R, Vec3 U, Vec3 V, double Sweep) : Piece3
{
    public Vec3 Point(double t) => C + (U * Math.Cos(t) + V * Math.Sin(t)) * R;
    public Vec3 Mid => Point(Sweep / 2);
    public override double Length => R * Sweep;
    public override Vec3 Start => Point(0);
    public override Vec3 End => Point(Sweep);
    // Walked back: from the end, its first direction the end's, turned the other way.
    public override Piece3 Reversed() => new Arc3(C, R, U * Math.Cos(Sweep) + V * Math.Sin(Sweep), U * Math.Sin(Sweep) - V * Math.Cos(Sweep), Sweep);
    public override Piece3 Moved(Vec3 by) => this with { C = C + by };
}

/// <summary>
/// A free bar's hook in space: its angle (°; 175 and more a half turn with its tail), its straight tail (m), and the way it bends
/// (<see cref="Toward"/>, a direction across the bar's end; none: into the bar's last bend, else down).
/// </summary>
public sealed record FreeHook(double Angle, double Length, Vec3? Toward = null)
{
    public JsonObject ToJson()
    {
        var o = new JsonObject { ["angle"] = Angle, ["length"] = Math.Round(Length, 6) };
        if (Toward is { } t) o["toward"] = FreeBars.J(t);
        return o;
    }

    public static FreeHook? From(JsonNode? n) => n is JsonObject o && Json.Number(o["angle"]) is { } a && a > 0
        ? new FreeHook(Math.Min(a, 180), Math.Max(0, Json.Number(o["length"]) ?? 0), FreeBars.V(o["toward"])) : null;
}

/// <summary>What the bend check finds at a point of the bar (its index in the control polygon, from 0).</summary>
public sealed record FreeBarIssue(string Code, int Point, string Message)
{
    public JsonObject ToJson() => new() { ["code"] = Code, ["point"] = Point, ["message"] = Message };
}

/// <summary>A free bar as its attributes say: the control polygon (model metres), Ø, steel, its own bend radius (null: the rules'), its hooks.</summary>
public sealed record FreeBarSpec(IReadOnlyList<Vec3> Points, double Diameter, string Steel, double? OwnRadius, FreeHook? Start, FreeHook? End);

/// <summary>
/// A free bar worked out (never stored): its nominal polygon with the hooks' tails, its centreline bent at the radius (lines and
/// arcs, the hooks' half turns too), the radius asked and the mandrel's, its nominal length (the polygon and the hooks, as the 2D
/// bars count it: π·r and the tail for a half turn) and its developed length (along the bends), whether it lies in a plane and that
/// plane's normal, its shape code (straight, L, U or polyline when planar and so shaped, else free) and what the bend check found.
/// </summary>
public sealed record FreeBarShape(IReadOnlyList<Vec3> Nominal, IReadOnlyList<Piece3> Centreline, double Radius, double Mandrel, double NominalLength,
    double DevelopedLength, bool Planar, Vec3 Normal, string Code, IReadOnlyList<FreeBarIssue> Issues);

/// <summary>
/// Free-form bars in the model (decision 928, GitHub #169, docs/plan-rebar-free.md): <c>IfcReinforcingBar</c> elements of the open
/// rebar module with an editable 3D centreline (control points, non-planar allowed), Ø, steel, the rules' bend radius or their
/// own, hooks, mark and partition, an optional concrete host, and a set of copies laid by spacing along a direction or along a
/// path. Everything else is derived on every ask: the bent centreline, the lengths, the mass, the bend check, the swept-disk body
/// (its circle and arcs by <see cref="Chords"/>). An imported bar (a reference, with its own body) is not one of them.
/// </summary>
public static class FreeBars
{
    public const string Class = "IfcReinforcingBar";
    public const int MaxPoints = 200, MaxCopies = 1000;
    /// <summary>How far a point may lie from the bar's plane for the bar to be planar (m).</summary>
    public const double PlaneTolerance = 0.001;
    /// <summary>The least distance between two consecutive control points (m).</summary>
    public const double MinSegment = 0.001;
    public static readonly string[] Codes = ["straight", "L", "U", "polyline", "free"];

    public static JsonArray J(Vec3 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6), Math.Round(p.Z, 6));
    public static Vec3? V(JsonNode? n) => n is JsonArray { Count: >= 3 } a && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y && Json.Number(a[2]) is { } z ? new Vec3(x, y, z) : null;
    static List<Vec3> Points(JsonNode? n) => n is JsonArray a ? [.. a.Select(V).OfType<Vec3>()] : [];

    /// <summary>Whether the entity is one of the module's free bars (an imported IfcReinforcingBar, a reference with its body, is not).</summary>
    public static bool Is(Entity e) => e.Class == Class && e.Attrs["points"] is JsonArray && !StoredBodies.Has(e);

    public static IEnumerable<Entity> Of(IModelView m) => m.OfClass(Class).Where(Is);

    public static FreeBarSpec SpecOf(Entity e)
    {
        var hooks = e.Attrs["hooks"] as JsonObject;
        return new FreeBarSpec(Points(e.Attrs["points"]), e.NumOrNull("diameter") ?? 0.012, e.Str("steel") ?? RebarShapes.DefaultSteel, e.NumOrNull("bendRadius"),
            FreeHook.From(hooks?["start"]), FreeHook.From(hooks?["end"]));
    }

    /// <summary>The bar worked out with the project's rules (their mandrel).</summary>
    public static FreeBarShape ShapeOf(IModelView m, Entity e)
    {
        var s = SpecOf(e);
        var shape = Shape(s, RebarRuleSection.BendRadius(m, s.Diameter));
        // In its host: the cover check against the box it follows (decision 1424), and in the members it is anchored into (decision 3491).
        var cover = FreeBarHosts.Check(m, e, s.Points, shape).ToList();
        return cover.Count == 0 ? shape : shape with { Issues = [.. shape.Issues, .. cover] };
    }

    static Vec3 Unit(Vec3 v) => v.Normalized();

    /// <summary><paramref name="v"/> made square to <paramref name="u"/> (a unit vector), unit length; null when it runs along it.</summary>
    static Vec3? Across(Vec3 v, Vec3 u)
    {
        var w = v - u * Vec3.Dot(v, u);
        return w.Length > 1e-9 ? w * (1 / w.Length) : null;
    }

    /// <summary>The way a hook at an end bends: its own, else into the bar's last bend, else down (along x for a vertical end).</summary>
    static Vec3 HookSide(FreeHook h, Vec3 u, Vec3? inward)
    {
        if (h.Toward is { } t && Across(t, u) is { } own) return own;
        if (inward is { } i) return i;
        return Across(new Vec3(0, 0, -1), u) ?? Across(new Vec3(1, 0, 0), u)!.Value;
    }

    /// <summary>
    /// The bar worked out from its spec and the rules' bend radius <paramref name="mandrel"/> (on the axis, m). Refuses a polygon of
    /// fewer than two points, or with two consecutive points closer than a millimetre.
    /// </summary>
    public static FreeBarShape Shape(FreeBarSpec s, double mandrel)
    {
        var pts = s.Points;
        if (pts.Count < 2) throw new CommandException("A bar has two points at least.");
        if (pts.Count > MaxPoints) throw new CommandException($"A bar has {MaxPoints} points at most.");
        for (var i = 0; i + 1 < pts.Count; i++)
            if ((pts[i + 1] - pts[i]).Length < MinSegment) throw new CommandException($"Points {i + 1} and {i + 2} of the bar are the same point.");
        var r = s.OwnRadius is { } own && own > 0 ? own : mandrel;
        var issues = new List<FreeBarIssue>();
        if (r < mandrel - 1e-9)
            issues.Add(new FreeBarIssue("mandrel", 0, FormattableString.Invariant($"The bend radius {Mm(r)} mm is under the mandrel's {Mm(mandrel)} mm for Ø{Mm(s.Diameter)}.")));
        // The polygon with the hooks' tails (a half turn's is built after the bends).
        var nominal = new List<Vec3>(pts);
        Vec3? InwardAt(IReadOnlyList<Vec3> p, int end, int prev, Vec3 u) => p.Count >= 3 ? Across(p[prev] - p[end], u) : null;
        var uEnd = Unit(pts[^1] - pts[^2]);
        var uStart = Unit(pts[0] - pts[1]);
        var sideEnd = s.End is { } he ? HookSide(he, uEnd, InwardAt(pts, pts.Count - 1, pts.Count - 3, uEnd)) : default;
        var sideStart = s.Start is { } hs ? HookSide(hs, uStart, InwardAt(pts, 0, 2, uStart)) : default;
        var halfStart = s.Start is { Angle: >= RebarShapes.HalfTurn };
        var halfEnd = s.End is { Angle: >= RebarShapes.HalfTurn };
        if (s.Start is { Angle: < RebarShapes.HalfTurn } h0 && h0.Length > 1e-9)
        {
            var a = h0.Angle * Math.PI / 180;
            nominal.Insert(0, pts[0] + (uStart * Math.Cos(a) + sideStart * Math.Sin(a)) * h0.Length);
        }
        if (s.End is { Angle: < RebarShapes.HalfTurn } h1 && h1.Length > 1e-9)
        {
            var a = h1.Angle * Math.PI / 180;
            nominal.Add(pts[^1] + (uEnd * Math.Cos(a) + sideEnd * Math.Sin(a)) * h1.Length);
        }
        var offset = nominal.Count > pts.Count && s.Start is { Angle: < RebarShapes.HalfTurn } ? 1 : 0;
        var n = nominal.Count;
        // Each corner's turn and the straight it needs on each side.
        var turn = new double[n];
        var tangent = new double[n];
        for (var i = 1; i + 1 < n; i++)
        {
            var (u, v) = (Unit(nominal[i] - nominal[i - 1]), Unit(nominal[i + 1] - nominal[i]));
            turn[i] = Math.Acos(Math.Clamp(Vec3.Dot(u, v), -1, 1));
            if (Math.PI - turn[i] < 1e-6)
            {
                issues.Add(new FreeBarIssue("fold", Math.Max(0, i - offset), FormattableString.Invariant($"The bar turns back on itself at point {Math.Max(0, i - offset) + 1}.")));
                turn[i] = 0;
            }
            tangent[i] = turn[i] < 1e-9 ? 0 : r * Math.Tan(turn[i] / 2);
        }
        // Shared between neighbouring bends: a straight too short for both gives each its share, and the bend a smaller radius (listed).
        var allowed = (double[])tangent.Clone();
        for (var j = 0; j + 1 < n; j++)
        {
            var len = (nominal[j + 1] - nominal[j]).Length;
            var need = tangent[j] + tangent[j + 1];
            if (need <= len + 1e-9) continue;
            var k = len / need;
            if (j > 0) allowed[j] = Math.Min(allowed[j], tangent[j] * k);
            if (j + 1 < n - 1) allowed[j + 1] = Math.Min(allowed[j + 1], tangent[j + 1] * k);
        }
        var radii = new double[n];
        for (var i = 1; i + 1 < n; i++)
        {
            if (turn[i] < 1e-9) continue;
            radii[i] = allowed[i] / Math.Tan(turn[i] / 2);
            if (allowed[i] < tangent[i] - 1e-9)
            {
                var at = Math.Clamp(i - offset, 0, pts.Count - 1);
                issues.Add(new FreeBarIssue("tight", at, FormattableString.Invariant($"The bend at point {at + 1} needs {Mm(tangent[i])} mm of straight bar on each side; there is room for a radius of {Mm(radii[i])} mm only, under the {Mm(r)} mm asked.")));
            }
        }
        // The centreline: straights between the bends, each bend an arc.
        var pieces = new List<Piece3>();
        var cur = nominal[0];
        for (var i = 1; i + 1 < n; i++)
        {
            var p = nominal[i];
            if (radii[i] <= 1e-9 || allowed[i] <= 1e-12)
            {
                if ((p - cur).Length > 1e-9) pieces.Add(new Line3(cur, p));
                cur = p;
                continue;
            }
            var (u, v) = (Unit(p - nominal[i - 1]), Unit(nominal[i + 1] - p));
            var t1 = p - u * allowed[i];
            if ((t1 - cur).Length > 1e-9) pieces.Add(new Line3(cur, t1));
            var toCentre = Across(v, u)!.Value;
            var c = t1 + toCentre * radii[i];
            pieces.Add(new Arc3(c, radii[i], -toCentre, u, turn[i]));
            cur = p + v * allowed[i];
        }
        if ((nominal[^1] - cur).Length > 1e-9) pieces.Add(new Line3(cur, nominal[^1]));
        // The half turns: round the bar's end at the radius, then the tail back along it.
        if (halfEnd && s.End is { } e1)
        {
            var e = nominal[^1];
            var arc = new Arc3(e + sideEnd * r, r, -sideEnd, uEnd, Math.PI);
            var far = e + sideEnd * (2 * r);
            pieces.Add(arc);
            if (e1.Length > 1e-9) pieces.Add(new Line3(far, far - uEnd * e1.Length));
        }
        if (halfStart && s.Start is { } e0)
        {
            var e = nominal[0];
            var arc = new Arc3(e + sideStart * r, r, -sideStart, uStart, Math.PI);
            var far = e + sideStart * (2 * r);
            var hook = new List<Piece3> { arc };
            if (e0.Length > 1e-9) hook.Add(new Line3(far, far - uStart * e0.Length));
            pieces.InsertRange(0, hook.AsEnumerable().Reverse().Select(x => x.Reversed()));
        }
        var nominalLength = 0.0;
        for (var i = 0; i + 1 < n; i++) nominalLength += (nominal[i + 1] - nominal[i]).Length;
        foreach (var (h, half) in new[] { (s.Start, halfStart), (s.End, halfEnd) })
            if (half && h != null) nominalLength += Math.PI * r + h.Length;
        var developed = pieces.Sum(x => x.Length);
        // Its plane: the polygon's, the half turns' far ends with it.
        var all = new List<Vec3>(nominal);
        if (halfStart) all.Add(nominal[0] + sideStart * (2 * r));
        if (halfEnd) all.Add(nominal[^1] + sideEnd * (2 * r));
        var (planar, normal) = PlaneOf(all);
        var code = planar && s.Start == null && s.End == null ? CodeOf(pts, normal) : planar ? "polyline" : "free";
        return new FreeBarShape(nominal, pieces, r, mandrel, nominalLength, developed, planar, normal, code, issues);
    }

    static string Mm(double m) => Math.Round(m * 1000, 1).ToString("0.#", CultureInfo.InvariantCulture);

    /// <summary>
    /// Whether the points lie in one plane (within <see cref="PlaneTolerance"/>), and its normal: the widest triangle's from the first
    /// point and the farthest; for points on a line, the horizontal square to it (x for a vertical line).
    /// </summary>
    public static (bool Planar, Vec3 Normal) PlaneOf(IReadOnlyList<Vec3> pts)
    {
        var p0 = pts[0];
        var far = pts.OrderByDescending(p => (p - p0).Length).First();
        var axis = far - p0;
        Vec3? normal = null;
        var best = 1e-9;
        foreach (var p in pts)
        {
            var c = Vec3.Cross(axis, p - p0);
            if (c.Length > best * Math.Max(1, axis.Length)) { best = c.Length / Math.Max(1, axis.Length); normal = c; }
        }
        if (normal is not { } nn || best < 1e-6)
        {
            var u = axis.Length > 1e-12 ? axis * (1 / axis.Length) : new Vec3(1, 0, 0);
            var h = Vec3.Cross(u, Vec3.UnitZ);
            return (true, h.Length > 1e-6 ? h * (1 / h.Length) : new Vec3(1, 0, 0));
        }
        var nrm = nn * (1 / nn.Length);
        // A normal pointing up, or towards +y, +x: the same for the same plane however the bar runs.
        if (nrm.Z < -1e-9 || (Math.Abs(nrm.Z) <= 1e-9 && (nrm.Y < -1e-9 || (Math.Abs(nrm.Y) <= 1e-9 && nrm.X < 0)))) nrm = -nrm;
        return (pts.All(p => Math.Abs(Vec3.Dot(p - p0, nrm)) <= PlaneTolerance), nrm);
    }

    /// <summary>A planar bar without hooks by its standard shape: straight (two points), L (one square bend), U (two square bends the same way), else polyline.</summary>
    static string CodeOf(IReadOnlyList<Vec3> pts, Vec3 normal)
    {
        if (pts.Count == 2) return "straight";
        static bool Square(Vec3 a, Vec3 b) => Math.Abs(Vec3.Dot(a.Normalized(), b.Normalized())) < Math.Sin(0.5 * Math.PI / 180);
        if (pts.Count == 3 && Square(pts[1] - pts[0], pts[2] - pts[1])) return "L";
        if (pts.Count == 4 && Square(pts[1] - pts[0], pts[2] - pts[1]) && Square(pts[2] - pts[1], pts[3] - pts[2])
            && Vec3.Dot(Vec3.Cross(pts[1] - pts[0], pts[2] - pts[1]), Vec3.Cross(pts[2] - pts[1], pts[3] - pts[2])) > 0) return "U";
        return "polyline";
    }

    /// <summary>A bar's shape code by its own attributes (the 2D bars' default radius: the code does not depend on it); "free" when it cannot be worked out.</summary>
    public static string CodeOf(Entity e) => Codes_.GetValue(e, x =>
    {
        try { var s = SpecOf(x); return Shape(s, RebarShapes.BendRadius(s.Diameter)).Code; }
        catch (CommandException) { return "free"; }
    });

    /// <summary>
    /// Each bar's code once (an entity is never changed, only replaced): the next free mark reads every bar's prefix, so thousands
    /// of bars added in one batch worked every earlier bar's shape out again for each new one (decision 2786).
    /// </summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Entity, string> Codes_ = new();

    /// <summary>The shape's label as the schedule writes it: the 2D catalogue's for a standard shape, else "Free form".</summary>
    public static string LabelOf(string code) => code == "free" ? "Free form" : RebarShapes.Def(code).Label;

    // ------------------------------------------------------------ the set

    public static int Count(Entity e) => (int)Math.Clamp(Math.Round(e.Num("count", 1)), 1, MaxCopies);

    /// <summary>
    /// Where each bar of the set stands, as an offset from the first: <c>count</c> bars <c>spacing</c> apart, along <c>path</c> when it
    /// has one (each bar moved to the point that far along it; spacing 0 spreads them over the path), else along <c>direction</c>
    /// (none: the bar's plane's normal). A set turned along its path (<see cref="AlignKey"/>) turns its copies too: <see cref="Copies"/>.
    /// </summary>
    public static List<Vec3> Offsets(Entity e, FreeBarShape shape) => [.. Copies(e, shape).Select(c => c.By)];

    /// <summary>The set's own key: its copies turned with its path's direction, not only moved along it (decision 3404).</summary>
    public const string AlignKey = "alignToPath";

    /// <summary>Whether the set's copies turn with its path (<see cref="AlignKey"/>; a set without a path has none).</summary>
    public static bool Aligned(Entity e) => e.Attrs[AlignKey] is JsonValue v && v.TryGetValue<bool>(out var b) && b && e.Attrs["path"] is JsonArray;

    /// <summary>A path's direction at a vertex is the mean of its two pieces' when they turn by this much at most (a curve given by points); else, at a corner, each piece keeps its own.</summary>
    public const double SmoothTurn = 15 * Math.PI / 180;

    /// <summary>
    /// Each bar of the set as the first one moved (<see cref="BarCopy.By"/>) and, along a path with <see cref="AlignKey"/>, turned about
    /// the path's first point by the change of the path's direction (its heading in plan and its grade; no roll) from its start to
    /// where the copy stands (decision 3404). Along a path given by points on a curve, the direction between two points runs from one
    /// point's to the next's (each the mean of its two pieces', the ends' carried on as the curve goes), so the copies turn with the
    /// curve itself and not by the chords; at a corner (a turn of more than 15°) each piece keeps its own direction.
    /// </summary>
    public static List<BarCopy> Copies(Entity e, FreeBarShape shape)
    {
        var count = Count(e);
        var spacing = Math.Max(0, e.Num("spacing", 0));
        var o = new List<BarCopy> { BarCopy.Moved(Vec3.Zero) };
        if (count == 1) return o;
        if (Points(e.Attrs["path"]) is { Count: >= 2 } path)
        {
            var cum = new double[path.Count];
            for (var i = 1; i < path.Count; i++) cum[i] = cum[i - 1] + (path[i] - path[i - 1]).Length;
            var total = cum[^1];
            if (total < 1e-9) return o;
            var step = spacing > 1e-9 ? spacing : total / (count - 1);
            var frames = Aligned(e) ? PathFrames(path) : null;
            var start = frames != null ? Frame(frames[0].Start) : default;
            for (var k = 1; k < count; k++)
            {
                var sAt = k * step;
                if (sAt > total + 1e-9) break;
                var i = Math.Clamp(Array.FindLastIndex(cum, c => c <= sAt + 1e-12), 0, path.Count - 2);
                var seg = cum[i + 1] - cum[i];
                var f = seg < 1e-12 ? 0 : Math.Clamp((sAt - cum[i]) / seg, 0, 1);
                var by = path[i] + (path[i + 1] - path[i]) * f - path[0];
                if (frames == null) { o.Add(BarCopy.Moved(by)); continue; }
                var (a, b) = frames[i];
                var now = Frame((a.H + (b.H - a.H) * f, a.G + (b.G - a.G) * f));
                o.Add(BarCopy.Turn(by, path[0], start, now));
            }
            return o;
        }
        if (spacing <= 1e-9) return o;
        var dir = V(e.Attrs["direction"]) is { } d && d.Length > 1e-9 ? d * (1 / d.Length) : shape.Normal;
        for (var k = 1; k < count; k++) o.Add(BarCopy.Moved(dir * (k * spacing)));
        return o;
    }

    static (double H, double G) HeadingOf(Vec3 t) => (Math.Atan2(t.Y, t.X), Math.Atan2(t.Z, Math.Sqrt(t.X * t.X + t.Y * t.Y)));

    static double Wrap(double a) => Math.IEEERemainder(a, 2 * Math.PI);

    /// <summary>The frame at a heading and grade: along the path, across it level (to its left), and its up.</summary>
    static (Vec3 T, Vec3 L, Vec3 U) Frame((double H, double G) a)
    {
        var t = new Vec3(Math.Cos(a.G) * Math.Cos(a.H), Math.Cos(a.G) * Math.Sin(a.H), Math.Sin(a.G));
        var l = new Vec3(-Math.Sin(a.H), Math.Cos(a.H), 0);
        return (t, l, Vec3.Cross(t, l));
    }

    /// <summary>Each piece of the path's direction (heading, grade) at its start and at its end, the headings unwrapped from the piece's own.</summary>
    static ((double H, double G) Start, (double H, double G) End)[] PathFrames(IReadOnlyList<Vec3> path)
    {
        var n = path.Count - 1;
        var d = new Vec3[n];
        for (var i = 0; i < n; i++) d[i] = (path[i + 1] - path[i]).Length > 1e-12 ? (path[i + 1] - path[i]).Normalized() : (i > 0 ? d[i - 1] : new Vec3(1, 0, 0));
        bool Smooth(int v) => v >= 1 && v < n && Math.Acos(Math.Clamp(Vec3.Dot(d[v - 1], d[v]), -1, 1)) <= SmoothTurn;
        (double H, double G) Mean(int v) => HeadingOf(d[v - 1] + d[v]);
        (double H, double G) Near((double H, double G) a, double h) => (h + Wrap(a.H - h), a.G);
        var o = new ((double H, double G), (double H, double G))[n];
        for (var i = 0; i < n; i++)
        {
            var own = HeadingOf(d[i]);
            var a = own;
            var b = own;
            if (Smooth(i)) a = Near(Mean(i), own.H);
            else if (i == 0 && Smooth(1)) { var m = Near(Mean(1), own.H); a = (2 * own.H - m.H, 2 * own.G - m.G); }
            if (Smooth(i + 1)) b = Near(Mean(i + 1), own.H);
            else if (i == n - 1 && Smooth(n - 1)) { var m = Near(Mean(n - 1), own.H); b = (2 * own.H - m.H, 2 * own.G - m.G); }
            o[i] = (a, b);
        }
        return o;
    }

    // ------------------------------------------------------------ the body

    /// <summary>The centreline as points: straights by their ends, arcs in chords by <see cref="Chords"/>.</summary>
    public static List<Vec3> Chain(IReadOnlyList<Piece3> pieces)
    {
        var o = new List<Vec3>();
        void Add(Vec3 p) { if (o.Count == 0 || (o[^1] - p).Length > 1e-9) o.Add(p); }
        foreach (var x in pieces)
        {
            if (x is Arc3 a)
            {
                var k = Chords.Count(a.R, a.Sweep);
                for (var i = 0; i <= k; i++) Add(a.Point(a.Sweep * i / k));
            }
            else { Add(x.Start); Add(x.End); }
        }
        return o;
    }

    /// <summary>
    /// A disk of <paramref name="radius"/> swept along <paramref name="chain"/>: a ring of <see cref="Chords.Circle"/> sides at each point,
    /// in the plane halving the turn there (so a sharp corner is mitred), carried along without twisting, closed by its two ends.
    /// </summary>
    public static Solid? Tube(IReadOnlyList<Vec3> chain, double radius, string? tag = null)
    {
        if (chain.Count < 2 || radius <= 1e-9) return null;
        var sides = Chords.Circle(radius);
        var n = chain.Count;
        var dirs = new Vec3[n - 1];
        for (var i = 0; i + 1 < n; i++) dirs[i] = Unit(chain[i + 1] - chain[i]);
        var (a, _) = VecMath.PlaneBasis(dirs[0]);
        var verts = new List<Vec3>(n * sides);
        for (var i = 0; i < n; i++)
        {
            var din = dirs[Math.Max(0, i - 1)];
            var dout = dirs[Math.Min(n - 2, i)];
            // The frame carried from the piece before onto this one, square to the way in.
            a = Across(a, din) ?? VecMath.PlaneBasis(din).U;
            var b = Vec3.Cross(din, a);
            var plane = (din + dout).Length > 1e-9 ? Unit(din + dout) : din;
            var c = chain[i];
            for (var k = 0; k < sides; k++)
            {
                var t = 2 * Math.PI * k / sides;
                var p = c + (a * Math.Cos(t) + b * Math.Sin(t)) * radius;
                // Onto the halving plane along the way in.
                var den = Vec3.Dot(din, plane);
                verts.Add(Math.Abs(den) > 1e-9 ? p - din * (Vec3.Dot(p - c, plane) / den) : p);
            }
            if (i + 1 < n) a = Across(a, dout) ?? VecMath.PlaneBasis(dout).U;
        }
        var faces = new List<FaceInput>();
        for (var i = 0; i + 1 < n; i++)
            for (var k = 0; k < sides; k++)
            {
                int p0 = i * sides + k, p1 = i * sides + (k + 1) % sides, q0 = p0 + sides, q1 = p1 + sides;
                faces.Add(new FaceInput([p0, p1, q1]));
                faces.Add(new FaceInput([p0, q1, q0]));
            }
        faces.Add(new FaceInput([.. Enumerable.Range(0, sides).Reverse()]));
        faces.Add(new FaceInput([.. Enumerable.Range((n - 1) * sides, sides)]));
        return SolidBuilder.Make(verts, faces, tag);
    }

    /// <summary>
    /// <see cref="Tube"/> along <paramref name="chain"/>, the same body moved for every chain of the same shape (decision 3402): a
    /// bridge's thousands of bars of a few shapes in different sets share one body, so the session tessellates, simplifies and
    /// outlines each shape once (<c>Session.MovedPart</c>). Kept by the chain's points from its first (to 1e-10 m) and the radius;
    /// the bodies are a translation of one built at the origin, the same as one built in place within 1e-9 m.
    /// </summary>
    public static Solid? SharedTube(IReadOnlyList<Vec3> chain, double radius)
    {
        if (chain.Count < 2 || radius <= 1e-9) return null;
        var o = chain[0];
        // Whole units of 1e-10 m (a long: no „-0” for a coordinate a rounding left just under zero).
        static long U(double v) => (long)Math.Round(v * 1e10);
        var key = new System.Text.StringBuilder(chain.Count * 30);
        key.Append(U(radius));
        foreach (var p in chain)
        {
            var r = p - o;
            key.Append('|').Append(U(r.X)).Append(',').Append(U(r.Y)).Append(',').Append(U(r.Z));
        }
        var k = key.ToString();
        if (!Tubes.TryGetValue(k, out var body))
        {
            body = Tube([.. chain.Select(p => p - o)], radius);
            if (body == null) return null;
            if (Tubes.Count >= MaxTubes) Tubes.Clear();
            Tubes[k] = body;
        }
        return SolidBuilder.Translate(body, o);
    }

    /// <summary>The bodies kept by shape (<see cref="SharedTube"/>); emptied when it holds <see cref="MaxTubes"/>.</summary>
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Solid> Tubes = new();
    const int MaxTubes = 4096;

    public static ElementGeometry? Geometry(Entity e, IModelView m, IServices services)
    {
        if (!Is(e)) return null;
        FreeBarShape shape;
        try { shape = ShapeOf(m, e); }
        catch (CommandException ex) { return new ElementGeometry([], Diagnostics: [ex.Message]); }
        var d = e.NumOrNull("diameter") ?? 0.012;
        var chain = Chain(shape.Centreline);
        var parts = new List<GeometryPart>();
        var copies = Copies(e, shape);
        // The set's bars are one body moved (decision 2786): built once, each copy its translation, sharing its faces, so the
        // session tessellates, simplifies and outlines it once for the set; a copy turned along the path (decision 3404) is that
        // body turned, drawn from its render turned. Every copy stays a part of its own in world coordinates: the quantities,
        // drawings, picking and exports see each bar as before.
        if (SharedTube(chain, d / 2) is { } first)
            for (var k = 0; k < copies.Count; k++)
                parts.Add(new GeometryPart($"Bar {k + 1}", RebarShapes.ColorOf(d), k == 0 ? first : copies[k].Place(first), null, copies.Count == 1 ? "bar" : $"bar:{k}"));
        var plan = new List<PlanItem>();
        foreach (var c in copies) plan.Add(new PlanItem("line", false, [.. chain.Select(p => c.Apply(p).Xy)]));
        return new ElementGeometry(parts, plan);
    }

    // ------------------------------------------------------------ what it comes to

    /// <summary>The nominal length one bar is scheduled at, with its count; its mass (by <see cref="MassPerMetre"/>).</summary>
    public static (int Count, double Length, double Developed, double Mass) Totals(IModelView m, Entity e, FreeBarShape shape)
    {
        var count = Offsets(e, shape).Count;
        return (count, shape.NominalLength, shape.DevelopedLength, count * shape.NominalLength * MassPerMetre(e));
    }

    /// <summary>A bar's own cross-section area (mm², decision 3405: a 15.7 mm strand is 150 mm², not the 194 of its diameter), or null.</summary>
    public const string AreaKey = "area";
    /// <summary>A bar's own mass per metre (kg/m), or null: before <see cref="AreaKey"/> when both are given.</summary>
    public const string MassKey = "massPerMetre";

    /// <summary>The mass per metre the bar's own area or mass says (its mass first), or null when it has neither.</summary>
    public static double? OwnMassPerMetre(Entity e) =>
        e.NumOrNull(MassKey) is { } kg && kg > 0 ? kg : e.NumOrNull(AreaKey) is { } mm2 && mm2 > 0 ? mm2 * 1e-6 * RebarShapes.SteelDensity : null;

    /// <summary>The mass per metre a bar is counted at in the quantities, the schedules and its mass: its own, else its diameter's (decision 3405).</summary>
    public static double MassPerMetre(Entity e) => OwnMassPerMetre(e) ?? RebarShapes.MassPerMetre(e.NumOrNull("diameter") ?? 0.012);

    /// <summary>The cross-section area (m²) a bar is written with: its own, else its own mass's at the steel's density, else its diameter's circle. Its body stays the nominal diameter's.</summary>
    public static double AreaOf(Entity e)
    {
        if (e.NumOrNull(AreaKey) is { } mm2 && mm2 > 0) return mm2 * 1e-6;
        if (e.NumOrNull(MassKey) is { } kg && kg > 0) return kg / RebarShapes.SteelDensity;
        var d = e.NumOrNull("diameter") ?? 0.012;
        return Math.PI * d * d / 4;
    }

    static IEnumerable<QuantitySet> Quantities(Entity e, ElementGeometry? g, IModelView m)
    {
        if (!Is(e)) yield break;
        FreeBarShape shape;
        try { shape = ShapeOf(m, e); } catch (CommandException) { yield break; }
        var (count, length, _, mass) = Totals(m, e, shape);
        yield return new QuantitySet("Qto_ReinforcingElementBaseQuantities", [new Quantity("Count", count, "COUNT"), new Quantity("Length", count * length, "LENGTH"), new Quantity("Weight", mass, "WEIGHT")]);
    }

    /// <summary>What the schedule notes of a free bar: its developed length beside the nominal one, and, bent in 3D, that BVBS's BF2D cannot hold it.</summary>
    public static string NoteOf(FreeBarShape shape, double developed, Notation? notation = null)
    {
        // Written as the project's notation says (decision 1423), Lapin's by default: „developed 4.64 m; 3D, not in BF2D”.
        var n = notation ?? RebarNotation.Default;
        var text = n.Format("schedule.developed", k => k == "length" ? developed.ToString("0.00", CultureInfo.InvariantCulture) : null);
        return shape.Planar ? text : text + "; " + n.Format("schedule.in3d", _ => null);
    }

    /// <summary>A planar bar as a 2D bar of the rebar module in its plane (a polyline, its half-turn hooks as 2D hooks), for BVBS's BF2D and the bending schedule; null when it is not planar.</summary>
    public static RebarSpec? Flat(Entity e, FreeBarShape shape)
    {
        if (!shape.Planar) return null;
        var s = SpecOf(e);
        var (u, v) = Basis(shape);
        var o = shape.Nominal[0];
        Vec2 P(Vec3 p) => new(Vec3.Dot(p - o, u), Vec3.Dot(p - o, v));
        var verts = shape.Nominal.Select(P).ToList();
        Hook? Half(FreeHook? h, bool start)
        {
            if (h is not { Angle: >= RebarShapes.HalfTurn }) return null;
            // The side it turns to, read in the plane as the 2D hooks read it (u.Perp unless flipped; the start's the other way).
            var (end, prev) = start ? (verts[0], verts[1]) : (verts[^1], verts[^2]);
            var dir = (end - prev).Normalized();
            // The half turn's centre lies on the side it turns to.
            var arc = start ? shape.Centreline.OfType<Arc3>().First() : shape.Centreline.OfType<Arc3>().Last();
            var c2 = P(arc.C) - end;
            var flip = Vec2.Dot(c2, dir.Perp) < 0;
            return new Hook(180, h.Length, start ? !flip : flip);
        }
        return new RebarSpec("polyline", new Dictionary<string, double> { ["bendRadius"] = shape.Radius }, verts, s.Diameter, Half(s.Start, true), Half(s.End, false), BendRadius: shape.Radius);
    }

    static (Vec3 U, Vec3 V) Basis(FreeBarShape shape)
    {
        var first = shape.Nominal[1] - shape.Nominal[0];
        var u = Across(first, shape.Normal) ?? VecMath.PlaneBasis(shape.Normal).U;
        return (u, Vec3.Cross(shape.Normal, u));
    }

    /// <summary>What the interface and a script read of a bar: its shape, lengths, mass, count, mark and what the bend check found.</summary>
    public static JsonObject Describe(IModelView m, Entity e)
    {
        var shape = ShapeOf(m, e);
        var (count, length, developed, mass) = Totals(m, e, shape);
        var st = RebarSettings.Of(m);
        var o = new JsonObject
        {
            ["shape"] = shape.Code, ["shapeLabel"] = LabelOf(shape.Code), ["planar"] = shape.Planar, ["mark"] = RebarMarks.TextOf(st, e),
            ["count"] = count, ["nominalLength"] = Math.Round(length, 4), ["developedLength"] = Math.Round(developed, 4), ["mass"] = Math.Round(mass, 3),
            ["bendRadius"] = Math.Round(shape.Radius, 5), ["mandrelRadius"] = Math.Round(shape.Mandrel, 5), ["normal"] = J(shape.Normal),
            ["area"] = Math.Round(AreaOf(e) * 1e6, 3), ["massPerMetre"] = Math.Round(MassPerMetre(e), 5), ["ownMass"] = OwnMassPerMetre(e) != null,
            ["bvbs"] = shape.Planar ? "BF2D" : "BF3D only",
            ["issues"] = new JsonArray([.. shape.Issues.Select(x => (JsonNode)x.ToJson())]),
            ["display"] = RebarDisplay.Of(e, RebarDisplay.FreeKind(e), st).ToJson(),
        };
        // The members it is anchored into, with the length it has in each (decision 3493).
        if (FreeBarHosts.Anchors(e).Count > 0) o["anchored"] = FreeBarHosts.AnchoredLengths(m, e, shape);
        return o;
    }

    // ------------------------------------------------------------ registration

    static readonly HashSet<string> Keys = [FreeBarHosts.CoverKey, FreeBarHosts.FollowKey, FreeBarHosts.AnchorsKey, FreeBarHosts.AnchorageKey, "points", "diameter", "steel", "bendRadius", "hooks", "mark", RebarMarks.PrefixKey, Rebars.PartitionKey, "host", "count", "spacing", "direction", "path", AlignKey, AreaKey, MassKey, "excludeSchedule", "name", RebarDisplay.Key, LabelStyle.Key];

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Free bar", [
            new("mark", "Mark", "number", Min: 1), new("diameter", "Diameter", "length", Min: 0.004, Max: 0.05),
            new("steel", "Steel", "choice", Choices: RebarShapes.Steels), new("bendRadius", "Bend radius", "length", Min: 0),
            new("count", "Bars in the set", "number", Min: 1), new("spacing", "Spacing", "length", Min: 0), new(AlignKey, "Turned along the path", "bool"),
            new(AreaKey, "Own area (mm²)", "number", Min: 0), new(MassKey, "Own mass per metre (kg/m)", "number", Min: 0),
            new("excludeSchedule", "Not in the schedule", "bool"), new(Rebars.PartitionKey, "Partition", "text"),
        ], "#0f766e"));
        r.Geometry(Class, Geometry);
        r.Quantities(Class, Quantities);
        var ifc = new FreeBarIfc();
        r.Service<IIfcReinforcingBars>(ifc);
        r.Service<IIfcElementSets>(ifc);
        r.Service<IElementPlacement>(new FreeBarPlacement());
        // Bars that follow their host, carried when it changes (decision 1424).
        r.Service<ICommandFollowUp>(new FreeBarFollowUp());

        // A free bar: {points: [[x, y, z]…] (model m), diameter?, steel?, bendRadius?, hooks?: {start?, end?: {angle, length?, toward?}},
        // mark?, markPrefix?, partition?, host?, anchorHosts?: [id…], anchorage? (m), cover? (m), followHost?, storeyId?, count?, spacing?, direction?: [x, y, z], path?: [[x, y, z]…], alignToPath?,
        // area? (mm²), massPerMetre? (kg/m), name?};
        // fromCurve: a drafted line's id instead of points (its points copied).
        r.Command("addBar", "Free bar", (ctx, a) => new JsonObject { ["id"] = Add(ctx, a).Id });
        // A bar drawn on a view made a bar of the model (decision 1425): {id}.
        r.Command("toModel", "Bar to the model", (ctx, a) => FreeBarConvert.ToModel(ctx, a));
        // A free bar changed: any of addBar's keys (null removes an optional one: bendRadius, hooks, host, anchorHosts, anchorage, direction, path, markPrefix, partition).
        r.Command("updateBar", "Change free bar", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") is { } found && Is(found) ? found : throw new CommandException("There is no such free bar.");
            var attrs = e.CloneAttrs();
            Write(ctx, attrs, a, creating: false);
            Shape(SpecOf(new Entity("", Class, "", attrs)), RebarRuleSection.BendRadius(ctx.Model, Json.Number(attrs["diameter"]) ?? 0.012));
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } given ? given : e.Name;
            attrs.Remove("name");
            // Its points as given now are laid against its host as it is now (decision 1424).
            FreeBarHosts.Sync(ctx.Model, ctx.Services, attrs);
            ctx.Replace(e.With(attrs: attrs, name: name));
            return null;
        });
        r.Query("describeBar", (q, a) => q.Model.Get((string?)a["id"] ?? "") is { } e && Is(e) ? Describe(q.Model, e) : null);
    }

    /// <summary>A free bar made from <c>addBar</c>'s arguments, on its storey: its mark the next free one unless given.</summary>
    public static Entity Add(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
            var attrs = new JsonObject { ["diameter"] = 0.012 };
            Write(ctx, attrs, a, creating: true);
            var shape = Shape(SpecOf(new Entity("", Class, "", attrs)), RebarRuleSection.BendRadius(m, Json.Number(attrs["diameter"]) ?? 0.012));
            var marks = MarkMemo.For(m);
            attrs["mark"] ??= marks.Next(m, (string?)attrs[Rebars.PartitionKey], shape.Code, (string?)attrs[RebarMarks.PrefixKey]);
            // A set made without a direction keeps the one it was laid along (the bar's plane's normal now), so moving a point later does not turn it.
            if (Count(new Entity("", Class, "", attrs)) > 1 && attrs["direction"] == null && attrs["path"] == null) attrs["direction"] = J(shape.Normal);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } given ? given : $"{LabelOf(shape.Code)} bar {Rebars.Mark(new Entity("", Class, "", attrs))}";
            attrs.Remove("name");
            FreeBarHosts.Sync(m, ctx.Services, attrs);
            var e = new Entity(ctx.NewId(), Class, name, attrs, "MAIN");
            ctx.Add(e);
            var storey = StoreyFor(m, a, attrs);
            Spatial.Contain(ctx, storey.Id, e.Id);
            marks.Added(m, e);
        return e;
    }

    /// <summary>
    /// The next free marks as the last bar added left them (decision 2786): a batch of thousands of addBar read every bar's mark
    /// for each new one. Kept per model for as long as nothing else changed it (its revision is the one the last bar left); else
    /// read again from every bar (<see cref="Rebars.NextMarkFor"/>).
    /// </summary>
    sealed class MarkMemo
    {
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IModelView, MarkMemo> Of = new();
        readonly Dictionary<(string Partition, string Prefix), int> _next = [];
        long _revision = -1;

        public static MarkMemo For(IModelView m)
        {
            var memo = Of.GetValue(m, _ => new MarkMemo());
            if (memo._revision != m.Revision) { memo._next.Clear(); memo._revision = m.Revision; }
            return memo;
        }

        public int Next(IModelView m, string? partition, string shape, string? ownPrefix)
        {
            var key = (partition?.Trim() ?? "", ownPrefix?.Trim() ?? RebarMarks.PrefixOf(RebarSettings.Of(m), RebarMarks.GroupOf(shape)));
            if (!_next.TryGetValue(key, out var next)) _next[key] = next = Rebars.NextMarkFor(m, partition, shape, ownPrefix);
            return next;
        }

        /// <summary>The bar just added: its mark taken in its partition and prefix, the model as it left it.</summary>
        public void Added(IModelView m, Entity bar)
        {
            var key = (Rebars.Partition(bar), RebarMarks.PrefixOf(RebarSettings.Of(m), bar));
            if (_next.TryGetValue(key, out var next)) _next[key] = Math.Max(next, Rebars.Mark(bar) + 1);
            _revision = m.Revision;
        }
    }

    /// <summary>The storey a new bar goes on: the one named, else its host's, else the highest whose level is under its lowest point, else the first.</summary>
    static Entity StoreyFor(IModelView m, JsonObject a, JsonObject attrs)
    {
        if ((string?)a["storeyId"] is { Length: > 0 } sid) return Spatial.Require(m, sid, IfcClass.BuildingStorey);
        if ((string?)attrs["host"] is { } h && Spatial.StoreyOf(m, h) is { } hs) return hs;
        var storeys = Spatial.Storeys(m).ToList();
        if (storeys.Count == 0) throw new CommandException("A bar stands on a storey: the project has none.");
        var low = Points(attrs["points"]).Min(p => p.Z);
        return storeys.Where(s => s.Num("elevation") <= low + 1e-6).OrderByDescending(s => s.Num("elevation")).FirstOrDefault() ?? storeys[0];
    }

    static void Write(ICommandContext ctx, JsonObject attrs, JsonObject a, bool creating)
    {
        var m = ctx.Model;
        // From a drafted line, polyline or arc (on any view: a section's lies in its plane), its points copied, no link kept (S2).
        if (a["points"] == null && (string?)a["fromCurve"] is { Length: > 0 } curveId)
        {
            var curve = m.Get(curveId) ?? throw new CommandException("There is no such line.");
            var run = ctx.Services.All<IDraftedGeometry>().Select(x => x.RunsOf(m, ctx.Services, curve)).FirstOrDefault(x => x is { Count: > 0 })?[0]
                ?? throw new CommandException("A bar follows a drafted line, polyline or arc.");
            var from = run.Points.Concat(run.Closed ? [run.Points[0]] : []).ToList();
            a = (JsonObject)a.DeepClone();
            a.Remove("fromCurve");
            a["points"] = new JsonArray([.. from.Select(p => (JsonNode)J(p))]);
        }
        if (a["points"] != null || creating)
        {
            var pts = a["points"] is JsonArray pa ? pa.Select(x => V(x) ?? throw new CommandException("A bar's point is [x, y, z] in metres.")).ToList() : throw new CommandException("A bar is given its points: [[x, y, z]…].");
            if (pts.Count < 2) throw new CommandException("A bar has two points at least.");
            if (pts.Count > MaxPoints) throw new CommandException($"A bar has {MaxPoints} points at most.");
            attrs["points"] = new JsonArray([.. pts.Select(p => (JsonNode)J(p))]);
        }
        if (Json.Number(a["diameter"]) is { } d)
            attrs["diameter"] = d >= 0.004 && d <= 0.05 ? d : throw new CommandException("A bar's diameter is 4 to 50 mm.");
        if (a.ContainsKey("steel")) { if (((string?)a["steel"])?.Trim() is { Length: > 0 } steel) attrs["steel"] = steel; else attrs.Remove("steel"); }
        else if (creating)
        {
            var completed = new JsonObject();
            RebarRuleSection.Complete(m, completed, Json.Number(attrs["diameter"]) ?? 0.012, "polyline");
            if ((string?)completed["steel"] is { } ruled) attrs["steel"] = ruled;
        }
        if (a.ContainsKey("bendRadius"))
        {
            if (Json.Number(a["bendRadius"]) is { } br) attrs["bendRadius"] = br > 0 && br <= 2 ? br : throw new CommandException("A bend radius is above 0 and at most 2 m.");
            else attrs.Remove("bendRadius");
        }
        if (a.ContainsKey("hooks"))
        {
            if (a["hooks"] is JsonObject ho)
            {
                var hooks = attrs["hooks"] as JsonObject is { } kept ? (JsonObject)kept.DeepClone() : new JsonObject();
                foreach (var end in new[] { "start", "end" })
                {
                    if (!ho.ContainsKey(end)) continue;
                    if (ho[end] is JsonObject h && Json.Number(h["angle"]) is { } angle && angle > 0)
                    {
                        if (angle > 180) throw new CommandException("A hook bends by 180° at most.");
                        var dia = Json.Number(attrs["diameter"]) ?? 0.012;
                        var length = Json.Number(h["length"]) ?? RebarRuleSection.HookLength(m, dia, angle);
                        if (!(length >= 0 && length <= 2)) throw new CommandException("A hook's tail is 0 to 2 m.");
                        hooks[end] = new FreeHook(angle, length, V(h["toward"])).ToJson();
                    }
                    else hooks.Remove(end);
                }
                if (hooks.Count > 0) attrs["hooks"] = hooks; else attrs.Remove("hooks");
            }
            else attrs.Remove("hooks");
        }
        if (Json.Number(a["mark"]) is { } mark) attrs["mark"] = mark >= 1 ? Math.Round(mark) : throw new CommandException("A mark is a whole number from 1.");
        foreach (var key in new[] { RebarMarks.PrefixKey, Rebars.PartitionKey })
            if (a.ContainsKey(key)) { if (((string?)a[key])?.Trim() is { Length: > 0 } t) attrs[key] = t; else attrs.Remove(key); }
        if (a.ContainsKey("host"))
        {
            if ((string?)a["host"] == "auto")
            {
                // The concrete element its first point lies in (decision 1424): the smallest whose box holds it; none: no host.
                var first = V((attrs["points"] as JsonArray)?[0]);
                var found = first is { } p0 ? FreeBarHosts.HostAt(m, ctx.Services, p0) : null;
                if (found != null) attrs["host"] = found.Id; else attrs.Remove("host");
            }
            else if ((string?)a["host"] is { Length: > 0 } hostId)
            {
                var host = m.Get(hostId) ?? throw new CommandException("There is no such host.");
                if (host.Class.EndsWith("Type", StringComparison.Ordinal) || Is(host)) throw new CommandException("A bar's host is an element: a beam, a column, a slab, a wall, a footing.");
                attrs["host"] = host.Id;
            }
            else attrs.Remove("host");
        }
        // The members its ends continue into (decision 3491): elements, the host and repeats left out; null or [] removes them.
        if (a.ContainsKey("anchorHosts"))
        {
            var ids = new List<string>();
            if (a["anchorHosts"] is JsonArray anchors)
                foreach (var x in anchors)
                {
                    var anchorId = x is JsonValue av0 && av0.TryGetValue<string>(out var sid) ? sid : throw new CommandException("A member a bar is anchored into is given by its id.");
                    var anchor = m.Get(anchorId) ?? throw new CommandException("There is no such member to anchor the bar into.");
                    if (anchor.Class.EndsWith("Type", StringComparison.Ordinal) || Is(anchor) || anchor.Class == Class)
                        throw new CommandException("A bar is anchored into an element: a beam, a column, a slab, a wall, a footing.");
                    if (!ids.Contains(anchorId)) ids.Add(anchorId);
                }
            if (ids.Count > 0) attrs[FreeBarHosts.AnchorsKey] = new JsonArray([.. ids.Select(x => (JsonNode)x)]); else attrs.Remove(FreeBarHosts.AnchorsKey);
        }
        // Its host is never one of them.
        if (attrs[FreeBarHosts.AnchorsKey] is JsonArray listed && (string?)attrs["host"] is { } own && listed.Any(x => (string?)x == own))
        {
            var left = listed.Select(x => (string?)x).Where(x => x != own).Select(x => (JsonNode?)x).ToArray();
            if (left.Length > 0) attrs[FreeBarHosts.AnchorsKey] = new JsonArray(left); else attrs.Remove(FreeBarHosts.AnchorsKey);
        }
        if (a.ContainsKey("anchorage"))
        {
            if (Json.Number(a["anchorage"]) is { } an) attrs[FreeBarHosts.AnchorageKey] = an >= 0.05 && an <= 5 ? an : throw new CommandException("A bar's anchorage is 50 mm to 5 m.");
            else attrs.Remove(FreeBarHosts.AnchorageKey);
        }
        if (Json.Number(a["count"]) is { } count)
            attrs["count"] = count >= 1 && count <= MaxCopies ? Math.Round(count) : throw new CommandException($"A set has 1 to {MaxCopies} bars.");
        if (Json.Number(a["spacing"]) is { } spacing)
            attrs["spacing"] = spacing >= 0 && spacing <= 10 ? spacing : throw new CommandException("A set's spacing is 0 to 10 m.");
        if (a.ContainsKey("direction"))
        {
            if (V(a["direction"]) is { } dir) attrs["direction"] = dir.Length > 1e-9 ? J(dir * (1 / dir.Length)) : throw new CommandException("A set's direction is a vector that is not zero.");
            else attrs.Remove("direction");
        }
        if (a.ContainsKey("path"))
        {
            if (a["path"] is JsonArray pa2 && pa2.Count >= 2)
            {
                var path = pa2.Select(x => V(x) ?? throw new CommandException("A path's point is [x, y, z] in metres.")).ToList();
                if (path.Count > MaxPoints) throw new CommandException($"A path has {MaxPoints} points at most.");
                attrs["path"] = new JsonArray([.. path.Select(p => (JsonNode)J(p))]);
            }
            else attrs.Remove("path");
        }
        // Its own area (mm²) or mass per metre (kg/m), decision 3405: what it is counted at, its body still the diameter's; null takes one off.
        if (a.ContainsKey(AreaKey))
        {
            if (Json.Number(a["area"]) is { } area) attrs[AreaKey] = area > 0 && area <= 20_000 ? area : throw new CommandException("A bar's own area is above 0 and at most 20,000 mm².");
            else attrs.Remove(AreaKey);
        }
        if (a.ContainsKey(MassKey))
        {
            if (Json.Number(a["massPerMetre"]) is { } kg) attrs[MassKey] = kg > 0 && kg <= 200 ? kg : throw new CommandException("A bar's own mass is above 0 and at most 200 kg/m.");
            else attrs.Remove(MassKey);
        }
        // Turned along its path (decision 3404): true turns each copy with the path's direction; false or null, moved only (the default).
        if (a.ContainsKey(AlignKey)) { if (a["alignToPath"] is JsonValue av && av.TryGetValue<bool>(out var align) && align) attrs[AlignKey] = true; else attrs.Remove(AlignKey); }
        if (a.ContainsKey(FreeBarHosts.CoverKey))
        {
            if (Json.Number(a["cover"]) is { } cv) attrs[FreeBarHosts.CoverKey] = cv >= 0 && cv <= 0.2 ? cv : throw new CommandException("The cover is 0 to 200 mm.");
            else attrs.Remove(FreeBarHosts.CoverKey);
        }
        if (a.ContainsKey(FreeBarHosts.FollowKey)) { if (a["followHost"] is JsonValue fv && fv.TryGetValue<bool>(out var follow) && !follow) attrs[FreeBarHosts.FollowKey] = false; else attrs.Remove(FreeBarHosts.FollowKey); }
        if (a.ContainsKey("excludeSchedule")) { if (a["excludeSchedule"] is JsonValue ev && ev.TryGetValue<bool>(out var ex) && ex) attrs["excludeSchedule"] = true; else attrs.Remove("excludeSchedule"); }
        // Which of a set's bars the views draw (decision 3480) and its label's own style (decision 3482), as a set's.
        if (a.ContainsKey(RebarDisplay.Key)) { if (BarDisplay.Checked(a[RebarDisplay.Key]) is { } dv) attrs[RebarDisplay.Key] = dv; else attrs.Remove(RebarDisplay.Key); }
        if (a.ContainsKey(LabelStyle.Key))
        {
            if (a[LabelStyle.Key] is JsonObject lo && lo.ContainsKey("style"))
            {
                if (attrs[LabelStyle.Key] is not JsonObject label) attrs[LabelStyle.Key] = label = new JsonObject();
                if (LabelStyle.Patch(label["style"] as JsonObject, lo["style"]) is { } stl) label["style"] = stl; else label.Remove("style");
                if (label.Count == 0) attrs.Remove(LabelStyle.Key);
            }
            else if (a[LabelStyle.Key] == null) attrs.Remove(LabelStyle.Key);
        }
        foreach (var k in a.Select(kv => kv.Key))
            if (k != "id" && k != "storeyId" && k != "fromCurve" && !Keys.Contains(k)) throw new CommandException($"A free bar has no „{k}”.");
    }
}

/// <summary>
/// One bar of a free bar set: the first bar moved by <see cref="By"/> and, when <see cref="Turned"/>, turned about <see cref="Pivot"/>
/// (the path's first point) by the rotation whose columns are <see cref="X"/>, <see cref="Y"/>, <see cref="Z"/> (decision 3404).
/// </summary>
public readonly record struct BarCopy(Vec3 By, Vec3 Pivot, Vec3 X, Vec3 Y, Vec3 Z, bool Turned)
{
    public static BarCopy Moved(Vec3 by) => new(by, Vec3.Zero, new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, 1), false);

    /// <summary>Turned from the frame <paramref name="from"/> to <paramref name="to"/> (R = F_to · F_fromᵀ) about <paramref name="pivot"/>, then moved by <paramref name="by"/>.</summary>
    public static BarCopy Turn(Vec3 by, Vec3 pivot, (Vec3 T, Vec3 L, Vec3 U) from, (Vec3 T, Vec3 L, Vec3 U) to)
    {
        Vec3 Col(double tx, double lx, double ux) => to.T * tx + to.L * lx + to.U * ux;
        return new(by, pivot, Col(from.T.X, from.L.X, from.U.X), Col(from.T.Y, from.L.Y, from.U.Y), Col(from.T.Z, from.L.Z, from.U.Z), true);
    }

    /// <summary>A point of the first bar where this copy has it.</summary>
    public Vec3 Apply(Vec3 p)
    {
        if (!Turned) return p + By;
        var q = p - Pivot;
        return Pivot + By + X * q.X + Y * q.Y + Z * q.Z;
    }

    /// <summary>How far the copy turns from the first bar (radians).</summary>
    public double Angle => Turned ? Math.Acos(Math.Clamp((X.X + Y.Y + Z.Z - 1) / 2, -1, 1)) : 0;

    /// <summary>The first bar's body where this copy has it: moved (its faces shared), or turned (<see cref="SolidBuilder.Turned"/>).</summary>
    public Solid Place(Solid first) => Turned ? SolidBuilder.Turned(first, X, Y, Z, Pivot + By - (X * Pivot.X + Y * Pivot.Y + Z * Pivot.Z)) : SolidBuilder.Translate(first, By);
}

/// <summary>Free bars in IFC: IfcReinforcingBar with swept disks along their centrelines, their type by mark, and Lapin's own set of what they are.</summary>
sealed class FreeBarIfc : IIfcReinforcingBars, IIfcElementSets
{
    public IfcReinforcingBarShape? BarOf(IModelView model, Entity element)
    {
        if (!FreeBars.Is(element)) return null;
        FreeBarShape shape;
        try { shape = FreeBars.ShapeOf(model, element); } catch (CommandException) { return null; }
        var d = element.NumOrNull("diameter") ?? 0.012;
        var pieces = shape.Centreline.Select(Piece).ToList();
        var directrices = FreeBars.Copies(element, shape).Select(c => (IReadOnlyList<IfcCurvePiece>)[.. pieces.Select(p => new IfcCurvePiece(c.Apply(p.Start), c.Apply(p.End), p.Mid is { } mid ? c.Apply(mid) : null))]).ToList();
        var mark = RebarMarks.TextOf(RebarSettings.Of(model), element);
        var key = FormattableString.Invariant($"{Rebars.Partition(element)}|{mark}|{Math.Round(d * 1000, 1)}");
        return new IfcReinforcingBarShape(directrices, d / 2, shape.Nominal, d, FreeBars.AreaOf(element), shape.DevelopedLength, element.Str("steel") ?? RebarShapes.DefaultSteel,
            "MAIN", "TEXTURED", key, mark, shape.Code, RebarShapes.ColorOf(d));
    }

    static (Vec3 Start, Vec3 End, Vec3? Mid) Piece(Piece3 p) => p is Arc3 a ? (a.Start, a.End, a.Mid) : (p.Start, p.End, null);

    public IEnumerable<IfcStandardSet> Sets(IModelView model, Entity element)
    {
        if (!FreeBars.Is(element)) yield break;
        FreeBarShape shape;
        try { shape = FreeBars.ShapeOf(model, element); } catch (CommandException) { yield break; }
        var (count, length, developed, mass) = FreeBars.Totals(model, element, shape);
        yield return new IfcStandardSet("Lapin_Rebar", [
            new IfcStandardProperty("Mark", "IFCLABEL", RebarMarks.TextOf(RebarSettings.Of(model), element)),
            new IfcStandardProperty("ShapeCode", "IFCLABEL", shape.Code),
            new IfcStandardProperty("Steel", "IFCLABEL", element.Str("steel") ?? RebarShapes.DefaultSteel),
            new IfcStandardProperty("BendRadius", "IFCPOSITIVELENGTHMEASURE", shape.Radius),
            new IfcStandardProperty("Count", "IFCCOUNTMEASURE", count),
            new IfcStandardProperty("NominalLength", "IFCPOSITIVELENGTHMEASURE", length),
            new IfcStandardProperty("DevelopedLength", "IFCPOSITIVELENGTHMEASURE", developed),
            new IfcStandardProperty("Mass", "IFCMASSMEASURE", mass),
            new IfcStandardProperty("Planar", "IFCBOOLEAN", shape.Planar),
        ]);
    }
}

/// <summary>Free bars moved, turned, mirrored, raised and copied with the rest: their points, path and set direction carried.</summary>
sealed class FreeBarPlacement : IElementPlacement
{
    public bool Handles(Entity e) => FreeBars.Is(e);

    public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving) => ctx.Replace(e.With(attrs: Carried(e, t)));

    public string? Copy(ICommandContext ctx, Entity e, Placement2D t)
    {
        var copy = new Entity(ctx.NewId(), e.Class, e.Name, Carried(e, t), e.PredefinedType);
        ctx.Add(copy);
        if (Spatial.StoreyOf(ctx.Model, e.Id) is { } storey) Spatial.Contain(ctx, storey.Id, copy.Id);
        return copy.Id;
    }

    public JsonObject? Carried(IModelView m, Entity e, Placement2D t) => Carried(e, t);

    static JsonObject Carried(Entity e, Placement2D t)
    {
        var attrs = e.CloneAttrs();
        Vec3 P(Vec3 p) { var q = t.Point(p.Xy); return new Vec3(q.X, q.Y, p.Z + t.Rise); }
        foreach (var key in new[] { "points", "path" })
            if (attrs[key] is JsonArray a) attrs[key] = new JsonArray([.. a.Select(FreeBars.V).OfType<Vec3>().Select(p => (JsonNode)FreeBars.J(P(p)))]);
        if (FreeBars.V(attrs["direction"]) is { } d) { var q = t.Dir(d.Xy); attrs["direction"] = FreeBars.J(new Vec3(q.X, q.Y, d.Z)); }
        if (attrs["hooks"] is JsonObject hooks)
            foreach (var end in new[] { "start", "end" })
                if (hooks[end] is JsonObject h && FreeBars.V(h["toward"]) is { } tw) { var q = t.Dir(tw.Xy); h["toward"] = FreeBars.J(new Vec3(q.X, q.Y, tw.Z)); }
        return attrs;
    }
}
