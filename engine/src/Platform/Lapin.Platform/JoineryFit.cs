using Lapin.Geometry;

namespace Lapin.Platform;

/// <summary>
/// What a foreign door's or window's body says of its parts (docs/plan-bim-bridge.md, AC1, decisions 971–972), read in the frame
/// of the wall it stands in; lengths in metres.
/// <list type="bullet">
/// <item><see cref="FrameWidth"/>: the frame's face width (its jambs'), <see cref="FrameDepth"/> across the wall,
/// <see cref="FrameFromRight"/>: how far its face towards the wall's right lies in from the wall's right face (Lapin's exterior
/// for a door or window not flipped).</item>
/// <item><see cref="Sash"/>: a window's sash or a door's leaf, when it has one: its face <c>Width</c> (Lapin's: a window's from the
/// frame's inner edge to the glass, a door leaf's from its own edge to the glass), its <c>Depth</c> across the wall, its centre's
/// <c>Offset</c> from the frame's centre towards the right face (Lapin's +Y), <c>Lap</c>, how far it runs over the frame's inner
/// edge, and a glazed leaf's glass set in from its bottom and top (<c>GlassBottom</c>, <c>GlassTop</c>; null for a window).</item>
/// <item><see cref="Glass"/>: its thickness and its centre's offset from the frame's centre towards the right; null when none.</item>
/// <item><see cref="Lining"/>: the width of boards lining the opening from the frame's faces to the wall's, when there are some.</item>
/// <item><see cref="Architrave"/>: mouldings on the wall's faces around the opening, when there are some.</item>
/// <item><see cref="Board"/>: a window's boards under it, inside and/or outside, when there are some.</item>
/// <item><see cref="Threshold"/>: a door's frame member across its bottom, under the leaf: its height; null when none.</item>
/// <item><see cref="Shutters"/>: panels on the exterior face beside the opening (shutters slid or folded open), when there are some.</item>
/// </list>
/// <see cref="Roles"/>: each part's role as read (frame, lining, architrave, sash, leaf, glass, hardware), in the order the parts
/// were given, so the fidelity gate compares the native element's parts with the file's role by role.
/// </summary>
/// <para>
/// <see cref="Operation"/> and <see cref="Handle"/> (decision 973): what the body cannot say, from the source's own parameters (an
/// Archicad library part's GDL): how it opens in the configurator's operations (side-left, tilt-turn-right, swing-left…), and whether
/// it has a handle; null: not said.
/// </para>
public sealed record JoineryFit(double FrameWidth, double FrameDepth, double FrameFromRight, JoineryFitSash? Sash, JoineryFitGlass? Glass, IReadOnlyList<string> Roles,
    double? Lining = null, JoineryFitArchitrave? Architrave = null, string? Operation = null, bool? Handle = null, JoineryFitBoard? Board = null, double? Threshold = null, JoineryFitShutters? Shutters = null,
    JoineryFitWings? Wings = null, System.Text.Json.Nodes.JsonObject? FrameSection = null, JoineryFitPair? Pair = null);

/// <summary>
/// A door's two leaves side by side with no mullion between them (decision 1128): the frame's inside parted at their meeting line,
/// <c>Left</c> and <c>Right</c> its two shares along the wall (from the frame's inner edges to the meeting line), and the <c>Gap</c>
/// between the leaves there. The leaf (<see cref="JoineryFit.Sash"/>) is read from both, its lap at the outer edges.
/// </summary>
public sealed record JoineryFitPair(double Left, double Right, double Gap);

/// <summary>A door leaf's <c>Rise</c> (decision 1098): how far it stands off the floor (or its threshold); null on it.</summary>
/// <c>LapTop</c> (decision 1102): a leaf's lap over the head when it is not its lap at the sides; null: the same.
/// <c>Shift</c> (decision 1106): a door leaf's centre along the wall off the frame's, + along it; null: centred.
/// A door leaf's <c>Lap</c> under 0 (decision 1128): a clearance, the leaf that far inside the frame's inner edge.
public sealed record JoineryFitSash(double Width, double Depth, double Offset, double Lap, double? GlassBottom = null, double? GlassTop = null, double? Rise = null, double? LapTop = null, double? Shift = null);

/// <summary>
/// A one-piece frame's wings (decision 1098): its jambs running on past the opening over a face of the wall: on its right face
/// (<c>Right</c>, Lapin's exterior unflipped) or its left, how far past the opening, how far proud, how far into it, across the head or not.
/// </summary>
/// <para><c>Height</c> (decision 1102): how high they stand from the bottom when short of the top (Revit's fire-exit door's feet); null: the frame's height.</para>
public sealed record JoineryFitWings(bool Right, double Past, double Proud, double Overlap, bool Head, double? Height = null);

public sealed record JoineryFitGlass(double Thickness, double Offset);

/// <summary>Architraves: on the wall's right face (<c>Right</c>, Lapin's exterior unflipped) and/or its left, their width, thickness and overlap into the opening.</summary>
public sealed record JoineryFitArchitrave(bool Right, bool Left, double Width, double Thickness, double Overlap, double? Foot = null);

/// <summary>
/// A window's boards (decision 1001): how far the inside one reaches past the frame's inner face (towards the wall's left) and the
/// outside one past its outer face, their thickness and their underside over the frame's bottom.
/// </summary>
public sealed record JoineryFitBoard(double Interior, double Exterior, double Thickness, double Bottom);

/// <summary>
/// Shutters standing open beside the opening on the exterior face (decision 1001): each leaf's stretch along the type's X (from the
/// opening's centre, as Lapin places the type: along the wall, or against it when flipped), their gap off the exterior face, their
/// thickness, and their bottom and height over the frame's bottom.
/// </summary>
public sealed record JoineryFitShutters(IReadOnlyList<(double A, double B)> Leaves, double Gap, double Thickness, double Rise, double Height);

public static class JoineryFits
{
    const double Tol = 1e-3;
    /// <summary>The thickest a pane of glass is read as (a triple glazing unit is about 50 mm).</summary>
    const double MaxGlass = 0.06;

    /// <summary>One part's box in the wall's frame: along the wall (U), across it towards its left (N), up (Z).</summary>
    readonly record struct Box(double U0, double U1, double N0, double N1, double Z0, double Z1)
    {
        public bool Real => U1 > U0;
        public double Across => N1 - N0;
        public double Face => (U1 - U0) * (Z1 - Z0);
        public double NC => (N0 + N1) / 2;
        public Box Union(Box o) => new(Math.Min(U0, o.U0), Math.Max(U1, o.U1), Math.Min(N0, o.N0), Math.Max(N1, o.N1), Math.Min(Z0, o.Z0), Math.Max(Z1, o.Z1));
        public bool OverlapsAcross(Box o) => Math.Min(N1, o.N1) - Math.Max(N0, o.N0) > Tol;
    }

    static Box Union(IEnumerable<Box> bs) => bs.Aggregate((a, b) => a.Union(b));

    /// <summary>
    /// The parts of a door's or window's body (each part's vertices, in the world) read in the frame of its wall: from
    /// <paramref name="origin"/> along <paramref name="dir"/>, its left <paramref name="left"/>, its faces at <paramref name="rightFace"/>
    /// and <paramref name="leftFace"/> along <paramref name="left"/>. Null when no frame is seen: parts at the body's outer edges,
    /// along both sides and over the top.
    /// <para>
    /// Architraves are the parts on the wall's faces, outside it, long beside the opening (short ones there are hardware); the frame and a lining are the parts reaching the outer box's sides,
    /// top or (a window's) bottom, the frame those standing across where the sash or leaf does, the lining the others; small parts
    /// (under a twentieth of the inside's face: handles, hinges) are hardware; of the large ones the thinnest are the glass, the
    /// rest the sash (a window) or the leaf (a door).
    /// </para>
    /// </summary>
    /// <summary>
    /// A section's corners (every edge along x or y, as a frame's rebated section is) in order round it: each column's points paired
    /// bottom up for the edges along y, each row's left to right for those along x, then walked; null when they do not close so.
    /// </summary>
    static List<Vec2>? Rectilinear(List<Vec2> pts)
    {
        const double t = 1e-4;
        var p = pts.Distinct().ToList();
        // A point on an edge's run (where two boxes of one section meet): its row and its column both odd, it inside one of them.
        for (var guard = 0; guard < 8; guard++)
        {
            var drop = p.FirstOrDefault(q =>
            {
                var row = p.Where(r => Math.Abs(r.Y - q.Y) < t).Select(r => r.X).ToList();
                var col = p.Where(r => Math.Abs(r.X - q.X) < t).Select(r => r.Y).ToList();
                return row.Count % 2 == 1 && col.Count % 2 == 1 && (q.X > row.Min() + t && q.X < row.Max() - t || q.Y > col.Min() + t && q.Y < col.Max() - t);
            }, new Vec2(double.NaN, 0));
            if (double.IsNaN(drop.X)) break;
            p.Remove(drop);
        }
        if (p.Count < 4 || p.Count % 2 != 0) return null;
        var next = new Dictionary<int, List<int>>();
        void Link(int a, int b) { (next.TryGetValue(a, out var la) ? la : next[a] = []).Add(b); (next.TryGetValue(b, out var lb) ? lb : next[b] = []).Add(a); }
        foreach (var g in Enumerable.Range(0, p.Count).GroupBy(i => Math.Round(p[i].X / t)))
        {
            var col = g.OrderBy(i => p[i].Y).ToList();
            if (col.Count % 2 != 0) return null;
            for (var k = 0; k < col.Count; k += 2) Link(col[k], col[k + 1]);
        }
        foreach (var g in Enumerable.Range(0, p.Count).GroupBy(i => Math.Round(p[i].Y / t)))
        {
            var row = g.OrderBy(i => p[i].X).ToList();
            if (row.Count % 2 != 0) return null;
            for (var k = 0; k < row.Count; k += 2) Link(row[k], row[k + 1]);
        }
        if (next.Values.Any(l => l.Count != 2)) return null;
        var o = new List<Vec2> { p[0] };
        var (prev, at) = (-1, 0);
        while (true)
        {
            var go = next[at][0] != prev ? next[at][0] : next[at][1];
            if (go == 0) break;
            if (o.Count > p.Count) return null;
            o.Add(p[go]);
            (prev, at) = (at, go);
        }
        return o.Count == p.Count ? o : null;
    }

    public static JoineryFit? Read(IReadOnlyList<IReadOnlyList<Vec3>> parts, Vec2 origin, Vec2 dir, Vec2 left, double rightFace, bool door, double? leftFace = null)
    {
        var boxes = new List<Box>();
        double U(Vec3 v) => Vec2.Dot(v.Xy - origin, dir);
        double N(Vec3 v) => Vec2.Dot(v.Xy - origin, left);
        static Box BoxOf(IEnumerable<Vec3> vs, Func<Vec3, double> u, Func<Vec3, double> n) { var l = vs.ToList(); return new Box(l.Min(u), l.Max(u), l.Min(n), l.Max(n), l.Min(v => v.Z), l.Max(v => v.Z)); }
        // A one-piece frame with wings (decision 1098: Revit's): the part reaching past the opening on both sides only outside the wall's
        // faces is read by what stands in the wall (its box there) and its wings by what stands outside.
        JoineryFitWings? wings = null;
        // Only a part as wide and as high as the body nearly is can be a frame with wings (a handle's rose is wider than its stem).
        var spanU = parts.Where(p => p.Count > 0).SelectMany(p => p).Select(U).DefaultIfEmpty(0).ToList();
        var spanZ = parts.Where(p => p.Count > 0).SelectMany(p => p).Select(v => v.Z).DefaultIfEmpty(0).ToList();
        var (bodyU, bodyZ) = (spanU.Max() - spanU.Min(), spanZ.Max() - spanZ.Min());
        for (var i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            if (p.Count == 0) { boxes.Add(default); continue; }
            var whole = BoxOf(p, U, N);
            bool In(Vec3 v) => N(v) > rightFace + Tol && (leftFace is not { } lf0 || N(v) < lf0 - Tol);
            var inside = p.Where(In).ToList();
            var outside = p.Where(v => N(v) < rightFace - Tol || leftFace is { } lf1 && N(v) > lf1 + Tol).ToList();
            if (wings == null && inside.Count >= 4 && outside.Count >= 4 && BoxOf(inside, U, N) is var ib && BoxOf(outside, U, N) is var ob && ob.U0 < ib.U0 - Tol && ob.U1 > ib.U1 + Tol
                && ib.U1 - ib.U0 > bodyU / 2 && ib.Z1 - ib.Z0 > bodyZ / 2)
            {
                // In the wall: the inside's run along and up; across, every point at or within the faces over that run.
                var across = p.Where(v => N(v) >= rightFace - Tol && (leftFace is not { } lf2 || N(v) <= lf2 + Tol) && U(v) >= ib.U0 - Tol && U(v) <= ib.U1 + Tol).ToList();
                boxes.Add(new Box(ib.U0, ib.U1, across.Min(N), across.Max(N), whole.Z0, ib.Z1));
                var right = ob.N1 <= rightFace + Tol;
                var mid = (ib.U0 + ib.U1) / 2;
                var reach = outside.Where(v => U(v) < mid).Select(U).DefaultIfEmpty(ib.U0).Max() - ib.U0;
                wings = new JoineryFitWings(right, Math.Round(ib.U0 - ob.U0, 5), Math.Round(right ? rightFace - ob.N0 : ob.N1 - leftFace!.Value, 5), Math.Round(Math.Max(0, reach), 5), ob.Z1 > ib.Z1 + Tol,
                    ob.Z1 < ib.Z1 - 0.1 ? Math.Round(ob.Z1 - whole.Z0, 5) : null);
                continue;
            }
            boxes.Add(whole);
        }
        var roles = new string[boxes.Count];
        for (var i = 0; i < boxes.Count; i++)
        {
            roles[i] = "";
            if (!boxes[i].Real) continue;
            if (boxes[i].N1 <= rightFace + Tol || leftFace is { } lf && boxes[i].N0 >= lf - Tol) roles[i] = "architrave";
        }
        var inWall = boxes.Where((b, i) => b.Real && roles[i] == "").ToList();
        if (inWall.Count == 0) return null;
        var all = Union(inWall);
        // What stands on a face but is short beside the opening (under half its narrower side: a handle's rose or escutcheon on the
        // far face, measured on Hillside House's doors, decision 1001) is hardware, not an architrave.
        var shortest = Math.Min(all.U1 - all.U0, all.Z1 - all.Z0) / 2;
        for (var i = 0; i < boxes.Count; i++)
            if (roles[i] == "architrave" && Math.Max(boxes[i].U1 - boxes[i].U0, boxes[i].Z1 - boxes[i].Z0) < shortest) roles[i] = "hardware";
        // A window's bottom where its jambs stand (a board set under it, decision 1001, reaches lower): a low member there is its frame's.
        var standing = inWall.Where(b => Math.Abs(b.U0 - all.U0) < Tol && b.Z1 - b.Z0 > (all.Z1 - all.Z0) / 2).Select(b => b.Z0).DefaultIfEmpty(all.Z0).Min();
        bool Edge(Box b) => Math.Abs(b.U0 - all.U0) < Tol || Math.Abs(b.U1 - all.U1) < Tol || Math.Abs(b.Z1 - all.Z1) < Tol || !door && (Math.Abs(b.Z0 - all.Z0) < Tol || Math.Abs(b.Z0 - standing) < Tol && b.Z1 - b.Z0 < (all.Z1 - all.Z0) / 5);
        for (var i = 0; i < boxes.Count; i++) if (boxes[i].Real && roles[i] == "" && Edge(boxes[i])) roles[i] = "edge";
        var edges = boxes.Where((b, i) => roles[i] == "edge").ToList();
        if (edges.Count == 0) return null;
        // The inside's face, for what is small: the outer box less the narrowest jambs seen.
        // (a one-piece frame, its jambs and head one part, gives no jamb of its own: left out.)
        var narrow = Math.Max(Tol, edges.Where(b => Math.Abs(b.U0 - all.U0) < Tol && b.U1 - b.U0 < (all.U1 - all.U0) / 2).Select(b => b.U1 - b.U0).DefaultIfEmpty(0).Min());
        var inner = (all.U1 - all.U0 - 2 * narrow) * (all.Z1 - all.Z0 - (door ? 1 : 2) * narrow);
        if (!(inner > 0)) return null;
        var large = new List<int>();
        for (var i = 0; i < boxes.Count; i++)
        {
            if (roles[i] != "" || !boxes[i].Real) continue;
            if (boxes[i].Face < inner / 20) roles[i] = "hardware"; else large.Add(i);
        }
        var thinnest = large.Count > 0 ? large.Min(i => boxes[i].Across) : 0;
        // A door's two leaves side by side (decision 1128): the two large parts no other stands within, as thick as each other, across
        // as each other, as high, a few millimetres apart along the wall; what stands within them is their glass when thinner.
        (int L, int R)? pair = null;
        if (door && large.Count >= 2)
        {
            static bool Within(Box a, Box b) => a.U0 >= b.U0 - Tol && a.U1 <= b.U1 + Tol && a.Z0 >= b.Z0 - Tol && a.Z1 <= b.Z1 + Tol;
            var outer = large.Where(i => !large.Any(j => j != i && Within(boxes[i], boxes[j]) && !Within(boxes[j], boxes[i]))).OrderBy(i => boxes[i].U0).ToList();
            if (outer.Count == 2 && (boxes[outer[0]], boxes[outer[1]]) is var (a, b) && b.U0 - a.U1 is var gap && gap > -Tol && gap < 0.02
                && Math.Abs(a.N0 - b.N0) < Tol && Math.Abs(a.N1 - b.N1) < Tol && Math.Abs(a.Z0 - b.Z0) < Tol && Math.Abs(a.Z1 - b.Z1) < Tol && a.Z1 - a.Z0 > (all.Z1 - all.Z0) / 2)
                pair = (outer[0], outer[1]);
        }
        foreach (var i in large)
            roles[i] = pair is var (pl, pr)
                ? i == pl || i == pr || boxes[i].Across > MaxGlass || boxes[i].Across >= boxes[pl].Across - Tol ? "leaf" : "glass"
                : boxes[i].Across <= MaxGlass && boxes[i].Across <= thinnest + Tol && (large.Count > 1 || !door) ? "glass" : door ? "leaf" : "sash";
        var glassBoxes = boxes.Where((b, i) => roles[i] == "glass").ToList();
        var sashBoxes = boxes.Where((b, i) => roles[i] is "sash" or "leaf").ToList();
        // The frame: the edge parts standing across where the sash or leaf (else the glass) does; the others line the opening.
        var held = sashBoxes.Count > 0 ? Union(sashBoxes) : glassBoxes.Count > 0 ? Union(glassBoxes) : (Box?)null;
        for (var i = 0; i < boxes.Count; i++)
            if (roles[i] == "edge") roles[i] = held is { } h && !boxes[i].OverlapsAcross(h) ? "lining" : "frame";
        var frames = boxes.Where((b, i) => roles[i] == "frame").ToList();
        if (frames.Count == 0) return null;
        var jambL = frames.Where(b => Math.Abs(b.U0 - all.U0) < Tol && b.Z1 - b.Z0 > (all.Z1 - all.Z0) / 2).ToList();
        var jambR = frames.Where(b => Math.Abs(b.U1 - all.U1) < Tol && b.Z1 - b.Z0 > (all.Z1 - all.Z0) / 2).ToList();
        var head = frames.Where(b => Math.Abs(b.Z1 - all.Z1) < Tol && b.U1 - b.U0 > (all.U1 - all.U0) / 2).ToList();
        if (jambL.Count == 0 || jambR.Count == 0 || head.Count == 0) return null;
        var width = Math.Min(jambL.Min(b => b.U1) - all.U0, all.U1 - jambR.Max(b => b.U0));
        System.Text.Json.Nodes.JsonObject? section = null;
        (double, double)? sectionN = null;
        double? oneThreshold = null;
        // A one-piece frame (its jambs and head one part): its face width from its own inner faces, the head's too.
        if (jambL.Count == 1 && jambR.Count == 1 && head.Count == 1 && jambL[0] == jambR[0] && jambL[0] == head[0]
            && Enumerable.Range(0, boxes.Count).FirstOrDefault(i => roles[i] == "frame" && boxes[i] == jambL[0], -1) is var fi and >= 0)
        {
            var vs = parts[fi].Where(v => N(v) >= jambL[0].N0 - Tol && N(v) <= jambL[0].N1 + Tol && U(v) >= all.U0 - Tol && U(v) <= all.U1 + Tol).ToList();
            var mid = (all.U0 + all.U1) / 2;
            var l = vs.Where(v => U(v) < mid && v.Z < (all.Z0 + all.Z1) / 2).Select(U).DefaultIfEmpty(all.U0).Max() - all.U0;
            var r = all.U1 - vs.Where(v => U(v) > mid && v.Z < (all.Z0 + all.Z1) / 2).Select(U).DefaultIfEmpty(all.U1).Min();
            var h = all.Z1 - vs.Where(v => v.Z > (all.Z0 + all.Z1) / 2 && U(v) >= all.U0 + Math.Min(l, r) - Tol && U(v) <= all.U1 - Math.Min(l, r) + Tol).Select(v => v.Z).DefaultIfEmpty(all.Z1).Min();
            width = Math.Min(l, Math.Min(r, h));
            // Its own section (decision 1102): the jamb's points where it starts over the bottom (a threshold's top, else the floor), read as
            // the outline of a frame profile: across it from the opening's side (x, towards the glass), out of the building (y: the wall's right).
            var jambFace = all.U0 + width;
            // Where the jamb starts: its lowest point within it (not on its outer edge) over the bottom.
            var foot = vs.Where(v => U(v) > all.U0 + 0.01 && U(v) < jambFace + Tol && v.Z > all.Z0 + Tol && v.Z < all.Z0 + 0.15).Select(v => v.Z).DefaultIfEmpty(double.NaN).Min();
            if (!double.IsNaN(foot)) oneThreshold = Math.Round(foot - all.Z0, 5);
            var level = double.IsNaN(foot) ? vs.Where(v => U(v) < mid && v.Z > all.Z0 + Tol).Select(v => v.Z).DefaultIfEmpty(all.Z0).Min() : foot;
            var ring = vs.Where(v => Math.Abs(v.Z - level) < Tol && U(v) < mid).Select(v => (X: U(v) - all.U0, Y: rightFace - N(v))).Distinct().ToList();
            if (ring.Count >= 4)
            {
                var (x0, x1, y0, y1) = (ring.Min(q => q.X), ring.Max(q => q.X), ring.Min(q => q.Y), ring.Max(q => q.Y));
                var (cx, cy) = ((x0 + x1) / 2, (y0 + y1) / 2);
                var ordered = Rectilinear([.. ring.Select(q => new Vec2(q.X - cx, q.Y - cy))]);
                var area = ordered == null ? 0 : Polygon2.SignedArea(ordered);
                if (ordered != null && Math.Abs(area) > 0.5 * (x1 - x0) * (y1 - y0) && Math.Abs(x1 - x0 - width) < 2 * Tol)
                {
                    if (area < 0) ordered.Reverse();
                    section = new System.Text.Json.Nodes.JsonObject
                    {
                        ["kind"] = "outline", ["name"] = "Read from its body", ["width"] = Math.Round(x1 - x0, 5), ["depth"] = Math.Round(y1 - y0, 5), ["threshold"] = "plain",
                        ["rings"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonArray([.. ordered.Select(q => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonArray(Math.Round(q.X, 6), Math.Round(q.Y, 6)))])),
                    };
                    // Its jambs across the wall as the section stands (a threshold deeper than them is its own).
                    sectionN = (rightFace - y1, rightFace - y0);
                }
            }
        }
        if (!(width > Tol && width < (all.U1 - all.U0) / 3)) return null;
        var frame = Union(frames);
        if (sectionN is var (sn0, sn1)) frame = frame with { N0 = sn0, N1 = sn1 };
        var fc = frame.NC;
        // A window's boards (decision 1001): what lines it only at its bottom (no jamb of it), flat, past the frame's inner or outer
        // face, is a board (Archicad's Window 27: a window board inside, set a little under the frame).
        JoineryFitBoard? board = null;
        var lined = Enumerable.Range(0, boxes.Count).Where(i => roles[i] == "lining").ToList();
        if (!door && lined.Count > 0 && !lined.Any(i => boxes[i].Z1 - boxes[i].Z0 > (all.Z1 - all.Z0) / 2))
        {
            var bottom = lined.Where(i => boxes[i].Z1 - boxes[i].Z0 < 0.1 && boxes[i].Z1 < frame.Z0 + 0.1).ToList();
            var inside = bottom.Where(i => boxes[i].N0 >= frame.N1 - Tol).ToList();
            var outside = bottom.Where(i => boxes[i].N1 <= frame.N0 + Tol).ToList();
            if (inside.Count + outside.Count > 0)
            {
                foreach (var i in inside.Concat(outside)) roles[i] = "board";
                var all2 = Union(inside.Concat(outside).Select(i => boxes[i]));
                board = new JoineryFitBoard(inside.Count > 0 ? Math.Round(Union(inside.Select(i => boxes[i])).N1 - frame.N1, 5) : 0,
                    outside.Count > 0 ? Math.Round(frame.N0 - Union(outside.Select(i => boxes[i])).N0, 5) : 0,
                    Math.Round(all2.Z1 - all2.Z0, 5), Math.Round(all2.Z0 - frame.Z0, 5));
            }
        }
        JoineryFitGlass? glass = glassBoxes.Count == 0 ? null : new JoineryFitGlass(Math.Round(glassBoxes.Max(g => g.Across), 5), Math.Round(fc - glassBoxes.Average(g => g.NC), 5));
        JoineryFitSash? sash = null;
        if (sashBoxes.Count > 0)
        {
            var s = Union(sashBoxes);
            var innerU0 = all.U0 + width;
            // A door leaf inside the frame's inner edge (decision 1128): its lap under 0, the clearance; a sash's never.
            var lap = door ? innerU0 - s.U0 : Math.Max(0, innerU0 - s.U0);
            if (door)
            {
                // A leaf: its glass set in from its own edges (Lapin's leaf is its own rectangle, lapped over the frame).
                var g = glassBoxes.Count > 0 ? Union(glassBoxes) : (Box?)null;
                sash = new JoineryFitSash(g is { } gb ? Math.Round(gb.U0 - s.U0, 5) : 0, Math.Round(s.Across, 5), Math.Round(fc - s.NC, 5), Math.Round(lap, 5),
                    g is { } b0 ? Math.Round(b0.Z0 - s.Z0, 5) : null, g is { } b1 ? Math.Round(s.Z1 - b1.Z1, 5) : null);
            }
            else
            {
                var face = glassBoxes.Count > 0 ? glassBoxes.Min(g => g.U0) - innerU0 : 0;
                sash = new JoineryFitSash(Math.Round(Math.Max(0, face), 5), Math.Round(s.Across, 5), Math.Round(fc - s.NC, 5), Math.Round(lap, 5));
            }
        }
        // A door's threshold (decision 1001): its frame's low member across its whole width at the bottom, the leaf standing on it.
        double? threshold = oneThreshold;
        if (door && frames.Where(b => Math.Abs(b.Z0 - all.Z0) < Tol && Math.Abs(b.U0 - all.U0) < Tol && Math.Abs(b.U1 - all.U1) < Tol && b.Z1 - b.Z0 < 0.05).ToList() is { Count: > 0 } sill)
            threshold = Math.Round(sill.Max(b => b.Z1) - all.Z0, 5);
        var linings = boxes.Where((b, i) => roles[i] == "lining").ToList();
        double? lining = linings.Count == 0 ? null
            : Math.Round(linings.Where(b => Math.Abs(b.U0 - all.U0) < Tol && b.Z1 - b.Z0 > (all.Z1 - all.Z0) / 2).Select(b => b.U1 - b.U0).DefaultIfEmpty(linings.Min(b => Math.Min(b.U1 - b.U0, b.Z1 - b.Z0))).Min(), 5);
        // Shutters (decision 1001): what stands on the exterior face beside the opening, not around it (Archicad's Window 27's
        // sliding panels of boards pushed aside): their leaves, each the run of parts on one side.
        JoineryFitShutters? shutters = null;
        var beside = Enumerable.Range(0, boxes.Count).Where(i => roles[i] == "architrave" && boxes[i].N1 <= rightFace + Tol
            && ((boxes[i].U0 + boxes[i].U1) / 2 < frame.U0 || (boxes[i].U0 + boxes[i].U1) / 2 > frame.U1)).ToList();
        // A side counts only where it reaches well past the frame (an architrave's jamb, out a few centimetres, does not).
        var mid0 = (frame.U0 + frame.U1) / 2;
        foreach (var side in beside.GroupBy(i => (boxes[i].U0 + boxes[i].U1) / 2 > mid0).ToList())
            if (side.Key ? side.Max(i => boxes[i].U1) - frame.U1 < 0.15 : frame.U0 - side.Min(i => boxes[i].U0) < 0.15) beside.RemoveAll(side.Contains);
        if (beside.Count > 0)
        {
            foreach (var i in beside) roles[i] = "shutters";
            var hand = dir.X * left.Y - dir.Y * left.X >= 0 ? 1 : -1;
            var mid = (frame.U0 + frame.U1) / 2;
            var sides = beside.GroupBy(i => (boxes[i].U0 + boxes[i].U1) / 2 > mid).Select(g => Union(g.Select(i => boxes[i])))
                .Select(b => hand > 0 ? (A: b.U0 - mid, B: b.U1 - mid) : (A: mid - b.U1, B: mid - b.U0)).OrderBy(x => x.A)
                .Select(x => (Math.Round(x.A, 5), Math.Round(x.B, 5))).ToList();
            var sb = Union(beside.Select(i => boxes[i]));
            shutters = new JoineryFitShutters(sides, Math.Round(rightFace - sb.N1, 5), Math.Round(sb.Across, 5), Math.Round(sb.Z0 - frame.Z0, 5), Math.Round(sb.Z1 - sb.Z0, 5));
        }
        var archs = boxes.Where((b, i) => roles[i] == "architrave").ToList();
        JoineryFitArchitrave? architrave = null;
        if (archs.Count > 0)
        {
            // Its left jamb: the part reaching furthest out at the opening's start; its width out past the opening and in over it.
            var jamb = archs.MinBy(b => b.U0);
            // A window's without a piece across under it (decision 1001): its jambs' foot over the frame's bottom.
            var under = archs.Any(b => b.U1 - b.U0 > (all.U1 - all.U0) / 2 && b.Z1 < (frame.Z0 + frame.Z1) / 2);
            double? foot = door || under ? null : Math.Round(archs.Min(b => b.Z0) - frame.Z0, 5);
            architrave = new JoineryFitArchitrave(archs.Any(b => b.N1 <= rightFace + Tol), leftFace is { } lf2 && archs.Any(b => b.N0 >= lf2 - Tol),
                Math.Round(jamb.U1 - jamb.U0, 5), Math.Round(archs.Max(b => b.Across), 5), Math.Round(Math.Max(0, jamb.U1 - all.U0), 5), foot);
        }
        // A leaf standing off the floor or its threshold (decision 1098).
        if (door && sash != null && Union(sashBoxes).Z0 - all.Z0 - (threshold ?? 0) is var rise && rise > Tol) sash = sash with { Rise = Math.Round(rise, 5) };
        // A leaf off the frame's centre along the wall (decision 1106): its lap the mean of its two sides', the rest its shift.
        if (door && sash != null && sashBoxes.Count > 0 && Union(sashBoxes) is var lb && (lb.U0 + lb.U1) / 2 - (all.U0 + all.U1) / 2 is var shiftU && Math.Abs(shiftU) > Tol / 4)
            sash = sash with { Lap = Math.Round((all.U0 + width - lb.U0 + lb.U1 - (all.U1 - width)) / 2, 5), Shift = Math.Round(shiftU, 5) };
        // Over the head otherwise than at the sides (decision 1102: Revit's fire-exit leaf, 19 mm at the sides, 18 over the head).
        if (door && sash != null && Union(sashBoxes).Z1 - (all.Z1 - width) is var top && Math.Abs(top - sash.Lap) > Tol / 2) sash = sash with { LapTop = Math.Round(top, 5) };
        // The pair's shares of the frame's inside, parted at the middle of the gap between the leaves (decision 1128).
        JoineryFitPair? leaves = null;
        if (pair is var (li, ri) && sash != null)
        {
            var meet = (boxes[li].U1 + boxes[ri].U0) / 2;
            leaves = new JoineryFitPair(Math.Round(meet - (all.U0 + width), 5), Math.Round(all.U1 - width - meet, 5), Math.Round(Math.Max(0, boxes[ri].U0 - boxes[li].U1), 5));
            if (!(leaves.Left > 0.1 && leaves.Right > 0.1)) return null;
        }
        return new JoineryFit(Math.Round(width, 5), Math.Round(frame.Across, 5), Math.Round(frame.N0 - rightFace, 5), sash, glass, roles, lining, architrave, Board: board, Threshold: threshold, Shutters: shutters,
            Wings: wings, FrameSection: section, Pair: leaves);
    }
}
