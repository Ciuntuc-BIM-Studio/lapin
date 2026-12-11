using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// What a plan's drafted linework becomes on the site (Convert to…, audit S12): a terrain of contours or surveyed lines (one
/// terrain of all the shapes chosen, at the heights a DXF brought or at the height given); a platform levelled into the terrain
/// on each closed outline; a road, a path or a terrain's breakline along lines meeting end to end, as Road from linework and
/// Breakline from linework made them (<see cref="LineworkElements"/>, whose chain a shape's group is). One undo step for all.
/// </summary>
public static class LineworkConverters
{
    static readonly string[] Plan = ["plan"];

    /// <summary>The heights of a shape's points: its own (a DXF's), else the height given for shapes without; null when it has neither.</summary>
    public static List<double>? Heights(LineworkShape s, double? given)
    {
        if (s.Heights is { } hs && hs.Count == s.Points.Count && hs.Any(double.IsFinite))
            return [.. hs.Select(h => double.IsFinite(h) ? h : given ?? hs.First(double.IsFinite))];
        return given is { } g ? [.. s.Points.Select(_ => g)] : null;
    }

    /// <summary>
    /// One terrain of the shapes chosen. Their heights (GitHub #208, flat contours): <c>own</c>, those a DXF brought, else the
    /// height given; <c>line</c>, along a straight line chosen with them that crosses them (the first it crosses at Start, each
    /// next an Interval further: <see cref="FlatContours.AlongLine"/>); <c>layer</c>, the number in each one's layer name.
    /// <c>boundary</c> <c>largest</c>: the largest closed shape chosen is the terrain's boundary, not a contour; <c>simplify</c>
    /// thins each contour within a tolerance. Heights along a line or by layer make the contours the terrain's breaklines
    /// (<c>civil.terrainFromContours</c>), and the same contours converted again rebuild that terrain, its id kept.
    /// </summary>
    public static readonly LineworkConverter Terrain = new("terrain", "Terrain", "civil", "any", Plan,
        [
            new("heights", "Heights", "choice", "own", ["own", "line", "layer"],
                ChoiceLabels: ["Their own (or the height below)", "Along a line drawn across them", "From the number in each layer's name"]),
            new("elevation", "Height of shapes that bring none", "length"),
            new("start", "Start: the first contour the line crosses", "length"),
            new("interval", "Interval to each next contour (negative: falling)", "length"),
            new("boundary", "Boundary", "choice", "hull", ["hull", "largest"], ChoiceLabels: ["Around all the contours", "The largest closed shape chosen"]),
            new("simplify", "Simplify contours within (empty: as drawn)", "length"),
        ],
        (q, view, s, o) =>
        {
            LineworkConversion.PlanStorey(q.Model, view);
            switch (HeightsMode(o))
            {
                case "line": break;
                case "layer":
                    // The boundary and the line have no elevation of their own: checked with the others, in Together.
                    if (FlatContours.LayerElevation(s.Layer) == null && !(s.Closed && (string?)o["boundary"] == "largest"))
                        throw new CommandException($"Its layer's name ({s.Layer ?? "0"}) has no number to read its elevation from.");
                    break;
                default:
                    if (Heights(s, LineworkConversion.Num(o, "elevation")) == null && !(s.Closed && (string?)o["boundary"] == "largest"))
                        throw new CommandException("It has no heights: a DXF's contours bring theirs; give a height for those drawn without, or take the heights along a line drawn across them.");
                    break;
            }
            return [];
        }, "One terrain through the points of every shape chosen (contours, surveyed lines), at their heights.")
    {
        Together = (q, view, shapes, o) =>
        {
            var storey = LineworkConversion.PlanStorey(q.Model, view);
            var mode = HeightsMode(o);
            var tolerance = LineworkConversion.Num(o, "simplify") ?? 0;
            var rest = shapes.ToList();
            // The boundary: the largest closed shape chosen, asked for.
            LineworkShape? boundary = null;
            if ((string?)o["boundary"] == "largest")
            {
                boundary = rest.Where(s => s.Closed && s.Points.Count >= 3).MaxBy(s => Math.Abs(Area(s.Points)))
                    ?? throw new CommandException("No closed shape among those chosen to be the boundary: draw it, or take the boundary around all the contours.");
                rest.Remove(boundary);
            }
            if (mode == "own")
            {
                var given = LineworkConversion.Num(o, "elevation");
                var pts = new List<Vec3>();
                var without = rest.Where(s => Heights(s, given) == null).ToList();
                rest = [.. rest.Except(without)];
                foreach (var s in rest)
                {
                    var hs = Heights(s, given)!;
                    var kept = Thinned(s, tolerance, out var index);
                    pts.AddRange(kept.Select((p, i) => new Vec3(p.X, p.Y, hs[index[i]])));
                }
                // Points met twice (contours touching, a closed shape's ends) once.
                var seen = new HashSet<(long, long)>();
                pts = [.. pts.Where(p => seen.Add(((long)Math.Round(p.X * 1000), (long)Math.Round(p.Y * 1000))))];
                if (pts.Count < 3 || !Tin.Spans(pts)) throw new CommandException("A terrain needs three points at least that are not in a line.");
                var args = new JsonObject
                {
                    ["storeyId"] = storey.Id,
                    ["points"] = new JsonArray([.. pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 9), Math.Round(p.Y, 9), Math.Round(p.Z, 9)))]),
                };
                Bound(args, boundary);
                var ids = rest.Select(s => s.Id).ToList();
                if (boundary != null) ids.Add(boundary.Id);
                List<LineworkGroup> own = [new(ids, [new("civil.addTerrain", args, $"A terrain of {pts.Count} points from {rest.Count} shapes")])];
                if (without.Count > 0) own.Add(new([.. without.Select(s => s.Id)], []) { Why = "It has no heights: give a height for the shapes drawn without, or take the heights along a line drawn across them." });
                return own;
            }
            // Flat contours: an elevation for each, from a line across them or from its layer's name.
            LineworkShape? across = null;
            double?[] z;
            if (mode == "line")
            {
                across = Across(rest) ?? throw new CommandException("Draw a straight line across the contours, from the first one on, and choose it with them: the first contour it crosses is at Start, each next one an Interval further.");
                rest.Remove(across);
                var start = LineworkConversion.Num(o, "start") ?? 0;
                var interval = LineworkConversion.Num(o, "interval") ?? throw new CommandException("Give the interval between the contours (negative when they fall along the line).");
                if (Math.Abs(interval) < 1e-9) throw new CommandException("The interval between the contours cannot be 0.");
                z = FlatContours.AlongLine([.. rest.Select(s => s.Points)], [.. rest.Select(s => s.Closed)], across.Points[0], across.Points[^1], start, interval);
            }
            else z = [.. rest.Select(s => FlatContours.LayerElevation(s.Layer))];
            var contours = new JsonArray();
            var used = new List<string>();
            var missed = new List<string>();
            var count = 0;
            for (var k = 0; k < rest.Count; k++)
            {
                var s = rest[k];
                if (z[k] is not { } h) { missed.Add(s.Id); continue; }
                var kept = Thinned(s, tolerance, out _);
                var line = new JsonArray([.. kept.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 9), Math.Round(p.Y, 9), Math.Round(h, 9)))]);
                if (s.Closed && kept.Count >= 3) line.Add((JsonNode)new JsonArray(Math.Round(kept[0].X, 9), Math.Round(kept[0].Y, 9), Math.Round(h, 9)));
                contours.Add((JsonNode)line);
                used.Add(s.Id);
                count += kept.Count;
            }
            if (used.Count < 2) throw new CommandException(mode == "line"
                ? "The line crosses fewer than two of the contours chosen: draw it across them all."
                : "Fewer than two contours have a number in their layer's name.");
            var made = new JsonObject { ["storeyId"] = storey.Id, ["contours"] = contours, ["from"] = new JsonArray([.. used.Select(id => (JsonNode)id)]) };
            Bound(made, boundary);
            var group = new List<string>(used);
            if (across != null) group.Add(across.Id);
            if (boundary != null) group.Add(boundary.Id);
            var lo = contours.Min(c => Json.Number(c![0]![2])!.Value);
            var hi = contours.Max(c => Json.Number(c![0]![2])!.Value);
            var span = $"{lo.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} to {hi.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
            var groups = new List<LineworkGroup> { new(group, [new("civil.terrainFromContours", made, $"A terrain of {used.Count} contours ({count} points), {span}")]) };
            if (missed.Count > 0) groups.Add(new(missed, []) { Why = mode == "line"
                ? "The line drawn across the contours does not cross this one: its elevation is not known (draw the line across it too)."
                : "Its layer's name has no number to read its elevation from." });
            return groups;
        },
    };

    static string HeightsMode(JsonObject o) => (string?)o["heights"] is "line" or "layer" ? (string)o["heights"]! : "own";

    /// <summary>The line drawn across the contours: a straight line chosen that crosses two of the others at least, the one crossing most (the last drawn of equals).</summary>
    static LineworkShape? Across(IReadOnlyList<LineworkShape> shapes)
    {
        LineworkShape? best = null;
        var most = 1;
        foreach (var l in shapes.Where(s => s.Kind == "line" && s.Points.Count == 2))
        {
            var n = shapes.Count(s => !ReferenceEquals(s, l) && FlatContours.FirstCrossing(s.Points, s.Closed, l.Points[0], l.Points[1]) != null);
            if (n >= most) (best, most) = (l, n);
        }
        return best;
    }

    /// <summary>A shape's points thinned within the tolerance, with the index each kept one had.</summary>
    static List<Vec2> Thinned(LineworkShape s, double tolerance, out List<int> index)
    {
        var kept = FlatContours.Simplify(s.Points, s.Closed, tolerance);
        index = [];
        var j = 0;
        foreach (var p in kept)
        {
            while (j < s.Points.Count && s.Points[j] != p) j++;
            index.Add(Math.Min(j, s.Points.Count - 1));
        }
        return kept;
    }

    /// <summary>The boundary as a terrain command takes it: its corners and its arcs (a circle by its four quarter arcs).</summary>
    static void Bound(JsonObject args, LineworkShape? boundary)
    {
        if (boundary == null) return;
        if (boundary.Kind == "ellipse") throw new CommandException("A terrain's boundary has straight edges or arcs: draw the ellipse as a polyline or with arcs.");
        var (corners, rises) = boundary.Outline();
        args["boundary"] = LineworkConversion.Points(corners);
        if (rises != null && rises.Any(r => Math.Abs(r) > 1e-9)) args["arcs"] = new JsonArray([.. rises.Select(r => (JsonNode)Math.Round(r, 9))]);
    }

    static double Area(IReadOnlyList<Vec2> p)
    {
        var a = 0.0;
        for (var i = 0; i < p.Count; i++) a += Vec2.Cross(p[i], p[(i + 1) % p.Count]);
        return a / 2;
    }

    public static readonly LineworkConverter Platforms = new("platform", "Platform", "civil", "closed", Plan,
        [new("elevation", "Elevation (empty: the ground's at its middle)", "length")],
        (q, view, s, o) =>
        {
            LineworkConversion.PlanStorey(q.Model, view);
            LineworkConversion.Straight(s, "A platform's outline");
            var mid = s.Middle;
            var terrain = q.Model.OfClass(IfcClass.GeographicElement).FirstOrDefault(t => t.PredefinedType == Terrains.Predefined && Terrains.Of(t).ElevationAt(mid.X, mid.Y) != null)
                ?? q.Model.OfClass(IfcClass.GeographicElement).FirstOrDefault(t => t.PredefinedType == Terrains.Predefined)
                ?? throw new CommandException("No terrain: a platform is levelled into one, so make the terrain first.");
            var args = new JsonObject { ["terrainId"] = terrain.Id, ["points"] = LineworkConversion.Points(s.Points) };
            if (LineworkConversion.Num(o, "elevation") is { } z) args["elevation"] = z;
            return [new("civil.addPlatform", args, $"A platform of {s.Points.Count} corners in {terrain.Name}")];
        }, "A platform levelled into the terrain on each closed outline.");

    /// <summary>
    /// The property's boundary (audit S12): a closed outline made the parcel of the terrain under it (the one whose ground holds
    /// its first corner, else the project's first), replacing the parcel it had; its edges straight or arcs (decision 623), a
    /// circle round by its four quarter arcs.
    /// </summary>
    public static readonly LineworkConverter Parcel = new("parcel", "Parcel", "civil", "closed", Plan, [],
        (q, view, s, _) =>
        {
            LineworkConversion.PlanStorey(q.Model, view);
            if (s.Kind == "ellipse") throw new CommandException("A parcel's edges are straight or arcs: the ellipse is not converted (draw it as a polyline or with arcs).");
            var terrains = q.Model.OfClass(IfcClass.GeographicElement).Where(t => t.PredefinedType == Terrains.Predefined).ToList();
            var (corners, rises) = s.Outline();
            var terrain = terrains.FirstOrDefault(t => Terrains.Of(t).ElevationAt(corners[0].X, corners[0].Y) != null) ?? terrains.FirstOrDefault()
                ?? throw new CommandException("No terrain: a parcel is the boundary of one, so make the terrain first.");
            var args = new JsonObject { ["terrainId"] = terrain.Id, ["points"] = LineworkConversion.Points(corners) };
            // Straight edges given as such: setParcel keeps the arcs a parcel of as many corners had.
            args["arcs"] = new JsonArray([.. (rises ?? new double[corners.Count]).Select(r => (JsonNode)Math.Round(r, 9))]);
            var replaces = terrain.Attrs["parcel"] is JsonArray { Count: > 0 } ? ", in place of its parcel" : "";
            return [new("civil.setParcel", args, $"The parcel of {terrain.Name}, {corners.Count} corners{replaces}")];
        }, "The parcel (the property's boundary) of the terrain under each closed outline, its arcs kept.");

    /// <summary>
    /// A terrain inside a closed outline (T1, docs/plan-site-grading.md): its corners, straight or arcs (a circle by its four quarter
    /// arcs), each vertex a point of the terrain with a grip; at the heights the shape brought (a DXF's), else at the height given,
    /// else on the ground under it (±0.00 where there is none).
    /// </summary>
    public static readonly LineworkConverter TerrainOnOutline = new("terrainOutline", "Terrain inside", "civil", "closed", Plan,
        [new("elevation", "Height (empty: the ground under it)", "length")],
        (q, view, s, o) =>
        {
            var storey = LineworkConversion.PlanStorey(q.Model, view);
            if (s.Kind == "ellipse") throw new CommandException("A terrain's outline has straight edges or arcs: the ellipse is not converted (draw it as a polyline or with arcs).");
            var (corners, rises) = s.Outline();
            var given = LineworkConversion.Num(o, "elevation");
            var own = s.Kind != "circle" && s.Heights is { } hs && hs.Count == s.Points.Count && hs.All(double.IsFinite) ? hs : null;
            var args = new JsonObject
            {
                ["storeyId"] = storey.Id,
                ["points"] = new JsonArray([.. corners.Select((c, i) => (JsonNode)(own != null
                    ? new JsonArray(Math.Round(c.X, 9), Math.Round(c.Y, 9), Math.Round(own[i], 9))
                    : new JsonArray(Math.Round(c.X, 9), Math.Round(c.Y, 9))))]),
                ["arcs"] = new JsonArray([.. (rises ?? new double[corners.Count]).Select(r => (JsonNode)Math.Round(r, 9))]),
            };
            if (given is { } z) args["elevation"] = z; else args["ground"] = true;
            return [new("civil.addTerrainOnOutline", args, $"A terrain inside {corners.Count} corners")];
        }, "A terrain inside each closed outline, every vertex of it a point with a grip.");

    /// <summary>
    /// The converter of what civil's linework becomes as <paramref name="kind"/> (road, path, breakline; a module's own, a track,
    /// through <see cref="LineworkElements.Makers"/>): the shapes chosen grouped by the chain each belongs to (lines and open
    /// polylines on its view and layer meeting end to end), one civil.fromLinework for each chain. A hook for premium modules too.
    /// </summary>
    public static LineworkConverter Along(string kind, string label, string description) => new(kind == "path" ? "civilPath" : kind, label, "civil", "open", Plan, [],
        (q, view, s, _) =>
        {
            LineworkConversion.PlanStorey(q.Model, view);
            if (q.Model.Get(s.Id) is not { } e || LineworkElements.Points(e) == null) throw new CommandException($"{label} follows lines and open polylines.");
            if (kind == "breakline" && !q.Model.OfClass(IfcClass.GeographicElement).Any(t => t.PredefinedType == Terrains.Predefined))
                throw new CommandException("No terrain: a breakline is the terrain's, so make the terrain first.");
            return [];
        }, description)
    {
        Together = (q, view, shapes, _) =>
        {
            var storey = LineworkConversion.PlanStorey(q.Model, view);
            var groups = new List<LineworkGroup>();
            var done = new HashSet<string>();
            foreach (var s in shapes)
            {
                if (done.Contains(s.Id)) continue;
                var e = q.Model.Get(s.Id)!;
                var (viewId, layer) = (e.Str("viewId"), e.Str("layer"));
                var pieces = q.Model.OfClass(IfcClass.Annotation).Where(x => x.Str("viewId") == viewId && x.Str("layer") == layer)
                    .Select(x => (E: x, Pts: LineworkElements.Points(x))).Where(x => x.Pts != null).Select(x => (x.E, Pts: x.Pts!)).ToList();
                var at = pieces.FindIndex(p => p.E.Id == s.Id);
                var chain = LineworkElements.Chains([.. pieces.Select(p => (IReadOnlyList<Vec3>)p.Pts)], 1e-3).First(c => c.Members.Contains(at));
                var members = chain.Members.Select(i => pieces[i].E.Id).ToHashSet();
                var ids = shapes.Where(x => members.Contains(x.Id)).Select(x => x.Id).ToList();
                foreach (var id in ids) done.Add(id);
                var args = new JsonObject { ["id"] = s.Id, ["as"] = kind, ["storeyId"] = storey.Id };
                groups.Add(new(ids, [new("civil.fromLinework", args, $"{label} along {chain.Members.Count} line{(chain.Members.Count == 1 ? "" : "s")} joined end to end")]));
            }
            return groups;
        },
    };

    public static readonly LineworkConverter Roads = Along("road", "Road", "A road (two lanes, kerbs and sidewalks) along lines meeting end to end; their heights give its profile.");
    public static readonly LineworkConverter Paths = Along("path", "Path", "A path along lines meeting end to end.");
    public static readonly LineworkConverter Breaklines = Along("breakline", "Breakline", "A breakline of the terrain along lines meeting end to end, at their heights (the ground's where they have none).");

    /// <summary>
    /// Contours from drawn lines (GitHub #82, decision 1342): each line, polyline, arc or circle chosen a contour of the terrain
    /// under it (a feature line at one elevation, T2: the ground passes through it exactly), at the elevation given, else at the
    /// one height a DXF's contour brought; a line whose heights vary (a DXF's 3D polyline) a feature line through them.
    /// </summary>
    public static readonly LineworkConverter Contours = new("contour", "Contour", "civil", "any", Plan,
        [new("elevation", "Elevation (empty: the heights it brought)", "length")],
        (q, view, s, o) =>
        {
            LineworkConversion.PlanStorey(q.Model, view);
            if (s.Kind == "ellipse") throw new CommandException("A contour's edges are straight or arcs: the ellipse is not converted (draw it as a polyline or with arcs).");
            var given = LineworkConversion.Num(o, "elevation");
            var hs = Heights(s, given) ?? throw new CommandException("It has no height: give the contour's elevation (a DXF's contours bring theirs).");
            var terrain = s.Points.Select(p => Terrains.Under(q.Model, p)).FirstOrDefault(t => t != null)
                ?? throw new CommandException("No terrain under it: a contour is the terrain's, so make the terrain first.");
            var args = new JsonObject { ["terrainId"] = terrain.Id };
            string what;
            if (given != null || hs.Max() - hs.Min() <= 1e-3)
            {
                var z = given ?? hs.Average();
                var (corners, rises) = s.Closed ? s.Outline() : (s.Points, null);
                args["points"] = LineworkConversion.Points(corners);
                args["elevation"] = Math.Round(z, 9);
                if (rises != null && rises.Any(r => Math.Abs(r) > 1e-9)) args["arcs"] = new JsonArray([.. rises.Select(r => (JsonNode)Math.Round(r, 9))]);
                what = $"A contour at {z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
            }
            else
            {
                args["points"] = new JsonArray([.. s.Points.Select((p, i) => (JsonNode)new JsonArray(Math.Round(p.X, 9), Math.Round(p.Y, 9), Math.Round(hs[i], 9)))]);
                what = $"A feature line through {s.Points.Count} heights";
            }
            if (s.Closed && s.Points.Count >= 3) args["closed"] = true;
            return [new("civil.addFeatureLine", args, $"{what} on {terrain.Name}")];
        }, "A contour of the terrain at its elevation on each line chosen (a line with varying heights a feature line through them): the ground passes through it.");

    public static void Register(IModuleRegistry r)
    {
        foreach (var c in new[] { Terrain, TerrainOnOutline, Platforms, Parcel, Roads, Paths, Breaklines, Contours }) r.Service<LineworkConverter>(c);
        TerrainFromContours.Register(r);
    }
}
