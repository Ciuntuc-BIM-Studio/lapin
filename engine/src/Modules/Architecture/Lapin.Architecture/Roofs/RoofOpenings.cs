using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Roofs;

/// <summary>
/// A roof window, a dormer or a roof cut-out (decision 1155), kept on its roof (<c>openings</c>): where it sits in plan and its
/// sizes (m, degrees); a cut-out's own settings are read from <see cref="Fields"/> (<see cref="RoofCutouts.Spec"/>).
/// </summary>
public sealed record RoofOpening(string Id, string Kind, string Name, Vec2 At, double Width, double Length, string DormerShape, double WallHeight, double Pitch, double Overhang, double Thickness)
{
    public const string Window = "window", Dormer = "dormer", Cutout = "cutout";

    /// <summary>The opening's entry as the roof keeps it.</summary>
    public JsonObject Fields { get; init; } = new();

    public static RoofOpening? From(JsonNode? n)
    {
        if (n is not JsonObject o || (string?)o["id"] is not { } id) return null;
        var kind = (string?)o["kind"] switch { Dormer => Dormer, Cutout => Cutout, _ => Window };
        var shed = (string?)o["dormerShape"] == "shed";
        return new RoofOpening(id, kind, (string?)o["name"] ?? (kind switch { Window => "Roof window", Dormer => "Dormer", _ => "Roof cut-out" }),
            new Vec2(Json.Number(o["x"]) ?? 0, Json.Number(o["y"]) ?? 0),
            Json.Number(o["width"]) ?? (kind switch { Window => 0.78, Dormer => 1.6, _ => RoofCutouts.DefaultWidth }),
            kind == Cutout ? Json.Number(o["depth"]) ?? RoofCutouts.DefaultDepth : Json.Number(o["length"]) ?? 1.18,
            shed ? "shed" : "gable", Json.Number(o["wallHeight"]) ?? 1.2, Json.Number(o["pitch"]) ?? (shed ? 15 : 40),
            Json.Number(o["overhang"]) ?? 0.2, Json.Number(o["thickness"]) ?? 0.15) { Fields = o };
    }
}

/// <summary>
/// Openings a roof hosts (BubbleBIM Pro's, ported): roof windows (a hole in a
/// slope, a frame and a pane) and dormers (a front wall with its window, two
/// cheeks, their own small roof meeting the slope in exact valleys, and the
/// notch they cut). Each sits on the plane under its plan point; everything is
/// built in that plane's frame: along the eave (D) and up the slope (N, in plan).
/// </summary>
public static class RoofOpenings
{
    /// <summary>A plane's frame: z over the plan, the eave direction, the inward (up-slope) plan direction, its tangent.</summary>
    public sealed record Host(int PlaneIndex, RoofPlane Plane, Func<Vec2, double> Z, Vec2 D, Vec2 N, double Tan)
    {
        /// <summary>
        /// How far over the plane the roof's covering's top lies, plumb (m), and how thick a dormer's roof is on it (square to its
        /// slope): a dormer meets the covering's top, not the plane under the rafters (in-app report #370, decision 4233); 0 unknown.
        /// </summary>
        public double Top { get; init; }
        public double DormerDeck { get; init; }
        public Vec3 At(Vec2 c, double along, double up) { var p = c + D * along + N * up; return p.At(Z(p)); }
    }

    /// <summary>
    /// An opening placed on its plane: the hole it cuts (on the plane, counter-clockwise in plan); a cut-out's layout with it
    /// (<see cref="Cutout"/>), a cut-out at the eave a notch in the plane's outline rather than a hole in it (<see cref="Notch"/>).
    /// </summary>
    public sealed record Placed(RoofOpening Opening, Host Host, Vec2 Center, IReadOnlyList<Vec3> Hole)
    {
        public RoofCutouts.Layout? Cutout { get; init; }
        public bool Notch => Cutout?.AtEave == true;
        /// <summary>
        /// A piece of a cut-out that crosses a ridge, a hip or a valley (decision 4200): the part of its outline over this plane, the
        /// roof opened through there (<see cref="RoofCutouts.Through"/>); its hole reaches the plane's edge, so the plane's band is
        /// cut by the outline's prism rather than made with a hole.
        /// </summary>
        public bool Through { get; init; }
        /// <summary>The whole outline of a through cut-out in plan, counter-clockwise: on its first piece only, so it is taken once.</summary>
        public IReadOnlyList<Vec2>? Outline { get; init; }
    }

    public static List<RoofOpening> Of(Entity roof) =>
        (roof.Attrs["openings"] as JsonArray)?.Select(RoofOpening.From).OfType<RoofOpening>().ToList() ?? [];

    public static Host? HostAt(RoofShape s, Vec2 p)
    {
        for (var i = 0; i < s.Planes.Count; i++)
        {
            var pl = s.Planes[i];
            if (!Polygon2.Contains(pl.Points.Select(q => q.Xy).ToList(), p)) continue;
            return HostOf(s, i);
        }
        return null;
    }

    /// <summary>The frame of the roof's plane <paramref name="i"/>.</summary>
    public static Host HostOf(RoofShape s, int i)
    {
        var pl = s.Planes[i];
        var a = s.Outline[pl.Edge]; var b = s.Outline[(pl.Edge + 1) % s.Outline.Count];
        var d = (b - a).Normalized();
        return new Host(i, pl, RoofSolver.PlaneZ(pl.Points), d, d.Perp, Math.Tan(pl.Pitch * Math.PI / 180));
    }

    /// <summary>The roof's openings that fit, each with its hole; the others are reported.</summary>
    public static List<Placed> Place(Entity roof, RoofShape s, IModelView m, List<string> diags)
    {
        var o = new List<Placed>();
        Roof.Resolved? resolved = null;
        foreach (var n in Of(roof))
        {
            var host = HostAt(s, n.At);
            if (host == null) { diags.Add($"„{n.Name}” lies on no slope of the roof."); continue; }
            if (n.Kind == RoofOpening.Cutout)
            {
                resolved ??= Roof.Resolve(roof, m);
                if (resolved == null) continue;
                // Across a ridge, a hip or a valley (decision 4200): the roof opened through on every slope its outline covers.
                if (RoofCutouts.Crosses(n, host, m))
                {
                    if (RoofCutouts.Through(n, host, s, diags) is not { } pieces) continue;
                    if (pieces.Any(c => o.Any(x => x.Host.PlaneIndex == c.Host.PlaneIndex && Overlap(x.Hole, c.Hole)))) { diags.Add($"„{n.Name}” overlaps another opening."); continue; }
                    o.AddRange(pieces);
                    continue;
                }
                if (RoofCutouts.Place(n, host, resolved, m, diags) is not { } cut) continue;
                if (o.Any(x => x.Host.PlaneIndex == host.PlaneIndex && Overlap(x.Hole, cut.Hole))) { diags.Add($"„{n.Name}” overlaps another opening."); continue; }
                o.Add(cut);
                continue;
            }
            if (n.Kind == RoofOpening.Dormer && (resolved ??= Roof.Resolve(roof, m)) is { } rr)
                host = host with { Top = rr.Thickness * Math.Sqrt(1 + host.Tan * host.Tan), DormerDeck = rr.Covering.Thickness + DormerDeckOver };
            var hole = n.Kind == RoofOpening.Window ? WindowHole(n, host, n.At) : DormerShape(n, host, n.At)?.Notch;
            if (hole == null) { diags.Add($"„{n.Name}”: the dormer is taller than the slope it sits on."); continue; }
            var plan = host.Plane.Points.Select(q => q.Xy).ToList();
            var inset = Polygon2.Offset(Polygon2.EnsureCcw(plan).ToList(), plan.Select(_ => -0.15).ToArray());
            if (hole.Any(q => !Polygon2.Contains(inset, q.Xy))) { diags.Add($"„{n.Name}” does not fit on the slope (at least 150 mm from its edges)."); continue; }
            if (o.Any(x => x.Host.PlaneIndex == host.PlaneIndex && Overlap(x.Hole, hole))) { diags.Add($"„{n.Name}” overlaps another opening."); continue; }
            o.Add(new Placed(n, host, n.At, hole));
        }
        return o;
    }

    internal static bool Overlap(IReadOnlyList<Vec3> a, IReadOnlyList<Vec3> b)
    {
        var (pa, pb) = (a.Select(p => p.Xy).ToList(), b.Select(p => p.Xy).ToList());
        return pa.Any(p => Polygon2.Contains(pb, p)) || pb.Any(p => Polygon2.Contains(pa, p));
    }

    internal static double Area(IReadOnlyList<Vec3> p) => VecMath.NewellNormal(p).Length;

    // ─── Roof windows ──────────────────────────────────────────────────────

    /// <summary>The hole: width along the eave, length up the slope (measured on the slope), centred on the plan point.</summary>
    static Vec3[] WindowHole(RoofOpening n, Host h, Vec2 c)
    {
        var up = n.Length / 2 * Math.Cos(Math.Atan(h.Tan));
        return [h.At(c, -n.Width / 2, -up), h.At(c, n.Width / 2, -up), h.At(c, n.Width / 2, up), h.At(c, -n.Width / 2, up)];
    }

    /// <summary>A roof window: a frame standing on the covering round its hole, and its pane.</summary>
    public static (List<Solid> Frame, List<Solid> Glass, PlanItem Plan) WindowGeometry(Placed p, double coverTop)
    {
        var frameSolids = new List<Solid>();
        var glass = new List<Solid>();
        var nrm = VecMath.NewellNormal(p.Hole.ToList()).Normalized();
        if (nrm.Z < 0) nrm = -nrm;
        // Lifted vertically onto the covering, like the covering itself.
        var lift = new Vec3(0, 0, coverTop / nrm.Z);
        var ring = p.Hole.Select(q => q + lift).ToList();
        const double curb = 0.12, frame = 0.07;
        for (var i = 0; i < 4; i++)
        {
            var (a, b) = (ring[i], ring[(i + 1) % 4]);
            var inward = Vec3.Cross(nrm, b - a).Normalized();
            if (Prism.SweepBox(a + nrm * (curb / 2) + inward * (frame / 2), b + nrm * (curb / 2) + inward * (frame / 2), frame, curb, "frame") is { } bar) frameSolids.Add(bar);
        }
        var pane = ring.Select((q, i) => q + nrm * (curb * 0.8) + (ring[(i + 2) % 4] - q).Normalized() * frame).ToArray();
        if (Prism.Extrude(pane, null, nrm * 0.02, "glass") is { } g) glass.Add(g);
        return (frameSolids, glass, new PlanItem("overhead", true, p.Hole.Select(q => q.Xy).ToArray()));
    }

    // ─── Dormers ───────────────────────────────────────────────────────────

    /// <summary>A dormer resolved in its host plane's frame (u along the eave, s up the slope in plan, from the front wall).</summary>
    public sealed record DormerParts(Vec3[] Notch, List<Vec3[]> RoofPlanes, Vec3[] Front, Vec3[] CheekL, Vec3[] CheekR, Vec3[]? FrontWindow, double Thickness);

    /// <summary>What a dormer's roof is thicker than the covering: its deck and rafters (m).</summary>
    public const double DormerDeckOver = 0.12;

    public static DormerParts? DormerShape(RoofOpening n, Host h, Vec2 c)
    {
        var w = n.Width;
        var shed = n.DormerShape == "shed";
        var pd = n.Pitch * Math.PI / 180;
        var o = n.Overhang;
        var t = n.Thickness;
        var tanD = Math.Tan(pd);
        // Worked out on a plane lifted plumb until the dormer roof's top meets the covering's top where its underside meets the
        // lifted plane (in-app report #370: it met the plane under the rafters, a slot of 10–15 cm behind it); its eaves stay as
        // high as the wall height says over the plane, the notch is the roof's hole on its plane and the walls stand on it.
        var lift = h.Top > 0 ? Math.Clamp(h.Top - h.DormerDeck / Math.Cos(pd), 0, Math.Max(0, n.WallHeight - 0.05)) : 0;
        var hw = n.WallHeight - lift;    // the front wall above the lifted plane
        var zb = h.Z(c);
        var z0 = zb + lift;
        var ze = z0 + hw;
        var down = new Vec3(0, 0, -lift);
        Vec3 P(double u, double s, double z) { var q = c + h.D * u + h.N * s; return q.At(z); }
        var front = new List<Vec3> { P(-w / 2, 0, z0), P(w / 2, 0, z0) };
        // The slope reaches the dormer's eave height this far back:
        var se = hw / h.Tan;
        Vec3[] notch, cheekL, cheekR;
        var planes = new List<Vec3[]>();
        if (shed)
        {
            // One plane rising back from the front eave, flatter than the slope, until it meets it.
            if (tanD >= h.Tan - 1e-3) return null;
            var sm = (hw + o * tanD) / (h.Tan - tanD);
            var zm = z0 + sm * h.Tan;
            double Zs(double s) => ze + s * tanD;
            notch = [P(-w / 2, 0, z0), P(w / 2, 0, z0), P(w / 2, sm, zm), P(-w / 2, sm, zm)];
            planes.Add([P(-w / 2 - o, -o, Zs(-o)), P(w / 2 + o, -o, Zs(-o)), P(w / 2 + o, sm, zm), P(-w / 2 - o, sm, zm)]);
            front.AddRange([P(w / 2, 0, ze), P(-w / 2, 0, ze)]);
            cheekL = Down([P(-w / 2, 0, z0), P(-w / 2, sm, zm), P(-w / 2, 0, ze)], 1, before: true);
            cheekR = Down([P(w / 2, 0, z0), P(w / 2, 0, ze), P(w / 2, sm, zm)], 2, before: false);
        }
        else
        {
            // Two planes from eaves at the walls' tops to a ridge up the slope; each meets the slope in a valley.
            var zr = ze + w / 2 * tanD;
            var sr = (zr - z0) / h.Tan;
            var ze2 = ze - o * tanD;                               // the eave, o outside the cheek
            var se2 = (ze2 - z0) / h.Tan;
            if (se2 <= -o) return null;
            notch = [P(-w / 2, 0, z0), P(w / 2, 0, z0), P(w / 2, se, ze), P(0, sr, zr), P(-w / 2, se, ze)];
            planes.Add([P(-w / 2 - o, -o, ze2), P(0, -o, zr), P(0, sr, zr), P(-w / 2 - o, se2, ze2)]);
            planes.Add([P(w / 2 + o, -o, ze2), P(w / 2 + o, se2, ze2), P(0, sr, zr), P(0, -o, zr)]);
            front.AddRange([P(w / 2, 0, ze), P(0, 0, zr), P(-w / 2, 0, ze)]);
            cheekL = Down([P(-w / 2, 0, z0), P(-w / 2, se, ze), P(-w / 2, 0, ze)], 1, before: true);
            cheekR = Down([P(w / 2, 0, z0), P(w / 2, 0, ze), P(w / 2, se, ze)], 2, before: false);
        }
        // The walls stand on the plane, the notch is on it: down by the lift (a cheek's back corner kept, the lifted one under it).
        front[0] += down; front[1] += down;
        notch = [.. notch.Select(q => q + down)];
        // A cheek's foot (its first corner) on the plane; its back corner on the lifted plane gets the plane's point under it,
        // on the foot's side of it (before it when the ring runs foot → back).
        Vec3[] Down(Vec3[] cheek, int back, bool before)
        {
            if (lift < 1e-9) return cheek;
            var l = cheek.ToList();
            l[0] += down;
            l.Insert(before ? back : back + 1, cheek[back] + down);
            return [.. l];
        }
        // The front window: centred, 0.25 m in from the cheeks, from 0.15 m over the slope to 0.15 m under the eave.
        var ww = w - 0.5;
        Vec3[]? win = ww > 0.3 && hw > 0.6 ? [P(-ww / 2, 0, z0 + 0.15), P(ww / 2, 0, z0 + 0.15), P(ww / 2, 0, ze - 0.15), P(-ww / 2, 0, ze - 0.15)] : null;
        return new DormerParts(notch, planes, [.. front], cheekL, cheekR, win, t);
    }

    /// <summary>A dormer: its walls (the front with its window), its roof, its pane.</summary>
    public static (List<Solid> Walls, List<Solid> Roof, List<Solid> Glass, PlanItem Plan) DormerGeometry(Placed p, double coveringThickness)
    {
        var d = DormerShape(p.Opening, p.Host, p.Center)!;
        var walls = new List<Solid>();
        var roof = new List<Solid>();
        var glass = new List<Solid>();
        var back = new Vec3(p.Host.N.X, p.Host.N.Y, 0) * d.Thickness;
        var side = new Vec3(p.Host.D.X, p.Host.D.Y, 0) * d.Thickness;
        if (Prism.Extrude(d.Front, d.FrontWindow is { } fw ? [fw] : null, back, "dormer") is { } front) walls.Add(front);
        if (Prism.Extrude(d.CheekL, null, side, "dormer") is { } l) walls.Add(l);
        if (Prism.Extrude(d.CheekR, null, -side, "dormer") is { } r) walls.Add(r);
        foreach (var pl in d.RoofPlanes)
        {
            var cos = Math.Abs(VecMath.NewellNormal(pl).Normalized().Z);
            if (Prism.Extrude(pl, null, new Vec3(0, 0, (coveringThickness + DormerDeckOver) / cos), "dormer-roof") is { } s) roof.Add(s);
        }
        if (d.FrontWindow is { } win && Prism.Extrude(win.Select(q => q + back * 0.4).ToArray(), null, back * 0.2, "glass") is { } g) glass.Add(g);
        return (walls, roof, glass, new PlanItem("overhead", true, d.Notch.Select(q => q.Xy).ToArray()));
    }

    /// <summary>What the openings count and cover: roof windows by size; dormers' walls (less their windows) and their covering.</summary>
    public static IEnumerable<Quantity> Quantities(IReadOnlyList<Placed> placed)
    {
        var windows = placed.Where(p => p.Opening.Kind == RoofOpening.Window).ToList();
        var dormers = placed.Where(p => p.Opening.Kind == RoofOpening.Dormer).ToList();
        if (windows.Count > 0) yield return new Quantity("RoofWindows", windows.Count, "COUNT", "Roof windows");
        foreach (var q in RoofCutouts.Quantities(placed)) yield return q;
        if (dormers.Count == 0) yield break;
        yield return new Quantity("Dormers", dormers.Count, "COUNT", "Dormers");
        var parts = dormers.Select(p => DormerShape(p.Opening, p.Host, p.Center)!).ToList();
        yield return new Quantity("DormerWallArea", parts.Sum(d => Area(d.Front) - (d.FrontWindow is { } fw ? Area(fw) : 0) + Area(d.CheekL) + Area(d.CheekR)), "AREA", "Dormer walls (front and cheeks)");
        yield return new Quantity("DormerRoofArea", parts.Sum(d => d.RoofPlanes.Sum(Area)), "AREA", "Dormer covering");
    }

    /// <summary>The dormers' covering, sloped (decision 335): the area of each dormer's roof planes; none without dormers.</summary>
    public static (int Count, double Area) DormerRoofs(IReadOnlyList<Placed> placed)
    {
        var dormers = placed.Where(p => p.Opening.Kind == RoofOpening.Dormer).Select(p => DormerShape(p.Opening, p.Host, p.Center)).OfType<DormerParts>().ToList();
        return (dormers.Count, dormers.Sum(d => d.RoofPlanes.Sum(Area)));
    }
}

/// <summary>
/// Each roof window's and dormer's frame on its slope, told to the interface with the roof (<c>openingFrames</c>, by the
/// opening's id; never stored): the eave's direction <c>d</c> and the up-slope one <c>n</c> in plan, and <c>k</c>, what a
/// length up the slope measures in plan. The roof's grips stand on a window's edges and corners and a dormer's sides by it,
/// and dragging one resizes it on the slope (decision 280).
/// </summary>
public sealed class RoofOpeningFrames : INodeProps
{
    public void Add(Entity e, IModelView m, JsonObject props)
    {
        if (e.Class != IfcClass.Roof || e.Attrs["openings"] is not JsonArray { Count: > 0 }) return;
        if (RoofTop.ShapeOf(e, m) is not { } s) return;
        var frames = new JsonObject();
        // A cut-out's front line's middle (decision 1155): on the eave when it opens onto it, so its grips stand on it.
        var cutouts = RoofOpenings.Of(e).Any(o => o.Kind == RoofOpening.Cutout)
            ? RoofOpenings.Place(e, s, m, []).Where(p => p.Cutout != null).ToDictionary(p => p.Opening.Id, p => p.Cutout!.C) : [];
        foreach (var o in RoofOpenings.Of(e))
            if (RoofOpenings.HostAt(s, o.At) is { } h)
            {
                var f = new JsonObject
                {
                    ["d"] = new JsonArray(h.D.X, h.D.Y),
                    ["n"] = new JsonArray(h.N.X, h.N.Y),
                    ["k"] = Math.Cos(Math.Atan(h.Tan)),
                };
                if (cutouts.TryGetValue(o.Id, out var c)) f["c"] = new JsonArray(Math.Round(c.X, 6), Math.Round(c.Y, 6));
                frames[o.Id] = f;
            }
        if (frames.Count > 0) props["openingFrames"] = frames;
    }
}
