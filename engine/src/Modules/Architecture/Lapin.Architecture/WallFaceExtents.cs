using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A wall's outermost layer reaching past the wall's face (forum topic 508, decisions 3709 and PLACEHOLDER-LAYERPROJ,
/// docs/plan-layer-extents.md): a coping or cap wider than the wall, a plinth, projecting cladding. It is a layer extent
/// across the thickness (<see cref="LayerExtents"/>), at the edge <see cref="Exterior"/> (the face of the first layer) or
/// <see cref="Interior"/> (the last layer's face), positive only, on the wall type or the wall. Only the layer with a thickness
/// at that face moves; the layer set and its usage stay as they are (IFC's layer set describes the wall's own thickness), and
/// what is past the face is a piece of its own, one body with its layer, as the pieces past the ends are.
/// <para>
/// What the wall's faces mean to the rest does not change: rooms, hosted elements, dimensions, snaps, finishes and sweeps keep
/// reading the bands (the wall's own faces); the projection is only in the wall's body, its plan cut and its quantities.
/// </para>
/// <para>
/// Stage 1 (what is built): straight, plumb walls of one thickness. At an end joined to another wall (an L, a node of three or
/// more) the piece ends on the line from the corner of the two faces to where the two outer lines meet — each the face moved
/// by its own projection, none for a wall without one — so two projections mitre with no notch and no overlap, and one meeting
/// a wall that does not project stops flush with that wall's face. A wall ending on this one's run (a T) runs its projection to
/// this wall's face, and this wall's projection on that side stops at the ending wall's outer lines (its faces moved by its
/// projections); at a crossing the relating wall's stops at the other's outer lines, the other's runs to the relating wall's
/// faces. Openings cut the projection through their own outline (the void reaches past the face; IFC's void too). A curved,
/// leaning or tapering wall, or one whose thickness varies, builds none and says so.
/// </para>
/// </summary>
public static class WallFaceExtents
{
    public const string Exterior = "exterior", Interior = "interior";
    public static readonly string[] Edges = [Exterior, Interior];
    public static bool IsFace(string edge) => edge is Exterior or Interior;

    /// <summary>A layer past a face: its band, the face (-1 the face at the band's smallest offset across the axis, +1 the other), how far past it, its heights over the wall's base.</summary>
    public readonly record struct Projection(Walls.Band Band, int Side, double Offset, double Z0, double Z1);

    /// <summary>The layer that may move past a face: at the exterior the first with a thickness, at the interior the last; null when none has one.</summary>
    public static int? Outermost(IReadOnlyList<double> thicknesses, string edge)
    {
        var thick = Enumerable.Range(0, thicknesses.Count).Where(i => thicknesses[i] > 1e-9).ToList();
        if (thick.Count == 0) return null;
        return edge == Exterior ? thick[0] : thick[^1];
    }

    /// <summary>Why a wall cannot carry a layer past its face (curved, leaning or tapering, or of a thickness varying along it); null when it can.</summary>
    public static string? Unsupported(IModelView m, Entity wall)
    {
        if (PathCurve.Of(wall).IsArc) return "a curved wall";
        if (WallLean.Touches(m, wall)) return "a leaning or tapering wall (or one joined to one)";
        if (Walls.Section(m, wall).Any(b => b.Sloped)) return "a wall whose thickness varies along it";
        return null;
    }

    /// <summary>The wall's extents past its faces (its type's, its own over them), offset positive.</summary>
    public static List<LayerExtents.Extent> Extents(Entity wall, IModelView m) =>
        LayerExtents.Effective(wall, m).Where(x => IsFace(x.Edge) && x.Offset > 1e-9).ToList();

    /// <summary>A problem to show on a wall that has a layer past a face it cannot build (stage 1); null otherwise.</summary>
    public static string? Problem(IModelView m, Entity wall) =>
        Extents(wall, m).Count > 0 && Unsupported(m, wall) is { } why ? $"A layer past the wall's face is built on straight, plumb walls of one thickness only: not on {why}." : null;

    /// <summary>Which face a face extent's layer is at (-1, +1) and its band; null when its layer is not the outermost one there.</summary>
    public static (Walls.Band Band, int Side)? Placed(IModelView m, Entity wall, IReadOnlyList<Walls.Band> bands, LayerExtents.Extent x)
    {
        var thick = bands.Where(b => b.To - b.From > 1e-9).ToList();
        if (thick.Count == 0 || !IsFace(x.Edge)) return null;
        var index = x.Edge == Exterior ? thick.Min(b => b.Index) : thick.Max(b => b.Index);
        if (x.Layer != index) return null;
        var band = thick.First(b => b.Index == index);
        var (yMin, yMax) = (bands.Min(b => b.From), bands.Max(b => b.To));
        int side;
        if (thick.Count == 1)
        {
            // One layer: the first layer's side as its usage lays it (from the smallest offset, or the other way round).
            var negative = Walls.UsageOf(m, wall.Id) is { } u && Layers.ReadUsage(u) is { Negative: true };
            side = (x.Edge == Exterior) != negative ? -1 : 1;
        }
        else side = Math.Abs(band.From - yMin) < 1e-9 ? -1 : Math.Abs(band.To - yMax) < 1e-9 ? 1 : 0;
        return side == 0 ? null : (band, side);
    }

    /// <summary>
    /// A wall's layers past its faces as its neighbours see them: each band, face, offset and heights over its base (its own
    /// height, the layer's range and its extents over its bottom and top). None for a wall that cannot carry them.
    /// </summary>
    public static List<Projection> Of(Entity wall, IModelView m)
    {
        var xs = Extents(wall, m);
        if (xs.Count == 0 || Unsupported(m, wall) != null) return [];
        var bands = Walls.Section(m, wall);
        var all = LayerExtents.Effective(wall, m);
        var height = Walls.HeightOf(m, wall);
        var o = new List<Projection>();
        foreach (var x in xs)
        {
            if (Placed(m, wall, bands, x) is not var (band, side)) continue;
            var (below, above) = Walls.HeightExtents(all, band, height, false);
            if (Walls.LayerSpan(band, height, below, above) is var (z0, z1)) o.Add(new Projection(band, side, x.Offset, z0, z1));
        }
        return o;
    }

    /// <summary>How far the wall's layers reach past each face at most (the face at the smallest offset, the other): what an opening's void goes through.</summary>
    public static (double Min, double Max) Reach(Entity wall, IModelView m)
    {
        var (lo, hi) = (0.0, 0.0);
        foreach (var p in Of(wall, m))
            if (p.Side < 0) lo = Math.Max(lo, p.Offset); else hi = Math.Max(hi, p.Offset);
        return (lo, hi);
    }

    /// <summary>
    /// Two convex rings (anticlockwise) sharing an edge, one way round in each, as one ring: a layer's cut in plan and its piece
    /// past the face drawn as one outline, with no seam between them; null when they share no whole edge.
    /// </summary>
    public static List<Vec2>? Merged(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b, double tol = 1e-6)
    {
        bool Same(Vec2 p, Vec2 q) => (p - q).Length <= tol;
        for (var i = 0; i < a.Count; i++)
        {
            var (a0, a1) = (a[i], a[(i + 1) % a.Count]);
            for (var j = 0; j < b.Count; j++)
            {
                var (b0, b1) = (b[j], b[(j + 1) % b.Count]);
                if (!Same(a0, b1) || !Same(a1, b0)) continue;
                var o = new List<Vec2>();
                for (var k = 0; k <= i; k++) o.Add(a[k]);
                // Round b from the vertex after b1 to the one before b0.
                for (var k = 2; k < b.Count; k++) o.Add(b[(j + k) % b.Count]);
                for (var k = i + 1; k < a.Count; k++) o.Add(a[k]);
                return o;
            }
        }
        return null;
    }
}

public static partial class Walls
{
    /// <summary>A line in plan: a point on it and its direction.</summary>
    readonly record struct Line(Vec2 P, Vec2 D);

    static Vec2? Meet(Line a, Line b)
    {
        var c = Vec2.Cross(a.D, b.D);
        if (Math.Abs(c) < 1e-9) return null;
        var t = Vec2.Cross(b.P - a.P, b.D) / c;
        return a.P + a.D * t;
    }

    /// <summary>
    /// The pieces of a straight wall's outermost layers past its faces (<see cref="WallFaceExtents"/>, decision
    /// PLACEHOLDER-LAYERPROJ): each in plan as the joins leave it (mitred with the walls joined at its ends, stopped by the walls
    /// ending on its run), in its height and its pieces in height, cut along the roof, the bodies under it and its top planes as
    /// the wall is, and by the openings through their own outline; joined in one body with the layer, and drawn in plan with the
    /// layer's cut as one outline. Added after the cut priorities, as the pieces past the ends are.
    /// </summary>
    static void AddFacePieces(Entity wall, IModelView m, List<GeometryPart> parts, List<PlanItem> plan, ISolidBooleans? booleans,
        Vec2 start, Vec2 dir, double length, double z, double height, double built, IReadOnlyList<Band> bands, IReadOnlyList<ZoneBand> zones,
        IReadOnlyList<LayerExtents.Extent> extents, Func<int, Band, bool, double> reach, bool roofed, double drop, Func<double, Solid?>? aboveRoof,
        IReadOnlyList<Solid> faceCuts, IReadOnlyList<Openings.Placed> openings, Openings.WallFrame frame, double shift, bool cutOpenings,
        double planCut, IReadOnlyList<(double From, double To)> gaps, List<string> problems)
    {
        var xs = WallFaceExtents.Extents(wall, m);
        if (xs.Count == 0) return;
        var left = dir.Perp;
        var (yMin, yMax) = (bands.Min(b => b.From), bands.Max(b => b.To));
        Vec2 P(double x, double y) => start + dir * x + left * y;
        double Along(Vec2 q) => Vec2.Dot(q - start, dir);
        var layered = LayerSets.BandsOf(m, wall.Id);
        var mine = new List<(Band Band, int Side, double Offset)>();
        foreach (var x in xs)
        {
            if (WallFaceExtents.Placed(m, wall, bands, x) is var (band, side)) mine.Add((band, side, x.Offset));
            else problems.Add($"Layer {x.Layer + 1} is not the outermost layer at the wall's {x.Edge} face: it does not reach past it.");
        }
        if (mine.Count == 0) return;
        var (dLo, dHi) = (mine.Where(p => p.Side < 0).Select(p => p.Offset).DefaultIfEmpty(0).Max(), mine.Where(p => p.Side > 0).Select(p => p.Offset).DefaultIfEmpty(0).Max());

        // The walls joined to this one: at each end (an L, a node), and those meeting its run (a T's stem, a crossing).
        var atEnd = new List<(Entity O, bool ByEnd)>[] { [], [] };
        var onRun = new List<(Entity O, bool Stem, bool Relating)>();
        foreach (var r in Joins.Of(m, wall.Id))
        {
            var relating = r.Relating == wall.Id;
            var my = (string?)r.Attrs?[relating ? "relatingConnection" : "relatedConnection"];
            var theirs = (string?)r.Attrs?[relating ? "relatedConnection" : "relatingConnection"];
            if (m.Get(Joins.Other(r, wall.Id)) is not { } o || o.Class != IfcClass.Wall) continue;
            if (my == "ATSTART") atEnd[0].Add((o, theirs is "ATSTART" or "ATEND"));
            else if (my == "ATEND") atEnd[1].Add((o, theirs is "ATSTART" or "ATEND"));
            else if (my == "ATPATH") onRun.Add((o, theirs is "ATSTART" or "ATEND", relating));
        }
        // A neighbour as this needs it: its frame, its faces and its own projections (absolute heights).
        var neighbours = new Dictionary<string, (Vec2 S, Vec2 D, Vec2 L, double YMin, double YMax, List<(int Side, double Offset, double Z0, double Z1)> Past, Entity E)?>();
        (Vec2 S, Vec2 D, Vec2 L, double YMin, double YMax, List<(int Side, double Offset, double Z0, double Z1)> Past, Entity E)? Neighbour(Entity o)
        {
            if (neighbours.TryGetValue(o.Id, out var n)) return n;
            var (s, e) = (Start(o), End(o));
            if (PathCurve.Of(o).IsArc || (e - s).Length < MinLength) return neighbours[o.Id] = null;
            var ob = Section(m, o);
            var d = (e - s).Normalized();
            var baseZ = Spatial.Base(m, o);
            return neighbours[o.Id] = (s, d, d.Perp, ob.Min(b => b.From), ob.Max(b => b.To),
                [.. WallFaceExtents.Of(o, m).Select(p => (p.Side, p.Offset, baseZ + p.Z0, baseZ + p.Z1))], o);
        }
        static double PastAt(List<(int Side, double Offset, double Z0, double Z1)> past, int side, double zAbs) =>
            past.Where(p => p.Side == side && p.Z0 <= zAbs + 1e-9 && p.Z1 >= zAbs - 1e-9).Select(p => p.Offset).DefaultIfEmpty(0).Max();

        // The openings' voids through the projections too (their own outline, a little past the outermost line).
        var voids = new List<(double Z0, double Z1, Solid Box)>();
        if (cutOpenings)
        {
            var wide = frame with { YMin = frame.YMin - dLo, YMax = frame.YMax + dHi };
            foreach (var o in openings)
            {
                // A recess of its own outline is a niche in one face: the projection runs on over it.
                if (o.Fill == null && o.Opening.Attrs[Openings.OutlineKey] is System.Text.Json.Nodes.JsonArray { Count: >= 3 }) continue;
                if (Openings.Cutter(wide, o with { Along = o.Along - shift }) is { } box) voids.Add((o.Sill, o.Sill + o.Height, box));
            }
        }
        if (voids.Count > 0 && booleans == null) problems.Add("Openings need the boolean library (manifold), missing here: the layer past the face is drawn uncut.");

        foreach (var (band, side, d) in mine)
        {
            var yFace = side < 0 ? yMin : yMax;
            var atFrom = side < 0;
            var (x0, x1) = (-reach(0, band, atFrom), length + reach(1, band, atFrom));
            if (x1 - x0 < 1e-6) continue;
            var face = new Line(P(0, yFace), dir);
            var outer = new Line(P(0, yFace + side * d), dir);
            // Its heights over the base as the layer's (its extents over its bottom and top; under a roof, up to it).
            var (below, above) = HeightExtents(extents, band, height, roofed);
            if (drop > 0 && (band.Z0 ?? 0) <= 1e-9) below += drop;
            var stack = LayerStack(m, band, zones, height, built, below, above);
            if (stack.Count == 0) continue;
            var (z0, z1) = (stack[0].Z0, stack[^1].Z1);
            // Where its neighbours' projections start or stop, it is built in heights: each mitres with what is there.
            var cuts = new SortedSet<double> { z0, z1 };
            foreach (var s in stack) { cuts.Add(s.Z0); cuts.Add(s.Z1); }
            foreach (var o in atEnd.SelectMany(e => e).Select(e => e.O).Concat(onRun.Select(r => r.O)))
                if (Neighbour(o) is { } n)
                    foreach (var p in n.Past) { cuts.Add(Math.Clamp(p.Z0 - z, z0, z1)); cuts.Add(Math.Clamp(p.Z1 - z, z0, z1)); }
            var levels = cuts.ToList();
            var reference = P((x0 + x1) / 2, yFace + side * d / 2);
            var margin = 6 * d + 1;
            var pieces = new List<(double H0, double H1, List<List<Vec2>> Rings)>();
            for (var li = 0; li + 1 < levels.Count; li++)
            {
                var (h0, h1) = (levels[li], levels[li + 1]);
                if (h1 - h0 < 1e-6) continue;
                var zMid = z + (h0 + h1) / 2;
                var (ya, yb) = side < 0 ? (yFace - d, yFace) : (yFace, yFace + d);
                List<Vec2> ring = [P(x0 - margin, ya), P(x1 + margin, ya), P(x1 + margin, yb), P(x0 - margin, yb)];
                for (var k = 0; k < 2 && ring.Count >= 3; k++)
                {
                    var xk = k == 0 ? x0 : x1;
                    var pf = P(xk, yFace);
                    Func<Vec2, double> keep = k == 0 ? q => Along(q) - x0 : q => x1 - Along(q);
                    // Joined there: the line from the faces' corner to where the outer lines meet (the partner's face whose corner it is).
                    (Line Face, Line Outer, double Dist)? best = null;
                    foreach (var (o, byEnd) in atEnd[k])
                    {
                        if (Neighbour(o) is not { } n) continue;
                        foreach (var os in new[] { -1, 1 })
                        {
                            var oy = os < 0 ? n.YMin : n.YMax;
                            var line = new Line(n.S + n.L * oy, n.D);
                            if (Meet(face, line) is not { } corner || (corner - pf).Length is var dist && dist > 0.002 || best is { } b && b.Dist <= dist) continue;
                            var past = byEnd ? PastAt(n.Past, os, zMid) : 0;
                            best = (line, new Line(n.S + n.L * (oy + os * past), n.D), dist);
                        }
                    }
                    if (best is { } j && Meet(outer, j.Outer) is { } po && (po - pf).Length <= margin)
                    {
                        var (pp, dd) = (pf, po - pf);
                        var sign = Math.Sign(Vec2.Cross(dd, reference - pp));
                        if (sign != 0) keep = q => sign * Vec2.Cross(dd, q - pp);
                    }
                    ring = Polygon2.ClipHalf(ring, keep);
                }
                List<List<Vec2>> rings = ring.Count >= 3 ? [ring] : [];
                // The walls meeting its run on this side: its projection stops at their outer lines.
                foreach (var (o, stem, relating) in onRun)
                {
                    if (Neighbour(o) is not { } n || rings.Count == 0) continue;
                    if (stem)
                    {
                        // A stem on the other side leaves this face whole: its far end tells the side.
                        var (os, oe) = (Start(o), End(o));
                        var far = Math.Abs(Vec2.Cross(dir, os - start)) > Math.Abs(Vec2.Cross(dir, oe - start)) ? os : oe;
                        if (Math.Sign(Vec2.Cross(dir, far - start)) != side) continue;
                    }
                    var withPast = stem || relating;
                    var lo = n.YMin - (withPast ? PastAt(n.Past, -1, zMid) : 0);
                    var hi = n.YMax + (withPast ? PastAt(n.Past, 1, zMid) : 0);
                    double Across(Vec2 q) => Vec2.Dot(q - n.S, n.L);
                    rings = [.. rings.SelectMany(rg => new[] { Polygon2.ClipHalf(rg, q => lo - Across(q)), Polygon2.ClipHalf(rg, q => Across(q) - hi) })
                        .Where(rg => rg.Count >= 3 && Math.Abs(Polygon2.SignedArea(rg)) > 1e-9)];
                }
                if (rings.Count > 0) pieces.Add((h0, h1, rings));
            }

            // Its bodies, in the materials of the layer's pieces in height, cut as the wall is, then by the openings.
            foreach (var (h0, h1, rings) in pieces)
                foreach (var s in stack)
                {
                    var (a, b) = (Math.Max(h0, s.Z0), Math.Min(h1, s.Z1));
                    if (b - a < 1e-6) continue;
                    foreach (var rg in rings)
                    {
                        if (Prism.ExtrudeFootprint(rg, z + a, b - a, s.Name) is not { } solid) continue;
                        var body = solid;
                        if (booleans != null)
                        {
                            var by = new List<Solid>();
                            if (roofed && aboveRoof?.Invoke(RoofShift(extents, band, height)) is { } over) by.Add(over);
                            by.AddRange(faceCuts);
                            by.AddRange(voids.Where(v => v.Z0 < b - 1e-9 && v.Z1 > a + 1e-9).Select(v => v.Box));
                            if (by.Count > 0)
                            {
                                try { body = booleans.Difference(body, by, body.Tag); }
                                catch (InvalidOperationException ex) { problems.Add($"{s.Name}: the layer past the face could not be cut ({ex.Message})."); }
                            }
                        }
                        if (body != null && Measure.Volume(body) > 1e-9)
                            LayerExtents.AddJoined(parts, new GeometryPart(s.Name, Materials.ColorOf(m, s.Material), body, s.Material, s.Key), booleans);
                    }
                }

            // In plan, where the cut passes through it: between the openings' gaps, one outline with the layer's cut.
            var atCut = pieces.FirstOrDefault(p => planCut >= p.H0 && planCut < p.H1);
            if (atCut.Rings == null) continue;
            var sub = layered != null && band.Index < layered.Count ? LayerSets.SubOf(m, layered[band.Index]) : null;
            foreach (var rg in atCut.Rings)
            {
                var (ax, bx) = (rg.Min(Along), rg.Max(Along));
                var at = ax;
                foreach (var g in gaps.Append((From: bx, To: bx)))
                {
                    var piece = ClipX(rg, start, dir, at, g.From);
                    at = Math.Max(at, g.To);
                    if (piece.Count < 3) continue;
                    var merged = false;
                    for (var i = 0; i < plan.Count && !merged; i++)
                    {
                        if (plan[i].Kind != "cut" || plan[i].Sub != sub || WallFaceExtents.Merged(plan[i].Points, piece) is not { } one) continue;
                        plan[i] = plan[i] with { Points = one };
                        merged = true;
                    }
                    if (!merged) plan.Add(new PlanItem("cut", true, piece, Sub: sub));
                }
            }
        }
    }

    /// <summary>
    /// A layer in its height as the wall builds it, over the wall's base: a zoned core's zones (the extents with the first and the
    /// last, its gable over the storey) or the layer's pieces in height, each with its material, name and part key.
    /// </summary>
    internal static List<(double Z0, double Z1, string? Material, string Name, string Key)> LayerStack(IModelView m, Band band, IReadOnlyList<ZoneBand> zones, double height, double built, double below, double above)
    {
        var stack = new List<(double Z0, double Z1, string? Material, string Name, string Key)>();
        if (band.Core && zones.Count > 0)
        {
            for (var zi = 0; zi < zones.Count; zi++)
            {
                var zb = zones[zi];
                stack.Add((zb.Z0 - (zi == 0 ? below : 0), zb.Z1 + (zi == zones.Count - 1 && built <= height + 1e-9 ? above : 0), zb.Zone.Material, zb.Zone.Name, "zone:" + zb.Zone.Key));
            }
            if (built > height + 1e-9 && (zones.LastOrDefault(zb => zb.Zone.Role == "masonry") ?? zones[^1]).Zone is var gz)
                stack.Add((height, built + above, gz.Material, $"Gable ({gz.Name})", "zone:gable"));
        }
        else if (LayerSpan(band, built, below, above) is var (lz0, lz1))
            foreach (var h in HeightPieces(m, band, lz0, lz1)) stack.Add((h.Z0, h.Z1, h.Material, h.Name, $"layer:{band.Index}"));
        stack.RemoveAll(h => h.Z1 - h.Z0 <= 1e-6);
        return stack;
    }
}
