using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Roofs;

/// <summary>
/// Where two roofs meet (a tester's report, decision 847; made one-sided by in-app reports #366 and #367, decision 4230): of two
/// roofs that overlap in plan, one is the main roof and stays whole, and the other, ticked to meet other roofs, is trimmed to
/// the main roof's top surface. Worked out on every ask from the two roofs' planes, never stored, so plans, sections, 3D, IFC
/// and the covering's areas follow, and an older project needs no upgrade.
/// <list type="bullet">
/// <item>The main roof: the one of higher cut priority (its own <c>cutPriority</c>); alike, the higher one (its top); as high,
/// the larger in plan; as large, the first made. It is never cut by the other: no hole is punched in it.</item>
/// <item>The other one, over the main roof's plan, is taken away where its top lies inside the main roof's body (between its
/// underside and its covering's top): so a wing ends on its valleys where its slopes go into the main roof's, whatever their
/// pitches and wall plates; a lean-to under a deep eave (its top under the main roof's soffit) runs on to the wall, and one
/// rising into the eave ends at the fascia.</item>
/// <item>A roof on a storey under the main one's, its plates lower (more than <see cref="Stacked"/>), stops at the main roof's
/// underside, soffit or fascia (decision 847), and runs on under them where it stays below.</item>
/// <item>What is left of it over the main roof's plan stays only where it joins the rest of it: a wing's ridge or gable
/// overhang carried past the main ridge, over the far slope, goes (#367), as does its eave strip under the main rafters.</item>
/// </list>
/// Under what is left of it the main roof keeps only its structure (the user's choice of 22.12.2026, decision 4301): its covering,
/// the layers over the structure and its eave's gutters and boards there go (<see cref="Uncover"/>), so from inside the wing's
/// attic its rafters show, not its tiles; from outside the two coverings meet on the valleys.
/// What is taken away from the trimmed roof is its whole depth over that part of the plan: covering, battens or deck, rafters, plates and
/// gutters (its downpipes stay). A roof recognised from a file is never cut (an import reproduces the file), though it cuts.
/// A roof whose <see cref="MeetsKey"/> is off is not trimmed (decision 1565); on, the default (absent), it is, where another roof
/// is the main one.
/// </summary>
public static partial class RoofJunctions
{
    /// <summary>Two plates this much apart are two roofs one over the other (m).</summary>
    public const double Stacked = 0.05;
    /// <summary>Surfaces this close are taken as touching, not as one in the other (m).</summary>
    const double Tol = 0.001;
    /// <summary>A cut reaches this far past its own region, so its sides never lie on the roof's own (m).</summary>
    const double Proud = 0.001;

    /// <summary>The roof's switch: Meets other roofs; absent or true, it does; false, it is kept apart from them.</summary>
    public const string MeetsKey = "meetsRoofs";

    /// <summary>Whether the roof meets the other roofs (cuts them and is cut by them): unless its <see cref="MeetsKey"/> is off.</summary>
    public static bool Meets(Entity roof) => roof.Attrs[MeetsKey] switch
    {
        System.Text.Json.Nodes.JsonValue v when v.TryGetValue<bool>(out var b) => b,
        System.Text.Json.Nodes.JsonValue v when v.TryGetValue<string>(out var t) => !string.Equals(t, "false", StringComparison.OrdinalIgnoreCase),
        _ => true,
    };

    /// <summary>A height over the plan, linear: z = A x + B y + C.</summary>
    internal readonly record struct Lin(double A, double B, double C)
    {
        public double At(Vec2 p) => A * p.X + B * p.Y + C;
        public static Lin operator -(Lin x, Lin y) => new(x.A - y.A, x.B - y.B, x.C - y.C);
        public Lin Plus(double d) => this with { C = C + d };
    }

    /// <summary>A convex piece of a roof in plan (counter-clockwise), on its plane <see cref="Plane"/> (−1 flat): its underside and its top.</summary>
    sealed record Piece(Vec2[] Ring, Lin Bottom, Lin Top, int Plane, double Cos);

    sealed record Body(Entity Roof, double PlateZ, List<Piece> Pieces, Vec2 Min, Vec2 Max)
    {
        /// <summary>Each plane's outline in plan (counter-clockwise), by its index (−1 a flat roof's).</summary>
        public Dictionary<int, Vec2[]> Planes { get; init; } = [];
        /// <summary>The highest point of its top.</summary>
        public double TopZ => Pieces.SelectMany(p => p.Ring.Select(p.Top.At)).Max();
        /// <summary>Its area in plan.</summary>
        public double Area => Pieces.Sum(p => Math.Abs(Polygon2.SignedArea(p.Ring)));
    }

    /// <summary>A region of a roof's plan taken away where it meets another roof: convex, counter-clockwise, on its plane <see cref="Plane"/> (−1 flat) whose slope's cosine is <see cref="Cos"/>.</summary>
    public sealed record Cut(int Plane, Vec2[] Region, double Cos)
    {
        /// <summary>Taken by a roof whose wall plates are higher than this one's (more than <see cref="Stacked"/>).</summary>
        public bool Under { get; init; }
        /// <summary>
        /// A region a roof trimmed to this one covers (<see cref="Covered"/>): how far out its tool reaches past each edge
        /// (edge i from corner i), held back on the valleys so the two coverings meet there with no slit; null, every edge
        /// <see cref="Proud"/>.
        /// </summary>
        public double[]? Reach { get; init; }
        /// <summary>A covered region's strips beyond the main roof's eave (its gutters and fascias there), as convex rings in plan.</summary>
        public IReadOnlyList<Vec2[]> Beyond { get; init; } = [];
        public double ProjectedArea => Math.Abs(Polygon2.SignedArea(Region));
        public double Area => ProjectedArea / Cos;
    }

    /// <summary>
    /// The parts of roof <paramref name="r"/>'s plan taken away by the other roofs of the model, each main over it (<see cref="Main"/>);
    /// none for a roof recognised from a file or kept apart (<see cref="Meets"/>).
    /// </summary>
    public static List<Cut> Cuts(Roof.Resolved r, RoofShape? shape, IModelView m)
    {
        var o = new List<Cut>();
        if (r.Roof.Attrs["imported"] != null || !Meets(r.Roof) || BodyOf(r, shape) is not { } me) return o;
        foreach (var (or, it) in Others(r, me, m))
            if (Main(it, me)) o.AddRange(Trim(me, it, Over(or, r, m)).Cuts);
        return o;
    }

    /// <summary>
    /// The parts of main roof <paramref name="r"/>'s plan that a roof trimmed to it covers (a wing run over its eave, decision 4230):
    /// its body stays whole under them, but its covering's areas, its lines in plan and the panels laid on it leave them out, as it is
    /// built. None where no roof is trimmed to it.
    /// </summary>
    public static List<Cut> Covered(Roof.Resolved r, RoofShape? shape, IModelView m)
    {
        var o = new List<Cut>();
        if (r.Roof.Attrs["imported"] != null || BodyOf(r, shape) is not { } me) return o;
        foreach (var (or, it) in Others(r, me, m))
            if (or.Roof.Attrs["imported"] == null && Meets(or.Roof) && Main(me, it))
                o.AddRange(Trim(it, me, Over(r, or, m)).Over);
        return o;
    }

    /// <summary>What the roof's covering leaves out where it meets other roofs: <see cref="Cuts"/> and <see cref="Covered"/>.</summary>
    public static List<Cut> Taken(Roof.Resolved r, RoofShape? shape, IModelView m) => [.. Cuts(r, shape, m), .. Covered(r, shape, m)];

    /// <summary>The other roofs whose eaves overlap this one's in plan, with their bodies.</summary>
    static IEnumerable<(Roof.Resolved R, Body B)> Others(Roof.Resolved r, Body me, IModelView m)
    {
        foreach (var other in m.OfClass(IfcClass.Roof))
        {
            if (other.Id == r.Roof.Id || Roof.Resolve(other, m) is not { } or || !Overlap(me, Roof.EaveOutline(or))) continue;
            if (BodyOf(or, or.Flat ? null : Roof.Solve(or).Shape) is { } it) yield return (or, it);
        }
    }

    /// <summary>
    /// Whether roof <paramref name="upper"/> is over roof <paramref name="lower"/> (decision 847): on another storey, its plates higher
    /// by more than <see cref="Stacked"/>; the lower one then stops at its underside, soffit or fascia, and runs on under where it stays below.
    /// </summary>
    static bool Over(Roof.Resolved upper, Roof.Resolved lower, IModelView m) =>
        upper.PlateZ - lower.PlateZ > Stacked && Spatial.StoreyOf(m, upper.Roof.Id)?.Id != Spatial.StoreyOf(m, lower.Roof.Id)?.Id;

    /// <summary>
    /// Roof <paramref name="me"/> trimmed to main roof <paramref name="it"/>: the regions of its plan taken away, and those of it left
    /// over the main roof's top, as regions of the main roof's planes (what it covers there).
    /// </summary>
    static (List<Cut> Cuts, List<Cut> Over, List<(Piece A, Piece B, Vec2[] Ring)> Seats) Trim(Body me, Body it, bool over)
    {
        var o = new List<Cut>();
        // Over the plan both share, piece by piece: above the main roof's top, inside its body, or under its underside.
        var kept = new List<(Piece A, Piece B, Vec2[] Ring, bool Above)>();
        var shared = 0.0;
        foreach (var a in me.Pieces)
            foreach (var b in it.Pieces)
            {
                var both = Convex(a.Ring, b.Ring);
                if (both.Count < 3) continue;
                shared += Math.Abs(Polygon2.SignedArea(both));
                var above = Polygon2.ClipHalf(both, p => (a.Top - b.Top).At(p) + Tol);
                var below = Polygon2.ClipHalf(both, p => (b.Top - a.Top).At(p) - Tol);
                var inside = Polygon2.ClipHalf(below, p => (a.Top - b.Bottom).At(p) - Tol);
                var under = Polygon2.ClipHalf(below, p => (b.Bottom - a.Top).At(p) + Tol);
                if (Real(inside)) o.Add(new Cut(a.Plane, inside.ToArray(), a.Cos) { Under = over });
                // Under a roof over it, it stops at its underside: nothing of it over that.
                if (over) { if (Real(above)) o.Add(new Cut(a.Plane, above.ToArray(), a.Cos) { Under = true }); continue; }
                if (Real(above)) kept.Add((a, b, above.ToArray(), true));
                if (Real(under)) kept.Add((a, b, under.ToArray(), false));
            }
        // What is left over the main roof stays where it joins the rest of the roof (or all of it, for a roof wholly over the main one's plan).
        var area = me.Pieces.Sum(p => Math.Abs(Polygon2.SignedArea(p.Ring)));
        var joined = over || area - shared < 1e-4 ? kept.Select(_ => true).ToArray()
            : Joined(kept.Select(k => k.Ring).ToList(), q => me.Pieces.Any(p => Polygon2.Contains(p.Ring, q)) && !it.Pieces.Any(p => Polygon2.Contains(p.Ring, q)));
        var covers = new List<Cut>();
        var seats = new List<(Piece, Piece, Vec2[])>();
        for (var k = 0; k < kept.Count; k++)
            if (!joined[k]) o.Add(new Cut(kept[k].A.Plane, kept[k].Ring, kept[k].A.Cos) { Under = over });
            else if (kept[k].Above)
            {
                // Covered where it stands clear over the main roof's top (more than Tol): a roof lying on it, as two drawn one on
                // the other, covers nothing.
                var (a, b) = (kept[k].A, kept[k].B);
                var clear = Polygon2.ClipHalf(kept[k].Ring, p => (a.Top - b.Top).At(p) - Tol);
                if (Real(clear)) { covers.Add(Covers(a, b, [.. clear], it)); seats.Add((a, b, [.. clear])); }
            }
        return (o, covers, seats);
    }

    /// <summary>How far past the main roof's eave a covered region takes its gutters, fascias and soffits with it (m).</summary>
    public const double EaveReach = 0.6;

    /// <summary>
    /// A region of main roof <paramref name="it"/>'s plane under piece <paramref name="a"/> of a roof trimmed to it (decision 4301):
    /// its tool held back by <see cref="Proud"/> on the valleys (where <paramref name="a"/>'s top rises clear of <paramref name="b"/>'s,
    /// so the main covering runs a little under the wing's, which is cut <see cref="Proud"/> past them: no slit) and carried <see cref="EaveReach"/> out
    /// past the main roof's eave, square to it.
    /// </summary>
    static Cut Covers(Piece a, Piece b, Vec2[] ring, Body it)
    {
        var n = ring.Length;
        var reach = new double[n];
        var beyond = new List<Vec2[]>();
        var ccw = Polygon2.SignedArea(ring) > 0;
        var gap = a.Top - b.Top;
        for (var e = 0; e < n; e++)
        {
            var (p, q) = (ring[e], ring[(e + 1) % n]);
            var d = q - p;
            reach[e] = Proud;
            if (d.Length < 1e-9) continue;
            if (Math.Abs(gap.At(p) - Tol) < 1e-7 && Math.Abs(gap.At(q) - Tol) < 1e-7) { reach[e] = -Proud; continue; }
            var outward = (ccw ? new Vec2(d.Y, -d.X) : new Vec2(-d.Y, d.X)).Normalized();
            var mid = p + d * 0.5 + outward * 2e-4;
            if (it.Pieces.Any(x => Polygon2.Contains(x.Ring, mid))) continue;
            // On the main roof's own outline: its eave strip there goes, square to the eave.
            var (p0, q0) = (p - d.Normalized() * Proud, q + d.Normalized() * Proud);
            Vec2[] strip = [p0, q0, q0 + outward * EaveReach, p0 + outward * EaveReach];
            beyond.Add(Polygon2.SignedArea(strip) > 0 ? strip : [.. strip.Reverse()]);
        }
        return new Cut(b.Plane, ccw ? ring : [.. ring.Reverse()], b.Cos) { Reach = ccw ? reach : [.. Enumerable.Range(0, n).Select(i => reach[(2 * n - 2 - i) % n])], Beyond = beyond };
    }

    /// <summary>The plan rings the cuts' tools stand on: each region a little proud of itself (as its <see cref="Cut.Reach"/> says), and what is beyond the eave.</summary>
    public static List<Vec2[]> Rings(IReadOnlyList<Cut> cuts) =>
        [.. cuts.SelectMany(c => c.Beyond.Prepend(Polygon2.Offset(c.Region, c.Reach ?? c.Region.Select(_ => Proud).ToArray())))];

    static bool Real(List<Vec2> region) => region.Count >= 3 && Math.Abs(Polygon2.SignedArea(region)) > 1e-6;

    /// <summary>Two pieces joined along less than this, or a piece on the main roof's edge along less, are not taken as joined (m).</summary>
    const double Joint = 0.01;

    /// <summary>
    /// Which of the convex <paramref name="rings"/> join the rest of the roof: those with an edge on the main roof's outline that
    /// the roof runs on past (<paramref name="outside"/> just beyond it), and those joined to them along an edge, piece by piece.
    /// </summary>
    static bool[] Joined(List<Vec2[]> rings, Func<Vec2, bool> outside)
    {
        var seen = new bool[rings.Count];
        var todo = new Queue<int>();
        for (var i = 0; i < rings.Count; i++)
        {
            var ring = rings[i];
            var ccw = Polygon2.SignedArea(ring) > 0;
            for (var e = 0; e < ring.Length && !seen[i]; e++)
            {
                var (p, q) = (ring[e], ring[(e + 1) % ring.Length]);
                var d = q - p;
                if (d.Length < Joint) continue;
                var outward = (ccw ? -d.Perp : d.Perp).Normalized() * 2e-4;
                if (new[] { 0.25, 0.5, 0.75 }.Any(t => outside(p + d * t + outward))) { seen[i] = true; todo.Enqueue(i); }
            }
        }
        while (todo.Count > 0)
        {
            var i = todo.Dequeue();
            for (var j = 0; j < rings.Count; j++)
                if (!seen[j] && Touch(rings[i], rings[j])) { seen[j] = true; todo.Enqueue(j); }
        }
        return seen;
    }

    /// <summary>Whether two rings share a stretch of an edge at least <see cref="Joint"/> long.</summary>
    static bool Touch(Vec2[] a, Vec2[] b)
    {
        for (var i = 0; i < a.Length; i++)
        {
            var (p, q) = (a[i], a[(i + 1) % a.Length]);
            var d = q - p;
            var len = d.Length;
            if (len < Joint) continue;
            var u = d * (1 / len);
            for (var j = 0; j < b.Length; j++)
            {
                var (r, s) = (b[j], b[(j + 1) % b.Length]);
                if (Math.Abs(Vec2.Cross(u, r - p)) > 1e-5 || Math.Abs(Vec2.Cross(u, s - p)) > 1e-5) continue;
                var (t0, t1) = (Vec2.Dot(r - p, u), Vec2.Dot(s - p, u));
                if (Math.Min(len, Math.Max(t0, t1)) - Math.Max(0, Math.Min(t0, t1)) >= Joint) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Whether roof <paramref name="main"/> is the main one over <paramref name="other"/> where they meet: the one the other is joined
    /// to by hand (<see cref="JoinKey"/>); else of higher cut priority;
    /// alike, higher (its top, by more than a centimetre); as high, larger in plan; as large, made first (its id).
    /// </summary>
    static bool Main(Body main, Body other)
    {
        // Joined by hand (Join roofs, decision 4314): the roof named by the other's JoinKey is the main one, whatever else.
        if (other.Roof.Str(JoinKey) == main.Roof.Id) return true;
        if (main.Roof.Str(JoinKey) == other.Roof.Id) return false;
        var (pm, po) = (main.Roof.NumOrNull("cutPriority") ?? 0, other.Roof.NumOrNull("cutPriority") ?? 0);
        if (Math.Abs(pm - po) > 1e-9) return pm > po;
        if (Math.Abs(main.TopZ - other.TopZ) > 0.01) return main.TopZ > other.TopZ;
        if (Math.Abs(main.Area - other.Area) > 1e-3) return main.Area > other.Area;
        return string.CompareOrdinal(main.Roof.Id, other.Roof.Id) < 0;
    }

    /// <summary>
    /// What a junction's tools never cut: the downpipes, and the parts that are the junction's own (the valley boards and flashings,
    /// decisions 4311 and 4312), laid where the two roofs meet.
    /// </summary>
    static bool Cuttable(GeometryPart p) => p.Key is not { } k || !(k.StartsWith("downpipe:") || k.StartsWith(ValleyBoardKey) || k.StartsWith(FlashingKey));

    /// <summary>The roof's built parts less what the other roofs take away (its downpipes left whole); the parts as they are when nothing is.</summary>
    public static List<GeometryPart> Apply(IReadOnlyList<GeometryPart> parts, IReadOnlyList<Cut> cuts, ISolidBooleans booleans, List<string> diags)
    {
        if (cuts.Count == 0) return parts.ToList();
        var bounds = parts.Where(Cuttable).Select(p => Measure.Bounds(p.Solid)).OfType<(Vec3 Min, Vec3 Max)>().ToList();
        if (bounds.Count == 0) return parts.ToList();
        var (z0, z1) = (bounds.Min(b => b.Min.Z) - 0.1, bounds.Max(b => b.Max.Z) + 0.1);
        var tools = Rings(cuts).Select(ring => Prism.ExtrudeFootprint(ring, z0, z1 - z0, "roof-junction")).OfType<Solid>().ToList();
        return Less(parts, tools, booleans, diags, "where it meets another roof");
    }

    /// <summary>
    /// Main roof <paramref name="r"/>'s parts less what lies over its structure where a roof trimmed to it covers it
    /// (<see cref="Covered"/>; the user's choice of 22.12.2026, decision 4301): its covering and the layers over the structure,
    /// and its gutters, fascias, soffits, bargeboards and snow guards along there, go; its structure stays whole under the wing.
    /// </summary>
    public static List<GeometryPart> Uncover(IReadOnlyList<GeometryPart> parts, Roof.Resolved r, IReadOnlyList<Cut> covered, ISolidBooleans booleans, List<string> diags)
    {
        if (covered.Count == 0 || !parts.Any(p => OverStructure(r, p.Key))) return parts.ToList();
        var top = parts.Where(p => OverStructure(r, p.Key)).ToList();
        var bounds = top.Select(p => Measure.Bounds(p.Solid)).OfType<(Vec3 Min, Vec3 Max)>().ToList();
        if (bounds.Count == 0) return parts.ToList();
        var (z0, z1) = (bounds.Min(b => b.Min.Z) - 0.1, bounds.Max(b => b.Max.Z) + 0.1);
        var tools = Rings(covered).Select(ring => Prism.ExtrudeFootprint(ring, z0, z1 - z0, "roof-covered")).OfType<Solid>().ToList();
        var cut = Less(top, tools, booleans, diags, "where another roof covers it").ToDictionary(p => p.Key!);
        // In the parts' order, so each keeps its place (and its GlobalId); one wholly under the wing is gone.
        return [.. parts.Where(p => !OverStructure(r, p.Key) || cut.ContainsKey(p.Key!)).Select(p => OverStructure(r, p.Key) ? cut[p.Key!] : p)];
    }

    /// <summary>
    /// The layer of a roof's build-up that is its structure (decision 4301): the highest one whose role is structure; with none,
    /// the rafters under them all when it is framed (−1), else its lowest layer (0), the deck the rest lie on. A roof without
    /// layers has its rafters or its deck, the covering over them.
    /// </summary>
    public static int StructureLayer(Roof.Resolved r)
    {
        for (var i = r.Layers.Count - 1; i >= 0; i--)
            if (r.Layers[i].Role == "structure") return i;
        return r.Framed ? -1 : 0;
    }

    /// <summary>
    /// Whether a part of the roof (by its key) lies over its structure, so a roof trimmed to it takes it away where it covers it:
    /// the covering, the layers over <see cref="StructureLayer"/>, gutters, fascias, soffits, bargeboards and snow guards. Its
    /// rafters, plates and trusses, its deck, its structure layer and those under it, its downpipes, dormers, roof windows and
    /// cut-outs stay.
    /// </summary>
    public static bool OverStructure(Roof.Resolved r, string? key) => key switch
    {
        null => false,
        "covering" or "snow" => true,
        _ when key.StartsWith("layer:") => int.TryParse(key.AsSpan(6), out var li) && li > StructureLayer(r),
        _ => key.StartsWith("gutter:") || key.StartsWith("fascia:") || key.StartsWith("soffit:") || key.StartsWith("barge:"),
    };

    /// <summary>The share of segment a→b in plan outside the rings (each convex, counter-clockwise): 1 when none meets it.</summary>
    public static double ShareOutside(IReadOnlyList<Vec2[]> rings, Vec2 a, Vec2 b)
    {
        if (rings.Count == 0 || (b - a).Length < 1e-12) return 1;
        var inside = new List<(double, double)>();
        foreach (var ring in rings) Polygon2.InsideIntervals([ring], a, b, 0, 1, inside);
        return Polygon2.Outside(inside).Sum(x => x.B - x.A);
    }

    /// <summary>The share of a ring's area in plan outside the rings (each convex, counter-clockwise, overlapping little): 1 when none meets it.</summary>
    public static double AreaShareOutside(IReadOnlyList<Vec2[]> rings, IReadOnlyList<Vec2> footprint)
    {
        var whole = Math.Abs(Polygon2.SignedArea(footprint));
        if (rings.Count == 0 || whole < 1e-12) return 1;
        var taken = Triangles(footprint).Sum(t => rings.Sum(ring => Convex(t, ring) is { Count: >= 3 } c ? Math.Abs(Polygon2.SignedArea(c)) : 0));
        return Math.Clamp(1 - taken / whole, 0, 1);
    }

    /// <summary>The roof's parts less the tools (its downpipes left whole), each part cut only by the tools its box meets; <paramref name="where"/> names the cut in a failure's message.</summary>
    internal static List<GeometryPart> Less(IReadOnlyList<GeometryPart> parts, IReadOnlyList<Solid> tools, ISolidBooleans booleans, List<string> diags, string where)
    {
        var boxes = tools.Select(t => Measure.Bounds(t)!.Value).ToList();
        var o = new List<GeometryPart>();
        foreach (var part in parts)
        {
            if (!Cuttable(part) || Measure.Bounds(part.Solid) is not { } pb) { o.Add(part); continue; }
            var mine = tools.Where((_, k) => Meets(boxes[k], pb)).ToList();
            if (mine.Count == 0) { o.Add(part); continue; }
            try { if (booleans.Difference(part.Solid, mine, part.Solid.Tag) is { } cut) o.Add(part with { Solid = cut, Pieces = CutPriorities.CutPieces(part.Pieces, mine, booleans) }); }
            catch (InvalidOperationException ex) { diags.Add($"{part.Name}: could not be cut {where} ({ex.Message})."); o.Add(part); }
        }
        return o;
    }

    /// <summary>The roof's lines in plan (its overhead outline, ridges, hips, valleys) less what the cuts took away; the items as they are when nothing is.</summary>
    public static List<PlanItem> Plan(IReadOnlyList<PlanItem> items, Roof.Resolved r, RoofShape? shape, IReadOnlyList<Cut> cuts)
    {
        if (cuts.Count == 0) return items.ToList();
        var own = Own(r, shape);
        var o = new List<PlanItem>();
        foreach (var item in items)
        {
            if (item.Kind is not ("overhead" or "ridge" or "hip" or "valley" or "break") || item.Points.Count < 2) { o.Add(item); continue; }
            var n = item.Points.Count;
            var kept = Enumerable.Range(0, item.Closed ? n : n - 1).Select(i => (A: item.Points[i], B: item.Points[(i + 1) % n]))
                .Select(s => (s.A, s.B, Kept: Kept(cuts, own, s.A, s.B))).ToList();
            if (kept.All(s => s.Kept is [(0, 1)])) { o.Add(item); continue; }
            foreach (var (a, b, intervals) in kept)
                foreach (var (t0, t1) in intervals)
                    if (t1 - t0 > 1e-9) o.Add(item with { Closed = false, Points = [a + (b - a) * t0, a + (b - a) * t1] });
        }
        return o;
    }

    /// <summary>The share of a line of the roof (segment a→b in plan) left by the cuts: 1 when none takes any of it.</summary>
    public static double ShareKept(Roof.Resolved r, RoofShape? shape, IReadOnlyList<Cut> cuts, Vec2 a, Vec2 b) =>
        cuts.Count == 0 ? 1 : Kept(cuts, Own(r, shape), a, b).Sum(x => x.B - x.A);

    /// <summary>The roof's own plan: its planes (its eave outline, flat).</summary>
    static List<Vec2[]> Own(Roof.Resolved r, RoofShape? shape) =>
        r.Flat || shape == null ? [Roof.EaveOutline(r)] : shape.Planes.Select(p => p.Points.Select(q => q.Xy).ToArray()).ToList();

    /// <summary>
    /// The parts of [0, 1] along a→b that stay: a line of the roof goes where the roof is gone on both its sides (cut, or
    /// not the roof: an eave whose plane is cut goes with it; a ridge goes only when both its planes are cut there).
    /// </summary>
    static List<(double A, double B)> Kept(IReadOnlyList<Cut> cuts, List<Vec2[]> own, Vec2 a, Vec2 b)
    {
        var d = b - a;
        if (d.Length < 1e-12) return [(0, 1)];
        var side = d.Normalized().Perp * 1e-4;
        var ts = new List<double> { 0, 1 };
        var scratch = new List<(double, double)>();
        foreach (var ring in cuts.Select(c => c.Region).Concat(own))
            foreach (var off in new[] { side, -side })
            {
                scratch.Clear();
                Polygon2.InsideIntervals([ring], a + off, b + off, 0, 1, scratch);
                foreach (var (t0, t1) in scratch) { ts.Add(t0); ts.Add(t1); }
            }
        ts.Sort();
        bool Gone(Vec2 p) => cuts.Any(c => Polygon2.Contains(c.Region, p)) || !own.Any(x => Polygon2.Contains(x, p));
        var o = new List<(double A, double B)>();
        for (var k = 0; k + 1 < ts.Count; k++)
        {
            var (t0, t1) = (ts[k], ts[k + 1]);
            if (t1 - t0 < 1e-12) continue;
            var mid = a + d * ((t0 + t1) / 2);
            if (Gone(mid + side) && Gone(mid - side)) continue;
            if (o.Count > 0 && Math.Abs(o[^1].B - t0) < 1e-12) o[^1] = (o[^1].A, t1); else o.Add((t0, t1));
        }
        return o;
    }

    /// <summary>The roof as convex pieces in plan, each with its underside and its top; null without a body.</summary>
    static Body? BodyOf(Roof.Resolved r, RoofShape? shape)
    {
        var pieces = new List<Piece>();
        if (r.Flat)
        {
            var bottom = new Lin(0, 0, r.BaseZ);
            foreach (var tri in Triangles(Roof.EaveOutline(r))) pieces.Add(new Piece(tri, bottom, bottom.Plus(r.Thickness), -1, 1));
        }
        else if (shape != null)
        {
            for (var i = 0; i < shape.Planes.Count; i++)
            {
                var pts = shape.Planes[i].Points;
                var n = VecMath.NewellNormal(pts);
                if (pts.Count < 3 || n.Length < 1e-12 || Math.Abs(n.Z) < 1e-6 * n.Length) continue;
                var cos = Math.Abs(n.Z) / n.Length;
                var o = pts[0];
                var bottom = new Lin(-n.X / n.Z, -n.Y / n.Z, o.Z + (n.X * o.X + n.Y * o.Y) / n.Z);
                foreach (var tri in Triangles(pts.Select(p => p.Xy).ToList())) pieces.Add(new Piece(tri, bottom, bottom.Plus(r.Thickness / cos), i, cos));
            }
        }
        if (pieces.Count == 0) return null;
        var all = pieces.SelectMany(p => p.Ring).ToList();
        var planes = new Dictionary<int, Vec2[]>();
        if (r.Flat) planes[-1] = Ccw(Roof.EaveOutline(r));
        else if (shape != null) for (var i = 0; i < shape.Planes.Count; i++) planes[i] = Ccw(shape.Planes[i].Points.Select(p => p.Xy).ToList());
        return new Body(r.Roof, r.PlateZ, pieces, new Vec2(all.Min(p => p.X), all.Min(p => p.Y)), new Vec2(all.Max(p => p.X), all.Max(p => p.Y))) { Planes = planes };
    }

    static bool Overlap(Body me, IReadOnlyList<Vec2> eaves)
    {
        if (eaves.Count < 3) return false;
        var (x0, y0, x1, y1) = (eaves.Min(p => p.X), eaves.Min(p => p.Y), eaves.Max(p => p.X), eaves.Max(p => p.Y));
        return x0 < me.Max.X - Tol && x1 > me.Min.X + Tol && y0 < me.Max.Y - Tol && y1 > me.Min.Y + Tol;
    }

    /// <summary>A ring in plan as counter-clockwise triangles.</summary>
    static IEnumerable<Vec2[]> Triangles(IReadOnlyList<Vec2> ring)
    {
        var pts = ring.ToList();
        if (pts.Count > 1 && (pts[0] - pts[^1]).Length < 1e-9) pts.RemoveAt(pts.Count - 1);
        if (pts.Count < 3) yield break;
        if (Polygon2.SignedArea(pts) < 0) pts.Reverse();
        var flat = pts.Select(p => new Vec3(p.X, p.Y, 0)).ToList();
        foreach (var (a, b, c) in Triangulator.Face(flat, Enumerable.Range(0, pts.Count).ToArray(), null, Vec3.UnitZ))
        {
            Vec2[] t = [pts[a], pts[b], pts[c]];
            var area = Polygon2.SignedArea(t);
            if (Math.Abs(area) < 1e-10) continue;
            yield return area > 0 ? t : [t[0], t[2], t[1]];
        }
    }

    /// <summary>Convex ring <paramref name="a"/> clipped by convex counter-clockwise ring <paramref name="b"/>.</summary>
    static List<Vec2> Convex(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b)
    {
        var o = a.ToList();
        for (var i = 0; i < b.Count && o.Count >= 3; i++)
        {
            var (p, q) = (b[i], b[(i + 1) % b.Count]);
            var e = q - p;
            o = Polygon2.ClipHalf(o, x => Vec2.Cross(e, x - p));
        }
        return o;
    }

    static bool Meets((Vec3 Min, Vec3 Max) a, (Vec3 Min, Vec3 Max) b) =>
        a.Min.X < b.Max.X && a.Max.X > b.Min.X && a.Min.Y < b.Max.Y && a.Max.Y > b.Min.Y && a.Min.Z < b.Max.Z && a.Max.Z > b.Min.Z;
}
