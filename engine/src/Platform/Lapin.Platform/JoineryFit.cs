using Lapin.Geometry;

namespace Lapin.Platform;

/// <summary>
/// What a foreign door's or window's body says of its frame, its sash or leaf and its glass (docs/plan-bim-bridge.md, AC1,
/// decision 970), read from its parts, in the frame of the wall it stands in: lengths in metres.
/// <list type="bullet">
/// <item><see cref="FrameWidth"/>: the frame's face width (its jambs'), <see cref="FrameDepth"/> across the wall,
/// <see cref="FrameFromRight"/>: how far its face towards the wall's right lies in from the wall's right face (Lapin's exterior
/// for a door or window not flipped).</item>
/// <item><see cref="Sash"/>: a window's sash or a door's leaf, when it has one: its face <c>Width</c> from the frame's inner edge
/// to the glass (Lapin's sash width), its <c>Depth</c> across the wall, its centre's <c>Offset</c> from the frame's centre towards
/// the right face (Lapin's +Y), and <c>Lap</c>, how far it runs over the frame's inner edge.</item>
/// <item><see cref="Glass"/>: its thickness and its centre's offset from the frame's centre towards the right; null when none is
/// seen (a solid leaf).</item>
/// </list>
/// <see cref="Roles"/>: each part's role as read (frame, sash, leaf, glass, hardware), in the order the parts were given, so
/// the fidelity gate compares the native element's parts with the file's role by role.
/// </summary>
public sealed record JoineryFit(double FrameWidth, double FrameDepth, double FrameFromRight, JoineryFitSash? Sash, JoineryFitGlass? Glass, IReadOnlyList<string> Roles);

public sealed record JoineryFitSash(double Width, double Depth, double Offset, double Lap);

public sealed record JoineryFitGlass(double Thickness, double Offset);

public static class JoineryFits
{
    const double Tol = 1e-3;
    /// <summary>The thickest a pane of glass is read as (a triple glazing unit is about 50 mm).</summary>
    const double MaxGlass = 0.06;

    /// <summary>One part's box in the wall's frame: along the wall (U), across it towards its left (N), up (Z).</summary>
    readonly record struct Box(double U0, double U1, double N0, double N1, double Z0, double Z1)
    {
        public double Across => N1 - N0;
        public double Face => (U1 - U0) * (Z1 - Z0);
        public double NC => (N0 + N1) / 2;
        public Box Union(Box o) => new(Math.Min(U0, o.U0), Math.Max(U1, o.U1), Math.Min(N0, o.N0), Math.Max(N1, o.N1), Math.Min(Z0, o.Z0), Math.Max(Z1, o.Z1));
    }

    /// <summary>
    /// The parts of a door's or window's body (each part's vertices, in the world) read in the frame of its wall: from
    /// <paramref name="origin"/> along <paramref name="dir"/>, its left <paramref name="left"/>, its right face at
    /// <paramref name="rightFace"/> along <paramref name="left"/> (negative: right of the origin). Null when no frame is seen:
    /// parts at the body's outer edges, along both sides and over the top.
    /// <para>
    /// The frame is every part reaching the outer box's sides, top or bottom; the glass, a thin part over most of the frame's
    /// inside; small parts (under a twentieth of the inside's face, handles and hinges) are hardware; the rest is the sash
    /// (a window) or the leaf (a door).
    /// </para>
    /// </summary>
    public static JoineryFit? Read(IReadOnlyList<IReadOnlyList<Vec3>> parts, Vec2 origin, Vec2 dir, Vec2 left, double rightFace, bool door)
    {
        var boxes = new List<Box>();
        foreach (var p in parts)
        {
            if (p.Count == 0) { boxes.Add(default); continue; }
            double U(Vec3 v) => Vec2.Dot(v.Xy - origin, dir);
            double N(Vec3 v) => Vec2.Dot(v.Xy - origin, left);
            boxes.Add(new Box(p.Min(U), p.Max(U), p.Min(N), p.Max(N), p.Min(v => v.Z), p.Max(v => v.Z)));
        }
        var real = boxes.Where(b => b.U1 > b.U0).ToList();
        if (real.Count == 0) return null;
        var all = real.Aggregate((a, b) => a.Union(b));
        bool Edge(Box b) => b.U1 > b.U0 && (Math.Abs(b.U0 - all.U0) < Tol || Math.Abs(b.U1 - all.U1) < Tol || Math.Abs(b.Z1 - all.Z1) < Tol
            || !door && Math.Abs(b.Z0 - all.Z0) < Tol);
        var roles = boxes.Select(b => Edge(b) ? "frame" : "").ToArray();
        var frames = boxes.Where((b, i) => roles[i] == "frame").ToList();
        // A frame: its two jambs (tall, at the sides) and its head.
        var jambL = frames.Where(b => Math.Abs(b.U0 - all.U0) < Tol && b.Z1 - b.Z0 > (all.Z1 - all.Z0) / 2).ToList();
        var jambR = frames.Where(b => Math.Abs(b.U1 - all.U1) < Tol && b.Z1 - b.Z0 > (all.Z1 - all.Z0) / 2).ToList();
        var head = frames.Where(b => Math.Abs(b.Z1 - all.Z1) < Tol && b.U1 - b.U0 > (all.U1 - all.U0) / 2).ToList();
        if (jambL.Count == 0 || jambR.Count == 0 || head.Count == 0) return null;
        var width = Math.Min(jambL.Min(b => b.U1) - all.U0, all.U1 - jambR.Max(b => b.U0));
        if (!(width > Tol && width < (all.U1 - all.U0) / 3)) return null;
        var frame = frames.Aggregate((a, b) => a.Union(b));
        var inner = (all.U1 - all.U0 - 2 * width) * (all.Z1 - all.Z0 - (door ? 1 : 2) * width);
        if (!(inner > 0)) return null;
        // Small parts are hardware; of the large ones, the thinnest (thin enough for glass) are the glass; the rest the sash or the leaf.
        var large = new List<int>();
        for (var i = 0; i < boxes.Count; i++)
        {
            if (roles[i] != "" || boxes[i].U1 <= boxes[i].U0) continue;
            if (boxes[i].Face < inner / 20) roles[i] = "hardware"; else large.Add(i);
        }
        var thinnest = large.Count > 0 ? large.Min(i => boxes[i].Across) : 0;
        foreach (var i in large)
            roles[i] = boxes[i].Across <= MaxGlass && boxes[i].Across <= thinnest + Tol && (large.Count > 1 || !door) ? "glass" : door ? "leaf" : "sash";
        var glassBoxes = boxes.Where((b, i) => roles[i] == "glass").ToList();
        var sashBoxes = boxes.Where((b, i) => roles[i] is "sash" or "leaf").ToList();
        var fc = frame.NC;
        JoineryFitGlass? glass = glassBoxes.Count == 0 ? null : new JoineryFitGlass(Math.Round(glassBoxes.Max(g => g.Across), 5), Math.Round(fc - glassBoxes.Average(g => g.NC), 5));
        JoineryFitSash? sash = null;
        if (sashBoxes.Count > 0)
        {
            var s = sashBoxes.Aggregate((a, b) => a.Union(b));
            var innerU0 = all.U0 + width;
            var lap = Math.Max(0, innerU0 - s.U0);
            // The sash's face from the frame's inner edge to the glass (Lapin's); a leaf without glass: its thickness only.
            var face = glassBoxes.Count > 0 ? glassBoxes.Min(g => g.U0) - innerU0 : 0;
            sash = new JoineryFitSash(Math.Round(Math.Max(0, face), 5), Math.Round(s.Across, 5), Math.Round(fc - s.NC, 5), Math.Round(lap, 5));
        }
        return new JoineryFit(Math.Round(width, 5), Math.Round(frame.Across, 5), Math.Round(frame.N0 - rightFace, 5), sash, glass, roles);
    }
}
