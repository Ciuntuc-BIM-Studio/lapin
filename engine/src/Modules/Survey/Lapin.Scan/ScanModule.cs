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
/// the faces a scanner can reach, those another element touches left out, overall and per main face; a verdict) and <c>scan.deviationPoints</c> for one element's colour map (each point with its signed distance).
/// The project's tolerance (<c>scan.options</c>, <c>scan.setOptions</c>, one undo step; 2 cm by default, the user's answer)
/// decides the verdict: <c>ok</c> when the 95th percentile is within it, else <c>check</c>. Everything is derived on every ask;
/// the points never enter the model.
/// </summary>
public sealed partial class ScanModule : ILapinModule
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
        // catalogue returns: {tolerance, defaultTolerance, minTolerance, maxTolerance, defaultRadius, maxRadius}, all in metres: the project's tolerance a scanned element is judged by.
        // {tolerance: m (0.001–0.5)}. One undo step.
        r.Command("setOptions", "Scan tolerance", (ctx, a) => { ScanSettings.Write(ctx, a); return ScanSettings.ToJson(ctx.Model); });
        // catalogue tolerance: the project's scan tolerance in metres (0.001–0.5; default 0.02).
        // catalogue returns: the options as scan.options gives them.
        // {ids: [element ids], links?: [point cloud link ids] (default: every cloud shown), radius?: m (default 0.10, at most 0.5)}.
        r.Query("deviation", (q, a) => Deviation(q, a));
        // {id, links?, radius?, max?: points sent (default 200 000)}.
        r.Query("deviationPoints", (q, a) => DeviationPoints(q, a));
        RegisterDetection(r);
        RegisterVision(r);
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
        // What lies on another surface near it (a floor along a wall's foot, a crossing wall) is not the element's.
        (signed, index, var other) = ScanDeviation.OwnSurfaces(surface, cloud.Xyz, signed, index);
        if (other > 0) notes.Add($"{other:N0} points on other surfaces near it (a floor, a ceiling, a crossing wall) left out.");
        return new(surface, cloud, signed, index, notes);
    }

    static JsonNode R(double v, int digits = 4) => Math.Round(v, digits);

    /// <summary>What never hides a face: spaces, voids, annotations, grids, the spatial structure, entourage.</summary>
    static readonly HashSet<string> NotPhysical = [IfcClass.Space, IfcClass.OpeningElement, IfcClass.Annotation, "IfcGrid", "IfcVirtualElement", IfcClass.BuildingStorey, IfcClass.Site, IfcClass.Building, IfcClass.Project, "LapinEntourage"];

    /// <summary>
    /// The elements round those measured, for telling which of their faces another element hides (decision 1695): every
    /// physical element of the model (as clash detection takes them), its box found once a call from its geometry and its
    /// triangles made only when it is near one measured.
    /// </summary>
    sealed class Round(IQueryContext q)
    {
        sealed record Item(string Id, Vec3 Min, Vec3 Max, ElementGeometry Geometry);
        List<Item>? _items;
        readonly Dictionary<string, List<List<(Vec3 A, Vec3 B, Vec3 C)>>> _parts = [];

        static bool IsElement(IQueryContext q, Entity e)
        {
            if (NotPhysical.Contains(e.Class) || !Superseded.Counts(q.Model, e)) return false;
            var kind = q.Describe(e.Class)?.Kind;
            if (kind != null) return kind == "element";
            return e.Class.StartsWith("Ifc", StringComparison.Ordinal) && !e.Class.EndsWith("Type", StringComparison.Ordinal) && (Spatial.StoreyOf(q.Model, e.Id) != null || e.Attrs[Links.Key] != null);
        }

        /// <summary>Every physical element with a body and its box (its solids' bounds, its meshes' points): nothing tessellated yet.</summary>
        List<Item> Items()
        {
            if (_items != null) return _items;
            _items = [];
            foreach (var e in q.Model.Entities)
            {
                if (!IsElement(q, e)) continue;
                ElementGeometry? g;
                try { g = q.Geometry(e.Id); }
                catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { continue; }
                if (g == null) continue;
                Vec3 min = new(double.MaxValue, double.MaxValue, double.MaxValue), max = -min;
                foreach (var p in g.Parts)
                {
                    if (p.Mesh is { } m)
                        for (var i = 0; i + 2 < m.Xyz.Length; i += 3) { var v = new Vec3(m.Xyz[i], m.Xyz[i + 1], m.Xyz[i + 2]); min = Collisions.Min(min, v); max = Collisions.Max(max, v); }
                    else if (p.Solid.Faces.Length > 0 && Measure.Bounds(p.Solid) is { } box) { min = Collisions.Min(min, box.Min); max = Collisions.Max(max, box.Max); }
                }
                if (min.X <= max.X) _items.Add(new Item(e.Id, min, max, g));
            }
            return _items;
        }

        /// <summary>The bodies of the elements touching <paramref name="s"/>'s box (grown a little), itself and its aggregate's parts or whole left out.</summary>
        public List<ScanFaces.Body> Near(string id, ScanSurface s)
        {
            var g = 2 * ScanFaces.Contact;
            Vec3 lo = s.Origin + s.Min - new Vec3(g, g, g), hi = s.Origin + s.Max + new Vec3(g, g, g);
            var kin = new HashSet<string> { id };
            foreach (var r in q.Model.RelationsOf(id, IfcClass.RelAggregates)) { kin.Add(r.Relating); foreach (var x in r.Related) kin.Add(x); }
            var o = new List<ScanFaces.Body>();
            foreach (var it in Items())
            {
                if (kin.Contains(it.Id)) continue;
                if (it.Max.X < lo.X || it.Max.Y < lo.Y || it.Max.Z < lo.Z || it.Min.X > hi.X || it.Min.Y > hi.Y || it.Min.Z > hi.Z) continue;
                if (!_parts.TryGetValue(it.Id, out var parts)) _parts[it.Id] = parts = ScanSurface.PartsOf(it.Geometry);
                if (ScanFaces.Body.Of(parts, s.Origin) is { } b) o.Add(b);
            }
            return o;
        }
    }

    /// <summary>The element's faces (a wall's by its axis and layers, any other's by the model's axes) and what hides them.</summary>
    static ScanFaces FacesOf(IQueryContext q, string id, ScanSurface s, Round round)
    {
        var others = round.Near(id, s);
        var e = q.Model.Get(id);
        if (e != null && e.Class is IfcClass.Wall or "IfcWallStandardCase" && e.Attrs["start"] != null && e.Attrs["end"] != null)
        {
            // The exterior: the first layer's side (the right of the axis, unless the wall is flipped), as a wall's reference line takes it.
            var bands = LayerSets.BandsOf(q.Model, id);
            var exteriorRight = bands is not { Count: > 0 } || bands[0].From <= bands[^1].From;
            try { return ScanFaces.ForWall(s, PathCurve.Of(e), exteriorRight, others); }
            catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { }
        }
        return ScanFaces.ByAxes(s, others);
    }

    static readonly (string, string)[] Opposite = [("exterior", "interior"), ("+x", "-x"), ("+y", "-y")];

    /// <summary>The notes the faces call for: none reachable, or a wall (or a side) scanned from one side only.</summary>
    static IEnumerable<string> FaceNotes(ScanDeviation.Stats s)
    {
        if (s.Faces.Count > 0 && s.ScannableArea < 1e-6) { yield return "Every face of the element touches another element: none can be scanned."; yield break; }
        if (s.Points == 0) yield break;
        foreach (var (a, b) in Opposite)
        {
            var fa = s.Faces.FirstOrDefault(f => f.Name == a);
            var fb = s.Faces.FirstOrDefault(f => f.Name == b);
            if (fa == null || fb == null || fa.Hidden || fb.Hidden) continue;
            // Each a main face: a tenth of what can be scanned at least.
            if (fa.Area - fa.HiddenArea < 0.1 * s.ScannableArea || fb.Area - fb.HiddenArea < 0.1 * s.ScannableArea) continue;
            var (hi, lo) = fa.Coverage >= fb.Coverage ? (fa, fb) : (fb, fa);
            if (hi.Coverage >= 0.6 && lo.Coverage <= 0.1)
                yield return $"Scanned from one side only: the {hi.Name} face is {hi.Coverage * 100:0} % covered, the {lo.Name} face {lo.Coverage * 100:0} %.";
        }
    }

    static JsonObject Deviation(IQueryContext q, JsonObject a)
    {
        // catalogue ids: the elements to measure (at most 500 a call); id: one element.
        // catalogue links: the point cloud links measured against (default: every cloud shown).
        // catalogue radius: the search radius round each element in metres (default 0.10, at most 0.5, never under the tolerance).
        // catalogue returns: {tolerance, radius, links, seconds, elements: [{id, name, points, mean, median, p95, max (m), within, coverage (0–1),
        // catalogue returns: area (m²), faces: [{name, area, coverage, hidden}], verdict ("ok": p95 within the tolerance, "check", "none": no points), notes}]}.
        var ids = (a["ids"] as JsonArray ?? (a["id"] is JsonValue ? new JsonArray(a["id"]!.DeepClone()) : throw new CommandException("Which elements (ids)?")))
            .Select(x => (string?)x).OfType<string>().Distinct().ToList();
        if (ids.Count > MaxElements) throw new CommandException($"{ids.Count} elements asked: scan.deviation measures at most {MaxElements} a call; ask in parts.");
        var tolerance = ScanSettings.Tolerance(q.Model);
        var radius = RadiusOf(a, tolerance);
        var links = LinksOf(q, a);
        var clock = Stopwatch.StartNew();
        var used = new HashSet<string>();
        var elements = MeasureAll(q, ids, links, radius, tolerance, used);
        return new JsonObject
        {
            ["tolerance"] = tolerance, ["radius"] = radius,
            ["links"] = new JsonArray(used.Select(x => (JsonNode)x).ToArray()),
            ["elements"] = elements,
            ["seconds"] = Math.Round(clock.Elapsed.TotalSeconds, 3),
        };
    }

    /// <summary>Each element's deviation from <paramref name="links"/>' points, as <c>scan.deviation</c> gives it; the links read added to <paramref name="used"/>.</summary>
    static JsonArray MeasureAll(IQueryContext q, IReadOnlyList<string> ids, List<Entity> links, double radius, double tolerance, HashSet<string> used)
    {
        var round = new Round(q);
        var elements = new JsonArray();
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
                var s = ScanDeviation.Measure(m.Surface, m.Cloud?.Xyz ?? [], m.Signed, m.Index, tolerance, FacesOf(q, id, m.Surface, round));
                o["points"] = s.Points;
                o["mean"] = R(s.Mean); o["median"] = R(s.Median); o["p95"] = R(s.P95); o["max"] = R(s.Max);
                o["within"] = R(s.Within); o["coverage"] = R(s.Coverage); o["area"] = R(s.Area, 3); o["scannableArea"] = R(s.ScannableArea, 3);
                o["faces"] = new JsonArray(s.Faces.Select(f => (JsonNode)new JsonObject
                {
                    ["name"] = f.Name, ["area"] = R(f.Area, 3), ["hiddenArea"] = R(f.HiddenArea, 3), ["coverage"] = R(f.Coverage), ["hidden"] = f.Hidden,
                }).ToArray());
                o["verdict"] = s.Points == 0 ? "none" : s.P95 <= tolerance ? "ok" : "check";
                m.Notes.AddRange(FaceNotes(s));
            }
            o["notes"] = new JsonArray(m.Notes.Select(x => (JsonNode)x).ToArray());
            elements.Add((JsonNode)o);
        }
        return elements;
    }

    static JsonObject DeviationPoints(IQueryContext q, JsonObject a)
    {
        // catalogue max: the most points sent (default 200 000, at most 2 000 000), thinned evenly.
        // catalogue returns: {id, tolerance, radius, origin, count, total, positions, distances (base64 float32, relative to origin; signed: outside +), min, max, notes}.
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
