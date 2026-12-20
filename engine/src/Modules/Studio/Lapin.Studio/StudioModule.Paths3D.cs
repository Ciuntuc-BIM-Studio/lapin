using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// 3D paths (forum topic 381, decisions 1177–1178): a line or polyline in space, its points anywhere (not on one plane), straight
/// between them or a smooth curve through them (<c>smooth</c>, an interpolating cubic as the parts editor's paths). Drawn with
/// the 3D polyline tool (one click a point), made from model edges picked one after another (joined end to end), and what
/// Follow Me sweeps along when its path is not on a plane. Seen in 3D as a line, in plan as its shadow; exported to IFC as an
/// IfcAnnotation with its 3D curve. Hidden (<see cref="HiddenKey"/>) while the solid swept along it says so.
/// </summary>
public sealed partial class StudioModule
{
    public const string Path3DClass = "LapinPath3D";

    /// <summary>A sweep's path (a drafted line or a 3D path) the solid made along it hides (<c>hidePath</c> on the solid, decision 1177).</summary>
    public const string HiddenKey = "pathHidden";

    /// <summary>A Follow Me solid's ready-made profile (decision 1177): its name and its rings (u, v; the first the outer), placed square to the path's start.</summary>
    public const string LibraryKey = "libraryProfile";

    const string PathColor = "#7a5cc2";

    public static bool IsPath3D(Entity? e) => e?.Class == Path3DClass;

    static void RegisterPaths3D(IModuleRegistry r)
    {
        r.Class(new(Path3DClass, "3D path", [new("smooth", "Smooth curve through the points", "bool"), new("closed", "Closed", "bool")], PathColor));
        r.Geometry(Path3DClass, Path3DGeometry);
        r.Service<IElementPlacement>(new Path3DPlacement());
        r.Service<IElementRise>(new Path3DRise());
        r.Service<IIfcAnnotationCurves>(new Path3DCurves());

        // {points: [[x, y, z]…] | edges: [[[x, y, z], [x, y, z]]…] (joined end to end, in any order and either way), closed?, smooth?,
        // storeyId?, name?}: a 3D path; returns {id}.
        r.Command("path3d", "3D path", (ctx, a) => new JsonObject { ["id"] = AddPath3D(ctx, a).Id });

        // {id, points?, closed?, smooth?}: a 3D path changed; a solid swept along it follows.
        r.Command("updatePath3d", "Change 3D path", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Path3DClass } p ? p : throw new CommandException("Which 3D path?");
            var attrs = e.CloneAttrs();
            if (a["points"] is JsonArray) attrs["points"] = PointsJson(PathPoints(a["points"]));
            foreach (var k in new[] { "closed", "smooth" }) if (a[k] is JsonValue) attrs[k] = Flag(a[k]);
            ctx.Replace(e.With(attrs: attrs));
            return new JsonObject { ["id"] = e.Id };
        });

        // {id (a Follow Me or a sweep solid), hide}: its path (the drafted line, or the 3D path) not drawn in plans and in 3D, shown
        // only while the solid is selected (decision 1177); one step.
        r.Command("hidePath", "Hide the path", (ctx, a) =>
        {
            var e = Solid(ctx.Model, (string?)a["id"] ?? "");
            if (ctx.Model.Get(e.Str("guide") ?? "") is not { } path || e.Str("operation") is not ("followMe" or "sweep"))
                throw new CommandException($"„{e.Name}” is swept along no path of its own.");
            HidePath(ctx, e.Id, Flag(a["hide"]));
            var still = Flag(ctx.Model.Get(path.Id)!.Attrs[HiddenKey]);
            return new JsonObject { ["id"] = e.Id, ["path"] = path.Id, ["hidden"] = still };
        });

        // {id}: the path a Follow Me or sweep solid follows, in the model ({points: [[x, y, z]…]}), for the 3D view to show while it is selected.
        r.Query("sweepPath", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "");
            if (e == null || e.Str("operation") is not ("followMe" or "sweep")) return null;
            var (path, _) = FollowedLine(q.Model, q.Services, e);
            return path == null ? null : new JsonObject { ["points"] = PointsJson(path), ["hidden"] = Flag(e.Attrs["hidePath"]) };
        });
    }

    /// <summary>A 3D path made from its arguments (points, or edges joined), contained on the storey given or the first.</summary>
    internal static Entity AddPath3D(ICommandContext ctx, JsonObject a)
    {
        var pts = a["edges"] is JsonArray edges ? Chain(edges.OfType<JsonArray>().Select(x => PathPoints(x)).ToList()) : PathPoints(a["points"]);
        var closed = Flag(a["closed"]);
        if (pts.Count > 3 && (pts[^1] - pts[0]).Length < 1e-6) { pts.RemoveAt(pts.Count - 1); closed = true; }
        if (pts.Count < 2) throw new CommandException("A 3D path needs two different points.");
        var attrs = new JsonObject { ["points"] = PointsJson(pts) };
        if (closed) attrs["closed"] = true;
        if (Flag(a["smooth"])) attrs["smooth"] = true;
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"3D path {ctx.Model.OfClass(Path3DClass).Count() + 1}";
        var e = new Entity(ctx.NewId(), Path3DClass, name, attrs);
        ctx.Add(e);
        var storey = (string?)a["storeyId"] is { Length: > 0 } sid ? Spatial.Require(ctx.Model, sid, IfcClass.BuildingStorey)
            : Spatial.Storeys(ctx.Model).OrderBy(s => Math.Abs(s.Num("elevation") - pts.Min(p => p.Z))).FirstOrDefault() ?? throw new CommandException("The project has no storey.");
        Spatial.Contain(ctx, storey.Id, e.Id);
        return e;
    }

    static List<Vec3> PathPoints(JsonNode? n)
    {
        if (n is not JsonArray list) throw new CommandException("A 3D path's points are [[x, y, z], …].");
        var o = new List<Vec3>();
        foreach (var p in list)
        {
            var v = Features.P(p) ?? throw new CommandException("A 3D path's points are [[x, y, z], …].");
            if (!double.IsFinite(v.X + v.Y + v.Z)) throw new CommandException("A 3D path's points are numbers.");
            if (o.Count == 0 || (v - o[^1]).Length > 1e-9) o.Add(v);
        }
        return o;
    }

    static JsonArray PointsJson(IEnumerable<Vec3> pts) => new(pts.Select(p => (JsonNode)Features.J(p)).ToArray());

    /// <summary>
    /// Edges joined end to end into one line (forum topic 381: "edges converted into lines or polylines"): in any order and either
    /// way, ends within a millimetre meeting; a chain that branches or breaks is refused, said.
    /// </summary>
    public static List<Vec3> Chain(IReadOnlyList<List<Vec3>> edges)
    {
        const double Tol = 1e-3;
        var left = edges.Where(e => e.Count >= 2 && (e[^1] - e[0]).Length > 1e-9 || e.Count > 2).Select(e => e.ToList()).ToList();
        if (left.Count == 0) throw new CommandException("Pick one edge at least.");
        var line = left[0];
        left.RemoveAt(0);
        while (left.Count > 0)
        {
            var found = false;
            for (var i = 0; i < left.Count && !found; i++)
            {
                var e = left[i];
                if ((e[0] - line[^1]).Length < Tol) { line.AddRange(e.Skip(1)); found = true; }
                else if ((e[^1] - line[^1]).Length < Tol) { line.AddRange(Enumerable.Reverse(e).Skip(1)); found = true; }
                else if ((e[^1] - line[0]).Length < Tol) { line.InsertRange(0, e.Take(e.Count - 1)); found = true; }
                else if ((e[0] - line[0]).Length < Tol) { line.InsertRange(0, Enumerable.Reverse(e).Take(e.Count - 1)); found = true; }
                if (found) left.RemoveAt(i);
            }
            if (!found) throw new CommandException("The edges picked do not join end to end into one line: pick edges that follow one another.");
        }
        return line;
    }

    /// <summary>A 3D path's line as built: its points, or the smooth curve through them (by the chord rule); closed, back to its first.</summary>
    public static List<Vec3> Path3DLine(Entity e)
    {
        var pts = e.Attrs["points"] is JsonArray a ? a.Select(Features.P).OfType<Vec3>().ToList() : [];
        var closed = Flag(e.Attrs["closed"]);
        if (pts.Count < 2) return pts;
        if (Flag(e.Attrs["smooth"]) && pts.Count > 2)
        {
            var through = closed ? [.. pts, pts[0]] : pts;
            return BSplineCurve.Interpolate(through, Math.Min(3, through.Count - 1)).Polyline();
        }
        return closed ? [.. pts, pts[0]] : pts;
    }

    static ElementGeometry? Path3DGeometry(Entity e, IModelView m, IServices services)
    {
        var line = Path3DLine(e);
        if (line.Count < 2) return new ElementGeometry([], Diagnostics: ["A 3D path needs two points."]);
        if (Flag(e.Attrs[HiddenKey])) return new ElementGeometry([], Snaps: []);
        var plan = new List<PlanItem> { new("symbol", false, line.Select(p => p.Xy).ToList(), Style: new Lapin.Drawing.LineStyleSpec(1, PathColor, "dashed")) };
        return new ElementGeometry([], plan, line.Select(p => p.Xy).ToList(), Lines: [line], LineColor: PathColor);
    }

    /// <summary>
    /// The line a Follow Me or sweep solid follows, in the model: a 3D path's, or a drafted line's (a spline's curve) on its view's plane.
    /// </summary>
    internal static (List<Vec3>? Line, string? Problem) FollowedLine(IModelView m, IServices? services, Entity solid)
    {
        // Edges of other elements (decision 3803): the ends it keeps, found again after each change of those elements.
        if (solid.Attrs[PathRefKey] is JsonArray) return RefLine(solid);
        if (m.Get(solid.Str("guide") ?? "") is not { } g) return (null, "The path is missing: draw it again to rebuild.");
        if (IsPath3D(g)) return Path3DLine(g) is { Count: >= 2 } l ? (l, null) : (null, "The 3D path needs two points.");
        if (Drafts.ShapeOf(g) is not { } gs) return (null, "The path is missing: draw it again to rebuild.");
        var (gp, problem) = PlaneOfSketch(m, services, g);
        return gp == null ? (null, problem) : (Geo.Polylines(gs)[0].Select(gp.World).ToList(), null);
    }

    sealed class Path3DPlacement : IElementPlacement
    {
        public bool Handles(Entity e) => IsPath3D(e);

        public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving) => ctx.Replace(e.With(attrs: Carried(ctx.Model, e, t)));

        public JsonObject? Carried(IModelView m, Entity e, Placement2D t)
        {
            var attrs = e.CloneAttrs();
            if (attrs["points"] is JsonArray a)
                attrs["points"] = PointsJson(a.Select(Features.P).OfType<Vec3>().Select(p => { var q = t.Point(p.Xy); return new Vec3(q.X, q.Y, p.Z); }));
            return attrs;
        }
    }

    sealed class Path3DRise : IElementRise
    {
        public bool Handles(Entity e) => IsPath3D(e);

        public bool Lift(ICommandContext ctx, Entity e, double dz)
        {
            var attrs = e.CloneAttrs();
            if (attrs["points"] is not JsonArray a) return false;
            attrs["points"] = PointsJson(a.Select(Features.P).OfType<Vec3>().Select(p => p with { Z = p.Z + dz }));
            ctx.Replace(e.With(attrs: attrs));
            return true;
        }
    }

    sealed class Path3DCurves : IIfcAnnotationCurves
    {
        public IfcAnnotationCurve? CurveOf(IModelView m, Entity e) =>
            IsPath3D(e) && Path3DLine(e) is { Count: >= 2 } l ? new IfcAnnotationCurve([l], "USERDEFINED", "3DPath") : null;
    }
}
