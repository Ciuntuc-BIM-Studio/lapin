using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// One part of an element named by what it means (docs/plan-python-notebook-2.md §1.5, decision 3504): a wall's
/// <c>axis</c>, <c>exterior</c> face or <c>top</c>, a slab's <c>outline</c>, a roof's <c>ridge</c>. An edge is a line of
/// points (<see cref="Closed"/> when it goes round, an outline); a face an outline with its <see cref="Normal"/> and its
/// holes, counter-clockwise seen from outside. Model coordinates, metres. Worked out from the element's attributes as its
/// named faces are (<see cref="ElementFaces"/>), so the part is the same part after the element is rebuilt; a raw face or
/// edge of the body (<c>face:3</c>, <c>edge:12</c>) is <see cref="Fragile"/>: its number changes with the body.
/// </summary>
public sealed record NamedPart(string Name, string Label, string Kind, IReadOnlyList<Vec3> Points, Vec3? Normal = null, bool Closed = false,
    IReadOnlyList<IReadOnlyList<Vec3>>? Holes = null, bool Fragile = false)
{
    public const string Edge = "edge", Face = "face";

    public bool IsFace => Kind == Face;

    /// <summary>A named face as a part: a face, or an edge when the face is a line or a curve (a curved wall's sides at its base).</summary>
    public static NamedPart From(string name, ElementFace f, string? label = null) => f.IsEdge
        ? new(name, label ?? f.Label, Edge, f.Outline, f.Normal)
        : new(name, label ?? f.Label, Face, f.Outline, f.Normal.Normalized(), true, f.Holes);

    /// <summary>An edge's length (round, when closed); a face's area, its holes taken out.</summary>
    public double Size
    {
        get
        {
            if (!IsFace)
            {
                var l = Points.Zip(Points.Skip(1), (a, b) => (b - a).Length).Sum();
                return Closed && Points.Count > 2 ? l + (Points[0] - Points[^1]).Length : l;
            }
            var n = (Normal ?? VecMath.NewellNormal(Points)).Normalized();
            double Area(IReadOnlyList<Vec3> ring) => Math.Abs(Vec3.Dot(VecMath.NewellNormal(ring), n));
            return Area(Points) - (Holes?.Sum(Area) ?? 0);
        }
    }

    static JsonArray Pt(Vec3 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6), Math.Round(p.Z, 6));

    public JsonObject ToJson()
    {
        var o = new JsonObject
        {
            ["name"] = Name, ["label"] = Label, ["kind"] = Kind, ["closed"] = Closed, ["fragile"] = Fragile,
            ["points"] = new JsonArray([.. Points.Select(p => (JsonNode)Pt(p))]),
        };
        if (Normal is { } n) o["normal"] = Pt(n.Normalized());
        if (IsFace)
        {
            o["area"] = Math.Round(Size, 6);
            o["plane"] = new JsonObject { ["origin"] = Pt(Points.Count > 0 ? Points[0] : Vec3.Zero), ["normal"] = Pt((Normal ?? Vec3.UnitZ).Normalized()) };
            if (Holes is { Count: > 0 } h) o["holes"] = new JsonArray([.. h.Select(r => (JsonNode)new JsonArray([.. r.Select(p => (JsonNode)Pt(p))]))]);
        }
        else o["length"] = Math.Round(Size, 6);
        return o;
    }
}

/// <summary>
/// The named parts of a module's classes (<see cref="NamedPart"/>), offered as a service: what a script refers to
/// (<c>lapin.ref.edge(id, "axis")</c>). A class no module covers here gets its named faces (<see cref="IElementFaces"/>)
/// under their roles, lower case (<c>side[0]</c>, <c>top</c>), and every element its raw faces and edges.
/// </summary>
public interface IElementParts
{
    bool Covers(string ifcClass);
    IReadOnlyList<NamedPart> PartsOf(Entity entity, IModelView model, IServices services);
}

public static class ElementParts
{
    /// <summary>
    /// The queries (decision 3504): <c>elements.parts {id}</c> (or <c>{ids}</c>), each element's named parts with their
    /// geometry and the count of its raw faces and edges; <c>elements.part {id, part}</c>, one part by its name, a raw
    /// <c>face:&lt;n&gt;</c> or <c>edge:&lt;n&gt;</c> too (marked fragile); <c>elements.partAt {id, point, normal?}</c>, the
    /// part a pick lands on (in 3D with the triangle's normal; in plan without it): an edge within a few centimetres,
    /// else the named face, else the nearest raw face, with <c>role</c> and <c>outline</c> as <c>core.faceAt</c> gives
    /// them (a face tool's hover lights it). Null for an element the model lacks.
    /// </summary>
    public static void Register(IModuleRegistry r)
    {
        r.Query("elements.parts", (q, a) =>
        {
            var ids = a["ids"] is JsonArray ? Args.Ids(a) : (string?)a["id"] is { } one ? [one] : [];
            if (ids.Count == 0) throw new CommandException("Which element? (id)");
            var list = ids.Select(id => q.Model.Get(id) is { } e ? (JsonNode)Describe(q, e) : null).ToArray();
            return a["ids"] is JsonArray ? new JsonArray(list) : list[0];
        });
        r.Query("elements.part", (q, a) =>
        {
            if (q.Model.Get((string?)a["id"] ?? "") is not { } e) return null;
            var name = ((string?)a["part"] ?? "").Trim();
            if (name.Length == 0) throw new CommandException("Which part? (part: axis, top, face:3…)");
            var part = Find(q, e, name) ?? throw new CommandException(
                $"{e.Class} {e.Id} has no part '{name}'; it has {string.Join(", ", Of(q.Services, e, q.Model).Select(p => p.Name).DefaultIfEmpty("only raw faces and edges (face:0…, edge:0…)"))}.");
            return Answer(e, part);
        });
        r.Query("elements.partAt", (q, a) =>
        {
            if (q.Model.Get((string?)a["id"] ?? "") is not { } e || Vec(a["point"]) is not { } p) return null;
            if (At(q, e, p, Vec(a["normal"])) is not { } part) return null;
            // As core.faceAt answers too, so a face tool asking it lights the part under the cursor: its role and outline.
            var o = Answer(e, part);
            o["role"] = part.Name;
            o["outline"] = o["points"]!.DeepClone();
            return o;
        });
    }

    static JsonObject Answer(Entity e, NamedPart part)
    {
        var o = part.ToJson();
        o["id"] = e.Id;
        o["ifcClass"] = e.Class;
        return o;
    }

    static Vec3? Vec(JsonNode? n) =>
        n is JsonArray { Count: >= 2 } v && Json.Number(v[0]) is { } x && Json.Number(v[1]) is { } y ? new Vec3(x, y, v.Count > 2 ? Json.Number(v[2]) ?? 0 : 0) : null;

    static JsonObject Describe(IQueryContext q, Entity e)
    {
        var raw = Raw(q, e);
        return new JsonObject
        {
            ["id"] = e.Id, ["ifcClass"] = e.Class, ["name"] = e.Name,
            ["parts"] = new JsonArray([.. Of(q.Services, e, q.Model).Select(p => (JsonNode)p.ToJson())]),
            ["faces"] = raw.Faces.Count, ["edges"] = raw.Edges.Count,
        };
    }

    /// <summary>An element's named parts: its module's, else its named faces under their roles; none when neither knows its class.</summary>
    public static IReadOnlyList<NamedPart> Of(IServices services, Entity e, IModelView m)
    {
        if (services.All<IElementParts>().FirstOrDefault(x => x.Covers(e.Class)) is { } own) return own.PartsOf(e, m, services);
        return [.. ElementFaces.Of(services, e, m).Select(f => NamedPart.From(f.Role.ToLowerInvariant(), f))];
    }

    /// <summary>A part by its name: a named one, or a raw <c>face:n</c> / <c>edge:n</c> of the body (fragile).</summary>
    public static NamedPart? Find(IQueryContext q, Entity e, string name)
    {
        if (Of(q.Services, e, q.Model).FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) is { } named) return named;
        var colon = name.IndexOf(':');
        if (colon < 0 || !int.TryParse(name.AsSpan(colon + 1), out var n) || n < 0) return null;
        var raw = Raw(q, e);
        return name[..colon].ToLowerInvariant() switch
        {
            "face" when n < raw.Faces.Count => raw.Faces[n],
            "edge" when n < raw.Edges.Count => raw.Edges[n],
            _ => null,
        };
    }

    /// <summary>How near a pick must be to an edge for the edge to be taken (m): in 3D, and in plan (measured in plan).</summary>
    public const double EdgeReach3d = 0.05, EdgeReachPlan = 0.08;

    /// <summary>The part a pick lands on: an edge near it, else the named face (<see cref="ElementFaces.At"/>), else the nearest raw face.</summary>
    public static NamedPart? At(IQueryContext q, Entity e, Vec3 p, Vec3? normal)
    {
        var parts = Of(q.Services, e, q.Model);
        var edge = parts.Where(x => !x.IsFace && x.Points.Count >= 2)
            .Select(x => (x, d: normal == null ? PlanDistance(x, p.Xy) : Distance(x, p)))
            .Where(t => t.d <= (normal == null ? EdgeReachPlan : EdgeReach3d)).OrderBy(t => t.d).Select(t => t.x).FirstOrDefault();
        if (edge != null) return edge;
        var faces = parts.Where(x => x.IsFace && x.Points.Count >= 3).ToList();
        var asFaces = faces.Select(x => new ElementFace(x.Name, x.Label, x.Points, x.Normal ?? VecMath.NewellNormal(x.Points), x.Holes)).ToList();
        if (ElementFaces.At(asFaces, p, normal) is { } hit) return faces[asFaces.IndexOf(hit)];
        // Nothing named there: the body's own face nearest the point, facing the pick's way in 3D.
        var raw = Raw(q, e).Faces;
        var n = normal?.Normalized();
        return raw.Where(f => n == null || Vec3.Dot(f.Normal!.Value, n.Value) > 0.7)
            .OrderBy(f => Math.Abs(Vec3.Dot(p - f.Points[0], f.Normal!.Value)) + (n == null ? PlanDistance(f, p.Xy) : 0))
            .FirstOrDefault();
    }

    static double Distance(NamedPart x, Vec3 p)
    {
        var best = double.MaxValue;
        foreach (var (a, b) in Segments(x))
        {
            var ab = b - a;
            var t = Vec3.Dot(ab, ab) < 1e-18 ? 0 : Math.Clamp(Vec3.Dot(p - a, ab) / Vec3.Dot(ab, ab), 0, 1);
            best = Math.Min(best, (a + ab * t - p).Length);
        }
        return best;
    }

    static double PlanDistance(NamedPart x, Vec2 p)
    {
        var best = double.MaxValue;
        foreach (var (a, b) in Segments(x)) best = Math.Min(best, Polyline2.SegmentDistance(p, a.Xy, b.Xy));
        return best;
    }

    static IEnumerable<(Vec3, Vec3)> Segments(NamedPart x)
    {
        for (var i = 0; i + 1 < x.Points.Count; i++) yield return (x.Points[i], x.Points[i + 1]);
        if ((x.Closed || x.IsFace) && x.Points.Count > 2) yield return (x.Points[^1], x.Points[0]);
    }

    /// <summary>
    /// The body's own faces and edges, numbered in the order the geometry gives them (its parts in turn; each face's outer
    /// ring; each edge once, the first time a ring runs along it): a fallback, fragile, as the numbers change with the body.
    /// </summary>
    public static (IReadOnlyList<NamedPart> Faces, IReadOnlyList<NamedPart> Edges) Raw(IQueryContext q, Entity e)
    {
        ElementGeometry? geo;
        try { geo = q.Geometry(e.Id); }
        catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { return ([], []); }
        var faces = new List<NamedPart>();
        var edges = new List<NamedPart>();
        foreach (var part in geo?.Parts ?? [])
        {
            var s = part.Solid;
            var seen = new HashSet<(int, int)>();
            foreach (var f in s.Faces)
            {
                if (f.Outer.Length < 3) continue;
                var ring = f.Outer.Select(i => s.Vertices[i]).ToList();
                var normal = f.Normal.Length > 1e-9 ? f.Normal.Normalized() : VecMath.NewellNormal(ring).Normalized();
                var holes = f.Holes.Where(h => h.Length >= 3).Select(h => (IReadOnlyList<Vec3>)h.Select(i => s.Vertices[i]).ToList()).ToList();
                faces.Add(new NamedPart($"face:{faces.Count}", $"Face {faces.Count}", NamedPart.Face, ring, normal, true, holes.Count > 0 ? holes : null, Fragile: true));
                foreach (var r in new[] { f.Outer }.Concat(f.Holes))
                    for (var i = 0; i < r.Length; i++)
                    {
                        var (a, b) = (r[i], r[(i + 1) % r.Length]);
                        if (a == b || !seen.Add((Math.Min(a, b), Math.Max(a, b)))) continue;
                        edges.Add(new NamedPart($"edge:{edges.Count}", $"Edge {edges.Count}", NamedPart.Edge, [s.Vertices[a], s.Vertices[b]], Fragile: true));
                    }
            }
        }
        return (faces, edges);
    }
}
