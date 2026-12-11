using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// A terrain of contour lines (GitHub #208): <c>civil.terrainFromContours</c> {storeyId, contours: [[[x, y, z], …], …], boundary?,
/// arcs?, from: [ids], name?}. Each contour is the terrain's points and one of its breaklines, so the ground passes through it
/// exactly (a closed one ends on its first point); the boundary its outline. <c>from</c>, the drafted shapes they were, ties the
/// terrain to them: the terrain made of any of those shapes before is rebuilt (its id, datum, platforms and all else kept); else
/// a new one, its datum the project's first terrain's, else the project's altitude, else the lowest contour's metre.
/// </summary>
public static class TerrainFromContours
{
    /// <summary>The drafted shapes a terrain's contours were made of (ids).</summary>
    public const string FromKey = "contoursFrom";

    public static void Register(IModuleRegistry r) => r.Command("terrainFromContours", "Terrain from contours", (ctx, a) =>
    {
        var storeyId = (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
        var lines = (a["contours"] as JsonArray ?? throw new CommandException("Which contours?")).OfType<JsonArray>().Select(l => PointLists.Xyz(l)).Where(l => l.Count >= 2).ToList();
        var pts = new List<Vec3>();
        var seen = new HashSet<(long, long)>();
        foreach (var p in lines.SelectMany(l => l))
            if (seen.Add(((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6)))) pts.Add(p);
        if (pts.Count < 3 || !Tin.Spans(pts)) throw new CommandException("The contours need three points at least that are not in a line.");
        var from = (a["from"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        var was = from.Count == 0 ? null : Terrains.All(ctx.Model).FirstOrDefault(t => t.Attrs[FromKey] is JsonArray f && f.Any(x => from.Contains((string?)x ?? "")));
        var attrs = was?.CloneAttrs() ?? Terrains.NewAttrs(ctx, pts, Terrains.AutoDatum(ctx.Model, pts));
        attrs["points"] = Terrains.PointsJson(pts);
        attrs["breaklines"] = new JsonArray([.. lines.Select(l => (JsonNode)Terrains.PointsJson(l))]);
        attrs[FromKey] = new JsonArray([.. from.Select(x => (JsonNode)x)]);
        // New points: a file's triangles, an outline's own points and the boundary they had go with the old ones.
        foreach (var k in new[] { "faces", TerrainOutlines.Flag, TerrainOutlines.OwnKey, Terrains.BoundaryKey, Terrains.BoundaryArcs }) attrs.Remove(k);
        if (a["boundary"] is JsonArray bArr && bArr.Count >= 3)
        {
            var (bPts, bArcs) = Terrains.OutlineArg(new JsonObject { ["points"] = bArr.DeepClone(), ["arcs"] = a["arcs"]?.DeepClone() }, null, "A terrain boundary");
            attrs[Terrains.BoundaryKey] = Terrains.ContourJson(bPts);
            ArcOutline.Write(attrs, bArcs, Terrains.BoundaryArcs);
        }
        var made = new JsonObject { ["points"] = pts.Count, ["contours"] = lines.Count };
        if (was != null)
        {
            Cage.Prune(attrs, pts);
            ctx.Replace(was.With(attrs: attrs));
            made["id"] = was.Id;
            made["updated"] = true;
            return made;
        }
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : "Terrain";
        var t = new Entity(ctx.NewId(), IfcClass.GeographicElement, name, attrs, Terrains.Predefined);
        ctx.Add(t);
        Spatial.Contain(ctx, storeyId, t.Id);
        var datum = Json.Number(attrs["datum"]) ?? 0;
        made["id"] = t.Id;
        made["datum"] = datum;
        if (Terrains.AdoptAltitude(ctx, datum) is { } note) made["note"] = note;
        return made;
    });
}
