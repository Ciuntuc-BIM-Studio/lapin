using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// Ducts and pipes a file brought as references made native runs (in-app idea #301, decisions 3330–3335): an IfcDuctSegment
/// another program wrote (FreeCAD, a fabricator's model) draws right in 3D but has no route to edit. Each straight segment is read
/// from its own body: its axis (the direction both its end faces face, every other face along it), its section (round: the
/// diameter of the circle its corners lie on; rectangular: its width across and height up), each end's point and height above
/// its storey (level, sloped or vertical), its system (the file's IfcDistributionSystem by IfcRelAssignsToGroup, else assumed
/// from its class and said so), its ports (nested in it, as the import carried them) and what each is connected to
/// (IfcRelConnectsPorts). A body that is not a straight prism of one round or rectangular section (a bend, a transition, a hollow
/// pipe wall, a section turned about its axis) is a review item and stays a reference; so is a cable carrier, a fitting and a
/// generic IFC2X3 flow segment (not made native in this stage). A port whose other side is not in the project, or does not meet
/// the end it is on, is flagged and the segment still converts.
/// <para>
/// Applied (<c>mep.convertToRuns</c>, one undo step), each segment becomes a run in place: the same element (its GlobalId, name,
/// class, predefined type, storey, group), its Tag its mark, its property sets, type and material carried as the file wrote them
/// (its own ports and system membership now the run's: its ports keep their GlobalIds at its ends, <c>sourcePorts</c>, and the
/// connections it made stay written to IFC). Its system is a native system with the file's GlobalId and name. What the run
/// builds is measured against the file's body as the import's gate measures (CLAUDE.md, standing principles): its box within
/// 1 mm (plus the file's own faceting of a round section) and its volume within 0.5 % of the file's cylinder or box; one
/// that differs is put back as the reference it was, and said.
/// </para>
/// </summary>
public static class RunConversion
{
    public static readonly string[] SegmentClasses = ["IfcDuctSegment", "IfcPipeSegment", "IfcCableSegment", "IfcCableCarrierSegment", "IfcFlowSegment"];
    public static readonly string[] FittingClasses = ["IfcDuctFitting", "IfcPipeFitting", "IfcCableCarrierFitting", "IfcFlowFitting"];

    /// <summary>The ports a converted run keeps from its file, each at its start or its end (their GlobalIds written to IFC there).</summary>
    public const string SourcePortsKey = "sourcePorts";

    /// <summary>The most a body's corners may stray from its two end planes, or a round section's from its circle (m).</summary>
    const double Tol = 0.0005;

    // ─── What a reference says ──────────────────────────────────────────────

    /// <summary>A port the file gave an element: its GlobalId, name and flow (SOURCE, SINK, SOURCEANDSINK, NOTDEFINED).</summary>
    public sealed record SourcePort(string GlobalId, string? Name, string Flow, string ElementId);

    /// <summary>A port of a segment read: the end it is on (start, end; null: none found), what it connects to, and what is wrong with it.</summary>
    public sealed record PortLink(SourcePort Port, string? End, string? ToElement, string? ToPort, string? Problem);

    /// <summary>A section: round (its diameter) or rectangular (its width across and height up, as a run's box takes them).</summary>
    public sealed record Section(string Shape, double Diameter, double Width, double Height, int Sides)
    {
        public double Size => Shape == "round" ? Diameter : Width;
    }

    /// <summary>The system a segment is put in: the file's (its GlobalId, name, IFC type), or one assumed from its class.</summary>
    public sealed record SystemPick(string? FileId, string Name, string Service, string? Predefined, bool Assumed);

    /// <summary>
    /// One element read: a segment with its centreline (start and end, world), section, storey and system, or a fitting; its ports;
    /// what keeps it a reference (<see cref="Review"/>: not converted) and what is only said (<see cref="Notes"/>).
    /// </summary>
    public sealed record Reading(string Id, string Class, string? Name, string Kind, string? Tag, string? StoreyId, double StoreyZ,
        Vec3? Start, Vec3? End, Section? Section, SystemPick? System, List<PortLink> Ports, List<string> Review, List<string> Notes)
    {
        public int Chain { get; set; }
        public bool Convertible => Kind == "segment" && Review.Count == 0 && Start != null && End != null && Section != null && System != null;

        public JsonObject ToJson()
        {
            var o = new JsonObject
            {
                ["id"] = Id, ["class"] = Class, ["name"] = Name, ["kind"] = Kind, ["tag"] = Tag, ["storeyId"] = StoreyId, ["chain"] = Chain,
                ["status"] = Convertible ? "convert" : Kind == "segment" ? "review" : "keep",
            };
            if (Start is { } a && End is { } b)
            {
                o["start"] = V(a); o["end"] = V(b);
                o["startElevation"] = R(a.Z - StoreyZ); o["endElevation"] = R(b.Z - StoreyZ);
                var plan = (b.Xy - a.Xy).Length;
                o["length"] = R((b - a).Length);
                o["vertical"] = plan < 1e-6;
                o["slope"] = plan < 1e-6 ? null : R(Math.Abs(b.Z - a.Z) / plan);
            }
            if (Section is { } s)
            {
                o["shape"] = s.Shape;
                if (s.Shape == "round") o["diameter"] = R(s.Diameter);
                else { o["width"] = R(s.Width); o["height"] = R(s.Height); }
            }
            if (System is { } sys)
                o["system"] = new JsonObject { ["fileId"] = sys.FileId, ["name"] = sys.Name, ["service"] = sys.Service, ["predefined"] = sys.Predefined, ["assumed"] = sys.Assumed };
            o["ports"] = new JsonArray([.. Ports.Select(p => (JsonNode)new JsonObject
            {
                ["id"] = p.Port.GlobalId, ["name"] = p.Port.Name, ["flow"] = p.Port.Flow, ["end"] = p.End, ["to"] = p.ToElement, ["toPort"] = p.ToPort, ["problem"] = p.Problem,
            })]);
            o["review"] = new JsonArray([.. Review.Select(x => (JsonNode)x)]);
            o["notes"] = new JsonArray([.. Notes.Select(x => (JsonNode)x)]);
            return o;
        }
    }

    static JsonArray V(Vec3 p) => new(R(p.X), R(p.Y), R(p.Z));
    static double R(double v) => Math.Round(v, 6);

    /// <summary>Whether an element is one this reads: a reference (its body from its file) of a segment's or a fitting's class.</summary>
    public static bool Takes(Entity e) =>
        (SegmentClasses.Contains(e.Class) || FittingClasses.Contains(e.Class)) && StoredBodies.Has(e) && !Runs.IsRun(e) && !Nodes.IsNode(e);

    /// <summary>The ports an element's file gave it (as the import carried them), or a converted run's.</summary>
    public static List<SourcePort> PortsOf(Entity e)
    {
        var o = new List<SourcePort>();
        foreach (var p in (e.Attrs[IfcSource.Key]?["ports"] as JsonArray)?.OfType<JsonObject>() ?? [])
            if (p["p"] is JsonObject snap && Arg(snap, 0) is { } gid)
                o.Add(new SourcePort(gid, Arg(snap, 2), Enum(snap, 7) ?? "NOTDEFINED", e.Id));
        foreach (var p in (e.Attrs[SourcePortsKey] as JsonArray)?.OfType<JsonObject>() ?? [])
            if ((string?)p["id"] is { } gid) o.Add(new SourcePort(gid, (string?)p["name"], (string?)p["flow"] ?? "NOTDEFINED", e.Id));
        return o;
    }

    /// <summary>The connections between ports an element's file made (IfcRelConnectsPorts), by the ports' GlobalIds.</summary>
    static IEnumerable<(string A, string B)> ConnectsOf(Entity e) =>
        ((e.Attrs[IfcSource.Key]?["connects"] as JsonArray)?.OfType<JsonObject>() ?? []).Select(c => ((string?)c["a"], (string?)c["b"]))
            .Where(c => c.Item1 != null && c.Item2 != null).Select(c => (c.Item1!, c.Item2!));

    /// <summary>A snapshot's attribute as text: a quoted string decoded, else null.</summary>
    static string? Arg(JsonObject snap, int i) =>
        snap["a"] is JsonArray a && i < a.Count && a[i] is JsonValue v && (string?)v is { Length: >= 2 } t && t[0] == '\'' && t[^1] == '\'' ? StepText.Decode(t[1..^1].Replace("''", "'")) : null;

    /// <summary>A snapshot's enumeration attribute (<c>.SOURCE.</c>) without its dots.</summary>
    static string? Enum(JsonObject snap, int i) =>
        snap["a"] is JsonArray a && i < a.Count && a[i] is JsonValue v && (string?)v is { Length: >= 3 } t && t[0] == '.' && t[^1] == '.' ? t[1..^1] : null;

    /// <summary>The element's Tag as its file wrote it (attribute 8 of a distribution element), when it has one.</summary>
    static string? TagOf(Entity e) => e.Attrs[IfcSource.Key]?["e"] is JsonObject snap && Arg(snap, 7) is { Length: > 0 } t ? t : null;

    /// <summary>The system the file assigns the element to (an IfcDistributionSystem first, else an IfcSystem), when it does.</summary>
    static (string? Id, string? Name, string? Predefined, string Type)? FileSystemOf(IModelView m, Entity e)
    {
        (string? Id, string? Name, string? Predefined, string Type)? best = null;
        foreach (var g in (e.Attrs[IfcSource.Key]?["groups"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            if (m.Get((string?)g["record"] ?? "") is not { } rec || rec.Attrs[IfcCarrySnap] is not JsonObject snap) continue;
            var t = (string?)snap["t"];
            if (t is not ("IFCDISTRIBUTIONSYSTEM" or "IFCSYSTEM")) continue;
            var found = (Arg(snap, 0), Arg(snap, 2), t == "IFCDISTRIBUTIONSYSTEM" ? Enum(snap, 6) : null, t);
            if (best == null || t == "IFCDISTRIBUTIONSYSTEM" && best.Value.Type != t) best = found;
        }
        return best;
    }

    /// <summary>The key a carried record keeps its snapshot under (IfcCarry.Snap, in the IFC library this module does not reference).</summary>
    const string IfcCarrySnap = "snap";

    /// <summary>The service an IfcDistributionSystemEnum names, or null when it names none Lapin draws.</summary>
    public static string? ServiceOf(string? predefined) => predefined switch
    {
        "VENTILATION" or "AIRCONDITIONING" or "COMPRESSEDAIR" => Services.SupplyAir,
        "EXHAUST" => Services.ExtractAir,
        "HEATING" => Services.Heating,
        "DOMESTICCOLDWATER" or "WATERSUPPLY" or "CHILLEDWATER" => Services.ColdWater,
        "DOMESTICHOTWATER" => Services.HotWater,
        "WASTEWATER" or "SEWAGE" or "DRAINAGE" or "STORMWATER" or "RAINWATER" => Services.Drainage,
        "GAS" => Services.Gas,
        "FUEL" or "OIL" => Services.FuelOil,
        "FIREPROTECTION" => Services.FireWater,
        "ELECTRICAL" or "POWERGENERATION" or "LIGHTING" => Services.Electrical,
        "FIREALARM" or "SECURITY" => Services.FireAlarm,
        _ => null,
    };

    /// <summary>The service a system's name says, when its type does not: "Extract air", "Heating flow", "Cold water"…</summary>
    static string? ServiceByName(string? name)
    {
        var n = (name ?? "").ToLowerInvariant();
        if (n.Length == 0) return null;
        if (n.Contains("exhaust") || n.Contains("extract")) return Services.ExtractAir;
        if (n.Contains("supply air") || n.Contains("ventilation") || n.Contains("fresh air")) return Services.SupplyAir;
        if (n.Contains("heating")) return Services.Heating;
        if (n.Contains("hot water")) return Services.HotWater;
        if (n.Contains("cold water") || n.Contains("water supply")) return Services.ColdWater;
        if (n.Contains("drain") || n.Contains("waste") || n.Contains("sewage")) return Services.Drainage;
        if (n.Contains("gas")) return Services.Gas;
        return null;
    }

    /// <summary>The system a segment goes in: its file's (the service its type names, else its name, else its class's), or assumed from its class.</summary>
    static SystemPick PickSystem(IModelView m, Entity e, List<string> notes)
    {
        var file = FileSystemOf(m, e);
        var byClass = e.Class switch { "IfcDuctSegment" => Services.SupplyAir, "IfcCableSegment" => Services.Electrical, _ => Services.ColdWater };
        var service = ServiceOf(file?.Predefined) ?? ServiceByName(file?.Name) ?? byClass;
        // A duct carries air, a cable is electrical: a file's system of another service keeps the class's.
        if (e.Class == "IfcDuctSegment" && !Services.IsAir(service) || e.Class == "IfcCableSegment" && !Services.IsCable(service) || e.Class == "IfcPipeSegment" && (Services.IsAir(service) || Services.IsCable(service)))
        {
            notes.Add("its file's system is not one its class carries: put in its class's service");
            service = byClass;
        }
        if (file is { } f)
        {
            var assumed = ServiceOf(f.Predefined) == null && ServiceByName(f.Name) == null;
            if (assumed) notes.Add("its file's system does not say what it carries: the service is assumed from its class");
            return new SystemPick(f.Id, f.Name ?? Services.Label(service), service, f.Predefined, assumed);
        }
        notes.Add("no system in the file: put in a system of its class's service (from IFC)");
        return new SystemPick(null, $"{Services.Label(service)} (from IFC)", service, null, true);
    }

    // ─── The body read ──────────────────────────────────────────────────────

    /// <summary>A body's triangles (world), from its parts' meshes or solids.</summary>
    public static List<(Vec3 A, Vec3 B, Vec3 C)> Triangles(ElementGeometry? g)
    {
        var o = new List<(Vec3, Vec3, Vec3)>();
        foreach (var p in g?.Parts ?? [])
        {
            if (p.Mesh is { } mesh)
            {
                Vec3 P(int i) => new(mesh.Xyz[3 * i], mesh.Xyz[3 * i + 1], mesh.Xyz[3 * i + 2]);
                for (var i = 0; i + 2 < mesh.Tris.Length; i += 3) o.Add((P(mesh.Tris[i]), P(mesh.Tris[i + 1]), P(mesh.Tris[i + 2])));
            }
            else if (p.Solid.Faces.Length > 0)
                foreach (var (a, b, c) in Measure.Triangles(p.Solid)) o.Add((p.Solid.Vertices[a], p.Solid.Vertices[b], p.Solid.Vertices[c]));
        }
        return o;
    }

    /// <summary>A straight body read: its centreline (from one end face's centre to the other's) and its section; or why it is none.</summary>
    public sealed record BodyRead(Vec3 A, Vec3 B, Section? Section, string? Problem);

    /// <summary>
    /// The axis, ends and section of a straight prism of one section, from its triangles: an axis is a direction both end faces
    /// face with every corner on one of the two end planes and every other face along it (a box has three: the one whose end faces
    /// are nearest <paramref name="toward"/>, the points of what it connects to, else the longest, unless another is about as long).
    /// </summary>
    public static BodyRead Read(IReadOnlyList<(Vec3 A, Vec3 B, Vec3 C)> tris, IReadOnlyList<Vec3> toward)
    {
        var faces = new List<(Vec3 N, double Area, Vec3 A, Vec3 B, Vec3 C)>();
        foreach (var (a, b, c) in tris)
        {
            var n = Vec3.Cross(b - a, c - a);
            var area = n.Length / 2;
            if (area > 1e-12) faces.Add((n * (1 / n.Length), area, a, b, c));
        }
        if (faces.Count < 4) return new BodyRead(default, default, null, "no body");
        // The corners once each (to a micrometre).
        var seen = new HashSet<(long, long, long)>();
        var verts = new List<Vec3>();
        foreach (var f in faces)
            foreach (var p in new[] { f.A, f.B, f.C })
                if (seen.Add(((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6), (long)Math.Round(p.Z * 1e6)))) verts.Add(p);
        var origin = verts[0];
        // The directions the faces face, either way (a body stored to 0.1 mm leans its small faces a little: within 0.8°).
        var dirs = new List<Vec3>();
        foreach (var f in faces)
            if (dirs.Count < 512 && !dirs.Any(d => Math.Abs(Vec3.Dot(d, f.N)) > 1 - 1e-4)) dirs.Add(f.N);
        var axes = new List<(Vec3 D, double Lo, double Hi)>();
        // A direction with every corner on one of two planes across it, the two ends' outlines not the same: a transition.
        var twoPlanes = false;
        foreach (var d0 in dirs)
        {
            double lo0 = double.MaxValue, hi0 = double.MinValue;
            foreach (var v in verts) { var t = Vec3.Dot(v - origin, d0); lo0 = Math.Min(lo0, t); hi0 = Math.Max(hi0, t); }
            if (hi0 - lo0 < 1e-4) continue;
            var mid0 = (lo0 + hi0) / 2;
            var lows = verts.Where(v => Vec3.Dot(v - origin, d0) < mid0).ToList();
            var highs = verts.Where(v => Vec3.Dot(v - origin, d0) >= mid0).ToList();
            if (lows.Count < 3 || highs.Count < 3) continue;
            // The axis from one end's corners' middle to the other's: exact for a prism whatever its faces lean.
            var shift = Centroid(highs) - Centroid(lows);
            var d = shift.Normalized();
            if (Vec3.Dot(d, d0) < 0.99) continue;
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (var v in verts) { var t = Vec3.Dot(v - origin, d); lo = Math.Min(lo, t); hi = Math.Max(hi, t); }
            if (verts.Any(v => { var t = Vec3.Dot(v - origin, d); return Math.Min(Math.Abs(t - lo), Math.Abs(t - hi)) > Tol; })) continue;
            if (axes.Any(x => Math.Abs(Vec3.Dot(x.D, d)) > 1 - 1e-4)) continue;
            // A prism: each corner of one end has one at the other, moved along the axis.
            if (Congruent(lows, highs, shift) && Congruent(highs, lows, -shift)) axes.Add((d, lo, hi));
            else twoPlanes = true;
        }
        const string Tapered = "tapered: its ends are of two sizes (a transition)";
        if (axes.Count == 0)
            return new BodyRead(default, default, null, twoPlanes ? Tapered : "not a straight body of one section (a bend, a fitting's shape)");
        // The axis: toward what it connects to, else the longest when it is clearly so.
        (Vec3 D, double Lo, double Hi) axis;
        if (toward.Count > 0)
        {
            // The end faces' middles nearest what it joins (the body's middle moved to each end plane).
            var mid = Centroid(verts);
            axis = axes.MinBy(x =>
            {
                var t = Vec3.Dot(mid - origin, x.D);
                Vec3 lo = mid + x.D * (x.Lo - t), hi = mid + x.D * (x.Hi - t);
                return toward.Sum(p => Math.Min((p - lo).Length, (p - hi).Length));
            });
        }
        else
        {
            var sorted = axes.OrderByDescending(x => x.Hi - x.Lo).ToList();
            if (sorted.Count > 1 && sorted[1].Hi - sorted[1].Lo > 0.85 * (sorted[0].Hi - sorted[0].Lo))
                return new BodyRead(default, default, null, "too short to tell which way it runs (connect it to what it joins, or convert it by hand)");
            axis = sorted[0];
        }
        var (D, Lo, Hi) = axis;
        bool OnLo(Vec3 v) => Math.Abs(Vec3.Dot(v - origin, D) - Lo) <= Tol;
        var cap = verts.Where(OnLo).ToList();
        var capArea = faces.Where(f => OnLo(f.A) && OnLo(f.B) && OnLo(f.C)).Sum(f => f.Area);
        // The sides' directions (the faces from one end to the other): two, a rectangle; many, round.
        var sides = new List<Vec3>();
        foreach (var f in faces.Where(f => !(OnLo(f.A) && OnLo(f.B) && OnLo(f.C)) && Math.Abs(Vec3.Dot(f.N, D)) < 0.01))
            if (!sides.Any(s => Math.Abs(Vec3.Dot(s, f.N)) > 1 - 1e-4)) sides.Add(f.N);
        Vec3 Plane(Vec3 v) => v - D * (Vec3.Dot(v - origin, D) - Lo);
        if (sides.Count == 2)
        {
            // As a run's box stands (Pipes.Box): its width across in plan, level, its height square to it and the axis.
            var across = Across(D);
            var up = Vec3.Cross(D, across).Normalized();
            if (up.Z < 0) up = -up;
            var xs = cap.Select(v => Vec3.Dot(v - origin, across)).ToList();
            var ys = cap.Select(v => Vec3.Dot(v - origin, up)).ToList();
            double x0 = xs.Min(), x1 = xs.Max(), y0 = ys.Min(), y1 = ys.Max();
            var aligned = xs.All(x => Math.Min(x - x0, x1 - x) <= Tol) && ys.All(y => Math.Min(y - y0, y1 - y) <= Tol);
            var centre = Plane(origin + across * ((x0 + x1) / 2) + up * ((y0 + y1) / 2));
            var start = centre;
            var end = centre + D * (Hi - Lo);
            // Its own sides' extents, for its area whichever way it is turned.
            var (a, b) = (sides[0], Vec3.Cross(D, sides[0]).Normalized());
            var wa = cap.Max(v => Vec3.Dot(v - origin, a)) - cap.Min(v => Vec3.Dot(v - origin, a));
            var wb = cap.Max(v => Vec3.Dot(v - origin, b)) - cap.Min(v => Vec3.Dot(v - origin, b));
            if (capArea < 0.98 * wa * wb) return new BodyRead(start, end, null, "hollow: a duct's walls drawn round an empty inside (a run is drawn solid)");
            if (!aligned) return new BodyRead(start, end, null, "rectangular, turned about its axis (a run's box stands level)");
            return new BodyRead(start, end, new Section("rectangular", 0, Mm4(x1 - x0), Mm4(y1 - y0), 4), null);
        }
        if (sides.Count >= 6)
        {
            var (u, w) = VecMath.PlaneBasis(D);
            var pts = cap.Select(v => new Vec2(Vec3.Dot(v - origin, u), Vec3.Dot(v - origin, w))).ToList();
            if (FitCircle(pts) is not { } fit) return new BodyRead(default, default, null, twoPlanes ? Tapered : "not a round or rectangular section");
            var c = fit.Centre;
            var radii = pts.Select(p => (p - c).Length).ToList();
            var r = radii.Max();
            var spread = Math.Max(Tol, r * 0.01);
            var outer = radii.Where(x => x > r - spread).ToList();
            var inner = radii.Where(x => x <= r - spread && x > Tol).ToList();
            var start = Plane(origin + u * c.X + w * c.Y);
            var end = start + D * (Hi - Lo);
            if (inner.Count >= 3) return new BodyRead(start, end, null, "hollow: a pipe wall round an empty inside (a run is drawn solid)");
            if (outer.Max() - outer.Min() > spread) return new BodyRead(default, default, null, twoPlanes ? Tapered : "not a round or rectangular section");
            return new BodyRead(start, end, new Section("round", Mm4(2 * r), Mm4(2 * r), Mm4(2 * r), outer.Count), null);
        }
        return new BodyRead(default, default, null, twoPlanes ? Tapered : "not a round or rectangular section");
    }

    /// <summary>A size to a tenth of a millimetre, as a reference's body is stored.</summary>
    static double Mm4(double v) => Math.Round(v, 4);

    static Vec3 Centroid(IReadOnlyList<Vec3> pts) => pts.Aggregate(Vec3.Zero, (acc, v) => acc + v) * (1.0 / pts.Count);

    /// <summary>Whether each point of <paramref name="from"/>, moved by <paramref name="by"/>, lands on one of <paramref name="to"/> (within the tolerance).</summary>
    static bool Congruent(IReadOnlyList<Vec3> from, IReadOnlyList<Vec3> to, Vec3 by)
    {
        const double Cell = 0.002;
        static (long, long, long) Key(Vec3 p) => ((long)Math.Floor(p.X / Cell), (long)Math.Floor(p.Y / Cell), (long)Math.Floor(p.Z / Cell));
        var grid = new Dictionary<(long, long, long), List<Vec3>>();
        foreach (var p in to) { var k = Key(p); (grid.TryGetValue(k, out var l) ? l : grid[k] = []).Add(p); }
        foreach (var p in from)
        {
            var q = p + by;
            var (kx, ky, kz) = Key(q);
            var found = false;
            for (var i = -1; i <= 1 && !found; i++)
                for (var j = -1; j <= 1 && !found; j++)
                    for (var k = -1; k <= 1 && !found; k++)
                        if (grid.TryGetValue((kx + i, ky + j, kz + k), out var l) && l.Any(x => (x - q).Length <= 2 * Tol)) found = true;
            if (!found) return false;
        }
        return true;
    }

    /// <summary>Across a run's box (as <see cref="Pipes.Box"/> lays it): level, square to its direction in plan; along x for a vertical one.</summary>
    static Vec3 Across(Vec3 d)
    {
        var flat = new Vec3(d.X, d.Y, 0);
        return flat.Length > 1e-9 ? Vec3.Cross(Vec3.UnitZ, flat).Normalized() : new Vec3(1, 0, 0);
    }

    /// <summary>The circle through points (least squares, about their middle), when there are three or more not in line.</summary>
    static (Vec2 Centre, double Radius)? FitCircle(IReadOnlyList<Vec2> pts)
    {
        if (pts.Count < 3) return null;
        var mx = pts.Average(p => p.X); var my = pts.Average(p => p.Y);
        double suu = 0, svv = 0, suv = 0, suuu = 0, svvv = 0, suvv = 0, svuu = 0;
        foreach (var p in pts)
        {
            double x = p.X - mx, y = p.Y - my;
            suu += x * x; svv += y * y; suv += x * y; suuu += x * x * x; svvv += y * y * y; suvv += x * y * y; svuu += y * x * x;
        }
        var det = suu * svv - suv * suv;
        if (Math.Abs(det) < 1e-18) return null;
        double bu = (suuu + suvv) / 2, bv = (svvv + svuu) / 2;
        var uc = (bu * svv - bv * suv) / det;
        var vc = (suu * bv - suv * bu) / det;
        var centre = new Vec2(uc + mx, vc + my);
        return (centre, pts.Average(p => (p - centre).Length));
    }

    // ─── Reading the elements ───────────────────────────────────────────────

    /// <summary>
    /// The elements read (the ones named, else every reference this takes), with their chains: those joined through their ports
    /// share a chain number (1, 2…), in the order met.
    /// </summary>
    public static List<Reading> ReadAll(IModelView m, Func<string, ElementGeometry?> geometry, IEnumerable<string>? ids)
    {
        var chosen = (ids?.Select(m.Get).OfType<Entity>() ?? SegmentClasses.Concat(FittingClasses).SelectMany(m.OfClass)).Where(Takes).DistinctBy(e => e.Id).ToList();
        // Every port the model knows (references' and converted runs'), and the connections between them, both ways.
        var portOwner = new Dictionary<string, SourcePort>();
        var links = new Dictionary<string, List<string>>();
        foreach (var e in m.Entities)
        {
            if (e.Attrs[IfcSource.Key] is not JsonObject && e.Attrs[SourcePortsKey] is not JsonArray) continue;
            foreach (var p in PortsOf(e)) portOwner.TryAdd(p.GlobalId, p);
            foreach (var (a, b) in ConnectsOf(e))
            {
                (links.TryGetValue(a, out var la) ? la : links[a] = []).Add(b);
                (links.TryGetValue(b, out var lb) ? lb : links[b] = []).Add(a);
            }
        }
        var pointsOf = new Dictionary<string, List<Vec3>>();
        List<Vec3> PointsOf(string id)
        {
            if (pointsOf.TryGetValue(id, out var known)) return known;
            var o = new List<Vec3>();
            if (m.Get(id) is { } x && Runs.IsRun(x)) { var line = Runs.Centreline(m, x, Runs.SettingOf(m, x), out _); if (line.Count > 0) { o.Add(line[0]); o.Add(line[^1]); } }
            else foreach (var (a, b, c) in Triangles(geometry(id))) { o.Add(a); o.Add(b); o.Add(c); }
            return pointsOf[id] = o;
        }
        static double Nearest(IReadOnlyList<Vec3> pts, Vec3 p) => pts.Count == 0 ? double.PositiveInfinity : pts.Min(q => (q - p).Length);

        var readings = new List<Reading>();
        foreach (var e in chosen)
        {
            var review = new List<string>();
            var notes = new List<string>();
            var storey = Spatial.StoreyOf(m, e.Id);
            var sz = storey?.Num("elevation") ?? 0;
            var isSegment = SegmentClasses.Contains(e.Class);
            var ports = PortsOf(e);
            // What each port connects to.
            var linked = ports.Select(p =>
            {
                var other = links.GetValueOrDefault(p.GlobalId)?.FirstOrDefault(o => o != p.GlobalId);
                var to = other != null && portOwner.TryGetValue(other, out var op) && m.Get(op.ElementId) != null ? op : null;
                var problem = other == null ? null : to == null ? "is connected to a port that is not in the project" : null;
                return new PortLink(p, null, to?.ElementId, other, problem);
            }).ToList();
            if (!isSegment)
            {
                notes.Add("a fitting stays a reference in this stage: the runs' ends stay connected to its ports in IFC");
                readings.Add(new Reading(e.Id, e.Class, e.Name, "fitting", TagOf(e), storey?.Id, sz, null, null, null, null, linked, review, notes));
                continue;
            }
            if (storey == null) review.Add("on no storey");
            if (e.Class == "IfcCableCarrierSegment") review.Add("a cable carrier: made native by its own tool (Cable tray), not converted in this stage");
            if (e.Class == "IfcFlowSegment") review.Add("an IFC2X3 flow segment: its class does not say whether it is a duct, a pipe or a cable");
            if (ports.Count > 2) review.Add("more than two ports: a segment with a branch is a fitting");
            var toward = linked.Where(l => l.ToElement != null).SelectMany(l => PointsOf(l.ToElement!)).ToList();
            var body = Read(Triangles(geometry(e.Id)), toward);
            if (body.Problem != null) review.Add(body.Problem);
            // Its ends to a tenth of a millimetre, as its body was stored.
            static Vec3 Snap(Vec3 p) => new(Mm4(p.X), Mm4(p.Y), Mm4(p.Z));
            Vec3? start = body.Section != null ? Snap(body.A) : null, end = body.Section != null ? Snap(body.B) : null;
            if (start is { } a0 && end is { } b0)
            {
                // Each linked port at the end nearer what it connects to; the others at the ends left.
                var size = body.Section!.Size;
                var ends = new string?[linked.Count];
                var order = Enumerable.Range(0, linked.Count).Where(i => linked[i].ToElement != null)
                    .Select(i => (I: i, DA: Nearest(PointsOf(linked[i].ToElement!), a0), DB: Nearest(PointsOf(linked[i].ToElement!), b0)))
                    .OrderByDescending(x => Math.Abs(x.DA - x.DB)).ToList();
                foreach (var (i, da, db) in order)
                {
                    var want = da <= db ? "start" : "end";
                    if (ends.Contains(want)) want = want == "start" ? "end" : "start";
                    ends[i] = want;
                    if (Math.Min(da, db) > Math.Max(0.05, 1.5 * size)) linked[i] = linked[i] with { Problem = "does not meet what it is connected to" };
                }
                for (var i = 0; i < linked.Count; i++)
                {
                    if (ends[i] != null) continue;
                    var free = new[] { "start", "end" }.Where(x => !ends.Contains(x)).ToList();
                    if (free.Count == 0) break;
                    // A port the flow enters by is the run's start (as Lapin's runs write theirs: start SINK, end SOURCE).
                    ends[i] = free.Count == 1 ? free[0] : linked[i].Port.Flow == "SOURCE" ? "end" : "start";
                }
                linked = [.. linked.Select((l, i) => l with { End = ends[i] })];
            }
            var system = review.Count == 0 ? PickSystem(m, e, notes) : null;
            if (start is { } s0 && end is { } e0)
            {
                // The run starts where the flow enters: a SINK port at its end, or a SOURCE at its start, turns it round; with no port
                // that says, a drain starts at its higher end (it falls from there).
                var flowWrong = linked.Any(l => l.End == "end" && l.Port.Flow == "SINK" || l.End == "start" && l.Port.Flow == "SOURCE");
                var flowSays = linked.Any(l => l.End != null && l.Port.Flow is "SINK" or "SOURCE");
                if (flowWrong || !flowSays && system?.Service == Services.Drainage && e0.Z > s0.Z + 1e-6)
                {
                    (start, end) = (end, start);
                    linked = [.. linked.Select(l => l with { End = l.End == "start" ? "end" : l.End == "end" ? "start" : null })];
                }
            }
            foreach (var l in linked.Where(l => l.Problem != null)) if (!notes.Contains("a port " + l.Problem)) notes.Add("a port " + l.Problem);
            readings.Add(new Reading(e.Id, e.Class, e.Name, "segment", TagOf(e), storey?.Id, sz, start, end, body.Section, system, linked, review, notes));
        }
        // Chains: what is joined through its ports, in the order met.
        var byId = readings.ToDictionary(r => r.Id);
        var chain = 0;
        foreach (var r in readings)
        {
            if (r.Chain != 0) continue;
            chain++;
            var stack = new Stack<Reading>([r]);
            while (stack.Count > 0)
            {
                var x = stack.Pop();
                if (x.Chain != 0) continue;
                x.Chain = chain;
                foreach (var l in x.Ports)
                    if (l.ToElement != null && byId.TryGetValue(l.ToElement, out var y) && y.Chain == 0) stack.Push(y);
                // A port connected from the other side only (its connection carried by the other element) joins too.
                foreach (var y in readings.Where(y => y.Chain == 0 && y.Ports.Any(p => p.ToElement == x.Id))) stack.Push(y);
            }
        }
        return readings;
    }

    // ─── The preview and the conversion ─────────────────────────────────────

    static List<string>? Ids(JsonObject a) => (a["ids"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToList() is { Count: > 0 } l ? l : null;

    /// <summary>What a conversion would do: every element read, its chain, and the counts.</summary>
    public static JsonObject Preview(IQueryContext q, JsonObject a)
    {
        var all = ReadAll(q.Model, q.Geometry, Ids(a));
        return new JsonObject
        {
            ["items"] = new JsonArray([.. all.OrderBy(r => r.Chain).Select(r => (JsonNode)r.ToJson())]),
            ["convert"] = all.Count(r => r.Convertible),
            ["review"] = all.Count(r => r.Kind == "segment" && !r.Convertible),
            ["fittings"] = all.Count(r => r.Kind == "fitting"),
            ["flagged"] = all.Count(r => r.Notes.Count > 0 && r.Convertible),
            ["chains"] = all.Select(r => r.Chain).Distinct().Count(),
        };
    }

    /// <summary>
    /// The segments read as convertible made native runs, in one step; each measured against its file's body and put back as the
    /// reference it was when it differs. <c>systemId</c> puts them all in one native system instead of their file's.
    /// </summary>
    public static JsonObject Apply(ICommandContext ctx, JsonObject a)
    {
        var readings = ReadAll(ctx.Model, ctx.Query.Geometry, Ids(a));
        var into = (string?)a["systemId"] is { } sid ? Systems.Require(ctx.Model, sid) : null;
        var converted = new JsonArray();
        var kept = new JsonArray();
        var systems = new Dictionary<string, string>();
        var circuits = new Dictionary<string, string>();
        foreach (var r in readings)
        {
            if (!r.Convertible)
            {
                if (r.Kind == "segment") kept.Add((JsonNode)new JsonObject { ["id"] = r.Id, ["name"] = r.Name, ["reason"] = r.Review.FirstOrDefault(), ["review"] = new JsonArray([.. r.Review.Select(x => (JsonNode)x)]) });
                continue;
            }
            var before = ctx.Model.Get(r.Id)!;
            var file = Triangles(ctx.Query.Geometry(r.Id));
            var system = into ?? SystemFor(ctx, r.System!, systems);
            // Its predefined type as its file gave it (RIGIDSEGMENT, FLEXIBLESEGMENT…), a run's rigid one when none.
            var fileType = before.Attrs[IfcSource.Key]?["e"] is JsonObject snap ? Enum(snap, 8) : null;
            var predefined = before.PredefinedType ?? (fileType is { } pt && pt != "NOTDEFINED" ? pt : "RIGIDSEGMENT");
            ctx.Replace(before.With(attrs: RunAttrs(before, r, system), predefinedType: predefined));
            var after = ctx.Model.Get(r.Id)!;
            var check = Gauge(file, Triangles(Runs.Geometry(after, ctx.Model)), r.Section!);
            if (check.Problem != null)
            {
                ctx.Replace(before);
                kept.Add((JsonNode)new JsonObject { ["id"] = r.Id, ["name"] = r.Name, ["reason"] = "differs from the file's body", ["detail"] = check.Problem, ["fidelity"] = check.ToJson() });
                continue;
            }
            // The circuits its file assigns it to (IfcDistributionCircuit, decision 3700): records of the run's electrical system, the file's GlobalIds kept.
            if (Systems.Service(system) == Services.Electrical)
            {
                var carried = FileCircuitsOf(ctx.Model, before).Select(fc => CircuitFor(ctx, fc, system, circuits).Id).ToList();
                if (carried.Count > 0) Circuits.Assign(ctx, ctx.Model.Get(carried[0])!, [r.Id]);
                foreach (var c in carried.Skip(1)) Circuits.Assign(ctx, ctx.Model.Get(c)!, [r.Id]);
            }
            converted.Add((JsonNode)new JsonObject { ["id"] = r.Id, ["name"] = r.Name, ["systemId"] = system.Id, ["fidelity"] = check.ToJson(), ["notes"] = new JsonArray([.. r.Notes.Select(n => (JsonNode)n)]) });
        }
        // The systems made that took nothing (every segment put back) go again.
        foreach (var id in systems.Values)
            if (ctx.Model.Get(id) is { } s && !Runs.Of(ctx.Model, id).Any() && s.Attrs["fromIfc"] is JsonValue) ctx.Remove(id);
        return new JsonObject { ["converted"] = converted, ["kept"] = kept, ["count"] = converted.Count };
    }

    /// <summary>The IfcDistributionCircuits a file assigns an element to: their GlobalIds, names and predefined types.</summary>
    static List<(string? Id, string Name, string? Predefined)> FileCircuitsOf(IModelView m, Entity e)
    {
        var o = new List<(string?, string, string?)>();
        foreach (var g in (e.Attrs[IfcSource.Key]?["groups"] as JsonArray)?.OfType<JsonObject>() ?? [])
            if (m.Get((string?)g["record"] ?? "") is { } rec && rec.Attrs[IfcCarrySnap] is JsonObject snap && (string?)snap["t"] == "IFCDISTRIBUTIONCIRCUIT")
                o.Add((Arg(snap, 0), Arg(snap, 2) ?? "", Enum(snap, 6)));
        return o;
    }

    /// <summary>The circuit record for a file's: one with its GlobalId, else one of its name in the system, else made (with its GlobalId when free; LIGHTING: a lighting circuit).</summary>
    static Entity CircuitFor(ICommandContext ctx, (string? Id, string Name, string? Predefined) fc, Entity system, Dictionary<string, string> made)
    {
        var key = fc.Id ?? "name:" + fc.Name + "/" + system.Id;
        if (made.TryGetValue(key, out var known) && ctx.Model.Get(known) is { } k) return k;
        var existing = (fc.Id != null && ctx.Model.Get(fc.Id) is { Class: Circuits.Class } byId ? byId : null)
            ?? Circuits.All(ctx.Model).FirstOrDefault(c => fc.Name.Length > 0 && c.Name == fc.Name && c.Str("systemId") == system.Id);
        if (existing == null)
        {
            var id = fc.Id is { } fid && GlobalId.IsValid(fid) && ctx.Model.Get(fid) == null ? fid : null;
            existing = Circuits.Create(ctx, system, fc.Name, null, id);
            if (fc.Predefined == "LIGHTING")
            {
                var attrs = existing.CloneAttrs();
                attrs["use"] = ElectricalCalc.Lighting;
                ctx.Replace(existing.With(attrs: attrs));
            }
        }
        made[key] = existing.Id;
        return ctx.Model.Get(existing.Id)!;
    }

    /// <summary>The native system for a file's: one with its GlobalId, else one of its name and service, else made (with its GlobalId when free).</summary>
    static Entity SystemFor(ICommandContext ctx, SystemPick pick, Dictionary<string, string> made)
    {
        var key = pick.FileId ?? "name:" + pick.Name + "/" + pick.Service;
        if (made.TryGetValue(key, out var known) && ctx.Model.Get(known) is { } k) return k;
        var existing = (pick.FileId != null ? ctx.Model.Get(pick.FileId) is { Class: Systems.Class } byId ? byId : null : null)
            ?? Systems.All(ctx.Model).FirstOrDefault(s => s.Name == pick.Name && Systems.Service(s) == pick.Service);
        if (existing != null) return existing;
        var id = pick.FileId is { } fid && GlobalId.IsValid(fid) && ctx.Model.Get(fid) == null ? fid : null;
        var system = Systems.Create(ctx, pick.Service, pick.Name, null, id);
        var attrs = system.CloneAttrs();
        attrs["fromIfc"] = true;
        if (pick.Predefined != null) attrs["ifcPredefined"] = pick.Predefined;
        ctx.Replace(system.With(attrs: attrs));
        made[key] = system.Id;
        return ctx.Model.Get(system.Id)!;
    }

    /// <summary>The attributes not carried into the run: the stored body and what only a reference keeps.</summary>
    static readonly string[] Dropped =
    [
        StoredBodies.Key, StoredBodies.BodyOf, StoredBodies.XfKey, .. StoredBodies.ExportOnly, StoredBodies.CutsKey, Plan2d.Key, ReferenceQuantities.Key,
        ReferenceLayers.AxisKey, ReferenceLayers.PartOfKey, "reference", "shape", "ifcClass",
    ];

    /// <summary>The reference's attributes made a run's: its route, size, system and ports; what its file said of it kept.</summary>
    static JsonObject RunAttrs(Entity e, Reading r, Entity system)
    {
        var attrs = e.CloneAttrs();
        foreach (var k in Dropped) attrs.Remove(k);
        // Its own ports and system are the run's now (written at its ends, its system the native one); its connections stay as the file made them.
        if (attrs[IfcSource.Key] is JsonObject src) { src.Remove("ports"); src.Remove("groups"); }
        var (a, b) = (r.Start!.Value, r.End!.Value);
        attrs["systemId"] = system.Id;
        attrs["points"] = Runs.J([a.Xy, b.Xy]);
        attrs["levels"] = new JsonArray(Math.Round(a.Z - r.StoreyZ, 6), Math.Round(b.Z - r.StoreyZ, 6));
        attrs["elevation"] = Math.Round(a.Z - r.StoreyZ, 6);
        attrs["size"] = Math.Round(r.Section!.Size, 6);
        if (r.Section.Shape == "rectangular") attrs["height"] = Math.Round(r.Section.Height, 6);
        attrs["pair"] = false;
        // No insulation of its own: the file's body is the bare segment (a wrap the file has is its own IfcCovering), so its native
        // system's default insulation (decision 3710) must not grow it; the user may give it one afterwards.
        attrs["insulation"] = 0;
        if (r.Tag is { } tag && attrs["mark"] == null) attrs["mark"] = tag;
        var ports = r.Ports.Where(p => p.End != null).Select(p => (JsonNode)new JsonObject { ["id"] = p.Port.GlobalId, ["name"] = p.Port.Name, ["flow"] = p.Port.Flow, ["end"] = p.End }).ToArray();
        if (ports.Length > 0) attrs[SourcePortsKey] = new JsonArray(ports);
        return attrs;
    }

    /// <summary>The GlobalId of the file's port a converted run keeps at an end, when it has one.</summary>
    public static string? PortAt(Entity run, string end) =>
        (run.Attrs[SourcePortsKey] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(p => (string?)p["end"] == end) is { } p && (string?)p["id"] is { } id && GlobalId.IsValid(id) ? id : null;

    // ─── Fidelity ───────────────────────────────────────────────────────────

    /// <summary>A run measured against its file's body: the volumes (m³), their difference as the gate counts it, the boxes' furthest side, and why it fails.</summary>
    public sealed record Check(double FileVolume, double NativeVolume, double Volume, double BoxMm, string? Problem)
    {
        public JsonObject ToJson() => new()
        {
            ["fileM3"] = Math.Round(FileVolume, 9), ["nativeM3"] = Math.Round(NativeVolume, 9), ["volume"] = Math.Round(Volume, 6), ["boxMm"] = Math.Round(BoxMm, 2), ["pass"] = Problem == null,
        };
    }

    /// <summary>
    /// The gate's measures (docs/spec-ifc.md, Poarta de fidelitate) for a run made of a straight body: the boxes within 1 mm on every
    /// side and the volumes within 0.5 %. A round section is a circle both draw by their own facets: its sides may differ by the file's
    /// facets' sagitta more, and the volume is compared as the two circles' (the native ring's area to the file's ring's).
    /// </summary>
    public static Check Gauge(IReadOnlyList<(Vec3 A, Vec3 B, Vec3 C)> file, IReadOnlyList<(Vec3 A, Vec3 B, Vec3 C)> native, Section section)
    {
        if (file.Count == 0 || native.Count == 0) return new Check(0, 0, 0, 0, "nothing to measure");
        static (Vec3 Lo, Vec3 Hi) Box(IReadOnlyList<(Vec3 A, Vec3 B, Vec3 C)> t)
        {
            var all = t.SelectMany(x => new[] { x.A, x.B, x.C }).ToList();
            return (new Vec3(all.Min(p => p.X), all.Min(p => p.Y), all.Min(p => p.Z)), new Vec3(all.Max(p => p.X), all.Max(p => p.Y), all.Max(p => p.Z)));
        }
        static double Volume(IReadOnlyList<(Vec3 A, Vec3 B, Vec3 C)> t, Vec3 o) => Math.Abs(t.Sum(x => Vec3.Dot(x.A - o, Vec3.Cross(x.B - o, x.C - o))) / 6);
        var (fl, fh) = Box(file);
        var (nl, nh) = Box(native);
        var fv = Volume(file, fl);
        var nv = Volume(native, fl);
        var boxMm = new[] { nl.X - fl.X, nl.Y - fl.Y, nl.Z - fl.Z, nh.X - fh.X, nh.Y - fh.Y, nh.Z - fh.Z }.Max(Math.Abs) * 1000;
        double allowedMm = 1, expected = 0;
        if (section.Shape == "round" && section.Sides >= 3)
        {
            var r = section.Diameter / 2;
            static double Ratio(int n) => n / (2 * Math.PI) * Math.Sin(2 * Math.PI / n);
            allowedMm += r * (1 - Math.Cos(Math.PI / section.Sides)) * 1000 + r * (1 - Math.Cos(Math.PI / Chords.Circle(r))) * 1000;
            expected = Ratio(Chords.Circle(r)) / Ratio(section.Sides) - 1;
        }
        var rel = fv > 1e-12 ? (nv - fv) / fv : 0;
        var problems = new List<string>();
        if (Math.Abs(rel - expected) > 0.005) problems.Add($"volume {(rel > 0 ? "+" : "")}{rel * 100:0.##} %");
        if (boxMm > allowedMm) problems.Add($"box {boxMm:0.#} mm");
        return new Check(fv, nv, rel, boxMm, problems.Count > 0 ? string.Join(", ", problems) : null);
    }

    public static void Register(IModuleRegistry r)
    {
        // What converting ducts, pipes and cables a file brought as references would do (in-app idea #301): each one read, its chain, what keeps it a reference.
        r.Query("convertPreview", (q, a) => Preview(q, a));
        // The convertible ones made native runs, one step; `ids` (else all), `systemId` (else their file's systems).
        r.Command("convertToRuns", "Convert to MEP runs", (ctx, a) => Apply(ctx, a));
        r.Service<IProjectUpgrade>(new ConvertedRunsInsulationUpgrade());
    }

    /// <summary>A run converted from an IFC segment: it carries what its file said of it, or the file's ports.</summary>
    public static bool IsConverted(Entity run) => run.Attrs[IfcSource.Key] is JsonObject || run.Attrs[SourcePortsKey] is JsonArray;
}

/// <summary>
/// Runs converted from IFC before runs had insulation (decision 3710) kept as their files made them: each one with no insulation of
/// its own is given 0, so its native system's default insulation does not grow it when the project opens. Nothing to do once done.
/// </summary>
public sealed class ConvertedRunsInsulationUpgrade : IProjectUpgrade
{
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        static bool Bare(Entity e) => Runs.IsRun(e) && RunConversion.IsConverted(e) && e.Attrs["insulation"] == null;
        if (!entities.Any(Bare)) return (entities, relations);
        return ([.. entities.Select(e =>
        {
            if (!Bare(e)) return e;
            var a = e.CloneAttrs();
            a["insulation"] = 0;
            return e.With(attrs: a);
        })], relations);
    }
}
