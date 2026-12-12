using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Driving bodies and the panels made from their faces (decisions 3180–3184, docs/plan-studio-furniture-panels.md; forum topics 491
/// and 493).
///
/// <para><b>A driving body</b> is a body of a part's definition with <c>mode: "driving"</c>: built as any extrusion, but a reference
/// volume the furniture is built round, never a body of the part (no quantities, IFC, part list or volume), drawn as a ghost with a
/// triangle on its front face pointing up. Its faces are named by where they come from, so they follow the parameters: <c>start</c>
/// and <c>end</c> (the extrusion's two ends) and <c>side:k</c> (the side over edge k of its outline), each labelled by the way it
/// faces in the part's frame (Left −X, Right +X, Front −Y, Back +Y, Bottom −Z, Top +Z) or by its place.</para>
///
/// <para><b>A panel</b> is a body <c>{op: "panel", face, from?, thickness, align, shift, limits, insets}</c>: the driving body cut by a
/// plane parallel to the face <c>shift</c> inward (0: the face itself), clipped by the panels it is limited by (each one's slab, the
/// side the panel stands on kept: a butt joint, the limiting panel running past), each edge moved in by its side's inset (left,
/// right, front, back, bottom, top: the way the edge faces in the part's frame), then given its thickness inside the face, outside
/// it or centred on it. Every number may be a formula of the part's parameters, so a panel follows its driving body. A panel is a
/// real body: material, grain, part type, IFC, quantities and the part list as every body. A panel whose face is gone is passed over
/// and named under Problems, the rest of the part built.</para>
/// </summary>
public static class PartPanels
{
    public const string Op = "panel";
    /// <summary>A body's mode: the driving body.</summary>
    public const string Driving = "driving";
    /// <summary>The key a driving body has among a placed part's geometry parts, before its name.</summary>
    public const string KeyPrefix = "driving:";
    /// <summary>The colour a driving body's ghost is drawn in.</summary>
    public const string Color = "#2f7ad1";
    public const double DefaultThickness = 0.018;
    public static readonly string[] Aligns = ["inside", "outside", "centre"];
    public static readonly string[] Sides = ["left", "right", "front", "back", "bottom", "top"];
    /// <summary>A panel's own fields (its thickness is among the body numbers).</summary>
    public static readonly string[] Keys = ["face", "from", "align", "shift", "limits", "insets"];

    public static bool Is(JsonObject b) => (string?)b["op"] == Op;
    public static bool IsDriving(JsonObject b) => (string?)b["mode"] == Driving;
    internal static bool IsDrivingPart(GeometryPart p) => p.Key?.StartsWith(KeyPrefix, StringComparison.Ordinal) == true;

    /// <summary>A face of a driving body in the part's frame: its outline and the way it faces, out of the body.</summary>
    public sealed record Face(string Body, string Key, string Label, Vec3 Normal, IReadOnlyList<Vec3> Outline)
    {
        public Vec3 Centre => Outline.Aggregate(Vec3.Zero, (a, p) => a + p) * (1.0 / Outline.Count);
    }

    /// <summary>A driving body as the prism it is: its outline counter-clockwise in its plane's (u, v), pushed along n from s0 to s1.</summary>
    sealed record Prismatic(string Name, List<Vec2> Ring, Vec3 Off, Vec3 U, Vec3 V, Vec3 N, double S0, double S1)
    {
        public Vec3 At(Vec2 p, double s) => Off + U * p.X + V * p.Y + N * s;
    }

    static IEnumerable<(string Name, JsonObject Body)> Named(JsonObject def) =>
        (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Select((b, i) => (Parts.BodyName(b, i + 1), b));

    static Prismatic PrismOf(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        if (((string?)b["op"] ?? "extrude") != "extrude" || PartSubD.Is(b))
            throw new CommandException($"{name}: a driving body is an extrusion (a revolved, swept or lofted one is not read yet).");
        foreach (var k in new[] { "taper", "twist" })
            if (b[k] != null && Parts.Eval(b[k], values, $"{name}'s {k}") != 0) throw new CommandException($"{name}: a driving body has no {k}.");
        var (outlines, plane, off, _) = PartBodies.Source(def, b, values, name);
        var ring = outlines.FirstOrDefault().Outer is { Count: >= 3 } r ? r : throw new CommandException($"{name} has no closed outline.");
        if (Polygon2.SignedArea(ring) < 0) ring = [.. Enumerable.Reverse(ring)];
        var depth = Parts.Eval(b["depth"], values, $"{name}'s depth");
        if (Math.Abs(depth) < 1e-9) throw new CommandException($"{name} has no depth.");
        var start = b["symmetric"] is JsonValue sv && sv.TryGetValue<bool>(out var sym) && sym ? -depth / 2 : 0;
        var (u, v, n) = Parts.Frame(plane);
        return new Prismatic(name, ring, off, u, v, n, start, start + depth);
    }

    /// <summary>Where a direction faces in the part's frame, or null when it is none of the six.</summary>
    public static string? Facing(Vec3 n) =>
        Math.Abs(n.X) > 0.99 ? (n.X < 0 ? "Left" : "Right") : Math.Abs(n.Y) > 0.99 ? (n.Y < 0 ? "Front" : "Back") : Math.Abs(n.Z) > 0.99 ? (n.Z < 0 ? "Bottom" : "Top") : null;

    static List<Face> FacesOf(Prismatic p)
    {
        var sg = Math.Sign(p.S1 - p.S0);
        var o = new List<Face>
        {
            new(p.Name, "start", Facing(-p.N * sg) ?? "Start", -p.N * sg, [.. p.Ring.Select(q => p.At(q, p.S0))]),
            new(p.Name, "end", Facing(p.N * sg) ?? "End", p.N * sg, [.. p.Ring.Select(q => p.At(q, p.S1))]),
        };
        for (var k = 0; k < p.Ring.Count; k++)
        {
            var (a, b) = (p.Ring[k], p.Ring[(k + 1) % p.Ring.Count]);
            if ((b - a).Length < 1e-9) continue;
            var d = (b - a).Normalized();
            var normal = (p.U * d.Y - p.V * d.X).Normalized();
            o.Add(new(p.Name, $"side:{k}", Facing(normal) ?? $"Side {k + 1}", normal, [p.At(a, p.S0), p.At(b, p.S0), p.At(b, p.S1), p.At(a, p.S1)]));
        }
        return o;
    }

    /// <summary>The driving bodies of a definition (those whose condition holds), each with its faces in the part's frame.</summary>
    public static List<Face> Faces(JsonObject def, IReadOnlyDictionary<string, double> values)
    {
        var o = new List<Face>();
        foreach (var (name, b) in Named(def))
        {
            if (!IsDriving(b) || b["when"] is { } when && Parts.Eval(when, values, $"{name}'s condition") == 0) continue;
            o.AddRange(FacesOf(PrismOf(def, b, values, name)));
        }
        return o;
    }

    static (string Name, JsonObject Body) DrivingOf(JsonObject def, string? from, string panel)
    {
        var all = Named(def).Where(x => IsDriving(x.Body)).ToList();
        if (from == null) return all.Count > 0 ? all[0] : throw new CommandException($"{panel}: the part has no driving body.");
        return all.FirstOrDefault(x => string.Equals(x.Name, from, StringComparison.OrdinalIgnoreCase)) is { Body: not null } hit ? hit
            : throw new CommandException($"{panel}: its driving body „{from}” is gone.");
    }

    static Face FaceOf(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        var (dn, db) = DrivingOf(def, (string?)b["from"], name);
        if (db["when"] is { } when && Parts.Eval(when, values, $"{dn}'s condition") == 0) throw new CommandException($"{name}: its driving body „{dn}” is switched off.");
        var key = (string?)b["face"];
        return FacesOf(PrismOf(def, db, values, dn)).FirstOrDefault(f => f.Key == key)
            ?? throw new CommandException($"{name}: the face it was made from ({key} of „{dn}”) is gone; pick another face for it.");
    }

    static double Number(JsonObject b, string key, double none, IReadOnlyDictionary<string, double> values, string name) =>
        b[key] == null ? none : Parts.Eval(b[key], values, $"{name}'s {key}");

    /// <summary>A panel's slab: the plane it was made on (a point and the face's outward normal) and how far along that normal it reaches, from t0 to t1.</summary>
    static (Vec3 Point, Vec3 Normal, double T0, double T1) Slab(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        var f = FaceOf(def, b, values, name);
        var shift = Number(b, "shift", 0, values, name);
        var t = Number(b, "thickness", DefaultThickness, values, name);
        var at = f.Outline[0] - f.Normal * shift;
        return (string?)b["align"] switch
        {
            "outside" => (at, f.Normal, 0, t),
            "centre" => (at, f.Normal, -t / 2, t / 2),
            _ => (at, f.Normal, -t, 0),
        };
    }

    /// <summary>The driving body cut by the plane parallel to a face, <paramref name="shift"/> inward (0: the face itself; outward when negative).</summary>
    static List<Vec3> Section(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name, Face f, double shift)
    {
        if (shift <= 1e-9) return [.. f.Outline.Select(p => p - f.Normal * shift)];
        var (_, db) = DrivingOf(def, (string?)b["from"], name);
        var p = PrismOf(def, db, values, f.Body);
        if (f.Key is "start" or "end")
        {
            if (shift >= Math.Abs(p.S1 - p.S0) - 1e-9) throw new CommandException($"{name}: its shift goes through the driving body.");
            return [.. f.Outline.Select(q => q - f.Normal * shift)];
        }
        // A side: the outline cut by the line parallel to its edge, shift inside; the stretch nearest the edge's middle kept.
        var k = int.Parse(f.Key["side:".Length..], CultureInfo.InvariantCulture);
        var (a, e) = (p.Ring[k], p.Ring[(k + 1) % p.Ring.Count]);
        var d = (e - a).Normalized();
        var outward = new Vec2(d.Y, -d.X);
        double F(Vec2 q) => Vec2.Dot(q - a, outward) + shift;
        var ts = new List<double>();
        for (var i = 0; i < p.Ring.Count; i++)
        {
            var (q0, q1) = (p.Ring[i], p.Ring[(i + 1) % p.Ring.Count]);
            var (f0, f1) = (F(q0), F(q1));
            if (f0 > 0 == f1 > 0) continue;
            var x = q0 + (q1 - q0) * (f0 / (f0 - f1));
            ts.Add(Vec2.Dot(x - a, d));
        }
        ts.Sort();
        var mid = (e - a).Length / 2;
        (double A, double B)? best = null;
        for (var i = 0; i + 1 < ts.Count; i += 2)
            if (ts[i + 1] - ts[i] > 1e-9 && (best == null || Math.Abs((ts[i] + ts[i + 1]) / 2 - mid) < Math.Abs((best.Value.A + best.Value.B) / 2 - mid)))
                best = (ts[i], ts[i + 1]);
        if (best is not { } s) throw new CommandException($"{name}: its shift goes through the driving body.");
        var (pa, pb) = (a + d * s.A - outward * shift, a + d * s.B - outward * shift);
        return [p.At(pa, p.S0), p.At(pb, p.S0), p.At(pb, p.S1), p.At(pa, p.S1)];
    }

    /// <summary>The panel's outline on its plane: the section, clipped by its limits, its edges moved in by their insets; and the plane's normal.</summary>
    internal static (List<Vec3> Outline, Face Face) Outline(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        var f = FaceOf(def, b, values, name);
        var shift = Number(b, "shift", 0, values, name);
        var loop = Section(def, b, values, name, f, shift);
        var centre = loop.Aggregate(Vec3.Zero, (x, q) => x + q) * (1.0 / loop.Count);
        foreach (var limit in (b["limits"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>())
        {
            if (limit.StartsWith("face:", StringComparison.Ordinal))
            {
                // A face of the driving body: what is inside it kept.
                var lf = FacesOf(PrismOf(def, DrivingOf(def, (string?)b["from"], name).Body, values, f.Body)).FirstOrDefault(x => x.Key == limit["face:".Length..]);
                if (lf == null) continue;
                loop = Polygon2.ClipHalf(loop, q => -Vec3.Dot(q - lf.Outline[0], lf.Normal), 1e-9);
                continue;
            }
            var other = Named(def).FirstOrDefault(x => string.Equals(x.Name, limit, StringComparison.OrdinalIgnoreCase) && Is(x.Body));
            if (other.Body == null) throw new CommandException($"{name}: the panel it stops at, „{limit}”, is gone.");
            // A panel switched off (its condition 0) stops nothing.
            if (other.Body == b || other.Body["when"] is { } ow && Parts.Eval(ow, values, $"{limit}'s condition") == 0) continue;
            var (at, n, t0, t1) = Slab(def, other.Body, values, limit);
            // A panel parallel to it is no limit; one it crosses neither (nothing to stop at).
            if (Math.Abs(Vec3.Dot(n, f.Normal)) > 0.99) continue;
            var dc = Vec3.Dot(centre - at, n);
            if (dc >= t1 - 1e-9) loop = Polygon2.ClipHalf(loop, q => Vec3.Dot(q - at, n) - t1, 1e-9);
            else if (dc <= t0 + 1e-9) loop = Polygon2.ClipHalf(loop, q => t0 - Vec3.Dot(q - at, n), 1e-9);
        }
        if (loop.Count < 3) throw new CommandException($"{name}: nothing is left of it between the panels it stops at.");
        if (b["insets"] is JsonObject insets && insets.Count > 0)
        {
            var (u, v) = VecMath.PlaneBasis(f.Normal);
            var origin = loop[0];
            var flat = loop.Select(q => VecMath.Project(q - origin, u, v)).ToList();
            if (Polygon2.SignedArea(flat) < 0) flat.Reverse();
            var by = new double[flat.Count];
            for (var i = 0; i < flat.Count; i++)
            {
                var d = flat[(i + 1) % flat.Count] - flat[i];
                if (d.Length < 1e-12) continue;
                var o2 = new Vec2(d.Y, -d.X).Normalized();
                var side = Facing(SideDir(u * o2.X + v * o2.Y))?.ToLowerInvariant();
                var given = side == null ? null : insets.FirstOrDefault(kv => kv.Key.Equals(side, StringComparison.OrdinalIgnoreCase)).Value;
                by[i] = given == null ? 0 : -Parts.Eval(given, values, $"{name}'s {side} inset");
            }
            var moved = Polygon2.Offset(flat, by);
            if (Math.Abs(Polygon2.SignedArea(moved)) < 1e-9 || Polygon2.SignedArea(moved) < 0) throw new CommandException($"{name}: its insets leave nothing of it.");
            loop = [.. moved.Select(q => origin + u * q.X + v * q.Y)];
        }
        return (loop, f);
    }

    /// <summary>A direction snapped to the nearest of the six the sides are named by.</summary>
    static Vec3 SideDir(Vec3 d)
    {
        var (x, y, z) = (Math.Abs(d.X), Math.Abs(d.Y), Math.Abs(d.Z));
        return x >= y && x >= z ? new Vec3(Math.Sign(d.X), 0, 0) : y >= z ? new Vec3(0, Math.Sign(d.Y), 0) : new Vec3(0, 0, Math.Sign(d.Z));
    }

    /// <summary>A panel's body: its outline given its thickness as its alignment says, with its corners for the steps' anchors.</summary>
    internal static List<PartBodies.Item> Pieces(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name, List<PartAnchors.Corner> corners)
    {
        var (loop, f) = Outline(def, b, values, name);
        var t = Number(b, "thickness", DefaultThickness, values, name);
        if (t <= 1e-9) throw new CommandException($"{name}: a panel's thickness is more than nothing.");
        var (start, dir) = (string?)b["align"] switch
        {
            "outside" => (Vec3.Zero, f.Normal * t),
            "centre" => (f.Normal * (t / 2), -f.Normal * t),
            _ => (Vec3.Zero, -f.Normal * t),
        };
        var ring = loop.Select(q => q + start).ToList();
        var solid = Prism.Extrude(ring, null, dir, "part") ?? throw new CommandException($"{name} could not be made.");
        for (var k = 0; k < ring.Count; k++)
        {
            corners.Add(new(name, 0, 0, k, ring.Count, 0, ring[k]));
            corners.Add(new(name, 0, 0, k, ring.Count, 1, ring[k] + dir));
        }
        return [new(name, (string?)b["material"], solid, null)];
    }

    // ------------------------------------------------------------ checks and fields

    /// <summary>A panel body as stored, checked: its face named, its numbers reading with the defaults, its alignment and sides known.</summary>
    internal static void Check(JsonObject b, string name, IReadOnlyDictionary<string, double> defaults)
    {
        if (((string?)b["face"])?.Trim() is not { Length: > 0 } face || !(face is "start" or "end" || face.StartsWith("side:", StringComparison.Ordinal) && int.TryParse(face[5..], NumberStyles.None, CultureInfo.InvariantCulture, out _)))
            throw new CommandException($"{name}: a panel names the face of its driving body it is made from (start, end or side:k).");
        if ((string?)b["align"] is { } align && !Aligns.Contains(align)) throw new CommandException($"{name}: a panel stands {string.Join(", ", Aligns)} its face.");
        foreach (var k in new[] { "thickness", "shift" }) if (b[k] != null) Parts.Eval(b[k], defaults, $"{name}'s {k}");
        if (b["limits"] is { } lim && (lim is not JsonArray la || la.Any(x => x is not JsonValue xv || !xv.TryGetValue<string>(out _))))
            throw new CommandException($"{name}: its limits are the names of the panels it stops at.");
        if (b["insets"] is { } ins)
        {
            if (ins is not JsonObject io) throw new CommandException($"{name}: its insets are {{left, right, front, back, bottom, top}}.");
            foreach (var (k, v) in io)
            {
                if (!Sides.Contains(k)) throw new CommandException($"{name}: „{k}” is not a side ({string.Join(", ", Sides)}).");
                Parts.Eval(v, defaults, $"{name}'s {k} inset");
            }
        }
    }

    /// <summary>A panel's fields as a command gives them (a null clears).</summary>
    internal static void Fields(JsonObject body, JsonObject a, IReadOnlyDictionary<string, double> defaults, string name)
    {
        foreach (var key in new[] { "face", "from", "align", "limits", "insets" })
            if (a.ContainsKey(key))
            {
                if (a[key] is { } v && !(v is JsonValue s && s.TryGetValue<string>(out var t) && t.Trim().Length == 0)) body[key] = v.DeepClone(); else body.Remove(key);
            }
        if (a.ContainsKey("shift"))
        {
            if (a["shift"] == null) body.Remove("shift");
            else { body["shift"] = a["shift"]!.DeepClone(); Parts.Eval(body["shift"], defaults, $"„{name}”'s shift"); }
        }
    }

    /// <summary>The driving body a panel is made from, by name (null when the part has none).</summary>
    internal static string? FromOf(JsonObject def, JsonObject panel) =>
        (string?)panel["from"] ?? Named(def).Where(x => IsDriving(x.Body)).Select(x => x.Name).FirstOrDefault();

    /// <summary>A body renamed: the panels made from it or stopping at it follow.</summary>
    internal static void Renamed(JsonObject def, string from, string to)
    {
        foreach (var (_, b) in Named(def).Where(x => Is(x.Body)))
        {
            if (string.Equals((string?)b["from"], from, StringComparison.OrdinalIgnoreCase)) b["from"] = to;
            if (b["limits"] is JsonArray l)
                for (var i = 0; i < l.Count; i++) if (string.Equals((string?)l[i], from, StringComparison.OrdinalIgnoreCase)) l[i] = to;
        }
    }

    /// <summary>A body removed: the panels stopping at it no longer do.</summary>
    internal static void Removed(JsonObject def, string name)
    {
        foreach (var (_, b) in Named(def).Where(x => Is(x.Body)))
            if (b["limits"] is JsonArray l)
            {
                foreach (var x in l.Where(x => string.Equals((string?)x, name, StringComparison.OrdinalIgnoreCase)).ToList()) l.Remove(x);
                if (l.Count == 0) b.Remove("limits");
            }
    }

    // ------------------------------------------------------------ the commands

    /// <summary>The key of a part's panel thickness parameter (its key T, Thickness or PanelThickness, or its label Thickness or Panel thickness), or null.</summary>
    internal static string? ThicknessParam(JsonObject def) =>
        PartParams.ParamsOf(def).Where(p => (string?)p["kind"] is null or "length")
            .FirstOrDefault(p => ((string?)p["key"])?.ToLowerInvariant() is "t" or "thickness" or "panelthickness" || ((string?)p["label"])?.ToLowerInvariant() is "thickness" or "panel thickness")?["key"]?.GetValue<string>();

    static string FreeName(JsonObject def, string label)
    {
        var names = Named(def).Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var basis = $"{label} panel";
        if (!names.Contains(basis)) return basis;
        for (var k = 2; ; k++) if (!names.Contains($"{basis} {k}")) return $"{basis} {k}";
    }

    /// <summary>
    /// {partId, face, from?, thickness?, align?, shift?, limits?, insets?, name?, material?, grain?, partType?, when?} → {name}: a panel
    /// made from a face of the driving body. Limits not given: every panel made earlier from the same driving body that is not
    /// parallel to it (it butts into them); [] none.
    /// </summary>
    public static JsonNode? Add(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var defaults = Parts.Values(def, null);
        var (from, _) = DrivingOf(def, (string?)a["from"], "The panel");
        var face = Faces(def, defaults).FirstOrDefault(f => f.Body.Equals(from, StringComparison.OrdinalIgnoreCase) && f.Key == (string?)a["face"])
            ?? throw new CommandException($"„{from}” has no face „{(string?)a["face"]}”.");
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : FreeName(def, face.Label);
        if (Named(def).Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) throw new CommandException($"The part has a body „{name}” already.");
        var body = new JsonObject { ["name"] = name, ["op"] = Op, ["face"] = face.Key };
        if ((string?)a["from"] != null) body["from"] = from;
        // Not given: the part's panel thickness parameter when it has one (T, Thickness, Panel thickness), else 18 mm.
        body["thickness"] = a["thickness"]?.DeepClone() ?? (ThicknessParam(def) is { } tp ? JsonValue.Create(tp) : JsonValue.Create(DefaultThickness));
        body["align"] = (string?)a["align"] ?? "inside";
        if (a["shift"] != null) body["shift"] = a["shift"]!.DeepClone();
        if (a["insets"] is JsonObject insets) body["insets"] = insets.DeepClone();
        if (a["limits"] is JsonArray limits) { if (limits.Count > 0) body["limits"] = limits.DeepClone(); }
        else
        {
            var auto = new JsonArray();
            foreach (var (on, ob) in Named(def).Where(x => Is(x.Body) && string.Equals((string?)x.Body["from"] ?? DrivingOf(def, null, x.Name).Name, from, StringComparison.OrdinalIgnoreCase)))
            {
                try { if (Math.Abs(Vec3.Dot(Slab(def, ob, defaults, on).Normal, face.Normal)) < 0.1) auto.Add((JsonNode)on); }
                catch (CommandException) { }
            }
            if (auto.Count > 0) body["limits"] = auto;
        }
        foreach (var key in new[] { "material" }) if (((string?)a[key])?.Trim() is { Length: > 0 } v) body[key] = v;
        StudioBoards.BodyFields(body, a);
        if (a["when"] != null) body["when"] = a["when"]!.DeepClone();
        Check(body, name, defaults);
        (def["bodies"] as JsonArray ?? (JsonArray)(def["bodies"] = new JsonArray())).Add((JsonNode)body);
        var done = PartSketches.Commit(ctx, type, def);
        // Made with the defaults, or refused with why.
        var made = PartBodies.Build(done, Parts.Values(done, null));
        if (made.Problems.FirstOrDefault(p => p.StartsWith(name + ":", StringComparison.Ordinal)) is { } problem) throw new CommandException(problem);
        return new JsonObject { ["name"] = name };
    }

    static JsonArray V(Vec3 v) => new(Math.Round(v.X, 9), Math.Round(v.Y, 9), Math.Round(v.Z, 9));

    /// <summary>A face as the interface reads it, in the world for a placed part (its point, height, turn and mirror applied).</summary>
    static JsonObject FaceJson(Face f, Func<Vec3, Vec3> place, Func<Vec3, Vec3> dir) => new()
    {
        ["body"] = f.Body, ["key"] = f.Key, ["label"] = f.Label, ["normal"] = V(dir(f.Normal).Normalized()), ["local"] = V(f.Normal),
        ["outline"] = new JsonArray([.. f.Outline.Select(p => (JsonNode)V(place(p)))]), ["centre"] = V(place(f.Centre)),
    };

    static (JsonObject Def, Dictionary<string, double> Values, Func<Vec3, Vec3> Place, Func<Vec3, Vec3> Dir, bool World) Target(IModelView m, string? id)
    {
        var e = m.Get(id ?? "") ?? throw new CommandException("There is no such part.");
        if (Parts.IsInstance(e))
        {
            var def = Parts.DefOf(Parts.TypeOf(m, e)) ?? throw new CommandException("Its part is gone.");
            var (place, dir, _) = Parts.Placing(e, m);
            return (def, Parts.ValuesIn(m, def, e), place, dir, true);
        }
        var d = Parts.DefOf(Parts.Require(m, e.Id))!;
        return (d, Parts.Values(d, null), p => p, p => p, false);
    }

    /// <summary>{partId} → {frame, faces}: the driving bodies' faces, in the part's frame for a part, in the world for a placed part.</summary>
    public static JsonNode DrivingFaces(IQueryContext q, JsonObject a)
    {
        var (def, values, place, dir, world) = Target(q.Model, (string?)a["partId"] ?? (string?)a["id"]);
        return new JsonObject { ["frame"] = world ? "world" : "part", ["faces"] = new JsonArray([.. Faces(def, values).Select(f => (JsonNode)FaceJson(f, place, dir))]) };
    }

    /// <summary>
    /// {id: a placed part (or a part), origin, dir, facing?: "x" | "y" | "z"} → the driving body's face the ray meets first ({body, key,
    /// label, normal, outline, centre}), or null. <c>facing</c> keeps only the faces square to that axis of the part (a vertical panel's
    /// left and right, a horizontal one's bottom and top, a frontal one's front and back).
    /// </summary>
    public static JsonNode? DrivingFaceAt(IQueryContext q, JsonObject a)
    {
        var (def, values, place, dir, _) = Target(q.Model, (string?)a["id"] ?? (string?)a["partId"]);
        var origin = Args.TryPoint3(a["origin"]) ?? throw new CommandException("Where the ray starts: [x, y, z].");
        var ray = (Args.TryPoint3(a["dir"]) ?? throw new CommandException("Which way the ray runs: [x, y, z].")).Normalized();
        var facing = (string?)a["facing"];
        (double T, Face F)? best = null;
        foreach (var f in Faces(def, values))
        {
            if (facing is "x" && Math.Abs(f.Normal.X) < 0.99 || facing is "y" && Math.Abs(f.Normal.Y) < 0.99 || facing is "z" && Math.Abs(f.Normal.Z) < 0.99) continue;
            var pts = f.Outline.Select(place).ToList();
            var n = dir(f.Normal).Normalized();
            var den = Vec3.Dot(ray, n);
            if (Math.Abs(den) < 1e-12) continue;
            var t = Vec3.Dot(pts[0] - origin, n) / den;
            if (t < 0 || best != null && t >= best.Value.T) continue;
            var hit = origin + ray * t;
            var (u, v) = VecMath.PlaneBasis(n);
            if (!Polygon2.Contains([.. pts.Select(p => VecMath.Project(p, u, v))], VecMath.Project(hit, u, v), 1e-6)) continue;
            best = (t, f);
        }
        return best is { } b ? FaceJson(b.F, place, dir) : null;
    }

    // ------------------------------------------------------------ the ghost

    /// <summary>A geometry without its driving bodies (what everything but the views reads).</summary>
    internal static ElementGeometry Drop(ElementGeometry g) => g.Parts.Any(IsDrivingPart) ? g with { Parts = [.. g.Parts.Where(p => !IsDrivingPart(p))] } : g;

    /// <summary>
    /// A placed part's driving bodies drawn as a ghost: their edges as lines in space, and a triangle on the front face (the one facing
    /// the part's −Y) pointing up. Null when it has none.
    /// </summary>
    internal static ElementGeometry? Ghost(Entity e, IModelView m, ElementGeometry g)
    {
        if (!g.Parts.Any(IsDrivingPart)) return null;
        var lines = new List<IReadOnlyList<Vec3>>();
        var front = Parts.IsInstance(e) ? Parts.Placing(e, m).Dir(new Vec3(0, -1, 0)) : new Vec3(0, -1, 0);
        foreach (var p in g.Parts.Where(IsDrivingPart))
        {
            var edges = p.Tessellate().Edges;
            for (var i = 0; i + 5 < edges.Length; i += 6)
                lines.Add([new Vec3(edges[i], edges[i + 1], edges[i + 2]), new Vec3(edges[i + 3], edges[i + 4], edges[i + 5])]);
            if (FrontTriangle(p.Solid, front) is { } tri) lines.Add(tri);
        }
        return g with { Parts = [.. g.Parts.Where(p => !IsDrivingPart(p))], Instance = null, Lines = [.. g.Lines ?? [], .. lines], LineColor = g.LineColor ?? Color, GhostLines = true };
    }

    /// <summary>The orientation mark: a triangle on the face facing <paramref name="front"/>, pointing up, a third of the face's smaller size.</summary>
    internal static IReadOnlyList<Vec3>? FrontTriangle(Solid s, Vec3 front)
    {
        var face = s.Faces.Where(f => f.Outer.Length >= 3).OrderByDescending(f => Vec3.Dot(f.Normal.Normalized(), front)).FirstOrDefault();
        if (face == null || Vec3.Dot(face.Normal.Normalized(), front) < 0.7) return null;
        var n = face.Normal.Normalized();
        var pts = face.Outer.Select(i => s.Vertices[i]).ToList();
        var c = pts.Aggregate(Vec3.Zero, (a, p) => a + p) * (1.0 / pts.Count);
        var up = Vec3.UnitZ - n * Vec3.Dot(Vec3.UnitZ, n);
        if (up.Length < 1e-6) return null;
        up = up.Normalized();
        var right = Vec3.Cross(up, n).Normalized();
        var (w, h) = (pts.Max(p => Vec3.Dot(p, right)) - pts.Min(p => Vec3.Dot(p, right)), pts.Max(p => Vec3.Dot(p, up)) - pts.Min(p => Vec3.Dot(p, up)));
        var size = Math.Min(Math.Min(w, h) / 3, 0.3);
        if (size < 1e-4) return null;
        var lift = n * 0.001;
        var apex = c + up * (size * 0.55) + lift;
        var l = c - up * (size * 0.45) - right * (size * 0.45) + lift;
        var r = c - up * (size * 0.45) + right * (size * 0.45) + lift;
        return [apex, l, r, apex];
    }

    public static void Register(IModuleRegistry r)
    {
        // Panels made from a driving body's faces (forum topics 491, 493).
        r.Command("addPartPanel", "Panel from face", Add);
        r.Query("drivingFaces", DrivingFaces);
        r.Query("drivingFaceAt", DrivingFaceAt);
    }
}
