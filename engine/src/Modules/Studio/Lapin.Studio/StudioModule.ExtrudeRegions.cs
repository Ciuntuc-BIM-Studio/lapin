using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Several regions of a sketch at once (docs/plan-sketch-regions-parts.md, stage R1): the regions picked on the level, a plan, a
/// reference plane or a face (each by a point inside it) merged where they touch (an island a hole unless it is picked too) and
/// extruded by one distance into one new solid (New), a solid each (EACH), or joined to, cut from or intersected with a solid
/// (Join, Cut, Intersect: live booleans). One command, one undo step.
/// </summary>
public sealed partial class StudioModule
{
    /// <summary>What a pick of a region resolves to: its plane, the region in the plane's coordinates, and what it stands on.</summary>
    sealed record RegionPick(WorkPlane Plane, List<Vec2> Outer, List<List<Vec2>> Holes, string? StoreyId, Entity? On, string? Material);

    /// <summary>The choices of what picked regions become (the bar's words and keywords: New, EACH, Join, Cut, Intersect).</summary>
    public static readonly string[] RegionModes = ["new", "each", "join", "cut", "intersect", "auto"];

    /// <summary>
    /// <c>{picks: [{viewId, point} | {id, point, normal}…], distance, mode?, target?, class?, phase?, name?, storeyId?}</c>: each pick
    /// a point inside a region, on a view's drafted lines (the level, a plan, a reference plane) or on an element's face (the lines
    /// sketched on it splitting it), all on one plane. The regions are merged into profiles (<see cref="SketchRegions.Merge"/>) and
    /// each profile extruded by the distance along the plane's normal (negative the other way): <c>new</c> (the default) one solid
    /// of them all (the first profile's, the others united into it), <c>each</c> a solid each, <c>join</c>, <c>cut</c> or
    /// <c>intersect</c> live booleans on the target (the element the face picks lie on, else <c>target</c>), <c>auto</c> join when
    /// out and cut when in. Returns <c>{id, ids, how, profiles, area}</c>.
    /// </summary>
    static JsonNode? ExtrudeRegions(ICommandContext ctx, JsonObject a)
    {
        var d = Json.Number(a["distance"]) ?? throw new CommandException("How far: type a distance (negative goes the other way).");
        if (Math.Abs(d) < 1e-6) throw new CommandException("Extrude by more than nothing.");
        var mode = ((string?)a["mode"])?.Trim().ToLowerInvariant() is { Length: > 0 } w ? w : "new";
        if (!RegionModes.Contains(mode)) throw new CommandException($"„{mode}” is not New, Each, Join, Cut or Intersect.");
        var given = (a["picks"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        if (given.Count == 0) throw new CommandException("Pick a region first: click inside a closed outline.");
        // On a part's sketch board, the part's bodies (stage R2).
        if (given.All(p => Views.Find(ctx.Model, (string?)p["viewId"] ?? "")?.Attrs[PartSketches.Key] is JsonObject))
        {
            var x = new JsonObject { ["regions"] = new JsonArray([.. given.Select(p => p.DeepClone())]), ["depth"] = d, ["mode"] = mode };
            if (((string?)a["name"])?.Trim() is { Length: > 0 } pn) x["name"] = pn;
            if ((string?)a["target"] is { Length: > 0 } of) x["of"] = of;
            return InPart(ctx, x, "extrude");
        }
        var picks = given.Select((p, i) => ResolveRegion(ctx, p) ?? throw new CommandException(given.Count == 1 ? "There is no closed region there." : $"Region {i + 1} is no longer a closed region: pick it again.")).ToList();
        var plane = picks[0].Plane;
        foreach (var p in picks.Skip(1))
            if (Vec3.Dot(p.Plane.Normal, plane.Normal) < 1 - 1e-6 || Math.Abs(Vec3.Dot(p.Plane.Origin - plane.Origin, plane.Normal)) > 1e-4)
                throw new CommandException("The regions picked lie on different planes: pick them on one face or one level.");
        // Every pick in the first one's coordinates.
        Vec2 L(Vec3 q) => plane.Local(q).At;
        List<Vec2> To(RegionPick p, List<Vec2> l) => p.Plane == plane ? l : [.. l.Select(q => L(p.Plane.World(q)))];
        var regions = picks.Select(p => new SketchRegions.Picked(To(p, p.Outer), [.. p.Holes.Select(h => (IReadOnlyList<Vec2>)To(p, h))])).ToList();
        var profiles = SketchRegions.Merge(regions);
        if (profiles.Count == 0) throw new CommandException("The regions picked make no outline.");
        if (mode == "auto") mode = d > 0 ? "join" : "cut";

        // What they are added to, cut from or intersected with.
        Entity? target = null;
        if (mode is "join" or "cut" or "intersect")
        {
            var id = (string?)a["target"] is { Length: > 0 } t ? t : picks.Select(p => p.On?.Id).FirstOrDefault(x => x != null);
            target = ctx.Model.Get(id ?? "") ?? throw new CommandException($"{Cap(mode)} with what: pick the regions on a solid's face, or select the solid first.");
            if (Spatial.StoreyOf(ctx.Model, target.Id) == null) throw new CommandException($"„{target.Name}” is not an element.");
            if (mode != "cut" && Rels(ctx.Model).Any(x => x.Related.Contains(target.Id) && TypeOf(x) != "Subtract")) throw new CommandException($"„{target.Name}” is already another element's operand.");
        }
        var on = picks[0].On;
        var storey = (string?)a["storeyId"] is { Length: > 0 } sid ? Spatial.Require(ctx.Model, sid, IfcClass.BuildingStorey).Id
            : (on != null ? Spatial.StoreyOf(ctx.Model, on.Id)?.Id : null) ?? picks[0].StoreyId
            ?? (Spatial.Storeys(ctx.Model).LastOrDefault(s => s.Num("elevation") <= plane.Origin.Z + 1e-6) ?? Spatial.Storeys(ctx.Model).FirstOrDefault())?.Id
            ?? throw new CommandException("The project has no storey.");
        var (cls, exportAs) = (string?)a["class"] is { Length: > 0 } word ? ClassOf(word)
            : on != null && on.Class.StartsWith("Ifc", StringComparison.Ordinal) && mode is "new" or "each" ? ClassOf(on.Class) : (IfcClass.BuildingElementProxy, null);
        string? phase = null;
        if ((string?)a["phase"] is { Length: > 0 } ph)
        {
            var phases = ctx.Services.Get<IPhaseService>() ?? throw new CommandException("Phases are not part of this edition: leave the phase out.");
            if (!phases.HasPhase(ctx.Model, ph)) throw new CommandException($"There is no phase „{ph}”.");
            phase = ph;
        }
        var baseName = ((string?)a["name"])?.Trim() is { Length: > 0 } nm ? nm : null;
        var material = picks.Select(p => p.Material).FirstOrDefault(x => x != null);
        var ids = new List<string>();
        for (var i = 0; i < profiles.Count; i++)
        {
            var pr = profiles[i];
            var name = baseName != null ? (profiles.Count > 1 && mode == "each" ? $"{baseName} {i + 1}" : baseName)
                : mode switch
                {
                    "join" => $"Joined to {target!.Name}",
                    "cut" => $"Cut from {target!.Name}",
                    "intersect" => $"Intersected with {target!.Name}",
                    _ => on != null ? $"Extruded from {on.Name}" : $"Extruded region {ctx.Model.OfClass(cls).Count() + 1}",
                };
            var attrs = new JsonObject
            {
                ["operation"] = "prism", ["depth"] = d, ["normal"] = Features.J(plane.Normal), [StandaloneKey] = true,
                ["outline"] = new JsonArray(pr.Outer.Select(q => (JsonNode)Features.J(plane.World(q))).ToArray()),
                ["holes"] = new JsonArray(pr.Holes.Select(h => (JsonNode)new JsonArray(h.Select(q => (JsonNode)Features.J(plane.World(q))).ToArray())).ToArray()),
            };
            if (exportAs != null) attrs["exportAs"] = exportAs;
            if (material != null) attrs["material"] = material;
            if (phase != null) attrs["phaseCreated"] = phase;
            if (mode == "cut") attrs["void"] = true;
            var solid = new Entity(ctx.NewId(), cls, name, attrs);
            ctx.Add(solid);
            Spatial.Contain(ctx, storey, solid.Id);
            ids.Add(solid.Id);
        }
        // New: one solid of them all, the others united into the first. Join, Cut, Intersect: live on the target.
        if (mode == "new" && ids.Count > 1)
            ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelInterferesElements, ids[0], [.. ids.Skip(1)], new JsonObject { ["interferenceType"] = "Union", ["name"] = "Lapin regions" }));
        if (target != null)
        {
            var op = mode switch { "join" => "Union", "cut" => "Subtract", _ => "Intersection" };
            ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelInterferesElements, target.Id, [.. ids], new JsonObject { ["interferenceType"] = op, ["name"] = $"Lapin {op.ToLowerInvariant()}" }));
        }
        var area = profiles.Sum(p => Math.Abs(Polygon2.SignedArea(p.Outer)) - p.Holes.Sum(h => Math.Abs(Polygon2.SignedArea(h))));
        return new JsonObject
        {
            ["id"] = ids[0], ["ids"] = new JsonArray([.. ids.Select(x => (JsonNode)x)]), ["how"] = mode,
            ["profiles"] = profiles.Count, ["area"] = area, ["target"] = target?.Id,
        };
    }

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>
    /// A pick of a region: <c>{viewId, point}</c> (or <c>{viewId, ray}</c>) on a view's drafted lines, or <c>{id, point, normal}</c> on
    /// an element's face (the face's outline and holes and the lines sketched on its plane split it); null when no closed region
    /// holds the point.
    /// </summary>
    static RegionPick? ResolveRegion(ICommandContext ctx, JsonObject p)
    {
        var m = ctx.Model;
        if ((string?)p["viewId"] is { Length: > 0 } viewId)
        {
            if (Views.Find(m, viewId) is not { } view || view.Str("kind") is "3d" or "section") return null;
            if (Sketches.PlaneOf(m, view) is not { } sp) return null;
            var plane = new WorkPlane(sp.Origin, sp.Right, sp.Up, sp.Normal.Normalized());
            if (PointOn(plane, p) is not { } at) return null;
            var segs = ViewSegments(m, view);
            if (segs.Count == 0 || RegionIn(segs, plane.Local(at).At) is not var (outer, holes)) return null;
            return new RegionPick(plane, outer, holes, sp.StoreyId, null, null);
        }
        if (Pick(ctx.Query, p) is not var (e, solids, pt, n)) return null;
        var face = BrepPick.Face(solids, pt, n);
        if (face == null) return null;
        var (fplane, fsegs) = FaceSegments(m, face);
        if (RegionIn(fsegs, fplane.Local(pt).At) is not var (fo, fh)) return null;
        var material = ctx.Query.Geometry(e.Id)?.Parts.FirstOrDefault(x => BrepPick.Face([x.Solid], pt, n) != null)?.Material;
        return new RegionPick(fplane, fo, fh, Spatial.StoreyOf(m, e.Id)?.Id, e, material);
    }

    /// <summary>A pick's point on the plane: given, or where its ray meets the plane.</summary>
    static Vec3? PointOn(WorkPlane plane, JsonObject p)
    {
        if (Features.P(p["point"]) is { } q) return q;
        if (p["ray"] is JsonObject ray && Features.P(ray["origin"]) is { } o && Features.P(ray["dir"]) is { } dir)
        {
            var den = Vec3.Dot(dir, plane.Normal);
            if (Math.Abs(den) < 1e-9) return null;
            var t = Vec3.Dot(plane.Origin - o, plane.Normal) / den;
            return t < 0 ? null : o + dir * t;
        }
        return null;
    }

    /// <summary>Every drafted line, arc and shape on a view, flat, as segments in its coordinates (a DXF's 3D linework bounds nothing).</summary>
    static List<(Vec2 A, Vec2 B)> ViewSegments(IModelView m, Entity view)
    {
        var all = new List<(Vec2 A, Vec2 B)>();
        foreach (var dr in Drafts.On(m, view.Id))
        {
            if (dr.Attrs["heights"] != null || Drafts.ShapeOf(dr) is not { } sh) continue;
            foreach (var run in Drafts.Flatten(sh)) for (var i = 0; i + 1 < run.Count; i++) all.Add((run[i], run[i + 1]));
        }
        return all;
    }

    /// <summary>
    /// A face's plane (the reference plane lying on it, when something was sketched on it, else one of its own) and the segments
    /// splitting it: its outline, its holes, and the lines sketched on the plane (hatches left out), as <see cref="RegionOnFace"/> takes them.
    /// </summary>
    static (WorkPlane Plane, List<(Vec2 A, Vec2 B)> Segments) FaceSegments(IModelView m, BrepFace face)
    {
        var n = face.Normal.Normalized();
        var view = FacePlane(m, face.Outer[0], n);
        WorkPlane plane;
        if (view != null) plane = RefPlanes.Of(view);
        else
        {
            var right = Math.Abs(n.Z) > 0.9 ? Vec3.Cross(new Vec3(0, 1, 0), n) : Vec3.Cross(n, new Vec3(0, 0, 1)) * -1;
            right = right.Normalized();
            plane = new WorkPlane(face.Outer[0], right, Vec3.Cross(n, right).Normalized(), n);
        }
        var segs = new List<(Vec2, Vec2)>();
        void Loop(IReadOnlyList<Vec2> pts, bool closed)
        {
            for (var i = 0; i + 1 < pts.Count; i++) segs.Add((pts[i], pts[i + 1]));
            if (closed && pts.Count > 2) segs.Add((pts[^1], pts[0]));
        }
        if (view != null)
            foreach (var d in Drafts.On(m, view.Id))
                if (Drafts.ShapeOf(d) is { } sh && d.Attrs["hatch"] == null)
                    foreach (var pl in Drafts.Flatten(sh)) Loop(pl, false);
        Vec2 L(Vec3 q) => plane.Local(q).At;
        Loop([.. face.Outer.Select(L)], true);
        foreach (var h in face.Holes) Loop([.. h.Select(L)], true);
        return (plane, segs);
    }

    /// <summary>
    /// The regions lying wholly inside a box on a view or a face (a drag box's corners, as rays, met with the plane: a Shift box
    /// adds them, a Ctrl+Shift box takes them off): <c>{viewId | id, point, normal; corners: [ray…]}</c> → <c>[{outline, holes, point, area}]</c>,
    /// each with a point inside it (the pick that stands for it).
    /// </summary>
    static JsonNode? RegionsIn(IQueryContext q, JsonObject a)
    {
        var m = q.Model;
        WorkPlane plane;
        List<(Vec2 A, Vec2 B)> segs;
        if ((string?)a["viewId"] is { Length: > 0 } viewId)
        {
            if (Views.Find(m, viewId) is not { } view || view.Str("kind") is "3d" or "section" || Sketches.PlaneOf(m, view) is not { } sp) return null;
            plane = new WorkPlane(sp.Origin, sp.Right, sp.Up, sp.Normal.Normalized());
            segs = ViewSegments(m, view);
        }
        else if (Pick(q, a) is var (_, solids, pt, n) && BrepPick.Face(solids, pt, n) is { } face) (plane, segs) = FaceSegments(m, face);
        else return null;
        var corners = (a["corners"] as JsonArray)?.OfType<JsonObject>().Select(r => PointOn(plane, new JsonObject { ["ray"] = r.DeepClone() })).ToList() ?? [];
        if (corners.Count < 3 || corners.Any(c => c == null)) return new JsonArray();
        var quad = corners.Select(c => plane.Local(c!.Value).At).ToList();
        if (Polygon2.SignedArea(quad) < 0) quad.Reverse();
        var (lo, hi) = (new Vec2(quad.Min(c => c.X), quad.Min(c => c.Y)), new Vec2(quad.Max(c => c.X), quad.Max(c => c.Y)));
        var near = segs.Where(s => Math.Max(s.A.X, s.B.X) >= lo.X && Math.Min(s.A.X, s.B.X) <= hi.X && Math.Max(s.A.Y, s.B.Y) >= lo.Y && Math.Min(s.A.Y, s.B.Y) <= hi.Y).ToList();
        var o = new JsonArray();
        static JsonArray Pts(IEnumerable<Vec3> l) => new(l.Select(x => (JsonNode)new JsonArray(x.X, x.Y, x.Z)).ToArray());
        var loops = SketchRegions.Regions(near);
        foreach (var outer in loops)
        {
            if (!outer.All(c => Polygon2.Contains(quad, c))) continue;
            var holes = IslandsOf(loops, outer);
            var inside = Polygon2.InteriorPoint(outer);
            o.Add((JsonNode)new JsonObject
            {
                ["outline"] = Pts(outer.Select(plane.World)), ["holes"] = new JsonArray(holes.Select(h => (JsonNode)Pts(h.Select(plane.World))).ToArray()),
                ["point"] = Features.J(plane.World(inside)), ["normal"] = Features.J(plane.Normal),
                ["area"] = Math.Abs(Polygon2.SignedArea(outer)) - holes.Sum(h => Math.Abs(Polygon2.SignedArea(h))),
            });
        }
        return o;
    }
}
