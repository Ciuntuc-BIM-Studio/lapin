using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Scan;

/// <summary>
/// Scan to BIM, stages S1, S2 and S4 (docs/plan-scan-to-bim.md): walls, slabs, doors, windows, bare openings, columns, beams,
/// stairs, ramps, pipes and ducts proposed from a zone of the linked clouds, accepted as native elements. <c>scan.zones</c> says what there is to detect in (the clouds, their crops, the storeys and the points in
/// each); <c>scan.detect</c> runs <see cref="ScanDetect"/> over a zone and returns candidates (measured values, a confidence,
/// their fit to the scan, notes; never points), held for the session only, never in the model; <c>scan.preview</c> gives their
/// geometry for the views to draw; <c>scan.reject</c> drops them; <c>scan.accept</c> makes them IfcWall and IfcSlab through
/// the architecture module's own commands (the project's types and layer sets, Lapin's wall joins) in one undo step, IfcDoor,
/// IfcWindow and bare openings through its door, window and opening commands (the project's nearest type by size, or one made
/// at the size measured), IfcColumn and IfcBeam through the structure module's (the project's nearest type by section, or one
/// made), stairs and ramps through the stair configurator's command, pipes and ducts as runs of a system of the mep module (the
/// system the person names, or one made of the service given; never guessed), and measures each against the scan as
/// <c>scan.deviation</c> does. The module requires only core: each of those modules is reached through the catalogue, and a kind
/// whose module the edition lacks is refused with its name.
/// </summary>
public sealed partial class ScanModule
{
    /// <summary>The most points a detection works on once thinned: past it the zone is thinned further, evenly, and a note says so.</summary>
    public const int MaxDetectPoints = 8_000_000;

    static void RegisterDetection(IModuleRegistry r)
    {
        // {}: the clouds (id, name, state, points, box, crop) and the storeys (id, name, elevation, top, points in their band).
        r.Query("zones", (q, a) => Zones(q));
        // catalogue returns: {links: [{id, name, state, visible, box: [x0, y0, z0, x1, y1, z1], crop?, points?}], storeys: [{id, name, elevation, top, points}], note}: what there is to detect in (a storey's points are estimated).
        // {links?, box? ({min, max} | [x0, y0, z0, x1, y1, z1]), storey?, kinds? (["wall", "slab"] by default; also "door", "window",
        // "opening", "column", "beam", "stair" (stairs and ramps), "ramp", "pipe", "duct"), density? (m, default 0.02), manhattan?}: the candidates found, held for this session. An opening names its wall
        // (a wall candidate, held even when walls were not asked) and the model's wall it lies in (host), when there is one.
        r.Query("detect", (q, a) => Detect(q, a));
        // {candidates: [ids], exteriorThickness?}: their geometry for the views (a wall's axis, thickness, base, height and outline in plan; a slab's outline, top and bottom;
        // an opening's rectangle across its wall in plan, its bottom and height).
        r.Query("preview", (q, a) => Preview(a));
        // {candidates: [ids]}: dropped. The model is not touched.
        r.Query("reject", (q, a) => Reject(a));
        // {candidates: [ids], type? | wallType? | slabType? | doorType? | windowType?, storey?, overrides? ({id: {type?, thickness?, base?,
        // top?, kind? ("door" | "window" | "opening"), width?, height?, sill?, system?}}), exteriorThickness? (m, for the walls seen from one side:
        // asked once a batch), createTypes?, columnType?, beamType?, stairType?, rampType?, system? | pipeSystem? | ductSystem?, service? |
        // pipeService? | ductService?}: one undo step. An opening goes in its wall accepted in the same batch (made first), or
        // already accepted, or the model's wall it lies in; else the batch is refused. Pipes and ducts go in the system named, or a
        // new one of the service given; without either the batch is refused (the service is the person's to say).
        r.Command("accept", "Accept scanned elements", (ctx, a) => Accept(ctx, a));
    }

    // ---- The candidates held for the session ----

    internal sealed class Candidate
    {
        public required string Id { get; init; }
        public required string Kind { get; init; }
        public ScanDetect.Wall? Wall { get; init; }
        public ScanDetect.Slab? Slab { get; init; }
        /// <summary>An opening (door, window, bare), its wall candidate and that wall as measured (project coordinates).</summary>
        public ScanDetect.Opening? Opening { get; init; }
        public string? WallCandidate { get; init; }
        public ScanDetect.Wall? HostWall { get; init; }
        /// <summary>Stage S4: a column, a beam or a duct, a pipe, a stair or a ramp (project coordinates).</summary>
        public ScanDetect.Column? Column { get; init; }
        public ScanDetect.Bar? Bar { get; init; }
        public ScanDetect.Pipe? Pipe { get; init; }
        public ScanDetect.Stair? Stair { get; init; }
        public required JsonObject Json { get; init; }
        public required List<string> Links { get; init; }
        public string? Accepted { get; set; }
    }

    /// <summary>The candidates of the latest detections, by id: in memory, never in the model, the file or its history.</summary>
    static class Held
    {
        static readonly object Lock = new();
        static readonly Dictionary<string, Candidate> ById = new(StringComparer.Ordinal);
        static readonly Queue<string> Order = new();
        static int _run;
        /// <summary>A prefix of this engine's own, so that two engines never name a candidate alike.</summary>
        static readonly string Prefix = Guid.NewGuid().ToString("N")[..6];
        const int Capacity = 20_000;

        public static int NextRun() { lock (Lock) return ++_run; }
        public static string IdOf(int run, string kind, int k) => $"scan-{Prefix}-{run}-{kind switch
        {
            "window" => "wn", "column" => "c", "beam" => "b", "stair" => "st", "ramp" => "r", "pipe" => "p", "duct" => "du", _ => kind[..1],
        }}{k}";

        public static void Add(Candidate c)
        {
            lock (Lock)
            {
                ById[c.Id] = c;
                Order.Enqueue(c.Id);
                while (Order.Count > Capacity) ById.Remove(Order.Dequeue());
            }
        }

        public static Candidate? Get(string id) { lock (Lock) return ById.GetValueOrDefault(id); }
        public static bool Remove(string id) { lock (Lock) return ById.Remove(id); }
    }

    static List<string> IdsOf(JsonObject a)
    {
        var arr = a["candidates"] as JsonArray ?? (a["candidates"] is JsonValue v ? new JsonArray(v.DeepClone()) : throw new CommandException("Which candidates (their ids)?"));
        var ids = arr.Select(x => (string?)x).OfType<string>().Distinct().ToList();
        if (ids.Count == 0) throw new CommandException("Which candidates (their ids)?");
        return ids;
    }

    static Candidate Require(string id) => Held.Get(id) ?? throw new CommandException($"{id} is not a candidate any more: detect again.");

    // ---- Zones ----

    /// <summary>A cloud's box in the project (min x, y, z, max x, y, z), its crop taken in; null when not known.</summary>
    static double[]? ProjectBox(IModelView m, Entity link)
    {
        if (PointCloudLinks.BoundsOf(link) is not { Length: 6 } fb) return null;
        var box = PointCloudLinks.BoxOf(PointCloudLinks.TransformOf(m, link), fb[0], fb[1], fb[2], fb[3], fb[4], fb[5]);
        if (PointCloudLinks.CropOf(link)?.Box() is { } c)
            box = [Math.Max(box[0], c[0]), Math.Max(box[1], c[1]), Math.Max(box[2], c[2]), Math.Min(box[3], c[3]), Math.Min(box[4], c[4]), Math.Min(box[5], c[5])];
        return box;
    }

    /// <summary>The storeys, lowest first, each with its band: from its elevation to the next one's (the top one's: its height, else 3 m).</summary>
    static List<(Entity Storey, double Bottom, double Top)> Bands(IModelView m)
    {
        var storeys = Spatial.Storeys(m).OrderBy(s => s.Num("elevation")).ToList();
        return [.. storeys.Select((s, i) => (s, s.Num("elevation"), i + 1 < storeys.Count ? storeys[i + 1].Num("elevation") : s.Num("elevation") + (s.NumOrNull("height") is { } h && h > 0 ? h : 3.0)))];
    }

    static JsonArray Arr(params double[] v) => new([.. v.Select(x => (JsonNode)Math.Round(x, 4))]);

    static JsonObject Zones(IQueryContext q)
    {
        var links = new JsonArray();
        var bands = Bands(q.Model);
        var perStorey = new double[bands.Count];
        foreach (var link in PointCloudLinks.All(q.Model))
        {
            var status = PointCloudLinks.Status(link, q.Deliveries);
            var o = new JsonObject { ["id"] = link.Id, ["name"] = link.Name, ["state"] = status["state"]?.DeepClone(), ["visible"] = Links.Visible(link) };
            if (ProjectBox(q.Model, link) is { } box) o["box"] = Arr(box);
            if (PointCloudLinks.CropOf(link) is { } crop) o["crop"] = crop.ToJson();
            if ((string?)status["state"] == "ready" && PointCloudLinks.StoreOf(link) is { } store)
            {
                o["points"] = store.Points;
                // Points per storey, estimated: each tile's count by the share of its cube's height within the band.
                var t = PointCloudLinks.TransformOf(q.Model, link);
                foreach (var n in store.Nodes)
                {
                    if (n.Count == 0) continue;
                    var (x, y, z, e) = store.CubeOf(n.Name);
                    var b = PointCloudLinks.BoxOf(t, x, y, z, x + e, y + e, z + e);
                    var h = b[5] - b[2];
                    if (h <= 0) continue;
                    for (var i = 0; i < bands.Count; i++)
                    {
                        var share = (Math.Min(b[5], bands[i].Top) - Math.Max(b[2], bands[i].Bottom)) / h;
                        if (share > 0) perStorey[i] += n.Count * share;
                    }
                }
            }
            links.Add((JsonNode)o);
        }
        var storeys = new JsonArray([.. bands.Select((b, i) => (JsonNode)new JsonObject
        {
            ["id"] = b.Storey.Id, ["name"] = b.Storey.Name, ["elevation"] = Math.Round(b.Bottom, 4), ["top"] = Math.Round(b.Top, 4),
            ["points"] = (long)Math.Round(perStorey[i]),
        })]);
        return new JsonObject { ["links"] = links, ["storeys"] = storeys, ["note"] = "A storey's points are estimated from the index's tiles." };
    }

    /// <summary>The zone a call names: a box, a storey's band (over the clouds' boxes in plan), or the clouds' boxes whole.</summary>
    static (Vec3 Min, Vec3 Max) ZoneOf(IQueryContext q, JsonObject a, List<Entity> links)
    {
        double[]? all = null;
        foreach (var link in links)
            if (ProjectBox(q.Model, link) is { } b)
                all = all == null ? b : [Math.Min(all[0], b[0]), Math.Min(all[1], b[1]), Math.Min(all[2], b[2]), Math.Max(all[3], b[3]), Math.Max(all[4], b[4]), Math.Max(all[5], b[5])];
        if (a["box"] is { } box)
        {
            double[] v;
            if (box is JsonArray { Count: 6 } six) v = [.. six.Select(x => Json.Number(x) ?? double.NaN)];
            else if (box is JsonObject bo && bo["min"] is JsonArray { Count: 3 } mn && bo["max"] is JsonArray { Count: 3 } mx)
                v = [.. mn.Concat(mx).Select(x => Json.Number(x) ?? double.NaN)];
            else throw new CommandException("A box is {min: [x, y, z], max: [x, y, z]} or [x0, y0, z0, x1, y1, z1].");
            if (v.Any(x => !double.IsFinite(x)) || v[3] <= v[0] || v[4] <= v[1] || v[5] <= v[2]) throw new CommandException("A box needs its least corner under its greatest.");
            return (new Vec3(v[0], v[1], v[2]), new Vec3(v[3], v[4], v[5]));
        }
        if (all == null) throw new CommandException("The clouds' extent is not known yet: wait for their index, or give a box.");
        if ((string?)a["storey"] is { } storeyId)
        {
            var band = Bands(q.Model).FirstOrDefault(b => b.Storey.Id == storeyId);
            if (band.Storey == null) throw new CommandException($"{storeyId} is not a storey.");
            // A little under its floor and over the next one, so that the slabs' faces are in.
            return (new Vec3(all[0], all[1], band.Bottom - 0.4), new Vec3(all[3], all[4], band.Top + 0.4));
        }
        return (new Vec3(all[0], all[1], all[2]), new Vec3(all[3], all[4], all[5]));
    }

    // ---- Detect ----

    static JsonObject Detect(IQueryContext q, JsonObject a)
    {
        // catalogue kinds: what to look for, a list of "wall", "slab", "door", "window", "opening", "column", "beam", "stair" (stairs and ramps), "ramp", "pipe", "duct" (default ["wall", "slab"]).
        // catalogue box: the zone, [x0, y0, z0, x1, y1, z1] or {min: [x, y, z], max: [x, y, z]} in project metres; else storey; else every cloud shown, whole.
        // catalogue storey: a storey's id: the zone is its band (from a little under its floor to a little over the next storey's).
        // catalogue links: the point cloud links read (default: those shown).
        // catalogue density: the voxel the points are thinned to as they are read, in metres (0.005–0.2, default 0.02).
        // catalogue manhattan: true turns the walls within 5° of the building's two main directions onto them.
        // catalogue returns: {zone, links, density, points, planes, levels: [{z, kind, area, points}], proposedStoreys: [z], mainDirection (°),
        // catalogue returns: candidates: [{id, kind, confidence (0–1), deviation: {points, mean, p95, verdict}, storey, notes, …}], notes, timing, seconds}.
        // catalogue returns: A wall: start, end, length, thickness (null when seen from one side: single), base, top, height, faces, snapped.
        // catalogue returns: A slab: outline, top, bottom, thickness, area. A door, window or opening: wall (its wall candidate), host (the model's wall it lies in),
        // catalogue returns: at, along, width, height, sill, bottom, head, floor, bothFaces, frame {fromInterior, fromAxis}, reveal, frameCover, leafCover, wallThickness.
        // catalogue returns: A column: shape (round | rectangular), at, width, depth, diameter?, rotation (°), base, top, height, faces, arc?. A beam or a duct: start, end, length,
        // catalogue returns: width, depth (a duct: height), bottom, top, sides. A pipe: start, end ([x, y, z], the lower first), length, diameter, slope, vertical, arc.
        // catalogue returns: A stair: at (its first riser's middle), direction (°), width, risers, riserHeight, going, run, base, top, height, floorAtFoot, floorAtTop, landingAtTop.
        // catalogue returns: A ramp: at, direction, width, run, slope, base, top, height.
        // catalogue returns: Lengths in metres. The candidates are held in memory for this session (never in the model) until accepted or rejected; never points.
        var clock = Stopwatch.StartNew();
        var links = LinksOf(q, a);
        if (links.Count == 0) throw new CommandException(PointCloudLinks.All(q.Model).Any() ? "No point cloud is shown: show one, or name it." : "No point cloud is linked.");
        var kinds = a["kinds"] is JsonArray ks ? ks.Select(x => (string?)x).OfType<string>().ToHashSet() : ["wall", "slab"];
        if (kinds.Count == 0 || kinds.Any(k => !Kinds.Contains(k)))
            throw new CommandException($"kinds are {string.Join(", ", Kinds.Select(k => $"\"{k}\""))}.");
        var openingKinds = kinds.Where(k => k is "door" or "window" or "opening").ToHashSet();
        var density = Json.Number(a["density"]) ?? ScanPoints.DefaultDensity;
        if (!(density >= ScanPoints.MinDensity && density <= ScanPoints.MaxDensity)) throw new CommandException($"The density is a voxel of {ScanPoints.MinDensity}–{ScanPoints.MaxDensity} m.");
        var manhattan = a["manhattan"] is JsonValue mv && mv.TryGetValue<bool>(out var mb) && mb;
        var (min, max) = ZoneOf(q, a, links);
        var origin = new Vec3(Math.Floor(min.X), Math.Floor(min.Y), Math.Floor(min.Z));
        var cloud = ScanClouds.GatherZone(q, links, origin, min, max, density, q.Cancellation);
        var notes = new List<string>(cloud.Notes);
        var read = clock.Elapsed.TotalSeconds;
        var xyz = cloud.Xyz;
        var count = cloud.Count;
        if (count > MaxDetectPoints)
        {
            var step = (int)Math.Ceiling((double)count / MaxDetectPoints);
            var kept = new float[3 * ((count + step - 1) / step)];
            for (int i = 0, k = 0; i < count; i += step, k++) { kept[3 * k] = xyz[3 * i]; kept[3 * k + 1] = xyz[3 * i + 1]; kept[3 * k + 2] = xyz[3 * i + 2]; }
            notes.Add($"{count:N0} points in the zone once thinned: one in {step} was kept. Detect a smaller zone for every point.");
            xyz = kept;
            count = kept.Length / 3;
        }
        var result = new JsonObject
        {
            ["zone"] = new JsonObject { ["min"] = Arr(min.X, min.Y, min.Z), ["max"] = Arr(max.X, max.Y, max.Z) },
            ["links"] = new JsonArray([.. cloud.Links.Select(x => (JsonNode)x)]), ["density"] = density, ["points"] = count,
        };
        if (count < 1000)
        {
            notes.Add("Too few scanned points in the zone to detect anything.");
            result["candidates"] = new JsonArray(); result["levels"] = new JsonArray(); result["planes"] = 0;
            result["notes"] = new JsonArray([.. notes.Select(x => (JsonNode)x)]);
            result["seconds"] = Math.Round(clock.Elapsed.TotalSeconds, 3);
            return result;
        }
        var r = ScanDetect.Run(xyz, count, new ScanDetect.Options
        {
            Density = density, Walls = kinds.Contains("wall"), Slabs = kinds.Contains("slab"), Openings = openingKinds.Count > 0, Manhattan = manhattan,
            Columns = kinds.Contains("column"), Beams = kinds.Contains("beam"), Pipes = kinds.Contains("pipe"), Ducts = kinds.Contains("duct"),
            Stairs = kinds.Contains("stair") || kinds.Contains("ramp"),
        }, q.Cancellation);
        var tolerance = ScanSettings.Tolerance(q.Model);
        var run = Held.NextRun();
        var candidates = new JsonArray();
        var bands = Bands(q.Model);
        string? StoreyAt(double z) => bands.Where(b => b.Bottom <= z + 0.1).Select(b => b.Storey.Id).LastOrDefault() ?? bands.FirstOrDefault().Storey?.Id;
        JsonObject Fit(int points, double mean, double p95) => new()
        {
            ["points"] = points, ["mean"] = Math.Round(mean, 4), ["p95"] = Math.Round(p95, 4), ["verdict"] = p95 <= tolerance ? "ok" : "check",
        };
        var n = 0;
        var wallIds = new List<(string Id, ScanDetect.Wall Wall)>();
        foreach (var w0 in r.Walls)
        {
            var w = w0 with { A = (w0.A.X + origin.X, w0.A.Y + origin.Y), B = (w0.B.X + origin.X, w0.B.Y + origin.Y), Base = w0.Base + origin.Z, Top = w0.Top + origin.Z };
            var id = Held.IdOf(run, "wall", ++n);
            var o = new JsonObject
            {
                ["id"] = id, ["kind"] = "wall",
                ["start"] = Arr(w.A.X, w.A.Y), ["end"] = Arr(w.B.X, w.B.Y), ["length"] = Math.Round(w.Length, 4),
                ["thickness"] = w.Thickness is { } t ? Math.Round(t, 4) : null, ["single"] = w.Single,
                ["base"] = Math.Round(w.Base, 4), ["top"] = Math.Round(w.Top, 4), ["height"] = Math.Round(w.Height, 4),
                ["confidence"] = w.Confidence, ["deviation"] = Fit(w.Points, w.Mean, w.P95), ["faces"] = w.Planes.Length,
                ["snapped"] = w.Snapped, ["storey"] = StoreyAt(w.Base),
                ["notes"] = new JsonArray([.. w.Notes.Select(x => (JsonNode)x)]),
            };
            Held.Add(new Candidate { Id = id, Kind = "wall", Wall = w, Json = o, Links = cloud.Links });
            wallIds.Add((id, w));
            // Walls not asked for are held all the same, for the openings to name: their wall may be accepted with them.
            if (kinds.Contains("wall")) candidates.Add((JsonNode)o.DeepClone());
        }
        n = 0;
        foreach (var x0 in r.Openings.Where(x => openingKinds.Contains(x.Kind)))
        {
            var (wallId, w) = wallIds[x0.Wall];
            var x = x0 with { Bottom = x0.Bottom + origin.Z };
            var id = Held.IdOf(run, x.Kind, ++n);
            var at = AlongAxis(w, x.Along);
            var host = HostIn(q.Model, w, at, x.Bottom, x.Head);
            var o = new JsonObject
            {
                ["id"] = id, ["kind"] = x.Kind, ["wall"] = wallId, ["host"] = host?.Id,
                ["at"] = Arr(at.X, at.Y), ["along"] = Math.Round(x.Along, 4),
                ["width"] = Math.Round(x.Width, 4), ["height"] = Math.Round(x.Height, 4), ["sill"] = Math.Round(x.Sill, 4),
                ["bottom"] = Math.Round(x.Bottom, 4), ["head"] = Math.Round(x.Head, 4), ["floor"] = x.Floor, ["bothFaces"] = x.BothFaces,
                ["frame"] = x.FrameFromInterior is { } fi ? new JsonObject { ["fromInterior"] = Math.Round(fi, 4), ["fromAxis"] = x.FrameOffset is { } fo ? Math.Round(fo, 4) : null } : null,
                ["reveal"] = x.Reveal is { } rv ? Math.Round(rv, 4) : null, ["frameCover"] = x.FrameCover, ["leafCover"] = x.LeafCover,
                ["wallThickness"] = w.Thickness is { } wt ? Math.Round(wt, 4) : null,
                ["confidence"] = x.Confidence, ["deviation"] = Fit(x.Points, x.Mean, x.P95), ["storey"] = StoreyAt(x.Bottom),
                ["notes"] = new JsonArray([.. x.Notes.Select(t => (JsonNode)t)]),
            };
            Held.Add(new Candidate { Id = id, Kind = x.Kind, Opening = x, WallCandidate = wallId, HostWall = w, Json = o, Links = cloud.Links });
            candidates.Add((JsonNode)o.DeepClone());
        }
        n = 0;
        foreach (var s0 in r.Slabs)
        {
            var s = s0 with { Outline = [.. s0.Outline.Select(p => (p.X + origin.X, p.Y + origin.Y))], Top = s0.Top + origin.Z, Bottom = s0.Bottom + origin.Z };
            var id = Held.IdOf(run, "slab", ++n);
            var o = new JsonObject
            {
                ["id"] = id, ["kind"] = "slab",
                ["outline"] = new JsonArray([.. s.Outline.Select(p => (JsonNode)Arr(p.X, p.Y))]),
                ["top"] = s.Top is { } t ? Math.Round(t, 4) : null, ["bottom"] = s.Bottom is { } b ? Math.Round(b, 4) : null,
                ["thickness"] = s.Thickness is { } th ? Math.Round(th, 4) : null, ["area"] = Math.Round(s.Area, 3),
                ["confidence"] = s.Confidence, ["deviation"] = Fit(s.Points, s.Mean, s.P95),
                ["storey"] = StoreyAt(s.Top ?? s.Bottom ?? 0),
                ["notes"] = new JsonArray([.. s.Notes.Select(x => (JsonNode)x)]),
            };
            Held.Add(new Candidate { Id = id, Kind = "slab", Slab = s, Json = o, Links = cloud.Links });
            candidates.Add((JsonNode)o.DeepClone());
        }
        AddMembers(r, origin, kinds, run, candidates, cloud.Links, Fit, StoreyAt);
        result["planes"] = r.Planes.Count;
        result["levels"] = new JsonArray([.. r.Levels.Select(l => (JsonNode)new JsonObject
        {
            ["z"] = Math.Round(l.Z + origin.Z, 4), ["kind"] = l.Kind, ["area"] = Math.Round(l.Area, 2), ["points"] = l.Points,
        })]);
        // Storeys the floors propose where the project has none near (within 10 cm).
        result["proposedStoreys"] = new JsonArray([.. r.Levels.Where(l => l.Kind == "floor" && l.Area >= 4)
            .Select(l => l.Z + origin.Z).Where(z => !bands.Any(b => Math.Abs(b.Bottom - z) <= 0.1)).Select(z => (JsonNode)Math.Round(z, 3))]);
        result["mainDirection"] = r.MainDirection is { } md ? Math.Round(md * 180 / Math.PI, 3) : null;
        result["candidates"] = candidates;
        result["notes"] = new JsonArray([.. notes.Select(x => (JsonNode)x)]);
        result["timing"] = new JsonObject { ["read"] = Math.Round(read, 3), ["detect"] = Math.Round(r.Seconds, 3) };
        result["seconds"] = Math.Round(clock.Elapsed.TotalSeconds, 3);
        return result;
    }

    // ---- Openings' walls ----

    /// <summary>The point <paramref name="along"/> metres along a wall's axis from its start.</summary>
    static (double X, double Y) AlongAxis(ScanDetect.Wall w, double along)
    {
        var len = Math.Max(1e-9, w.Length);
        return (w.A.X + (w.B.X - w.A.X) / len * along, w.A.Y + (w.B.Y - w.A.Y) / len * along);
    }

    /// <summary>The right of a wall's axis (its exterior), a unit vector.</summary>
    static (double X, double Y) RightOf(ScanDetect.Wall w)
    {
        var len = Math.Max(1e-9, w.Length);
        return ((w.B.Y - w.A.Y) / len, -(w.B.X - w.A.X) / len);
    }

    /// <summary>A straight wall's body across its axis (left positive): from its layers, else 10 cm each way.</summary>
    static (double Lo, double Hi) BodyOf(IModelView m, string wallId) =>
        LayerSets.BandsOf(m, wallId) is { Count: > 0 } b ? (b.Min(x => Math.Min(x.From, x.To)), b.Max(x => Math.Max(x.From, x.To))) : (-0.1, 0.1);

    /// <summary>A wall's base (z): its storey's elevation and its base offset.</summary>
    static double WallBase(IModelView m, Entity wall) => (Spatial.StoreyOf(m, wall.Id)?.Num("elevation") ?? 0) + wall.Num("baseOffset");

    /// <summary>
    /// The model's straight wall an opening found in <paramref name="w"/> lies in: parallel to it within 3°, the opening's middle
    /// (<paramref name="at"/>) within its body (5 cm spare) and its run, its bottom and head within its height; the nearest to its
    /// body's middle. Null when none.
    /// </summary>
    static Entity? HostIn(IModelView m, ScanDetect.Wall w, (double X, double Y) at, double bottom, double head)
    {
        var len = Math.Max(1e-9, w.Length);
        double tx = (w.B.X - w.A.X) / len, ty = (w.B.Y - w.A.Y) / len;
        Entity? best = null;
        var bestD = double.MaxValue;
        foreach (var e in m.OfClass(IfcClass.Wall))
        {
            var c = PathCurve.Of(e);
            if (c.IsArc || c.Chord < 1e-6) continue;
            double ex = (c.End.X - c.Start.X) / c.Chord, ey = (c.End.Y - c.Start.Y) / c.Chord;
            if (Math.Abs(ex * tx + ey * ty) < Math.Cos(3 * Math.PI / 180)) continue;
            double px = at.X - c.Start.X, py = at.Y - c.Start.Y;
            var along = px * ex + py * ey;
            if (along < 0 || along > c.Chord) continue;
            var left = -px * ey + py * ex;
            var (lo, hi) = BodyOf(m, e.Id);
            if (left < lo - 0.05 || left > hi + 0.05) continue;
            var bas = WallBase(m, e);
            if (e.NumOrNull("height") is { } h && (bottom < bas - 0.1 || head > bas + h + 0.1)) continue;
            var d = Math.Abs(left - (lo + hi) / 2);
            if (d < bestD) { bestD = d; best = e; }
        }
        return best;
    }

    // ---- Preview and reject ----

    /// <summary>A wall's outline in plan: its axis set off by half its thickness each way (a single face: the face and the thickness behind it).</summary>
    static List<(double X, double Y)> WallOutline(ScanDetect.Wall w, double? thickness)
    {
        var len = Math.Max(1e-9, w.Length);
        // The left of A→B.
        double lx = -(w.B.Y - w.A.Y) / len, ly = (w.B.X - w.A.X) / len;
        var t = thickness ?? 0;
        var (left, right) = w.Single ? (0.0, -t) : (t / 2, -t / 2);
        return [(w.A.X + lx * right, w.A.Y + ly * right), (w.B.X + lx * right, w.B.Y + ly * right), (w.B.X + lx * left, w.B.Y + ly * left), (w.A.X + lx * left, w.A.Y + ly * left)];
    }

    static JsonObject Preview(JsonObject a)
    {
        // catalogue candidates: the candidates' ids (from scan.detect).
        // catalogue exteriorThickness: the thickness given to the walls seen from one side (m), for their outline.
        // catalogue returns: {items: [{id, kind, accepted (the element made, else null), start?, end?, thickness?, single?, base?, height?, outline: [[x, y]], top?, bottom?, wall?,
        // catalogue returns: axis? (a pipe's: [[x, y, z], [x, y, z]]), radius?, treads? (a stair's: [{outline, z}])}]}.
        var exterior = Json.Number(a["exteriorThickness"]);
        var items = new JsonArray();
        foreach (var id in IdsOf(a)) items.Add((JsonNode)PreviewOf(Require(id), exterior));
        return new JsonObject { ["items"] = items };
    }

    /// <summary>One candidate's geometry for the views (<c>scan.preview</c>'s item), the walls seen from one side at <paramref name="exterior"/>.</summary>
    static JsonObject PreviewOf(Candidate c, double? exterior)
    {
        var id = c.Id;
        var o = new JsonObject { ["id"] = id, ["kind"] = c.Kind, ["accepted"] = c.Accepted };
        if (c.Wall is { } w)
        {
            var t = w.Thickness ?? exterior;
            o["start"] = Arr(w.A.X, w.A.Y); o["end"] = Arr(w.B.X, w.B.Y);
            o["thickness"] = t is { } tt ? Math.Round(tt, 4) : null; o["single"] = w.Single;
            o["base"] = Math.Round(w.Base, 4); o["height"] = Math.Round(w.Height, 4);
            o["outline"] = new JsonArray([.. WallOutline(w, t).Select(p => (JsonNode)Arr(p.X, p.Y))]);
        }
        else if (c.Slab is { } s)
        {
            o["outline"] = new JsonArray([.. s.Outline.Select(p => (JsonNode)Arr(p.X, p.Y))]);
            o["top"] = s.Top is { } top ? Math.Round(top, 4) : null; o["bottom"] = s.Bottom is { } b ? Math.Round(b, 4) : null;
        }
        else if (c.Opening is { } x && c.HostWall is { } hw)
        {
            // A box through its wall: its width along the axis, across the wall's body (behind the face of a wall seen alone).
            var t = hw.Thickness ?? exterior ?? x.Reveal ?? 0.1;
            var (p0, p1) = (AlongAxis(hw, x.Along - x.Width / 2), AlongAxis(hw, x.Along + x.Width / 2));
            var (rx, ry) = RightOf(hw);
            var (near, far) = hw.Single ? (0.0, t) : (-t / 2, t / 2);
            o["wall"] = c.WallCandidate;
            o["start"] = Arr(p0.X, p0.Y); o["end"] = Arr(p1.X, p1.Y); o["thickness"] = Math.Round(t, 4);
            o["base"] = Math.Round(x.Bottom, 4); o["height"] = Math.Round(x.Height, 4);
            o["outline"] = new JsonArray(Arr(p0.X + rx * near, p0.Y + ry * near), Arr(p1.X + rx * near, p1.Y + ry * near), Arr(p1.X + rx * far, p1.Y + ry * far), Arr(p0.X + rx * far, p0.Y + ry * far));
        }
        else PreviewMember(c, o);
        return o;
    }

    static JsonObject Reject(JsonObject a)
    {
        // catalogue candidates: the candidates' ids to drop; the model is not touched.
        // catalogue returns: {rejected: how many were dropped}.
        var n = 0;
        foreach (var id in IdsOf(a)) if (Held.Remove(id)) n++;
        return new JsonObject { ["rejected"] = n };
    }

    // ---- Accept ----

    /// <summary>A query over the model as the command has it so far: geometry built by the classes' producers, for measuring what it made.</summary>
    sealed class EditQuery(ICommandContext ctx) : IQueryContext
    {
        public IModelView Model => ctx.Model;
        public IServices Services => ctx.Services;
        public ClassDescriptor? Describe(string ifcClass) => ctx.Describe(ifcClass);
        public IDeliveries? Deliveries => ctx.Deliveries ?? ctx.Query.Deliveries;
        public CancellationToken Cancellation => ctx.Query.Cancellation;

        public ElementGeometry? Geometry(string entityId)
        {
            if (ctx.Model.Get(entityId) is not { } e || ctx.Services.Get<IGeometryProducers>()?.Geometry(e.Class) is not { } producer) return null;
            var g = producer(e, ctx.Model, ctx.Services);
            if (g != null) foreach (var f in ctx.Services.All<IGeometryFilter>()) g = f.Apply(e, g, ctx.Model, ctx.Services) ?? g;
            return g;
        }
    }

    static double TypeThickness(IModelView m, string typeId) => LayerSets.LayersOf(m, typeId).Sum(l => l.Thickness);

    /// <summary>The type of <paramref name="cls"/> whose layers add up nearest <paramref name="thickness"/>; null when the project has none with layers.</summary>
    static (string Id, double Thickness)? Closest(IModelView m, string cls, double thickness) =>
        m.OfClass(cls).Select(t => (t.Id, Thickness: TypeThickness(m, t.Id))).Where(t => t.Thickness > 0)
            .OrderBy(t => Math.Abs(t.Thickness - thickness)).ThenBy(t => t.Id, StringComparer.Ordinal).Select(t => ((string, double)?)t).FirstOrDefault();

    static Func<JsonObject, JsonNode?> CommandOf(ICommandContext ctx, string name, string what)
    {
        var catalog = ctx.Services as ModuleCatalog;
        var entry = catalog?.Command(name) ?? throw new CommandException($"{what} need the {name[..Math.Max(0, name.IndexOf('.'))]} module, which this edition lacks.");
        return args => entry.Handler(ctx, args);
    }

    static JsonObject Accept(ICommandContext ctx, JsonObject a)
    {
        // catalogue candidates: the candidates' ids to make into elements, all in one undo step (walls first, then the openings into them).
        // catalogue type: a wall, floor, door, window, column, beam, stair or ramp type id for every candidate of its kind; wallType, slabType, doorType, windowType: one per kind.
        // catalogue overrides: per candidate id, {type?, thickness?, base?, top?, kind? ("door" | "window" | "opening"), width?, height?, sill?, system?} (metres).
        // catalogue exteriorThickness: the thickness of the walls seen from one side (m, 0.03–1.5): asked once a batch; the batch is refused without it (or a type).
        // catalogue createTypes: true makes a type (from the thickness, size or section measured) where the project has none within the tolerance; else the nearest is used, with a note.
        // catalogue columnType: a column type for every column (default: the project's nearest in section, either way round).
        // catalogue beamType: a beam type for every beam (default: the project's nearest in section).
        // catalogue stairType: a stair type for every stair (default: the project's straight one, else Lapin's concrete stair).
        // catalogue rampType: a ramp type for every ramp (default: the project's straight one, else Lapin's ramp).
        // catalogue system: a system of the project (mep) for every pipe and duct. Asked of the person, never guessed.
        // catalogue pipeSystem: a system for the pipes only.
        // catalogue ductSystem: a system for the ducts only (an air system).
        // catalogue service: without a system, the service of a new system made for them ("Scanned pipes", "Scanned ducts"): heating, coldWater, hotWater, drainage, supplyAir, extractAir, gas, …
        // catalogue pipeService: the service of a new system for the pipes only.
        // catalogue ductService: the service of a new system for the ducts only (supplyAir or extractAir).
        // catalogue storey: a storey's id for every element made (default: the storey each one stands on).
        // catalogue returns: {elements: [{candidate, id, kind, type, deviation (as scan.deviation)}], tolerance, notes}.
        var ids = IdsOf(a);
        var m = ctx.Model;
        var tolerance = ScanSettings.Tolerance(m);
        var cands = ids.Select(Require).ToList();
        foreach (var c in cands)
            if (c.Accepted is { } prior && m.Get(prior) != null) throw new CommandException($"{c.Id} was accepted already ({prior}).");
        var overrides = a["overrides"] as JsonObject;
        JsonObject? Over(string id) => overrides?[id] as JsonObject;
        var createTypes = a["createTypes"] is JsonValue cv && cv.TryGetValue<bool>(out var cb) && cb;
        string? Given(string cls, string? named)
        {
            var id = named ?? ((string?)a["type"] is { } t && m.Get(t)?.Class == cls ? t : null);
            if (id != null && m.Get(id)?.Class != cls)
                throw new CommandException($"{id} is not {cls switch { IfcClass.WallType => "a wall type", IfcClass.SlabType => "a floor type", IfcClass.DoorType => "a door type", _ => "a window type" }}.");
            return id;
        }
        var wallType = Given(IfcClass.WallType, (string?)a["wallType"]);
        var slabType = Given(IfcClass.SlabType, (string?)a["slabType"]);
        var doorType = Given(IfcClass.DoorType, (string?)a["doorType"]);
        var windowType = Given(IfcClass.WindowType, (string?)a["windowType"]);
        if ((string?)a["type"] is { } anyType && m.Get(anyType)?.Class is not (IfcClass.WallType or IfcClass.SlabType or IfcClass.DoorType or IfcClass.WindowType
            or IfcClass.ColumnType or IfcClass.BeamType or IfcClass.StairType or IfcClass.RampType))
            throw new CommandException($"{anyType} is not a wall, floor, door, window, column, beam, stair or ramp type.");
        var storeyGiven = (string?)a["storey"];
        if (storeyGiven != null) Spatial.Require(m, storeyGiven, IfcClass.BuildingStorey);
        var bands = Bands(m);
        if (bands.Count == 0) throw new CommandException("The project has no storey.");
        string StoreyAt(double z) => storeyGiven ?? bands.Where(b => b.Bottom <= z + 0.1).Select(b => b.Storey.Id).LastOrDefault() ?? bands[0].Storey.Id;
        double Elevation(string storey) => m.Get(storey)?.Num("elevation") ?? 0;

        var exterior = Json.Number(a["exteriorThickness"]);
        if (exterior is { } ex && !(ex >= 0.03 && ex <= 1.5)) throw new CommandException("exteriorThickness is between 0.03 and 1.5 m.");
        var singles = cands.Where(c => c.Wall is { Single: true } && Json.Number(Over(c.Id)?["thickness"]) == null && (string?)Over(c.Id)?["type"] == null && wallType == null).ToList();
        if (singles.Count > 0 && exterior == null)
            throw new CommandException($"{singles.Count} wall{(singles.Count == 1 ? " was" : "s were")} seen from one side only: give their thickness (exteriorThickness), or a type.");

        var notes = new List<string>();
        var made = new List<(Candidate C, string Id, string? Type)>();
        var created = new Dictionary<string, string>();

        // Types: the one given, else the project's nearest within the tolerance, else (when the user agrees) a new one, else the nearest.
        string? TypeFor(string cls, double? thickness, string? given, string what)
        {
            if (given != null) return given;
            if (thickness is not { } t) return null;
            var near = Closest(ctx.Model, cls, t);
            if (near is { } n && Math.Abs(n.Thickness - t) <= Math.Max(tolerance, 0.005)) return n.Id;
            if (createTypes)
            {
                var mm = Math.Round(t * 200) / 200;
                var key = $"{cls}:{mm}";
                if (created.TryGetValue(key, out var have)) return have;
                var name = $"Scanned {what} {LayerSets.Millimetres(mm)}";
                var cmd = cls == IfcClass.WallType ? "architecture.createWallType" : "architecture.createSlabType";
                var r = CommandOf(ctx, cmd, "New types")(new JsonObject
                {
                    ["name"] = name,
                    ["layers"] = new JsonArray(new JsonObject { ["material"] = cls == IfcClass.WallType ? "Masonry" : "Concrete", ["thickness"] = mm, ["core"] = true }),
                });
                var id = (string?)r?["id"] ?? throw new CommandException($"The type {name} could not be made.");
                created[key] = id;
                notes.Add($"New type {name}: no type of the project is {LayerSets.Millimetres(t)} mm thick.");
                return id;
            }
            if (near is { } far)
            {
                notes.Add($"No {what} type of the project is {LayerSets.Millimetres(t)} mm thick: {ctx.Model.Get(far.Id)?.Name} ({LayerSets.Millimetres(far.Thickness)} mm) was used. Give a type, or let new types be made.");
                return far.Id;
            }
            return null;
        }

        // Walls: made unjoined on their measured line, set where their bodies match the faces, their ends met, then joined.
        var walls = new List<(Candidate C, string Id, (double X, double Y) A, (double X, double Y) B, double Thickness)>();
        var addWall = cands.Any(c => c.Wall != null) ? CommandOf(ctx, "architecture.addWall", "Walls") : null;
        foreach (var c in cands.Where(c => c.Wall != null))
        {
            var w = c.Wall!;
            var ov = Over(c.Id);
            var thickness = Json.Number(ov?["thickness"]) ?? w.Thickness ?? exterior;
            var type = TypeFor(IfcClass.WallType, thickness, (string?)ov?["type"] ?? wallType, "wall");
            var bas = Json.Number(ov?["base"]) ?? w.Base;
            var top = Json.Number(ov?["top"]) ?? w.Top;
            if (!(top - bas > 0.05)) throw new CommandException($"{c.Id}: its top is not over its base.");
            var storey = StoreyAt(bas);
            var args = new JsonObject
            {
                ["storeyId"] = storey, ["x1"] = w.A.X, ["y1"] = w.A.Y, ["x2"] = w.B.X, ["y2"] = w.B.Y,
                ["height"] = Math.Round(top - bas, 6), ["baseOffset"] = Math.Round(bas - Elevation(storey), 6), ["join"] = false,
            };
            if (type != null) args["typeId"] = type;
            var id = (string?)addWall!(args)?["id"] ?? throw new CommandException($"{c.Id}: the wall could not be made.");
            // Its body across the axis (left positive): set so that it lies centred between the two faces, or behind the one face.
            var bandsOf = LayerSets.BandsOf(ctx.Model, id);
            double lo = bandsOf is { Count: > 0 } ? bandsOf.Min(b => Math.Min(b.From, b.To)) : -(thickness ?? 0) / 2;
            double hi = bandsOf is { Count: > 0 } ? bandsOf.Max(b => Math.Max(b.From, b.To)) : (thickness ?? 0) / 2;
            var shift = w.Single ? -hi : -(lo + hi) / 2;
            var len = w.Length;
            double lx = -(w.B.Y - w.A.Y) / len, ly = (w.B.X - w.A.X) / len;
            walls.Add((c, id, (w.A.X + lx * shift, w.A.Y + ly * shift), (w.B.X + lx * shift, w.B.Y + ly * shift), hi - lo));
            made.Add((c, id, Types.Of(ctx.Model, id, IfcClass.WallType)?.Id));
            if (w.Single) notes.Add($"{c.Id}: seen from one side; its {LayerSets.Millimetres(hi - lo)} mm laid behind the face scanned.");
        }
        // The ends: each carried to where its axis meets another wall's of the batch, when that is within their thicknesses.
        var ends = walls.Select(w => new[] { w.A, w.B }).ToList();
        for (var i = 0; i < walls.Count; i++)
            for (var e = 0; e < 2; e++)
            {
                var (p, other) = (ends[i][e], ends[i][1 - e]);
                double dx = p.X - other.X, dy = p.Y - other.Y, len = Math.Sqrt(dx * dx + dy * dy);
                (double X, double Y)? best = null;
                var bestD = double.MaxValue;
                for (var j = 0; j < walls.Count; j++)
                {
                    if (j == i) continue;
                    var (q0, q1) = (ends[j][0], ends[j][1]);
                    double ex2 = q1.X - q0.X, ey2 = q1.Y - q0.Y, l2 = Math.Sqrt(ex2 * ex2 + ey2 * ey2);
                    var cross = dx / len * ey2 / l2 - dy / len * ex2 / l2;
                    if (Math.Abs(cross) < Math.Sin(10 * Math.PI / 180)) continue;
                    // Where the lines meet, along i's axis from its other end, and along j's from q0.
                    var tq = ((other.X - q0.X) * dy - (other.Y - q0.Y) * dx) / (ex2 * dy - ey2 * dx);
                    var x = q0.X + tq * ex2;
                    var y = q0.Y + tq * ey2;
                    var reach = (walls[i].Thickness + walls[j].Thickness) / 2 + 0.1;
                    var d = Math.Sqrt((x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y));
                    // On j's run (or just past its end, by its half thickness and the reach), and near i's end.
                    if (tq * l2 < -reach || tq * l2 > l2 + reach || d > reach || d >= bestD) continue;
                    // Never past i's other end.
                    if ((x - other.X) * dx + (y - other.Y) * dy <= 0.1 * len) continue;
                    best = (x, y);
                    bestD = d;
                }
                if (best is { } b) ends[i][e] = b;
            }
        for (var i = 0; i < walls.Count; i++)
        {
            var e = ctx.Model.Get(walls[i].Id)!;
            var attrs = e.CloneAttrs();
            attrs["start"] = new JsonArray(Math.Round(ends[i][0].X, 6), Math.Round(ends[i][0].Y, 6));
            attrs["end"] = new JsonArray(Math.Round(ends[i][1].X, 6), Math.Round(ends[i][1].Y, 6));
            ctx.Replace(e.With(attrs: attrs));
        }
        if (walls.Count > 0 && ctx.Services.Get<IPathElements>() is { } paths)
            foreach (var w in walls) Joins.Auto(ctx, paths, w.Id, JoinStyle.Mitre);

        // Slabs: on their outline, their top where scanned (else their bottom and the type's thickness over it).
        var addSlab = cands.Any(c => c.Slab != null) ? CommandOf(ctx, "architecture.addSlab", "Floors") : null;
        foreach (var c in cands.Where(c => c.Slab != null))
        {
            var s = c.Slab!;
            var ov = Over(c.Id);
            var thickness = Json.Number(ov?["thickness"]) ?? s.Thickness;
            var type = TypeFor(IfcClass.SlabType, thickness, (string?)ov?["type"] ?? slabType, "floor");
            var top = Json.Number(ov?["top"]) ?? s.Top;
            var bottom = Json.Number(ov?["base"]) ?? s.Bottom;
            var guess = top ?? bottom!.Value + (type != null ? TypeThickness(ctx.Model, type) : 0.2);
            var storey = StoreyAt(guess);
            var args = new JsonObject
            {
                ["storeyId"] = storey, ["offset"] = Math.Round(guess - Elevation(storey), 6),
                ["points"] = new JsonArray([.. s.Outline.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]),
            };
            if (type != null) args["typeId"] = type;
            string id;
            try { id = (string?)addSlab!(args)?["id"] ?? throw new CommandException("no id"); }
            catch (CommandException err) { throw new CommandException($"{c.Id}: the floor could not be made ({err.Message})."); }
            if (top == null && LayerSets.BandsOf(ctx.Model, id) is { Count: > 0 } sb)
            {
                // Only its underside scanned: its top its own thickness over it.
                var t = -sb.Min(b => Math.Min(b.From, b.To));
                var e = ctx.Model.Get(id)!;
                var attrs = e.CloneAttrs();
                attrs["offset"] = Math.Round(bottom!.Value + t - Elevation(storey), 6);
                ctx.Replace(e.With(attrs: attrs));
            }
            made.Add((c, id, Types.Of(ctx.Model, id, IfcClass.SlabType)?.Id));
        }

        // Stage S4: columns, beams, stairs and ramps, pipes and ducts, through their own modules.
        AcceptMembers(ctx, a, cands, Over, StoreyAt, tolerance, createTypes, notes, made);

        // Openings: in their walls (made above in this batch, accepted before, or the model's), through the door, window and opening
        // commands; a door's or window's type the project's nearest in size, else one made at the size measured.
        var wallMade = walls.ToDictionary(w => w.C.Id, w => w.Id);
        var createdJoinery = new Dictionary<string, string>();
        (string? Id, bool Snap) JoineryType(string kind, double width, double height, double sill, string? given)
        {
            var cls = kind == "door" ? IfcClass.DoorType : IfcClass.WindowType;
            (double W, double H)? SizeOf(Entity t) => t.Attrs["spec"] is JsonObject sp && Json.Number(sp["width"]) is { } tw && Json.Number(sp["height"]) is { } th ? (tw, th) : null;
            var near = ctx.Model.OfClass(cls).Select(t => (t.Id, Size: SizeOf(t))).Where(t => t.Size != null)
                .OrderBy(t => Math.Max(Math.Abs(t.Size!.Value.W - width), Math.Abs(t.Size!.Value.H - height))).ThenBy(t => t.Id, StringComparer.Ordinal).FirstOrDefault();
            bool Within((double W, double H)? z) => z is { } v && Math.Max(Math.Abs(v.W - width), Math.Abs(v.H - height)) <= Math.Max(tolerance, 0.005);
            if (given != null)
            {
                if (ctx.Model.Get(given)?.Class != cls) throw new CommandException($"{given} is not a {kind} type.");
                return (given, Within(SizeOf(ctx.Model.Get(given)!)));
            }
            if (near.Id != null && Within(near.Size)) return (near.Id, true);
            var (mw, mh) = (Math.Round(width * 200) / 200, Math.Round(height * 200) / 200);
            if (createTypes)
            {
                var key = $"{kind}:{mw}:{mh}";
                if (createdJoinery.TryGetValue(key, out var have)) return (have, true);
                var name = $"Scanned {kind} {LayerSets.Millimetres(mw)}×{LayerSets.Millimetres(mh)}";
                var q0 = (ctx.Services as ModuleCatalog)?.Query("architecture.joineryDefault") ?? throw new CommandException("Doors and windows need the architecture module, which this edition lacks.");
                var spec = q0(new EditQuery(ctx), new JsonObject { ["kind"] = kind, ["name"] = name }) as JsonObject ?? throw new CommandException($"The type {name} could not be made.");
                spec["width"] = mw; spec["height"] = mh;
                if (kind == "window")
                {
                    spec["sillHeight"] = Math.Round(Math.Max(0, sill) * 200) / 200;
                    // A narrow window: one sash, not the default's two.
                    if (mw < 0.8 && spec["panels"] is JsonArray { Count: > 1 } panels)
                    {
                        spec["columns"] = new JsonArray(1);
                        spec["panels"] = new JsonArray(panels[0]!.DeepClone());
                    }
                }
                string id;
                try { id = (string?)CommandOf(ctx, "architecture.createJoineryType", "New types")(new JsonObject { ["spec"] = spec })?["id"] ?? throw new CommandException("no id"); }
                catch (CommandException err) { throw new CommandException($"The type {name} could not be made ({err.Message})."); }
                createdJoinery[key] = id;
                notes.Add($"New type {name}: no {kind} type of the project is that size.");
                return (id, true);
            }
            if (near.Id != null)
            {
                notes.Add($"No {kind} type of the project is {LayerSets.Millimetres(mw)}×{LayerSets.Millimetres(mh)}: {ctx.Model.Get(near.Id)?.Name} was used at the size measured. Give a type, or let new types be made.");
                return (near.Id, false);
            }
            notes.Add($"The project has no {kind} type: the default one was used at the size measured.");
            return (null, false);
        }
        foreach (var c in cands.Where(c => c.Opening != null))
        {
            var x = c.Opening!;
            var hw = c.HostWall!;
            var ov = Over(c.Id);
            var kind = (string?)ov?["kind"] ?? c.Kind;
            if (kind is not ("door" or "window" or "opening")) throw new CommandException($"{c.Id}: its kind is door, window or opening.");
            var at = AlongAxis(hw, x.Along);
            var hostId = (c.WallCandidate is { } wc && wallMade.TryGetValue(wc, out var madeNow) ? madeNow : null)
                ?? (c.WallCandidate is { } wc2 && Held.Get(wc2)?.Accepted is { } before && ctx.Model.Get(before) is { Class: IfcClass.Wall } ? before : null)
                ?? HostIn(ctx.Model, hw, at, x.Bottom, x.Head)?.Id
                ?? throw new CommandException($"{c.Id}: its wall ({c.WallCandidate}) is not in the model: accept the wall first, or with it.");
            var wall = ctx.Model.Get(hostId)!;
            var width = Json.Number(ov?["width"]) ?? x.Width;
            var height = Json.Number(ov?["height"]) ?? x.Height;
            // A door's (anything reaching the floor) sill is the wall's base; a window's its height over it.
            var sill = Json.Number(ov?["sill"]) ?? (x.Floor ? 0 : Math.Round(x.Bottom - WallBase(ctx.Model, wall), 4));
            if (Math.Abs(sill) < 0.01) sill = 0;
            var args = new JsonObject { ["wallId"] = hostId, ["x"] = Math.Round(at.X, 6), ["y"] = Math.Round(at.Y, 6), ["sill"] = sill, ["sillFrom"] = "structural" };
            string id;
            string? typeId = null;
            try
            {
                if (kind == "opening")
                {
                    args["width"] = Math.Round(width, 4); args["height"] = Math.Round(height, 4);
                    id = (string?)CommandOf(ctx, "architecture.addWallOpening", "Openings")(args)?["id"] ?? throw new CommandException("no id");
                }
                else
                {
                    var (type, snap) = JoineryType(kind, width, height, sill, (string?)ov?["type"] ?? (kind == "door" ? doorType : windowType));
                    if (type != null) args["typeId"] = type;
                    if (!snap) { args["width"] = Math.Round(width, 4); args["height"] = Math.Round(height, 4); }
                    id = (string?)CommandOf(ctx, kind == "door" ? "architecture.addDoor" : "architecture.addWindow", "Doors and windows")(args)?["id"] ?? throw new CommandException("no id");
                    typeId = Types.Of(ctx.Model, id, kind == "door" ? IfcClass.DoorType : IfcClass.WindowType)?.Id;
                    // The frame where it was scanned across the wall: from the body's middle, positive towards the interior (the wall's left).
                    if (x.FrameOffset is { } fo)
                    {
                        var (rx, ry) = RightOf(hw);
                        double fx = at.X + rx * fo, fy = at.Y + ry * fo;
                        var cw = PathCurve.Of(ctx.Model.Get(hostId)!);
                        double ux = (cw.End.X - cw.Start.X) / cw.Chord, uy = (cw.End.Y - cw.Start.Y) / cw.Chord;
                        var left = -(fx - cw.Start.X) * uy + (fy - cw.Start.Y) * ux;
                        var (lo, hi) = BodyOf(ctx.Model, hostId);
                        CommandOf(ctx, "architecture.setJoineryPosition", "Doors and windows")(new JsonObject
                        {
                            ["ids"] = new JsonArray(id), ["from"] = "centre", ["distance"] = Math.Round(left - (lo + hi) / 2, 4),
                        });
                    }
                }
            }
            catch (CommandException err) { throw new CommandException($"{c.Id}: the {kind} could not be made in its wall ({err.Message})."); }
            made.Add((c, id, typeId));
        }

        foreach (var (c, id, _) in made) c.Accepted = id;
        // Each element measured against the scan, as scan.deviation measures it (the clouds its candidate came from).
        var q = new EditQuery(ctx);
        var links = cands.SelectMany(c => c.Links).Distinct().Select(l => ctx.Model.Get(l)).OfType<Entity>().Where(PointCloudLinks.Is).ToList();
        var radius = Math.Max(DefaultRadius, tolerance);
        var measured = MeasureAll(q, [.. made.Select(x => x.Id)], links, radius, tolerance, []);
        var elements = new JsonArray();
        for (var i = 0; i < made.Count; i++)
        {
            var (c, id, type) = made[i];
            elements.Add((JsonNode)new JsonObject
            {
                ["candidate"] = c.Id, ["id"] = id, ["kind"] = c.Kind, ["type"] = type, ["deviation"] = measured[i]!.DeepClone(),
            });
        }
        return new JsonObject
        {
            ["elements"] = elements, ["tolerance"] = tolerance,
            ["notes"] = new JsonArray([.. notes.Select(x => (JsonNode)x)]),
        };
    }
}
