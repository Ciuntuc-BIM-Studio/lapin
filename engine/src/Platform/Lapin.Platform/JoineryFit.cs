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
    double? Lining = null, JoineryFitArchitrave? Architrave = null, string? Operation = null, bool? Handle = null, JoineryFitBoard? Board = null, double? Threshold = null, JoineryFitShutters? Shutters = null);

public sealed record JoineryFitSash(double Width, double Depth, double Offset, double Lap, double? GlassBottom = null, double? GlassTop = null);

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
    public static JoineryFit? Read(IReadOnlyList<IReadOnlyList<Vec3>> parts, Vec2 origin, Vec2 dir, Vec2 left, double rightFace, bool door, double? leftFace = null)
    {
        var boxes = new List<Box>();
        foreach (var p in parts)
        {
            if (p.Count == 0) { boxes.Add(default); continue; }
            double U(Vec3 v) => Vec2.Dot(v.Xy - origin, dir);
            double N(Vec3 v) => Vec2.Dot(v.Xy - origin, left);
            boxes.Add(new Box(p.Min(U), p.Max(U), p.Min(N), p.Max(N), p.Min(v => v.Z), p.Max(v => v.Z)));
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
        var narrow = Math.Max(Tol, edges.Where(b => Math.Abs(b.U0 - all.U0) < Tol).Select(b => b.U1 - b.U0).DefaultIfEmpty(0).Min());
        var inner = (all.U1 - all.U0 - 2 * narrow) * (all.Z1 - all.Z0 - (door ? 1 : 2) * narrow);
        if (!(inner > 0)) return null;
        var large = new List<int>();
        for (var i = 0; i < boxes.Count; i++)
        {
            if (roles[i] != "" || !boxes[i].Real) continue;
            if (boxes[i].Face < inner / 20) roles[i] = "hardware"; else large.Add(i);
        }
        var thinnest = large.Count > 0 ? large.Min(i => boxes[i].Across) : 0;
        foreach (var i in large)
            roles[i] = boxes[i].Across <= MaxGlass && boxes[i].Across <= thinnest + Tol && (large.Count > 1 || !door) ? "glass" : door ? "leaf" : "sash";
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
        if (!(width > Tol && width < (all.U1 - all.U0) / 3)) return null;
        var frame = Union(frames);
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
            var lap = Math.Max(0, innerU0 - s.U0);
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
        double? threshold = null;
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
        return new JoineryFit(Math.Round(width, 5), Math.Round(frame.Across, 5), Math.Round(frame.N0 - rightFace, 5), sash, glass, roles, lining, architrave, Board: board, Threshold: threshold, Shutters: shutters);
    }
}
