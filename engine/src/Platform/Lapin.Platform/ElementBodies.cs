using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Elements' bodies as the engine builds them, exact: each part's B-rep with its planar faces (an outer loop and its holes,
/// indices into the part's points), never triangles. What a program working on solids reads (topologicpy's Cells, a
/// structural or energy model): <c>lapinbim.to_topologic</c> (docs/python.md, *Using topologicpy*), the reverse of
/// <c>element.createBody</c>. Rooms (IfcSpace) come too, as the volume of air the room is, which a mesh export leaves out.
/// </summary>
public static class ElementBodies
{
    /// <summary>The most points one answer carries, all elements together: a bigger ask is refused, saying so.</summary>
    public const int MaxPoints = 2_000_000;

    /// <summary>
    /// <c>element.bodies {ids, layers?}</c>: for each id, in order, <c>{id, ifcClass, name, storey, parts: [{name, key, material,
    /// vertices: [[x, y, z], …], faces: [{outer: [i, …], holes: [[i, …], …]}, …], properties?: {name: value}}]}</c> (model coordinates, metres, Z up, each face
    /// counter-clockwise seen from outside). A storey, a building or the site brings the elements it contains (an assembly its
    /// parts, as an element's id does). <c>layers</c>: <c>all</c> (the default), <c>noFinishes</c> or <c>core</c>, as the mesh
    /// export takes it. <c>unknownIds</c>: those the model lacks; <c>skippedIds</c>: those with no body.
    /// </summary>
    public static void Register(IModuleRegistry r) => r.Query("element.bodies", (q, a) =>
    {
        var ids = Args.Ids(a);
        if (ids.Count == 0) throw new CommandException("Which elements? (ids)");
        var layers = ViewStyles.LayersOf(a["layers"]);
        var m = q.Model;
        var unknown = new JsonArray();
        var skipped = new JsonArray();
        var elements = new JsonArray();
        var seen = new HashSet<string>();
        var bands = new Dictionary<string, IReadOnlyList<LayerBand>?>();
        var points = 0;
        foreach (var id in ids)
        {
            if (m.Get(id) is not { } asked) { unknown.Add((JsonNode)id); continue; }
            var any = false;
            foreach (var e in Reach(m, asked))
            {
                if (!seen.Add(e.Id)) { any = true; continue; }
                ElementGeometry? geo;
                try { geo = q.Geometry(e.Id); }
                catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { continue; }
                var parts = new JsonArray();
                foreach (var p in geo?.Parts ?? [])
                {
                    if (!ViewStyles.Shows3d(m, layers, e.Id, p, bands)) continue;
                    var solid = p.Solid;
                    if (solid.Faces.Length == 0) continue;
                    points += solid.Vertices.Length;
                    if (points > MaxPoints) throw new CommandException($"The bodies asked for have more than {MaxPoints:N0} points: ask for fewer elements at a time.");
                    parts.Add((JsonNode)Part(p, solid, m));
                }
                if (parts.Count == 0) continue;
                any = true;
                elements.Add((JsonNode)new JsonObject
                {
                    ["id"] = e.Id, ["ifcClass"] = e.Class, ["name"] = e.Name,
                    ["storey"] = Spatial.StoreyOf(m, e, followHost: true)?.Id,
                    ["parts"] = parts,
                });
            }
            if (!any) skipped.Add((JsonNode)id);
        }
        return new JsonObject { ["elements"] = elements, ["unknownIds"] = unknown, ["skippedIds"] = skipped };
    });

    static JsonObject Part(GeometryPart p, Solid s, IModelView m)
    {
        static JsonArray Ring(int[] ring) => new([.. ring.Select(i => (JsonNode)i)]);
        var faces = new JsonArray();
        foreach (var f in s.Faces)
        {
            if (f.Outer.Length < 3) continue;
            var face = new JsonObject { ["outer"] = Ring(f.Outer) };
            if (f.Holes.Length > 0) face["holes"] = new JsonArray([.. f.Holes.Where(h => h.Length >= 3).Select(h => (JsonNode)Ring(h))]);
            faces.Add((JsonNode)face);
        }
        var o = new JsonObject
        {
            ["name"] = p.Name, ["key"] = p.Key,
            ["material"] = p.Material != null ? m.Get(p.Material)?.Name ?? p.Material : null,
            ["vertices"] = new JsonArray([.. s.Vertices.Select(v => (JsonNode)new JsonArray(Math.Round(v.X, 6), Math.Round(v.Y, 6), Math.Round(v.Z, 6)))]),
            ["faces"] = faces,
        };
        // The part's own properties (a dome's vent: its hinge and how far it stands open), as its property set carries them.
        if (p.Properties is { Count: > 0 } props)
        {
            var po = new JsonObject();
            foreach (var (k, v) in props) po[k] = v;
            o["properties"] = po;
        }
        return o;
    }

    /// <summary>The entity and, after it, what it brings: a container (site, building, storey) what it contains and aggregates, an element its parts; in depth, each once.</summary>
    static IEnumerable<Entity> Reach(IModelView m, Entity first)
    {
        var seen = new HashSet<string>();
        var stack = new Stack<Entity>([first]);
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            if (!seen.Add(e.Id)) continue;
            yield return e;
            var container = e.Class is IfcClass.Site or IfcClass.Building or IfcClass.BuildingStorey;
            var held = new List<Entity>();
            if (container) held.AddRange(m.RelatedOf(e.Id, IfcClass.RelContainedInSpatialStructure));
            held.AddRange(m.RelatedOf(e.Id, IfcClass.RelAggregates));
            for (var i = held.Count - 1; i >= 0; i--) stack.Push(held[i]);
        }
    }
}
