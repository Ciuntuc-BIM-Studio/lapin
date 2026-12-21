using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Architecture.Stairs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Roofs;

/// <summary>
/// Roof cut-outs (decision 1155, docs/plan-roof-cutout.md): a recessed balcony cut into a slope (a <i>Dacheinschnitt</i>, a roof
/// terrace), a third kind of roof opening kept on its roof beside roof windows and dormers. Laid out in its slope's frame (u
/// along the eave from its middle, s up the slope in plan from its front line): the roof opened over it (its hole on the plane,
/// or a notch in the plane's outline when its front is on the eave), its floor falling to the front, two cheek walls to the
/// roof's top, a parapet at the front (the roof's own cut front when set back, or a guard of its own), a railing, the covering
/// returned over the cheeks, and its back wall: a wall element that takes doors (<see cref="BackWalls"/>) or a part of the roof.
/// </summary>
public static class RoofCutouts
{
    public const double DefaultWidth = 2.5, DefaultDepth = 2.0;
    /// <summary>The smallest a cut-out is made, m: its width and its depth.</summary>
    public const double MinSize = 0.8;

    public static readonly string[] Fronts = ["setback", "eave"];
    public static readonly string[] FloorModes = ["parapet", "level"];
    public static readonly string[] BackWallModes = ["wall", "part"];
    public static readonly string[] Guards = ["railing", "parapet", "none"];
    public static IReadOnlyList<string> RailStyles => StairSpec.RailingStyles;

    /// <summary>The fields a cut-out keeps beyond its place and width (<see cref="RoofOpening.Fields"/>), as the commands take them.</summary>
    public static readonly string[] NumberFields = ["depth", "floorValue", "floorThickness", "fall", "wallThickness", "guardHeight", "covered"];
    public static readonly string[] TextFields = ["front", "floorMode", "backWall", "guard", "railStyle", "floorTypeId", "wallTypeId"];

    /// <summary>A cut-out's settings read from its entry, the types' thicknesses and materials from the model.</summary>
    public sealed record Spec(double Width, double Depth, bool AtEave, string FloorMode, double FloorValue, double FloorThickness, string? FloorMaterial,
        double Fall, double WallThickness, string? WallMaterial, string? WallTypeId, string BackWall, string Guard, double GuardHeight, string RailStyle,
        bool Flashing, double Covered);

    static string Pick(string? v, string[] choices, string fallback) => v != null && choices.Contains(v) ? v : fallback;

    public static Spec SpecOf(RoofOpening n, IModelView m)
    {
        var o = n.Fields;
        var atEave = (string?)o["front"] == "eave";
        var floorMode = Pick((string?)o["floorMode"], FloorModes, atEave ? "level" : "parapet");
        var (ft, fm) = TypeLayers(m, (string?)o["floorTypeId"], IfcClass.SlabType);
        var (wt, wm) = TypeLayers(m, (string?)o["wallTypeId"], IfcClass.WallType);
        return new Spec(n.Width, n.Length, atEave, floorMode, Json.Number(o["floorValue"]) ?? (floorMode == "parapet" ? 1.0 : 0),
            ft ?? Math.Clamp(Json.Number(o["floorThickness"]) ?? 0.2, 0.05, 1), fm, Math.Clamp(Json.Number(o["fall"]) ?? 1.5, 0, 10),
            wt ?? Math.Clamp(Json.Number(o["wallThickness"]) ?? 0.2, 0.05, 1), wm, wt != null ? (string?)o["wallTypeId"] : null,
            Pick((string?)o["backWall"], BackWallModes, "wall"), Pick((string?)o["guard"], Guards, "railing"),
            Math.Clamp(Json.Number(o["guardHeight"]) ?? 1.0, 0.3, 2.5), Pick((string?)o["railStyle"], [.. StairSpec.RailingStyles], "bar"),
            o["flashing"] is not JsonValue fv || !fv.TryGetValue<bool>(out var fb) || fb, Math.Max(0, Json.Number(o["covered"]) ?? 0));
    }

    /// <summary>A type's whole thickness and its thickest layer's material; nulls without such a type.</summary>
    static (double? Thickness, string? Material) TypeLayers(IModelView m, string? typeId, string cls)
    {
        if (typeId is not { Length: > 0 } || m.Get(typeId) is not { } type || type.Class != cls) return (null, null);
        var layers = LayerSets.LayersOf(m, typeId);
        var t = layers.Sum(l => l.Thickness);
        if (layers.Count == 0 || t <= 0.01) return (null, null);
        var mat = layers.MaxBy(l => l.Thickness)!.Material;
        return (t, mat is { Length: > 0 } ? Materials.Find(m, mat)?.Id ?? mat : null);
    }

    /// <summary>
    /// A cut-out laid out on its slope: its front line's middle <see cref="C"/> (on the eave line when it opens onto it), the
    /// slope's frame, its sizes, the plane's height (the rafters' underside) and the roof's top over it, its floor's top at the
    /// back wall (<see cref="Zf"/>), falling to the front.
    /// </summary>
    public sealed record Layout(string Id, string Name, Vec2 C, Vec2 D, Vec2 N, Func<Vec2, double> Plane, double TopOffset, Spec Spec, double Zf)
    {
        public double W => Spec.Width;
        public double Depth => Spec.Depth;
        public bool AtEave => Spec.AtEave;
        /// <summary>How deep the roof is open: the depth less what the roof still covers at the back.</summary>
        public double Open => Depth - Math.Min(Spec.Covered, Depth);
        public double Tc => Spec.WallThickness;
        public Vec2 Plan(double u, double s) => C + D * u + N * s;
        public Vec3 P(double u, double s, double z) => Plan(u, s).At(z);
        public double ZPlane(double s) => Plane(Plan(0, s));
        public double ZTop(double s) => ZPlane(s) + TopOffset;
        public double FloorTop(double s) => Zf - Spec.Fall / 100 * (Depth - s);
        /// <summary>The walls' foot: the floor's underside at its front, its lowest.</summary>
        public double Zb => FloorTop(0) - Spec.FloorThickness;
        /// <summary>A wall across the front: the roof's own cut front when set back, or the parapet asked for.</summary>
        public bool Upstand => !AtEave || Spec.Guard == "parapet";
        public double UpstandTop => Spec.Guard == "parapet" ? Math.Max(AtEave ? double.NegativeInfinity : ZTop(0), FloorTop(0) + Spec.GuardHeight) : ZTop(0);
        /// <summary>The hole the roof gets, on the plane, counter-clockwise in plan.</summary>
        public Vec3[] Hole => [On(-W / 2, 0), On(W / 2, 0), On(W / 2, Open), On(-W / 2, Open)];
        Vec3 On(double u, double s) { var q = Plan(u, s); return q.At(Plane(q)); }
        /// <summary>The clear height at the back wall: the floor's top to the roof's underside.</summary>
        public double BackHeight => ZPlane(Depth) - Zf;
    }

    /// <summary>The plane's eave in plan: its lowest edge running along the eave (the longest, if several).</summary>
    static (Vec2 A, Vec2 B)? EaveOf(RoofOpenings.Host h)
    {
        var pts = h.Plane.Points;
        var low = pts.Min(q => q.Z);
        (Vec2 A, Vec2 B)? best = null;
        for (var i = 0; i < pts.Count; i++)
        {
            var (a, b) = (pts[i], pts[(i + 1) % pts.Count]);
            if (Math.Abs(a.Z - low) > 1e-6 || Math.Abs(b.Z - low) > 1e-6) continue;
            var e = b.Xy - a.Xy;
            if (e.Length < 1e-6 || Math.Abs(Vec2.Cross(e.Normalized(), h.D)) > 1e-4) continue;
            if (best is not { } bb || e.Length > (bb.B - bb.A).Length) best = (a.Xy, b.Xy);
        }
        return best;
    }

    /// <summary>A cut-out on its slope, or null with the reason (by its name) when it does not fit.</summary>
    public static RoofOpenings.Placed? Place(RoofOpening n, RoofOpenings.Host h, Roof.Resolved r, IModelView m, List<string> diags)
    {
        var spec = SpecOf(n, m);
        var c = n.At;
        var plan = h.Plane.Points.Select(q => q.Xy).ToList();
        var inset = Polygon2.Offset(Polygon2.EnsureCcw(plan).ToList(), plan.Select(_ => -0.15).ToArray());
        if (spec.AtEave)
        {
            if (EaveOf(h) is not { } e) { diags.Add($"„{n.Name}” has no eave to open onto on its slope."); return null; }
            c += h.N * Vec2.Dot(e.A - c, h.N);
            var (ua, ub) = (Vec2.Dot(e.A - c, h.D), Vec2.Dot(e.B - c, h.D));
            if (-spec.Width / 2 < Math.Min(ua, ub) + 0.15 - 1e-9 || spec.Width / 2 > Math.Max(ua, ub) - 0.15 + 1e-9)
            { diags.Add($"„{n.Name}” does not fit on the slope (at least 150 mm from its edges)."); return null; }
        }
        var cos = Math.Cos(Math.Atan(h.Tan));
        var top = r.Thickness / cos;
        var storeyTop = r.PlateZ - r.Roof.Num("eaveOffset");
        // The floor's top at the back wall: under the roof's top at the front by the parapet's height, or at its level.
        var draft = new Layout(n.Id, n.Name, c, h.D, h.N, h.Z, top, spec, 0);
        var frontFloor = spec.FloorMode == "level" ? storeyTop + spec.FloorValue : draft.ZTop(0) - spec.FloorValue;
        var l = draft with { Zf = frontFloor + spec.Fall / 100 * spec.Depth };
        if (spec.Covered > spec.Depth - 0.5 + 1e-9) { diags.Add($"„{n.Name}”: the roof would cover it all; leave at least 500 mm of it open."); return null; }
        // Past the slope's edges (hips, ridges, verges, valleys): 150 mm, as every opening; at the eave its front is the eave.
        var check = spec.AtEave
            ? new[] { l.Plan(-l.W / 2, Math.Min(0.2, l.Open)), l.Plan(l.W / 2, Math.Min(0.2, l.Open)), l.Plan(l.W / 2, l.Depth), l.Plan(-l.W / 2, l.Depth) }
            : [l.Plan(-l.W / 2, 0), l.Plan(l.W / 2, 0), l.Plan(l.W / 2, l.Depth), l.Plan(-l.W / 2, l.Depth)];
        if (check.Any(q => !Polygon2.Contains(inset, q))) { diags.Add($"„{n.Name}” does not fit on the slope (at least 150 mm from its edges)."); return null; }
        if (l.FloorTop(0) > l.ZTop(0) + 1e-6) { diags.Add($"„{n.Name}”: its floor would stand above the roof at its front; set it lower."); return null; }
        if (l.BackHeight < 1.0) { diags.Add($"„{n.Name}” would be under 1 m high at its back wall; set its floor lower or make it shallower."); return null; }
        if (l.BackHeight < 2.0) diags.Add($"„{n.Name}” is {l.BackHeight.ToString("0.00", CultureInfo.InvariantCulture)} m high at its back wall, under 2 m.");
        return new RoofOpenings.Placed(n, h, c, l.Hole) { Cutout = l };
    }

    // ─── Across a ridge, a hip or a valley ─────────────────────────────────

    /// <summary>How far a through cut-out keeps from the roof's eaves and verges, m: as every opening from its slope's edges.</summary>
    const double EdgeMargin = 0.15;

    /// <summary>
    /// Whether the cut-out's outline (its width along its slope's eave, its depth up the slope in plan, from its front line's
    /// middle) leaves the slope it stands on: it then crosses a ridge, a hip or a valley (or the roof's edge), and is no balcony
    /// but the roof opened through (<see cref="Through"/>). One that opens onto the eave never is.
    /// </summary>
    public static bool Crosses(RoofOpening n, RoofOpenings.Host h, IModelView m)
    {
        if ((string?)n.Fields["front"] == "eave") return false;
        var plan = h.Plane.Points.Select(q => q.Xy).ToList();
        return Corners(n, h, 0).Any(q => !Polygon2.Contains(plan, q, 1e-6));
    }

    /// <summary>The outline's corners in plan, grown by <paramref name="grow"/> on every side; counter-clockwise.</summary>
    static List<Vec2> Corners(RoofOpening n, RoofOpenings.Host h, double grow)
    {
        var (a, d) = (n.Width / 2 + grow, n.Length + grow);
        Vec2 At(double u, double s) => n.At + h.D * u + h.N * s;
        return Polygon2.EnsureCcw([At(-a, -grow), At(a, -grow), At(a, d), At(-a, d)]).ToList();
    }

    /// <summary>The part of a ring inside a convex counter-clockwise one.</summary>
    static List<Vec2> Inside(IReadOnlyList<Vec2> ring, IReadOnlyList<Vec2> convex)
    {
        var o = ring.ToList();
        for (var i = 0; i < convex.Count && o.Count >= 3; i++)
        {
            var (p, e) = (convex[i], convex[(i + 1) % convex.Count] - convex[i]);
            o = Polygon2.ClipHalf(o, x => Vec2.Cross(e, x - p));
        }
        return o;
    }

    /// <summary>
    /// A cut-out across a ridge, a hip or a valley (decisions 4200–4204), laid on the roof: its outline in plan, as a cut-out on
    /// one slope is given (in the frame of the slope under its front line's middle), and a piece on every plane it covers, each
    /// the part of the outline over that plane (<see cref="RoofOpenings.Placed.Through"/>). The roof is opened through over it;
    /// nothing of a balcony is built (a floor, cheeks, a parapet and a back wall belong to one slope). Null with the reason when
    /// it reaches within 150 mm of an eave or a verge, or past the roof.
    /// </summary>
    public static List<RoofOpenings.Placed>? Through(RoofOpening n, RoofOpenings.Host h, RoofShape s, List<string> diags)
    {
        if (n.Width < MinSize - 1e-9 || n.Length < MinSize - 1e-9) { diags.Add($"„{n.Name}” is under {MinSize * 1000:0} mm wide or deep."); return null; }
        var plans = s.Planes.Select(p => (IReadOnlyList<Vec2>)Polygon2.EnsureCcw(p.Points.Select(q => q.Xy).ToList()).ToList()).ToList();
        // The planes cover the roof once: what they hold of the outline grown by the margin is all of it, or it is too near an edge.
        var grown = Corners(n, h, EdgeMargin);
        var held = plans.Sum(p => Inside(p, grown) is { Count: >= 3 } part ? Math.Abs(Polygon2.SignedArea(part)) : 0);
        if (held < Math.Abs(Polygon2.SignedArea(grown)) - 1e-6)
        { diags.Add($"„{n.Name}” does not fit on the roof (at least 150 mm from its eaves and verges)."); return null; }
        var outline = Corners(n, h, 0);
        var o = new List<RoofOpenings.Placed>();
        for (var i = 0; i < s.Planes.Count; i++)
        {
            if (Inside(plans[i], outline) is not { Count: >= 3 } part || Math.Abs(Polygon2.SignedArea(part)) < 1e-6) continue;
            var host = i == h.PlaneIndex ? h : RoofOpenings.HostOf(s, i);
            o.Add(new RoofOpenings.Placed(n, host, n.At, [.. part.Select(q => q.At(host.Z(q)))]) { Through = true, Outline = o.Count == 0 ? outline : null });
        }
        return o.Count > 0 ? o : null;
    }

    /// <summary>The through cut-outs' pieces as regions taken away from their planes: the roof's lines (its ridges, hips, valleys) stop at them, in plan and in the takeoff.</summary>
    public static List<RoofJunctions.Cut> ThroughCuts(IEnumerable<RoofOpenings.Placed> placed) =>
        [.. placed.Where(p => p.Through).Select(p => new RoofJunctions.Cut(p.Host.PlaneIndex, [.. p.Hole.Select(q => q.Xy)], Math.Cos(p.Host.Plane.Pitch * Math.PI / 180)))];

    /// <summary>The through cut-outs' outlines; none (and nothing placed) on a roof without cut-outs.</summary>
    public static List<RoofOpenings.Placed> ThroughOf(Entity roof, RoofShape shape, IModelView m) =>
        roof.Attrs["openings"] is JsonArray list && list.Any(x => (string?)x?["kind"] == RoofOpening.Cutout)
            ? [.. RoofOpenings.Place(roof, shape, m, []).Where(p => p.Through)] : [];

    /// <summary>
    /// The roof's parts opened through over the outlines (decision 4201): each cut by the outline's plumb prism, so its deck, its
    /// covering or layers, and whatever timber, batten or gutter still stands in it end on the outline's faces. Keys (and GlobalIds) stay.
    /// </summary>
    public static List<GeometryPart> Open(IReadOnlyList<GeometryPart> parts, IReadOnlyList<RoofOpenings.Placed> through, ISolidBooleans booleans, List<string> diags)
    {
        var outlines = through.Where(p => p.Outline != null).Select(p => p.Outline!).ToList();
        var bounds = parts.Select(p => Measure.Bounds(p.Solid)).OfType<(Vec3 Min, Vec3 Max)>().ToList();
        if (outlines.Count == 0 || bounds.Count == 0) return [.. parts];
        var (z0, z1) = (bounds.Min(b => b.Min.Z) - 0.1, bounds.Max(b => b.Max.Z) + 0.1);
        var tools = outlines.Select(c => Prism.ExtrudeFootprint(c, z0, z1 - z0, "roof-cutout")).OfType<Solid>().ToList();
        return RoofJunctions.Less(parts, tools, booleans, diags, "where a cut-out opens the roof");
    }

    /// <summary>
    /// A plane's band outline notched by the cut-outs that open onto its eave: each one's front corners on the eave edge, its back
    /// corners up the slope, the outline going round them. Lifted points (the band's underside) keep their plane.
    /// </summary>
    public static Vec3[] Notched(IReadOnlyList<Vec3> profile, IEnumerable<RoofOpenings.Placed> notches)
    {
        var ring = profile.ToList();
        var z = RoofSolver.PlaneZ(ring);
        foreach (var p in notches)
        {
            var l = p.Cutout!;
            var (fl, fr, bl, br) = (l.Plan(-l.W / 2, 0), l.Plan(l.W / 2, 0), l.Plan(-l.W / 2, l.Open), l.Plan(l.W / 2, l.Open));
            for (var i = 0; i < ring.Count; i++)
            {
                var (a, b) = (ring[i].Xy, ring[(i + 1) % ring.Count].Xy);
                var e = b - a;
                var len2 = Vec2.Dot(e, e);
                if (len2 < 1e-12) continue;
                double T(Vec2 q) => Vec2.Dot(q - a, e) / len2;
                double Off(Vec2 q) => Math.Abs(Vec2.Cross(e, q - a)) / Math.Sqrt(len2);
                if (Off(fl) > 1e-5 || Off(fr) > 1e-5) continue;
                var (tl, tr) = (T(fl), T(fr));
                if (Math.Min(tl, tr) < 1e-9 || Math.Max(tl, tr) > 1 - 1e-9) continue;
                var seq = tl < tr ? new[] { fl, bl, br, fr } : [fr, br, bl, fl];
                ring.InsertRange(i + 1, seq.Select(q => q.At(z(q))));
                break;
            }
        }
        return [.. ring];
    }

    // ─── What is built ─────────────────────────────────────────────────────

    /// <summary>The key of a cut-out's part: its kind and the cut-out's id (so its GlobalId is derived from it and stays).</summary>
    public static string Key(string kind, string id) => $"cutout-{kind}:{id}";

    /// <summary>The cut-out's cheeks' side profile (s, z): from the front to the back, on the walls' foot, up to the roof's top (its underside where it still covers it).</summary>
    static List<(double S, double Z)> CheekProfile(Layout l)
    {
        var o = new List<(double, double)> { (0, l.Zb), (l.Depth, l.Zb) };
        if (l.Open < l.Depth - 1e-9)
        {
            o.Add((l.Depth, l.ZPlane(l.Depth)));
            o.Add((l.Open, l.ZPlane(l.Open)));
            o.Add((l.Open, l.ZTop(l.Open)));
        }
        else o.Add((l.Depth, l.ZTop(l.Depth)));
        o.Add((0, l.ZTop(0)));
        return o;
    }

    static string Color(IModelView m, string? material, string fallback) => material != null ? Materials.ColorOf(m, material) : fallback;

    /// <summary>The cut-out's parts, each keyed by its id, and its outline in plan.</summary>
    public static (List<GeometryPart> Parts, PlanItem Plan) Geometry(RoofOpenings.Placed p, Entity roof, IModelView m)
    {
        var l = p.Cutout!;
        var s = l.Spec;
        var id = l.Id;
        var parts = new List<GeometryPart>();
        var a = l.W / 2;
        var tc = l.Tc;
        var wallColor = Color(m, s.WallMaterial, "#ece8df");
        Vec3 Across(double u) => new(l.D.X * u, l.D.Y * u, 0);
        Vec3 Up(double v) => new(l.N.X * v, l.N.Y * v, 0);

        // The cheeks: from the floor's foot to the roof's top, the roof's cut faces on their outer faces.
        var cheeks = new List<Solid>();
        var side = CheekProfile(l);
        foreach (var u0 in new[] { -a, a - tc })
            if (Prism.ExtrudeOriented(side.Select(q => l.P(u0, q.S, q.Z)).ToList(), Across(tc), "cutout-cheek") is { } cheek) cheeks.Add(cheek);
        if (cheeks.Count > 0) parts.Add(new GeometryPart("Cut-out cheeks", wallColor, Openings.Combine(cheeks, "cutout-cheek"), s.WallMaterial, Key("walls", id)));

        // Across the front: the wall under the roof's cut front edge, or the parapet asked for.
        var s0 = 0.0;
        if (l.Upstand)
        {
            s0 = tc;
            var t = l.UpstandTop;
            if (Prism.ExtrudeOriented([l.P(-a + tc, 0, l.Zb), l.P(a - tc, 0, l.Zb), l.P(a - tc, 0, t), l.P(-a + tc, 0, t)], Up(tc), "cutout-parapet") is { } up)
                parts.Add(new GeometryPart("Cut-out parapet", wallColor, up, s.WallMaterial, Key("parapet", id)));
        }

        // The floor between them, falling to the front.
        if (Prism.ExtrudeOriented([l.P(-a + tc, s0, l.FloorTop(s0)), l.P(a - tc, s0, l.FloorTop(s0)), l.P(a - tc, l.Depth, l.Zf), l.P(-a + tc, l.Depth, l.Zf)],
                new Vec3(0, 0, -s.FloorThickness), "cutout-floor") is { } floor)
            parts.Add(new GeometryPart("Cut-out floor", Color(m, s.FloorMaterial, "#cfcac0"), floor, s.FloorMaterial, Key("floor", id)));

        // The back wall as a part of the roof, when it is not a wall of its own.
        if (s.BackWall == "part" && Prism.ExtrudeOriented([l.P(-a, l.Depth, l.Zb), l.P(a, l.Depth, l.Zb), l.P(a, l.Depth, l.ZPlane(l.Depth)), l.P(-a, l.Depth, l.ZPlane(l.Depth))], Up(tc), "cutout-back") is { } back)
            parts.Add(new GeometryPart("Cut-out back wall", wallColor, back, s.WallMaterial, Key("backwall", id)));

        // The railing on the parapet (or at the floor's front edge), up to the guard's height over the floor.
        if (Railing(l) is { } rail)
        {
            var (metal, glass) = Railings.Solids(rail.Path, new StairRailing("both", rail.Height, 0.045, 0.04, 1.2, s.RailStyle, "round", 0.11, 0, 0, "#3a3d42"));
            if (metal.Count > 0) parts.Add(new GeometryPart("Cut-out railing", "#3a3d42", Openings.Combine(metal, "railing"), null, Key("railing", id)));
            if (glass.Count > 0) parts.Add(new GeometryPart("Cut-out railing glass", "#9cc8e8", Openings.Combine(glass, "glass"), null, Key("glass", id)));
        }

        // The covering returned over the cheeks' tops and the parapet's.
        if (s.Flashing)
        {
            const double t = 0.02, lap = 0.05;
            var bands = new List<Solid>();
            var end = l.Open;
            foreach (var (u0, u1) in new[] { (-a - lap, -a + tc + 0.02), (a - tc - 0.02, a + lap) })
                if (Prism.ExtrudeOriented([l.P(u0, 0, l.ZTop(0)), l.P(u1, 0, l.ZTop(0)), l.P(u1, end, l.ZTop(end)), l.P(u0, end, l.ZTop(end))], new Vec3(0, 0, t), "cutout-flashing") is { } band)
                    bands.Add(band);
            if (l.Upstand && Prism.ExtrudeOriented([l.P(-a, -lap, l.UpstandTop), l.P(a, -lap, l.UpstandTop), l.P(a, tc + 0.02, l.UpstandTop), l.P(-a, tc + 0.02, l.UpstandTop)], new Vec3(0, 0, t), "cutout-flashing") is { } capping)
                bands.Add(capping);
            if (bands.Count > 0)
                parts.Add(new GeometryPart("Cut-out flashing", RoofCoverings.ColorOf(roof, m, Roof.Resolve(roof, m)?.Covering ?? RoofCatalog.CoveringOf(null)), Openings.Combine(bands, "cutout-flashing"),
                    RoofCoverings.MaterialOf(roof, m), Key("flashing", id)));
        }
        return (parts, new PlanItem("overhead", true, [l.Plan(-a, 0), l.Plan(a, 0), l.Plan(a, l.Depth), l.Plan(-a, l.Depth)]));
    }

    /// <summary>The railing's foot line and height: on the parapet (or the floor's front edge), up to the guard's height; null when none is wanted or the parapet already guards.</summary>
    static (List<Vec3> Path, double Height)? Railing(Layout l)
    {
        if (l.Spec.Guard != "railing") return null;
        var a = l.W / 2 - l.Tc;
        var (sr, z) = l.Upstand ? (l.Tc / 2, l.UpstandTop) : (0.06, l.FloorTop(0.06));
        var height = l.FloorTop(0) + l.Spec.GuardHeight - z;
        if (height < 0.15 || a < 0.1) return null;
        return ([l.P(-a, sr, z), l.P(a, sr, z)], Math.Max(0.3, height));
    }

    /// <summary>What the cut-outs count: how many, their floors' area, their walls' (cheeks, parapets, a back wall built with the roof), their railings' length.</summary>
    public static IEnumerable<Quantity> Quantities(IReadOnlyList<RoofOpenings.Placed> placed)
    {
        var cuts = placed.Where(p => p.Cutout != null).Select(p => p.Cutout!).ToList();
        if (cuts.Count == 0) yield break;
        yield return new Quantity("RoofCutouts", cuts.Count, "COUNT", "Roof cut-outs");
        yield return new Quantity("CutoutFloorArea", cuts.Sum(l => (l.W - 2 * l.Tc) * (l.Depth - (l.Upstand ? l.Tc : 0))), "AREA", "Cut-out floors");
        double Walls(Layout l)
        {
            var side = CheekProfile(l);
            var area = 2 * RoofOpenings.Area(side.Select(q => l.P(0, q.S, q.Z)).ToList());
            if (l.Upstand) area += (l.W - 2 * l.Tc) * (l.UpstandTop - l.Zb);
            if (l.Spec.BackWall == "part") area += l.W * (l.ZPlane(l.Depth) - l.Zb);
            return area;
        }
        yield return new Quantity("CutoutWallArea", cuts.Sum(Walls), "AREA", "Cut-out walls (cheeks, parapets)");
        var rails = cuts.Where(l => Railing(l) != null).Sum(l => l.W - 2 * l.Tc);
        if (rails > 0) yield return new Quantity("CutoutRailingLength", rails, "LENGTH", "Cut-out railings");
    }

    // ─── The configurator's preview ────────────────────────────────────────

    static JsonArray Pt(double s, double z) => new(Math.Round(s, 4), Math.Round(z, 4));
    static JsonArray Poly(IEnumerable<(double S, double Z)> pts) => new([.. pts.Select(p => (JsonNode)Pt(p.S, p.Z))]);

    /// <summary>
    /// The section through a cut-out's middle, as the engine builds it (s from its front line, z over the floor's top at the back
    /// wall): the roof cut before and behind it, the floor, a cheek seen beyond, the parapet, the back wall, the railing; with a
    /// summary, or the reason it does not fit. The cut-out is <paramref name="entry"/> (a draft, or one the roof holds).
    /// </summary>
    public static JsonObject Preview(Entity roof, JsonObject entry, IModelView m)
    {
        var o = new JsonObject();
        if (Roof.Resolve(roof, m) is not { } r || RoofTop.ShapeOf(roof, m) is not { } shape) { o["problem"] = "A cut-out needs a sloped roof."; return o; }
        if (RoofOpening.From(entry) is not { } n) { o["problem"] = "No such cut-out."; return o; }
        var host = RoofOpenings.HostAt(shape, n.At);
        if (host == null) { o["problem"] = $"„{n.Name}” lies on no slope of the roof."; return o; }
        var diags = new List<string>();
        // Across a ridge, a hip or a valley (decision 4200): no balcony to draw, the roof opened through.
        if (Crosses(n, host, m))
        {
            if (Through(n, host, shape, diags) is not { } pieces) { o["problem"] = diags.FirstOrDefault() ?? "It does not fit on the roof."; return o; }
            o["through"] = true;
            o["note"] = "It crosses a ridge, a hip or a valley: the roof is opened through over its outline, with no floor, walls or railing.";
            o["summary"] = new JsonArray(
                new JsonArray("Opening in plan", $"{(n.Width * n.Length).ToString("0.00", CultureInfo.InvariantCulture)} m²"),
                new JsonArray("Slopes opened", pieces.Count.ToString(CultureInfo.InvariantCulture)),
                new JsonArray("Roof taken away", $"{pieces.Sum(p => RoofOpenings.Area(p.Hole)).ToString("0.00", CultureInfo.InvariantCulture)} m²"));
            return o;
        }
        if (Place(n with { Kind = RoofOpening.Cutout }, host, r, m, diags) is not { Cutout: { } l })
        {
            o["problem"] = diags.FirstOrDefault() ?? "It does not fit on the roof.";
            return o;
        }
        var z0 = l.Zf;
        (double, double) Q(double s, double z) => (s, z - z0);
        var plane = host.Plane.Points.Select(q => Vec2.Dot(q.Xy - l.C, l.N)).ToList();
        var (lo, hi) = (Math.Max(plane.Min(), -1.5), Math.Min(plane.Max(), l.Depth + 1.5));
        var roofParts = new JsonArray();
        if (!l.AtEave && lo < -1e-6) roofParts.Add((JsonNode)Poly([Q(lo, l.ZPlane(lo)), Q(0, l.ZPlane(0)), Q(0, l.ZTop(0)), Q(lo, l.ZTop(lo))]));
        if (hi > l.Open + 1e-6) roofParts.Add((JsonNode)Poly([Q(l.Open, l.ZPlane(l.Open)), Q(hi, l.ZPlane(hi)), Q(hi, l.ZTop(hi)), Q(l.Open, l.ZTop(l.Open))]));
        o["roof"] = roofParts;
        var s0 = l.Upstand ? l.Tc : 0;
        o["floor"] = Poly([Q(s0, l.FloorTop(s0)), Q(l.Depth, l.Zf), Q(l.Depth, l.Zf - l.Spec.FloorThickness), Q(s0, l.FloorTop(s0) - l.Spec.FloorThickness)]);
        o["cheek"] = Poly(CheekProfile(l).Select(q => Q(q.S, q.Z)));
        if (l.Upstand) o["parapet"] = Poly([Q(0, l.Zb), Q(l.Tc, l.Zb), Q(l.Tc, l.UpstandTop), Q(0, l.UpstandTop)]);
        var tb = l.Spec.BackWall == "part" ? l.Tc : BackWallThickness(m, l);
        o["back"] = Poly([Q(l.Depth, l.Spec.BackWall == "part" ? l.Zb : l.Zf), Q(l.Depth + tb, l.Spec.BackWall == "part" ? l.Zb : l.Zf), Q(l.Depth + tb, l.ZPlane(l.Depth)), Q(l.Depth, l.ZPlane(l.Depth))]);
        if (Railing(l) is { } rail)
        {
            var sr = Vec2.Dot(rail.Path[0].Xy - l.C, l.N);
            o["railing"] = Poly([Q(sr, rail.Path[0].Z), Q(sr, rail.Path[0].Z + rail.Height)]);
        }
        static string M(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        o["summary"] = new JsonArray(
            new JsonArray("Floor", $"{M((l.W - 2 * l.Tc) * (l.Depth - s0))} m²"),
            new JsonArray("Clear height at the back wall", $"{M(l.BackHeight)} m"),
            new JsonArray("Parapet over the floor", l.Upstand ? $"{M(l.UpstandTop - l.FloorTop(0))} m" : "—"),
            new JsonArray("Floor over the storey", $"{M(l.FloorTop(0) - (r.PlateZ - r.Roof.Num("eaveOffset")))} m"));
        if (diags.Count > 0) o["note"] = diags[0];
        return o;
    }

    /// <summary>The back wall's thickness: its type's, else the cut-out's walls'.</summary>
    static double BackWallThickness(IModelView m, Layout l) =>
        l.Spec.WallTypeId is { } t && LayerSets.LayersOf(m, t) is { Count: > 0 } layers ? layers.Sum(x => x.Thickness) : l.Tc;

    // ─── The back wall, a wall of its own ──────────────────────────────────

    /// <summary>The attribute a cut-out's back wall names it by: {roofId, id}.</summary>
    public const string LinkKey = "roofCutout";

    public static (string RoofId, string Id)? LinkOf(Entity wall) =>
        wall.Class == IfcClass.Wall && wall.Attrs[LinkKey] is JsonObject o && (string?)o["roofId"] is { } r && (string?)o["id"] is { } i ? (r, i) : null;

    /// <summary>
    /// The cut-outs' back walls kept with them (decision 1155), after every command, in its undo step: a cut-out whose back wall is
    /// a wall (<c>backWall: wall</c>) has one, an IfcWall on the storey at its floor's level, its first (exterior) face on the back
    /// line, from the floor's top at the back to the roof's underside, as wide as the cut-out, attached to no roof (<c>roofTop:
    /// none</c>); made, moved, resized and retyped as the cut-out and its roof change, taken away with them (the doors in it with
    /// it); its GlobalId stays. Deleted by hand, its cut-out builds it with the roof instead (<c>backWall: part</c>); retyped by
    /// hand, the type becomes the cut-out's walls' type.
    /// </summary>
    public sealed class BackWalls : ICommandFollowUp
    {
        public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
        {
            var changes = edit.EntityChanges.ToList();
            if (changes.Count == 0) return result;
            var m = ctx.Model;
            var roofs = new HashSet<string>();
            var gone = new HashSet<string>();
            foreach (var c in changes)
            {
                if (c.After is { Class: IfcClass.Roof } ar) roofs.Add(ar.Id);
                else if (c.Before is { Class: IfcClass.Roof } br && c.After == null) gone.Add(br.Id);
                if (c.Before is { } bw && LinkOf(bw) is { } bl) roofs.Add(bl.RoofId);
                if (c.After is { } aw && LinkOf(aw) is { } al) roofs.Add(al.RoofId);
            }
            if (roofs.Count == 0 && gone.Count == 0) return result;
            // Deleted by hand: the cut-out builds it with the roof.
            foreach (var c in changes)
                if (c.After == null && c.Before is { } w && LinkOf(w) is { } link && m.Get(link.RoofId) is { Class: IfcClass.Roof } roof)
                    SetField(ctx, roof, link.Id, "backWall", "part");
            // Retyped by hand: the type becomes the cut-out's walls'.
            foreach (var rc in edit.RelationChanges.ToList())
            {
                if ((rc.After ?? rc.Before) is not { Class: IfcClass.RelDefinesByType } rel) continue;
                foreach (var wid in rel.Related)
                    if (m.Get(wid) is { } w && LinkOf(w) is { } link && Walls.TypeOf(m, wid) is { } type && m.Get(link.RoofId) is { Class: IfcClass.Roof } roof
                        && RoofOpenings.Of(roof).FirstOrDefault(o => o.Id == link.Id) is { } cut && (string?)cut.Fields["wallTypeId"] != type.Id
                        && !(cut.Fields["wallTypeId"] == null && changes.Any(x => x.Before == null && x.After?.Id == wid)))
                        SetField(ctx, roof, link.Id, "wallTypeId", type.Id);
            }
            var walls = m.OfClass(IfcClass.Wall).Where(w => LinkOf(w) is { } l && (roofs.Contains(l.RoofId) || gone.Contains(l.RoofId))).ToList();
            var delete = new List<string>();
            var kept = new HashSet<string>();
            foreach (var rid in roofs)
            {
                if (m.Get(rid) is not { Class: IfcClass.Roof } roof) continue;
                foreach (var (cut, wallId) in Sync(ctx, roof, walls)) kept.Add(wallId);
            }
            foreach (var w in walls) if (!kept.Contains(w.Id) && m.Get(w.Id) != null) delete.Add(w.Id);
            if (delete.Count > 0)
            {
                var del = (ctx.Services as ModuleCatalog)?.Command("element.delete") ?? throw new CommandException("Nothing can delete here.");
                del.Handler(ctx, new JsonObject { ["ids"] = new JsonArray([.. delete.Select(x => (JsonNode)x)]) });
            }
            return result;
        }

        static void SetField(ICommandContext ctx, Entity roof, string id, string key, JsonNode value)
        {
            var current = ctx.Model.Get(roof.Id) ?? roof;
            var attrs = current.CloneAttrs();
            if (attrs["openings"] is not JsonArray list) return;
            foreach (var o in list.OfType<JsonObject>())
                if ((string?)o["id"] == id && (string?)o["kind"] == RoofOpening.Cutout) o[key] = value.DeepClone();
            ctx.Replace(current.With(attrs: attrs));
        }

        /// <summary>Each cut-out of the roof that wants a back wall with its wall, made or brought to it; what it keeps.</summary>
        static IEnumerable<(string Cutout, string Wall)> Sync(ICommandContext ctx, Entity roof, List<Entity> walls)
        {
            var m = ctx.Model;
            roof = m.Get(roof.Id) ?? roof;
            if (RoofTop.ShapeOf(roof, m) is not { } shape) yield break;
            var placed = RoofOpenings.Place(roof, shape, m, []).Where(p => p.Cutout is { Spec.BackWall: "wall" }).ToList();
            foreach (var p in placed)
            {
                var l = p.Cutout!;
                // Its own; else one whose cut-out went to another roof (a roof split) and is no longer there.
                var wall = walls.FirstOrDefault(w => LinkOf(w) is { } k && k.RoofId == roof.Id && k.Id == l.Id)
                    ?? walls.FirstOrDefault(w => LinkOf(w) is { } k && k.Id == l.Id && k.RoofId != roof.Id
                        && (m.Get(k.RoofId) is not { } other || RoofOpenings.Of(other).All(o => o.Id != l.Id)));
                var id = Fit(ctx, roof, l, wall is null ? null : m.Get(wall.Id));
                if (wall != null && wall.Id == id) walls.Remove(wall);
                yield return (l.Id, id);
            }
        }

        /// <summary>The cut-out's back wall where it belongs: made when there is none, its axis set so its exterior face is on the back line.</summary>
        static string Fit(ICommandContext ctx, Entity roof, Layout l, Entity? wall)
        {
            var m = ctx.Model;
            var type = l.Spec.WallTypeId is { } tid && m.Get(tid) is { Class: IfcClass.WallType } t ? t : null;
            var (start, end) = (l.Plan(-l.W / 2, l.Depth), l.Plan(l.W / 2, l.Depth));
            if (wall == null)
            {
                // On the storey at its floor's level (the attic's, when there is one), else on the roof's.
                var storey = Spatial.Storeys(m).Where(s => s.Num("elevation") <= l.Zf + 0.05).MaxBy(s => s.Num("elevation"))
                    ?? Spatial.StoreyOf(m, roof.Id) ?? throw new CommandException("The roof is not on a storey.");
                wall = Walls.AddUnjoined(ctx, storey.Id, start, end, Math.Max(0.1, l.BackHeight), l.Zf - storey.Num("elevation"), type);
                wall = m.Get(wall.Id)!;
            }
            else if (type != null && Walls.TypeOf(m, wall.Id)?.Id != type.Id) { Walls.SetType(ctx, wall, type); wall = m.Get(wall.Id)!; }
            // The exterior (the first layer, the wall's right as drawn along the eave) faces the balcony: the axis that far up the slope.
            var yMin = Walls.Frame(wall, m)?.YMin ?? -Walls.DefaultThickness / 2;
            var shift = new Vec2(l.N.X, l.N.Y) * -yMin;
            var attrs = wall.CloneAttrs();
            attrs["start"] = new JsonArray(Math.Round(start.X + shift.X, 9), Math.Round(start.Y + shift.Y, 9));
            attrs["end"] = new JsonArray(Math.Round(end.X + shift.X, 9), Math.Round(end.Y + shift.Y, 9));
            attrs["height"] = Math.Round(Math.Max(0.1, l.BackHeight), 9);
            attrs["baseOffset"] = Math.Round(l.Zf - Spatial.Elevation(m, wall), 9);
            attrs["roofTop"] = "none";
            attrs[LinkKey] = new JsonObject { ["roofId"] = roof.Id, ["id"] = l.Id };
            var next = wall.With(attrs: attrs);
            if (!JsonNode.DeepEquals(next.Attrs, wall.Attrs)) ctx.Replace(next);
            return wall.Id;
        }
    }
}
