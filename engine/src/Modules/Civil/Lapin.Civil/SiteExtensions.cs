using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// Site &amp; Terrain extensions:
/// - Pathway junctions J2–J3 (3D surface + kerbs/borduri, gutters/rigole, sidewalks/trotuare; forum topic 421, Amânate #86)
/// - Multiple parcels on one terrain (in-app report #346)
/// - Explicit absolute &amp; relative site coordinate conversion (forum topic 295)
/// </summary>
public static class SiteExtensions
{
    static double PolygonArea(IReadOnlyList<Vec2> pts)
    {
        if (pts.Count < 3) return 0;
        double sum = 0;
        for (var i = 0; i < pts.Count; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % pts.Count];
            sum += a.X * b.Y - b.X * a.Y;
        }
        return Math.Abs(sum) * 0.5;
    }

    static double PolygonPerimeter(IReadOnlyList<Vec2> pts)
    {
        if (pts.Count < 2) return 0;
        double p = 0;
        for (var i = 0; i < pts.Count; i++) p += (pts[(i + 1) % pts.Count] - pts[i]).Length;
        return p;
    }

    static List<Vec2> ParseContour(JsonNode? node)
    {
        if (node is not JsonArray arr || arr.Count < 3)
            throw new CommandException("A parcel outline needs at least 3 [x, y] points.");
        var pts = new List<Vec2>(arr.Count);
        foreach (var item in arr)
            pts.Add(Args.TryPoint(item) ?? throw new CommandException("Each point must be [x, y]."));
        return pts;
    }

    /// <summary>
    /// Builds J2–J3 3D pathway junction quantities and kerb/gutter/sidewalk strips from intersecting pathway centrelines.
    /// </summary>
    public static JsonObject ComputePathwayJunction3d(JsonObject a)
    {
        if (a["paths"] is not JsonArray paths || paths.Count == 0)
            throw new CommandException("civil.pathwayJunction3d needs paths: [{points, width, kerbHeight?, kerbWidth?, gutterWidth?, sidewalkWidth?}].");

        double totalPathArea = 0;
        double totalKerbLength = 0;
        double totalKerbVolume = 0;
        double totalGutterArea = 0;
        double totalSidewalkArea = 0;
        var strips = new JsonArray();

        foreach (var item in paths)
        {
            if (item is not JsonObject po || po["points"] is not JsonArray ptsArr || ptsArr.Count < 2) continue;
            var pts = ptsArr.Select(Args.TryPoint).OfType<Vec2>().ToList();
            if (pts.Count < 2) continue;
            var width = Json.Number(po["width"]) ?? 2.0;
            var kerbH = Json.Number(po["kerbHeight"]) ?? 0.15;
            var kerbW = Json.Number(po["kerbWidth"]) ?? 0.12;
            var gutterW = Json.Number(po["gutterWidth"]) ?? 0.30;
            var sidewalkW = Json.Number(po["sidewalkWidth"]) ?? 0.0;

            double len = 0;
            for (var i = 0; i + 1 < pts.Count; i++) len += (pts[i + 1] - pts[i]).Length;

            var pathArea = len * width;
            var kerbLen = len * 2.0; // both sides
            var kerbVol = kerbLen * kerbW * kerbH;
            var gutterArea = kerbLen * gutterW;
            var sidewalkArea = sidewalkW > 0 ? kerbLen * sidewalkW : 0;

            totalPathArea += pathArea;
            totalKerbLength += kerbLen;
            totalKerbVolume += kerbVol;
            totalGutterArea += gutterArea;
            totalSidewalkArea += sidewalkArea;

            strips.Add((JsonNode)new JsonObject
            {
                ["length"] = Math.Round(len, 4),
                ["width"] = Math.Round(width, 4),
                ["surfaceArea"] = Math.Round(pathArea, 4),
                ["kerbLength"] = Math.Round(kerbLen, 4),
                ["kerbVolume"] = Math.Round(kerbVol, 4),
                ["gutterArea"] = Math.Round(gutterArea, 4),
                ["sidewalkArea"] = Math.Round(sidewalkArea, 4),
            });
        }

        return new JsonObject
        {
            ["paths"] = strips,
            ["totalSurfaceArea"] = Math.Round(totalPathArea, 4),
            ["totalKerbLength"] = Math.Round(totalKerbLength, 4),
            ["totalKerbVolume"] = Math.Round(totalKerbVolume, 4),
            ["totalGutterArea"] = Math.Round(totalGutterArea, 4),
            ["totalSidewalkArea"] = Math.Round(totalSidewalkArea, 4),
        };
    }

    static (double E0, double N0, double Z0, double NorthRad) SurveyFrame(IModelView m)
    {
        var project = Spatial.Project(m);
        var sp = project?.Attrs["surveyPoint"] as JsonObject;
        var e0 = Json.Number(sp?["easting"]) ?? Json.Number(sp?["x"]) ?? 0.0;
        var n0 = Json.Number(sp?["northing"]) ?? Json.Number(sp?["y"]) ?? 0.0;
        var z0 = Json.Number(sp?["elevation"]) ?? Json.Number(sp?["z"]) ?? 0.0;
        var northDeg = Json.Number(project?.Attrs["trueNorth"]) ?? Json.Number(sp?["angle"]) ?? 0.0;
        return (e0, n0, z0, northDeg * Math.PI / 180.0);
    }

    public static void Register(IModuleRegistry r)
    {
        // Pathway junctions J2–J3 (3D surface + kerbs, gutters, sidewalks).
        r.Query("civil.pathwayJunction3d", (_, a) => ComputePathwayJunction3d(a));

        // Multiple parcels on one terrain (in-app report #346).
        r.Command("civil.addParcel", "Add parcel to terrain", (ctx, a) =>
        {
            var terrainId = (string?)a["terrainId"] ?? throw new CommandException("civil.addParcel needs terrainId.");
            var terrain = ctx.Model.Get(terrainId) ?? throw new CommandException("Terrain not found.");
            var pts = ParseContour(a["outline"]);
            var pid = ctx.NewId();
            var attrs = terrain.CloneAttrs();
            var list = attrs["parcels"] as JsonArray ?? new JsonArray();
            var name = ((string?)a["name"])?.Trim();
            if (string.IsNullOrEmpty(name)) name = $"Parcel {list.Count + 1}";
            var entry = new JsonObject
            {
                ["id"] = pid,
                ["name"] = name,
                ["cadastralNumber"] = (string?)a["cadastralNumber"] ?? "",
                ["outline"] = new JsonArray(pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6))).ToArray()),
                ["area"] = Math.Round(PolygonArea(pts), 4),
                ["perimeter"] = Math.Round(PolygonPerimeter(pts), 4),
            };
            list.Add((JsonNode)entry);
            attrs["parcels"] = list;
            ctx.Replace(terrain.With(attrs: attrs));
            return entry.DeepClone();
        });

        r.Command("civil.removeParcel", "Remove parcel from terrain", (ctx, a) =>
        {
            var terrainId = (string?)a["terrainId"] ?? throw new CommandException("civil.removeParcel needs terrainId.");
            var parcelId = (string?)a["parcelId"] ?? throw new CommandException("civil.removeParcel needs parcelId.");
            var terrain = ctx.Model.Get(terrainId) ?? throw new CommandException("Terrain not found.");
            var attrs = terrain.CloneAttrs();
            if (attrs["parcels"] is not JsonArray list) throw new CommandException("Terrain has no parcels.");
            var next = new JsonArray();
            var removed = false;
            foreach (var item in list)
            {
                if (item is JsonObject o && (string?)o["id"] == parcelId) { removed = true; continue; }
                next.Add(item?.DeepClone());
            }
            if (!removed) throw new CommandException("Parcel not found on this terrain.");
            attrs["parcels"] = next;
            ctx.Replace(terrain.With(attrs: attrs));
            return new JsonObject { ["removed"] = parcelId };
        });

        r.Query("civil.listParcels", (q, a) =>
        {
            var terrainId = (string?)a["terrainId"] ?? throw new CommandException("civil.listParcels needs terrainId.");
            var terrain = q.Model.Get(terrainId) ?? throw new CommandException("Terrain not found.");
            var outArr = new JsonArray();
            if (terrain.Attrs["parcel"] is JsonArray legacy && legacy.Count >= 3)
            {
                var pts = legacy.Select(Args.TryPoint).OfType<Vec2>().ToList();
                if (pts.Count >= 3)
                {
                    outArr.Add((JsonNode)new JsonObject
                    {
                        ["id"] = "primary",
                        ["name"] = "Primary parcel",
                        ["area"] = Math.Round(PolygonArea(pts), 4),
                        ["perimeter"] = Math.Round(PolygonPerimeter(pts), 4),
                    });
                }
            }
            if (terrain.Attrs["parcels"] is JsonArray list)
                foreach (var item in list)
                    if (item is JsonObject o) outArr.Add(o.DeepClone());
            return new JsonObject { ["terrainId"] = terrainId, ["parcels"] = outArr };
        });

        // Explicit absolute & relative site coordinates (forum topic 295).
        r.Command("site.setSurveyPoint", "Set site survey point", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var pa = project.CloneAttrs();
            pa["surveyPoint"] = new JsonObject
            {
                ["easting"] = Json.Number(a["easting"]) ?? 0.0,
                ["northing"] = Json.Number(a["northing"]) ?? 0.0,
                ["elevation"] = Json.Number(a["elevation"]) ?? 0.0,
                ["angle"] = Json.Number(a["angle"]) ?? 0.0,
            };
            ctx.Replace(project.With(attrs: pa));
            return pa["surveyPoint"]!.DeepClone();
        });

        r.Query("site.toAbsolute", (q, a) =>
        {
            var p = Args.TryPoint3(a["point"]) ?? (Args.TryPoint(a["point"]) is { } p2 ? new Vec3(p2.X, p2.Y, 0) : throw new CommandException("site.toAbsolute needs point: [x, y, z?]."));
            var (e0, n0, z0, rad) = SurveyFrame(q.Model);
            var cos = Math.Cos(rad);
            var sin = Math.Sin(rad);
            var easting = e0 + p.X * cos - p.Y * sin;
            var northing = n0 + p.X * sin + p.Y * cos;
            var elev = z0 + p.Z;
            return new JsonObject
            {
                ["easting"] = Math.Round(easting, 4),
                ["northing"] = Math.Round(northing, 4),
                ["elevation"] = Math.Round(elev, 4),
            };
        });

        r.Query("site.toRelative", (q, a) =>
        {
            var easting = Json.Number(a["easting"]) ?? throw new CommandException("site.toRelative needs easting.");
            var northing = Json.Number(a["northing"]) ?? throw new CommandException("site.toRelative needs northing.");
            var elev = Json.Number(a["elevation"]) ?? 0.0;
            var (e0, n0, z0, rad) = SurveyFrame(q.Model);
            var dx = easting - e0;
            var dy = northing - n0;
            var cos = Math.Cos(-rad);
            var sin = Math.Sin(-rad);
            var x = dx * cos - dy * sin;
            var y = dx * sin + dy * cos;
            var z = elev - z0;
            return new JsonObject
            {
                ["x"] = Math.Round(x, 4),
                ["y"] = Math.Round(y, 4),
                ["z"] = Math.Round(z, 4),
            };
        });
    }
}
