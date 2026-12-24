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
    public static readonly string[] Keys = ["face", "from", "align", "shift", "limits", "insets", MitresKey, GrainEdgeKey];
    /// <summary>The panels a panel meets in a mitre (decision 3187): both cut on the plane through the lines their outer and their inner planes meet on.</summary>
    public const string MitresKey = "mitres";
    /// <summary>The edge of a panel that leads its grain (decision 3188), by the side it faces in the part's frame (as an inset is): left … top.</summary>
    public const string GrainEdgeKey = "grainEdge";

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
        var (loop, f, _) = Cut(def, b, values, name);
        return (loop, f);
    }

    /// <summary><see cref="Outline"/> with the planes its limits cut it on (a butt joint's end lies on one through the panel's whole thickness).</summary>
    static (List<Vec3> Outline, Face Face, List<PanelSlab.Plane> Cuts) Cut(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        var cuts = new List<PanelSlab.Plane>();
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
                cuts.Add(new PanelSlab.Plane(lf.Outline[0], lf.Normal));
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
            if (dc >= t1 - 1e-9) { loop = Polygon2.ClipHalf(loop, q => Vec3.Dot(q - at, n) - t1, 1e-9); cuts.Add(new PanelSlab.Plane(at + n * t1, n)); }
            else if (dc <= t0 + 1e-9) { loop = Polygon2.ClipHalf(loop, q => t0 - Vec3.Dot(q - at, n), 1e-9); cuts.Add(new PanelSlab.Plane(at + n * t0, n)); }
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
        return (loop, f, cuts);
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
        var (loop, f, cuts) = Cut(def, b, values, name);
        var t = Number(b, "thickness", DefaultThickness, values, name);
        if (t <= 1e-9) throw new CommandException($"{name}: a panel's thickness is more than nothing.");
        var (start, dir) = (string?)b["align"] switch
        {
            "outside" => (Vec3.Zero, f.Normal * t),
            "centre" => (f.Normal * (t / 2), -f.Normal * t),
            _ => (Vec3.Zero, -f.Normal * t),
        };
        var ring = loop.Select(q => q + start).ToList();
        // Its sides where it meets other panels at an angle (decision 3187): each a plane of its own, else square to its face as before.
        if (JointSides(def, b, values, name, loop, f, cuts) is { } sides)
        {
            var (_, _, t0, t1) = Slab(def, b, values, name);
            var n = f.Normal.Normalized();
            var ccw = Vec3.Dot(VecMath.NewellNormal(loop), n) > 0;
            var (outer, planes) = ccw ? (loop, sides) : (Enumerable.Reverse(loop).ToList(), ReversedSides(sides));
            var (solid2, why, low, high) = PanelSlab.Make(outer, [], n, t0, t1, planes);
            if (solid2 == null) throw new CommandException($"{name}: {why}");
            // As the square panel has them: the corners on its plane first (its face's side as it stands), then the far ones.
            var (near, far) = (string?)b["align"] == "outside" ? (low, high) : (high, low);
            for (var k = 0; k < near.Count; k++)
            {
                corners.Add(new(name, 0, 0, k, near.Count, 0, near[k]));
                corners.Add(new(name, 0, 0, k, near.Count, 1, far[k]));
            }
            return [new(name, (string?)b["material"], solid2, null)];
        }
        var solid = Prism.Extrude(ring, null, dir, "part") ?? throw new CommandException($"{name} could not be made.");
        for (var k = 0; k < ring.Count; k++)
        {
            corners.Add(new(name, 0, 0, k, ring.Count, 0, ring[k]));
            corners.Add(new(name, 0, 0, k, ring.Count, 1, ring[k] + dir));
        }
        return [new(name, (string?)b["material"], solid, null)];
    }

    /// <summary>The side planes of a loop turned the other way: side i of the reversed loop is side n − 2 − i of the loop (mod n).</summary>
    static PanelSlab.Plane?[] ReversedSides(PanelSlab.Plane?[] sides)
    {
        var n = sides.Length;
        var o = new PanelSlab.Plane?[n];
        for (var i = 0; i < n; i++) o[i] = sides[((n - 2 - i) % n + n) % n];
        return o;
    }

    /// <summary>The panels of a definition that name <paramref name="name"/> in a list of theirs (limits, mitres).</summary>
    static IEnumerable<(string Name, JsonObject Body)> Naming(JsonObject def, string key, string name) =>
        Named(def).Where(x => Is(x.Body) && (x.Body[key] as JsonArray ?? []).Any(y => string.Equals((string?)y, name, StringComparison.OrdinalIgnoreCase)));

    static bool Off(JsonObject b, IReadOnlyDictionary<string, double> values, string name) =>
        b["when"] is { } w && Parts.Eval(w, values, $"{name}'s condition") == 0;

    /// <summary>
    /// A panel's sides where it meets others at an angle, or null when every side stays square to its face (what every panel had
    /// before, so nothing already drawn changes):
    /// <list type="bullet">
    /// <item>an edge its limits cut it on: the end lies on that plane through the panel's whole thickness (a butt joint at any angle);</item>
    /// <item>an edge on the face of a panel that butts into it (this one runs past): it reaches that panel's outer plane at a convex
    /// corner (each face behind the other's plane), its inner one at a concave corner, so the corner is closed at any angle and alignment;</item>
    /// <item>an edge on the face of a panel it meets in a mitre: the plane through the lines their outer planes and their inner planes meet on.</item>
    /// </list>
    /// </summary>
    static PanelSlab.Plane?[]? JointSides(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name, List<Vec3> loop, Face f, List<PanelSlab.Plane> cuts)
    {
        var count = loop.Count;
        var sides = new PanelSlab.Plane?[count];
        var any = false;
        var n = f.Normal.Normalized();
        var centre = loop.Aggregate(Vec3.Zero, (x, q) => x + q) * (1.0 / count);
        bool On(PanelSlab.Plane p, int i) => Math.Abs(p.Distance(loop[i])) < 1e-7 && Math.Abs(p.Distance(loop[(i + 1) % count])) < 1e-7;
        bool Square(PanelSlab.Plane p) => Math.Abs(Vec3.Dot(p.N, n)) < 1e-9;
        // A butt joint's end, at an angle.
        foreach (var c in cuts)
            for (var i = 0; i < count; i++)
                if (sides[i] == null && On(c, i) && !Square(c)) { sides[i] = c; any = true; }
        var (_, _, myT0, myT1) = Slab(def, b, values, name);
        var myAt = loop[0];
        // Where another panel's face plane holds an edge of this one: how that panel's slab and this one's meet there.
        void Meet(string otherName, JsonObject other, bool mitre)
        {
            if (other == b || Off(other, values, otherName)) return;
            var (at, on, t0, t1) = Slab(def, other, values, otherName);
            on = on.Normalized();
            if (Math.Abs(Vec3.Dot(on, n)) > 0.9995) return;
            var face = new PanelSlab.Plane(at, on);
            for (var i = 0; i < count; i++)
            {
                if (sides[i] != null || !On(face, i)) continue;
                var (a0, a1) = (loop[i], loop[(i + 1) % count]);
                PanelSlab.Plane? plane;
                if (mitre)
                {
                    var d = (a1 - a0).Normalized();
                    var across = new PanelSlab.Plane((a0 + a1) * 0.5, d);
                    var top = PanelSlab.Meet(new(myAt + n * myT1, n), new(at + on * t1, on), across);
                    var low = PanelSlab.Meet(new(myAt + n * myT0, n), new(at + on * t0, on), across);
                    var nn = top is { } p && low is { } q ? Vec3.Cross(d, q - p) : Vec3.Zero;
                    plane = nn.Length < 1e-12 ? null : new PanelSlab.Plane(top!.Value, nn.Normalized());
                }
                else
                {
                    var convex = Vec3.Dot(on, centre - a0) < 0;
                    plane = new PanelSlab.Plane(at + on * (convex ? t1 : t0), on);
                    // Square to its face already (an inside panel at a square convex corner): nothing changes there.
                    if (Square(plane) && Math.Abs(plane.Distance(a0)) < 1e-9) continue;
                }
                if (plane == null) continue;
                sides[i] = plane;
                any = true;
            }
        }
        var mitres = (b[MitresKey] as JsonArray ?? []).Select(x => (string?)x).OfType<string>().ToList();
        foreach (var m in mitres)
            if (Named(def).FirstOrDefault(x => string.Equals(x.Name, m, StringComparison.OrdinalIgnoreCase) && Is(x.Body)) is { Body: not null } o) Meet(o.Name, o.Body, mitre: true);
        foreach (var (on2, ob) in Naming(def, "limits", name)) Meet(on2, ob, mitre: false);
        return any ? sides : null;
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
        if (b[MitresKey] is { } mit && (mit is not JsonArray ma || ma.Any(x => x is not JsonValue xv || !xv.TryGetValue<string>(out _))))
            throw new CommandException($"{name}: its mitres are the names of the panels it meets in a mitre.");
        if (b[GrainEdgeKey] is { } ge && (ge is not JsonValue gv || !gv.TryGetValue<string>(out var gs) || !Sides.Contains(gs)))
            throw new CommandException($"{name}: the edge that leads its grain is one of {string.Join(", ", Sides)}.");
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
        foreach (var key in new[] { "face", "from", "align", "limits", "insets", MitresKey, GrainEdgeKey })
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
            foreach (var key in new[] { "limits", MitresKey })
                if (b[key] is JsonArray l)
                    for (var i = 0; i < l.Count; i++) if (string.Equals((string?)l[i], from, StringComparison.OrdinalIgnoreCase)) l[i] = to;
        }
    }

    /// <summary>A body removed: the panels stopping at it no longer do.</summary>
    internal static void Removed(JsonObject def, string name)
    {
        foreach (var (_, b) in Named(def).Where(x => Is(x.Body)))
            foreach (var key in new[] { "limits", MitresKey })
                if (b[key] is JsonArray l)
                {
                    foreach (var x in l.Where(x => string.Equals((string?)x, name, StringComparison.OrdinalIgnoreCase)).ToList()) l.Remove(x);
                    if (l.Count == 0) b.Remove(key);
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
        return g with { Parts = [.. g.Parts.Where(p => !IsDrivingPart(p))], Instance = null, Lines = [.. g.Lines ?? [], .. lines], LineColor = g.LineColor ?? Color, GhostLines = true, GhostReference = true };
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

    // ------------------------------------------------------------ joints (decision 3187)

    /// <summary>
    /// {partId, a, b, kind: butt | mitre | none, through?: a | b, flip?}: the joint between two panels of a part, in one undo step. A butt
    /// is a limit (the one that stops names the one that runs through in its limits, as the form's Stops at does): by default as it was,
    /// else a stops at b; <c>through</c> says which runs through, <c>flip</c> swaps them. A mitre names each in the other's mitres and
    /// drops their limits on each other; none drops both. Two parallel panels have no corner to join.
    /// </summary>
    public static JsonNode? Joint(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"] ?? (string?)a["id"]);
        var values = Parts.Values(def, null);
        (string Name, JsonObject Body) Panel(string? n) =>
            Named(def).FirstOrDefault(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase) && Is(x.Body)) is { Body: not null } hit ? hit
            : throw new CommandException($"The part has no panel „{n}”.");
        var pa = Panel((string?)a["a"]);
        var pb = Panel((string?)a["b"]);
        if (pa.Body == pb.Body) throw new CommandException("A joint is between two panels.");
        var kind = ((string?)a["kind"])?.ToLowerInvariant() switch { null => null, "miter" => "mitre", var k => k };
        if (kind is not (null or "butt" or "mitre" or "none")) throw new CommandException($"„{kind}” is not a joint: butt, mitre or none.");
        static bool Names(JsonObject body, string key, string other) => (body[key] as JsonArray ?? []).Any(x => string.Equals((string?)x, other, StringComparison.OrdinalIgnoreCase));
        static void Put(JsonObject body, string key, string other, bool on)
        {
            var l = body[key] as JsonArray ?? [];
            foreach (var x in l.Where(x => string.Equals((string?)x, other, StringComparison.OrdinalIgnoreCase)).ToList()) l.Remove(x);
            if (on) l.Add((JsonNode)other);
            if (l.Count > 0) body[key] = l; else body.Remove(key);
        }
        var wasMitre = Names(pa.Body, MitresKey, pb.Name) || Names(pb.Body, MitresKey, pa.Name);
        var aStops = Names(pa.Body, "limits", pb.Name);
        var bStops = Names(pb.Body, "limits", pa.Name);
        kind ??= wasMitre ? "mitre" : aStops || bStops ? "butt" : "butt";
        if (kind != "none")
        {
            var (_, na, _, _) = Slab(def, pa.Body, values, pa.Name);
            var (_, nb, _, _) = Slab(def, pb.Body, values, pb.Name);
            if (Math.Abs(Vec3.Dot(na, nb)) > 0.99) throw new CommandException($"„{pa.Name}” and „{pb.Name}” are parallel: there is no corner to join.");
        }
        // Which runs through a butt: given, else as it was (a stops at b unless b already stopped at a), flipped when asked.
        var bThrough = (string?)a["through"] switch
        {
            null => !(bStops && !aStops),
            "a" => false, "b" => true,
            var x when string.Equals(x, pa.Name, StringComparison.OrdinalIgnoreCase) => false,
            var x when string.Equals(x, pb.Name, StringComparison.OrdinalIgnoreCase) => true,
            var x => throw new CommandException($"„{x}” is not one of the two panels."),
        };
        if (a["flip"] is JsonValue fv && fv.TryGetValue<bool>(out var flip) && flip) bThrough = !bThrough;
        Put(pa.Body, MitresKey, pb.Name, kind == "mitre");
        Put(pb.Body, MitresKey, pa.Name, kind == "mitre");
        Put(pa.Body, "limits", pb.Name, kind == "butt" && bThrough);
        Put(pb.Body, "limits", pa.Name, kind == "butt" && !bThrough);
        var done = PartSketches.Commit(ctx, type, def);
        var made = PartBodies.Build(done, Parts.Values(done, null));
        foreach (var n in new[] { pa.Name, pb.Name })
            if (made.Problems.FirstOrDefault(p => p.StartsWith(n + ":", StringComparison.Ordinal)) is { } problem) throw new CommandException(problem);
        return new JsonObject { ["kind"] = kind, ["through"] = kind == "butt" ? (bThrough ? pb.Name : pa.Name) : null };
    }

    /// <summary>
    /// {partId} → [{a, b, kind, through}]: every joint between the part's panels: a butt per limit (the panel it stops at runs through),
    /// a mitre per pair naming each other. What the panel's form lists, with Flip.
    /// </summary>
    public static JsonNode Joints(IQueryContext q, JsonObject a)
    {
        var e = q.Model.Get((string?)a["partId"] ?? (string?)a["id"] ?? "") ?? throw new CommandException("There is no such part.");
        var def = Parts.DefOf(Parts.IsInstance(e) ? Parts.TypeOf(q.Model, e) : Parts.Require(q.Model, e.Id)) ?? throw new CommandException("Its part is gone.");
        var o = new JsonArray();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, b) in Named(def).Where(x => Is(x.Body)))
        {
            foreach (var l in (b["limits"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>().Where(l => !l.StartsWith("face:", StringComparison.Ordinal)))
                o.Add((JsonNode)new JsonObject { ["a"] = name, ["b"] = l, ["kind"] = "butt", ["through"] = l });
            foreach (var m in (b[MitresKey] as JsonArray ?? []).Select(x => (string?)x).OfType<string>())
                if (seen.Add(string.Compare(name, m, StringComparison.OrdinalIgnoreCase) < 0 ? $"{name}\n{m}" : $"{m}\n{name}"))
                    o.Add((JsonNode)new JsonObject { ["a"] = name, ["b"] = m, ["kind"] = "mitre", ["through"] = null });
        }
        return o;
    }

    // ------------------------------------------------------------ grain (decision 3188)

    /// <summary>
    /// The direction of the edge that leads a panel's grain (its <c>grainEdge</c>, a side as an inset names it), in the part's frame: the
    /// longest edge of its outline facing that side, found again as the outline changes; null when none is set or none faces it.
    /// </summary>
    internal static Vec3? GrainDir(JsonObject def, JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        if ((string?)b[GrainEdgeKey] is not { } side) return null;
        List<Vec3> loop;
        Face f;
        try { (loop, f) = Outline(def, b, values, name); } catch (CommandException) { return null; }
        return EdgeFacing(loop, f.Normal, side) is var (p, q) ? Positive((q - p).Normalized()) : null;
    }

    /// <summary>A direction turned to point the positive way of its largest component (so a grain reads the same whichever end it starts at).</summary>
    static Vec3 Positive(Vec3 d)
    {
        var (x, y, z) = (Math.Abs(d.X), Math.Abs(d.Y), Math.Abs(d.Z));
        var c = x >= y && x >= z ? d.X : y >= z ? d.Y : d.Z;
        return c < 0 ? -d : d;
    }

    /// <summary>The side an edge of a panel's outline faces in the part's frame (left … top), as the insets name them.</summary>
    static string? SideOfEdge(Vec3 p, Vec3 q, Vec3 normal, Vec3 centre)
    {
        var d = q - p;
        if (d.Length < 1e-12) return null;
        var outward = Vec3.Cross(d, normal);
        if (Vec3.Dot(outward, (p + q) * 0.5 - centre) < 0) outward = -outward;
        return Facing(SideDir(outward))?.ToLowerInvariant();
    }

    static (Vec3 P, Vec3 Q)? EdgeFacing(List<Vec3> loop, Vec3 normal, string side)
    {
        var centre = loop.Aggregate(Vec3.Zero, (x, q) => x + q) * (1.0 / loop.Count);
        (Vec3, Vec3)? best = null;
        var longest = 0.0;
        for (var i = 0; i < loop.Count; i++)
        {
            var (p, q) = (loop[i], loop[(i + 1) % loop.Count]);
            if (SideOfEdge(p, q, normal, centre) != side || (q - p).Length <= longest) continue;
            longest = (q - p).Length;
            best = (p, q);
        }
        return best;
    }

    /// <summary>
    /// {id: a placed part, point, normal} → {body, side, label, normal, outline, arrow} or null: Panel grain's hover in 3D: the panel
    /// under the cursor, its face lit, an arrow along the edge of its outline nearest the point (the edge a click makes lead the grain).
    /// </summary>
    public static JsonNode? GrainAt(IQueryContext q, JsonObject a)
    {
        if (q.Model.Get((string?)a["id"] ?? "") is not { } e || !Parts.IsInstance(e) || Args.TryPoint3(a["point"]) is not { } at || Args.TryPoint3(a["normal"]) is not { } hitN) return null;
        if (Parts.DefOf(Parts.TypeOf(q.Model, e)) is not { } def) return null;
        var values = Parts.ValuesIn(q.Model, def, e);
        var (place, dir, _) = Parts.Placing(e, q.Model);
        (double D, string Name, List<Vec3> Loop, Vec3 N)? best = null;
        foreach (var (name, b) in Named(def).Where(x => Is(x.Body) && !Off(x.Body, values, x.Name)))
        {
            List<Vec3> loop; Face f;
            try { (loop, f) = Outline(def, b, values, name); } catch (CommandException) { continue; }
            var (_, _, t0, t1) = Slab(def, b, values, name);
            var n = dir(f.Normal).Normalized();
            var w = loop.Select(place).ToList();
            // How far the point is from the panel's slab (off its plane band, then outside its outline).
            var s = Vec3.Dot(at - w[0], n);
            var off = s < t0 ? t0 - s : s > t1 ? s - t1 : 0;
            var (u, v) = VecMath.PlaneBasis(n);
            var flat = w.Select(p => VecMath.Project(p, u, v)).ToList();
            var pt = VecMath.Project(at, u, v);
            var outside = Polygon2.Contains(flat, pt, 1e-6) ? 0 : Enumerable.Range(0, flat.Count).Min(i => Polyline2.SegmentDistance(pt, flat[i], flat[(i + 1) % flat.Count]));
            var d = off + outside;
            if (best == null || d < best.Value.D) best = (d, name, loop, f.Normal);
        }
        if (best is not { } hit || hit.D > 0.05) return null;
        var lp = hit.Loop;
        var wl = lp.Select(place).ToList();
        var k = Enumerable.Range(0, wl.Count).OrderBy(i => BrepPick.SegDistance(wl[i], wl[(i + 1) % wl.Count], at)).First();
        var side = SideOfEdge(lp[k], lp[(k + 1) % lp.Count], hit.N, lp.Aggregate(Vec3.Zero, (x, y) => x + y) * (1.0 / lp.Count));
        if (side == null) return null;
        var (s0, s1) = (wl[k], wl[(k + 1) % wl.Count]);
        var along = (s1 - s0).Normalized();
        var wn = dir(hit.N).Normalized();
        var lit = hitN.Length > 1e-9 && Vec3.Dot(hitN.Normalized(), wn) < 0 ? -wn : wn;
        var inward = Vec3.Cross(wn, along).Normalized();
        var centreW = wl.Aggregate(Vec3.Zero, (x, y) => x + y) * (1.0 / wl.Count);
        if (Vec3.Dot(inward, centreW - s0) < 0) inward = -inward;
        var length = (s1 - s0).Length;
        Vec3 OnFace(Vec3 v) => v + lit * Vec3.Dot(at - v, lit);
        var mid = OnFace((s0 + s1) * 0.5 + inward * Math.Min(0.05, length / 6));
        var half = Math.Max(0.03, length / 6);
        var head = Math.Min(half * 0.4, 0.06);
        var (tail, tip) = (mid - along * half, mid + along * half);
        return new JsonObject
        {
            ["body"] = hit.Name, ["side"] = side, ["label"] = string.Create(CultureInfo.InvariantCulture, $"{hit.Name}: grain along its {side} edge ({length * 1000:0} mm)"),
            ["normal"] = V(lit), ["outline"] = new JsonArray([.. wl.Select(p => (JsonNode)V(OnFace(p)))]),
            ["arrow"] = new JsonArray((JsonNode)new JsonArray(V(tail), V(tip)), (JsonNode)new JsonArray(V(tip), V(tip - along * head + inward * head * 0.6)), (JsonNode)new JsonArray(V(tip), V(tip - along * head - inward * head * 0.6))),
        };
    }

    public static void Register(IModuleRegistry r)
    {
        // Panels made from a driving body's faces (forum topics 491, 493).
        r.Command("addPartPanel", "Panel from face", Add);
        r.Query("drivingFaces", DrivingFaces);
        r.Query("drivingFaceAt", DrivingFaceAt);
        // Joints between panels (decision 3187) and the edge that leads a panel's grain (decision 3188).
        r.Command("partPanelJoint", "Panel joint", Joint);
        // catalogue description: A part's panel joints (decision 3187): {partId | id}. Nothing changes; studio.partPanelJoint sets one.
        r.Query("partPanelJoints", Joints);
        r.Query("panelGrainAt", GrainAt);
    }
}
