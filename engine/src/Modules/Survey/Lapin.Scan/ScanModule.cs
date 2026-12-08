using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Scan;

/// <summary>
/// Scan to BIM (docs/plan-scan-to-bim.md, decision 1691), open: stage S0, the measure every later stage is judged by. How far
/// the model's elements stand from the linked point clouds and Gaussian splats (their centres): <c>scan.deviation</c> per
/// element (points used, mean, median, 95th percentile and largest distance, the share within the tolerance, the coverage of
/// its surface, a verdict) and <c>scan.deviationPoints</c> for one element's colour map (each point with its signed distance).
/// The project's tolerance (<c>scan.options</c>, <c>scan.setOptions</c>, one undo step; 2 cm by default, the user's answer)
/// decides the verdict: <c>ok</c> when the 95th percentile is within it, else <c>check</c>. Everything is derived on every ask;
/// the points never enter the model.
/// </summary>
public sealed class ScanModule : ILapinModule
{
    public string Id => "scan";
    public string Name => "Scan to BIM";

    /// <summary>The search radius round an element when the call does not say (m), and the largest one taken.</summary>
    public const double DefaultRadius = 0.10, MaxRadius = 0.5;
    /// <summary>The elements one <c>scan.deviation</c> measures at most.</summary>
    public const int MaxElements = 500;
    /// <summary>The points <c>scan.deviationPoints</c> sends when the call does not say, and the most it sends.</summary>
    public const int DefaultMaxPoints = 200_000, MaxPoints = 2_000_000;

    public void Register(IModuleRegistry r)
    {
        r.Query("options", (q, _) => ScanSettings.ToJson(q.Model));
        // {tolerance: m (0.001–0.5)}. One undo step.
        r.Command("setOptions", "Scan tolerance", (ctx, a) => { ScanSettings.Write(ctx, a); return ScanSettings.ToJson(ctx.Model); });
        // {ids: [element ids], links?: [point cloud link ids] (default: every cloud shown), radius?: m (default 0.10, at most 0.5)}.
        r.Query("deviation", (q, a) => Deviation(q, a));
        // {id, links?, radius?, max?: points sent (default 200 000)}.
        r.Query("deviationPoints", (q, a) => DeviationPoints(q, a));
    }

    static double RadiusOf(JsonObject a, double tolerance)
    {
        var r = Json.Number(a["radius"]) ?? DefaultRadius;
        if (!(r >= 0.001 && r <= MaxRadius)) throw new CommandException($"The search radius is between 0.001 and {MaxRadius} m.");
        // Never smaller than the tolerance: a point within it always counts.
        return Math.Max(r, tolerance);
    }

    /// <summary>The links measured against: those named (each a point cloud), else every cloud shown.</summary>
    static List<Entity> LinksOf(IQueryContext q, JsonObject a)
    {
        if (a["links"] is JsonArray named)
            return named.Select(x => (string?)x).OfType<string>().Distinct().Select(id =>
            {
                var link = Links.Require(q.Model, id);
                return PointCloudLinks.Is(link) ? link : throw new CommandException($"{link.Name} is not a point cloud.");
            }).ToList();
        return PointCloudLinks.All(q.Model).Where(Links.Visible).ToList();
    }

    sealed record Measured(ScanSurface? Surface, ScanClouds.Gathered? Cloud, float[] Signed, int[] Index, List<string> Notes);

    /// <summary>An element's surface and the scan's points within the radius of it, with their signed distances.</summary>
    static Measured MeasureOne(IQueryContext q, string id, List<Entity> links, double radius)
    {
        var notes = new List<string>();
        if (q.Model.Get(id) == null) { notes.Add("Not in the model."); return new(null, null, [], [], notes); }
        ElementGeometry? g;
        try { g = q.Geometry(id); }
        catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { g = null; }
        var surface = ScanSurface.Of(g, radius);
        if (surface == null) { notes.Add("The element has no body to measure."); return new(null, null, [], [], notes); }
        if (links.Count == 0)
        {
            notes.Add(PointCloudLinks.All(q.Model).Any() ? "No point cloud is shown: show one, or name it." : "No point cloud is linked.");
            return new(surface, null, [], [], notes);
        }
        var grow = new Vec3(radius, radius, radius);
        var cloud = ScanClouds.Gather(q, links, surface.Origin, surface.Origin + surface.Min - grow, surface.Origin + surface.Max + grow);
        notes.AddRange(cloud.Notes);
        var (signed, index) = ScanDeviation.Distances(surface, cloud.Xyz, cloud.Count, radius);
        if (signed.Length == 0 && cloud.Links.Count > 0) notes.Add($"No scanned point lies within {radius:0.###} m of the element.");
        return new(surface, cloud, signed, index, notes);
    }

    static JsonNode R(double v, int digits = 4) => Math.Round(v, digits);

    static JsonObject Deviation(IQueryContext q, JsonObject a)
    {
        var ids = (a["ids"] as JsonArray ?? (a["id"] is JsonValue ? new JsonArray(a["id"]!.DeepClone()) : throw new CommandException("Which elements (ids)?")))
            .Select(x => (string?)x).OfType<string>().Distinct().ToList();
        if (ids.Count > MaxElements) throw new CommandException($"{ids.Count} elements asked: scan.deviation measures at most {MaxElements} a call; ask in parts.");
        var tolerance = ScanSettings.Tolerance(q.Model);
        var radius = RadiusOf(a, tolerance);
        var links = LinksOf(q, a);
        var clock = Stopwatch.StartNew();
        var elements = new JsonArray();
        var used = new HashSet<string>();
        foreach (var id in ids)
        {
            var m = MeasureOne(q, id, links, radius);
            if (m.Cloud != null) foreach (var l in m.Cloud.Links) used.Add(l);
            var o = new JsonObject { ["id"] = id, ["name"] = q.Model.Get(id)?.Name };
            if (m.Surface == null)
            {
                o["points"] = 0; o["verdict"] = "none";
            }
            else
            {
                var s = ScanDeviation.Measure(m.Surface, m.Cloud?.Xyz ?? [], m.Signed, m.Index, tolerance);
                o["points"] = s.Points;
                o["mean"] = R(s.Mean); o["median"] = R(s.Median); o["p95"] = R(s.P95); o["max"] = R(s.Max);
                o["within"] = R(s.Within); o["coverage"] = R(s.Coverage); o["area"] = R(s.Area, 3);
                o["verdict"] = s.Points == 0 ? "none" : s.P95 <= tolerance ? "ok" : "check";
            }
            o["notes"] = new JsonArray(m.Notes.Select(x => (JsonNode)x).ToArray());
            elements.Add((JsonNode)o);
        }
        return new JsonObject
        {
            ["tolerance"] = tolerance, ["radius"] = radius,
            ["links"] = new JsonArray(used.Select(x => (JsonNode)x).ToArray()),
            ["elements"] = elements,
            ["seconds"] = Math.Round(clock.Elapsed.TotalSeconds, 3),
        };
    }

    static JsonObject DeviationPoints(IQueryContext q, JsonObject a)
    {
        var id = (string?)a["id"] ?? throw new CommandException("Which element (id)?");
        var tolerance = ScanSettings.Tolerance(q.Model);
        var radius = RadiusOf(a, tolerance);
        var max = (int)Math.Round(Json.Number(a["max"]) ?? DefaultMaxPoints);
        if (max < 1 || max > MaxPoints) throw new CommandException($"max is between 1 and {MaxPoints:N0} points.");
        var m = MeasureOne(q, id, LinksOf(q, a), radius);
        var total = m.Signed.Length;
        var step = total > max ? (int)Math.Ceiling((double)total / max) : 1;
        var n = (total + step - 1) / step;
        var pos = new float[3 * n];
        var dist = new float[n];
        double lo = 0, hi = 0;
        var xyz = m.Cloud?.Xyz ?? [];
        for (var k = 0; k < n; k++)
        {
            var i = k * step;
            var p = m.Index[i];
            pos[3 * k] = xyz[3 * p]; pos[3 * k + 1] = xyz[3 * p + 1]; pos[3 * k + 2] = xyz[3 * p + 2];
            dist[k] = m.Signed[i];
            lo = Math.Min(lo, dist[k]); hi = Math.Max(hi, dist[k]);
        }
        var notes = m.Notes;
        if (step > 1) notes.Add($"{total:N0} points lie within the radius: one in {step} is sent.");
        var origin = m.Surface?.Origin ?? new Vec3(0, 0, 0);
        return new JsonObject
        {
            ["id"] = id, ["tolerance"] = tolerance, ["radius"] = radius,
            ["origin"] = new JsonArray(R(origin.X, 6), R(origin.Y, 6), R(origin.Z, 6)),
            ["count"] = n, ["total"] = total,
            ["positions"] = Convert.ToBase64String(MemoryMarshal.AsBytes(pos.AsSpan())),
            ["distances"] = Convert.ToBase64String(MemoryMarshal.AsBytes(dist.AsSpan())),
            ["min"] = R(lo), ["max"] = R(hi),
            ["notes"] = new JsonArray(notes.Select(x => (JsonNode)x).ToArray()),
        };
    }
}

/// <summary>The project's Scan to BIM options, on the project as <c>scanSettings</c>: the deviation tolerance (m).</summary>
public static class ScanSettings
{
    public const string Key = "scanSettings";
    /// <summary>The tolerance when the project does not say (m): 2 cm, the user's answer of 08.12.2026.</summary>
    public const double DefaultTolerance = 0.02, MinTolerance = 0.001, MaxTolerance = 0.5;

    public static double Tolerance(IModelView m) =>
        Json.Number(Spatial.Project(m)?.Attrs[Key]?["tolerance"]) is { } t && t >= MinTolerance && t <= MaxTolerance ? t : DefaultTolerance;

    public static JsonObject ToJson(IModelView m) => new()
    {
        ["tolerance"] = Tolerance(m), ["defaultTolerance"] = DefaultTolerance, ["minTolerance"] = MinTolerance, ["maxTolerance"] = MaxTolerance,
        ["defaultRadius"] = ScanModule.DefaultRadius, ["maxRadius"] = ScanModule.MaxRadius,
    };

    public static void Write(ICommandContext ctx, JsonObject a)
    {
        var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var settings = (project.Attrs[Key] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
        if (a.ContainsKey("tolerance"))
        {
            if (a["tolerance"] is null) settings.Remove("tolerance");
            else
            {
                var t = Json.Number(a["tolerance"]);
                if (t is not { } v || !(v >= MinTolerance && v <= MaxTolerance)) throw new CommandException($"The tolerance is between {MinTolerance} and {MaxTolerance} m.");
                settings["tolerance"] = Math.Round(v, 6);
            }
        }
        var attrs = project.CloneAttrs();
        if (settings.Count == 0) attrs.Remove(Key); else attrs[Key] = settings;
        ctx.Replace(project.With(attrs: attrs));
    }
}
