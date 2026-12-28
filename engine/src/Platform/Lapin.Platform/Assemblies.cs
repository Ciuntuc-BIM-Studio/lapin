using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The wholes an element is a part of (the interface's drill-down picking, View → Select assemblies step by step):
/// its aggregation chain through <c>IfcRelAggregates</c> up to the spatial structure (a steel hall over its members,
/// an IfcElementAssembly over its parts, an assembly in another), and above it the group the chain is in
/// (<c>IfcRelAssignsToGroup</c>, docs/groups.md; groups do not nest). The interface reads the same rule from the
/// relationships it holds (ui/src/platform/assemblies.ts) so a click needs no round trip; <c>core.assemblyPath</c> is
/// for the other clients (MCP) and is the rule's specification.
/// </summary>
public static class Assemblies
{
    /// <summary>The spatial structure, where an aggregation chain ends (an element's storey, a storey's building).</summary>
    public static readonly HashSet<string> SpatialClasses =
    [
        IfcClass.Project, IfcClass.Site, IfcClass.Building, IfcClass.BuildingStorey, IfcClass.Space,
        "IfcFacility", "IfcFacilityPart", "IfcBridge", "IfcBridgePart", "IfcRoad", "IfcRoadPart", "IfcRailway", "IfcRailwayPart",
        "IfcMarineFacility", "IfcMarinePart", "IfcSpatialZone", "IfcExternalSpatialElement",
    ];

    /// <summary>The whole <paramref name="id"/> is a part of, below the spatial structure; null at the top.</summary>
    public static Entity? WholeOf(IModelView m, string id) =>
        m.RelatingOf(id, IfcClass.RelAggregates) is { } w && !SpatialClasses.Contains(w.Class) ? w : null;

    /// <summary>
    /// The chain from the top to <paramref name="id"/>: the group (when the chain is in one), the outermost whole, …,
    /// the element itself; just the element when it is part of nothing; empty when there is no such entity.
    /// </summary>
    public static List<string> PathOf(IModelView m, string id)
    {
        if (m.Get(id) is null) return [];
        var path = new List<string> { id };
        var seen = new HashSet<string> { id };
        for (var w = WholeOf(m, id); w != null && seen.Add(w.Id); w = WholeOf(m, w.Id)) path.Insert(0, w.Id);
        if (m.Get(path[0]) is not { Class: Groups.Class })
            foreach (var x in path)
                if (Groups.Of(m, x) is { } g) { path.Insert(0, g.Id); break; }
        return path;
    }

    /// <summary>
    /// The queries <c>core.assemblyPath {id}</c> → <c>{path: [top, …, id]}</c>, or null for an unknown id; <c>core.parts {id}</c>
    /// → <c>{parts: [{key, name, own}]}</c>, the element's parts that have a key (the bottom of the selection levels, forum topic
    /// 643); <c>core.partInfo {id, key}</c> → one part's name, material, property set, properties, measures, quantities and volume,
    /// or null when the element has no part of that key.
    /// </summary>
    public static void Register(IModuleRegistry r)
    {
        r.Query("core.assemblyPath", (q, a) => PathOf(q.Model, (string?)a["id"] ?? "") is { Count: > 0 } p
            ? new JsonObject { ["path"] = new JsonArray([.. p.Select(x => (JsonNode)x)]) } : null);
        r.Query("core.parts", (q, a) => q.Model.Get((string?)a["id"] ?? "") is { } e && PartsOf(q, e.Id) is { } parts
            ? new JsonObject { ["parts"] = new JsonArray([.. parts.Select(p => (JsonNode)new JsonObject { ["key"] = p.Key, ["name"] = p.Name, ["own"] = HasOwnData(p) })]) } : null);
        r.Query("core.partInfo", (q, a) => q.Model.Get((string?)a["id"] ?? "") is { } e && PartOf(q, e.Id, (string?)a["key"] ?? "") is { } part ? PartJson(part) : null);
    }

    /// <summary>The element's parts that have a key, in the order its geometry gives them; null when it has no geometry.</summary>
    public static List<GeometryPart>? PartsOf(IQueryContext q, string id)
    {
        ElementGeometry? g;
        try { g = q.Geometry(id); }
        catch (Exception) { return null; }
        return g?.Parts.Where(p => !string.IsNullOrEmpty(p.Key)).ToList();
    }

    /// <summary>The part of <paramref name="id"/> whose key is <paramref name="key"/>, or null.</summary>
    public static GeometryPart? PartOf(IQueryContext q, string id, string key) =>
        key.Length == 0 ? null : PartsOf(q, id)?.FirstOrDefault(p => p.Key == key);

    /// <summary>Whether a part carries data of its own (properties, measures or quantities): an assembly's plate or bolt, a roof's timber member.</summary>
    public static bool HasOwnData(GeometryPart p) => p.Properties is { Count: > 0 } || p.Measures is { Count: > 0 } || p.Quantities is { Count: > 0 };

    /// <summary>A part as the interface reads it, read-only: what IFC writes on the part's own element.</summary>
    public static JsonObject PartJson(GeometryPart p)
    {
        double? volume = null;
        try { volume = p.Unit is { } u && p.Instances is { Count: > 0 } copies ? Lapin.Geometry.Measure.Volume(u) * copies.Count : Lapin.Geometry.Measure.Volume(p.Solid); }
        catch (Exception) { volume = null; }
        return new JsonObject
        {
            ["key"] = p.Key,
            ["name"] = p.Name,
            ["material"] = p.Material,
            ["propertySet"] = p.PropertySet,
            ["properties"] = new JsonArray([.. (p.Properties ?? []).Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["value"] = x.Value })]),
            ["measures"] = new JsonArray([.. (p.Measures ?? []).Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["value"] = x.Value, ["kind"] = x.Kind })]),
            ["quantities"] = new JsonArray([.. (p.Quantities ?? []).Select(set => (JsonNode)new JsonObject
            {
                ["name"] = set.Name,
                ["quantities"] = new JsonArray([.. set.Quantities.Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["value"] = x.Value, ["kind"] = x.Kind })]),
            })]),
            ["volume"] = volume,
        };
    }
}
