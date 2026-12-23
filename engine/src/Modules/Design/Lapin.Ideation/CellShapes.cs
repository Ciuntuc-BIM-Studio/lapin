using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ideation;

/// <summary>
/// A room's outline edited as Arcol's and Hypar's sketches are (decisions 4390–4399): a side pushed or pulled along its normal,
/// a part of a side pushed (an L, a notch or a bump), a side split, a corner moved (keeping an orthogonal corner square), a side
/// made an arc and back, a corner removed. Pure: an outline in, an outline out, refused with a message when it would cross
/// itself or vanish. Outlines are counter-clockwise (as <see cref="ArcOutline.Check"/> makes them) with a rise per side
/// (<see cref="ArcOutline"/>'s: positive to the left of the way the side runs, so inwards here); a side's <b>sagitta</b> is
/// its bulge outwards, the rise turned round. The interface works the same out on the screen while a grip is dragged
/// (ui/src/modules/ideation/shapes.ts), and sends the gesture here to be made.
/// <para>After an edit, sides of no length go and a corner between two straight sides on one line is merged away, unless it
/// was such a corner before the edit (a split the user made, waiting to be dragged).</para>
/// </summary>
public static class CellShapes
{
    /// <summary>Two corners closer than this (m) are one.</summary>
    public const double Tol = 1e-4;
    /// <summary>Sides within this of parallel (the sine of the angle between them) are taken as parallel.</summary>
    const double Parallel = 0.017;

    public sealed record Outline(List<Vec2> Corners, double[] Rises)
    {
        public int Count => Corners.Count;
        public Vec2 A(int i) => Corners[Mod(i, Count)];
        public Vec2 B(int i) => Corners[Mod(i + 1, Count)];
        public double Rise(int i) => Rises[Mod(i, Count)];
        public double Area => Math.Abs(ArcOutline.SignedArea(Corners, Rises));
    }

    static int Mod(int i, int n) => ((i % n) + n) % n;

    /// <summary>An outline as kept (corners and rises, any way round) made counter-clockwise; refused when it encloses nothing.</summary>
    public static Outline Of(IReadOnlyList<Vec2> corners, IReadOnlyList<double>? rises)
    {
        var (c, r) = ArcOutline.Check(corners, rises, "A room");
        return new(c, r ?? new double[c.Count]);
    }

    /// <summary>Side i's direction (unit) and its outward normal (to its right, the outline running anticlockwise).</summary>
    public static (Vec2 Dir, Vec2 Out, double Length) Side(Outline o, int i)
    {
        var d = o.B(i) - o.A(i);
        var l = d.Length;
        var dir = l > 0 ? d * (1 / l) : new Vec2(1, 0);
        return (dir, new Vec2(dir.Y, -dir.X), l);
    }

    static void CheckSide(Outline o, int i)
    {
        if (i < 0 || i >= o.Count) throw new CommandException($"The room has sides 0 to {o.Count - 1}.");
    }

    /// <summary>
    /// Side <paramref name="i"/> pushed <paramref name="by"/> metres outwards (pulled in when negative), or only its part from
    /// <paramref name="from"/> to <paramref name="to"/> (metres along it from its start): a neighbouring side at an angle to it
    /// stretches or shrinks along its own line, so a square corner stays square; a neighbour on the same line (the rest of a side
    /// split) or an arc keeps its place, and a new side joins it square to the one pushed. Pushing a part makes an L (a part up
    /// to a corner) or a notch or a bump (a part in the middle). An arc is pushed whole, keeping its sagitta.
    /// </summary>
    public static Outline Push(Outline o, int i, double by, double? from = null, double? to = null)
    {
        CheckSide(o, i);
        if (!double.IsFinite(by)) throw new CommandException("How far: by, in metres.");
        var before = Collinear(o);
        if (from != null || to != null)
        {
            var (dir, _, len) = Side(o, i);
            var (t0, t1) = (Math.Clamp(from ?? 0, 0, len), Math.Clamp(to ?? len, 0, len));
            if (t0 > t1) (t0, t1) = (t1, t0);
            if (t1 - t0 < 0.01) throw new CommandException("The part of the side to push is at least a centimetre long.");
            if (Math.Abs(o.Rise(i)) > 1e-9 && (t0 > Tol || t1 < len - Tol)) throw new CommandException("An arc side is pushed whole: make it straight first to push a part of it.");
            var a = o.A(i);
            var c0 = o.Corners.ToList();
            var r0 = o.Rises.ToList();
            var at = i + 1;
            if (t0 > Tol) { c0.Insert(at, a + dir * t0); r0.Insert(at, 0); at++; }
            if (t1 < len - Tol) { c0.Insert(at, a + dir * t1); r0.Insert(at, 0); }
            o = new(c0, [.. r0]);
            if (t0 > Tol) i++;
        }
        if (Math.Abs(by) < 1e-9) return o;
        var (_, outN, _) = Side(o, i);
        var shift = outN * by;
        var n = o.Count;
        var corners = new List<Vec2>();
        var rs = new List<double>();
        for (var k = 0; k < n; k++)
        {
            if (k == Mod(i, n))
            {
                // The side's start: along the side before it, or a new square side from where it was.
                var (pd, _, pl) = Side(o, i - 1);
                var dot = Vec2.Dot(pd, outN);
                if (Math.Abs(o.Rise(i - 1)) < 1e-9 && Math.Abs(Vec2.Cross(pd, Side(o, i).Dir)) > Parallel && Math.Abs(dot) > 1e-9)
                {
                    var s = by / dot;
                    if (pl + s < -Tol) throw new CommandException("Too far: a side next to it would turn back on itself.");
                    corners.Add(o.A(i) + pd * s); rs.Add(o.Rise(i));
                }
                else { corners.Add(o.A(i)); rs.Add(0); corners.Add(o.A(i) + shift); rs.Add(o.Rise(i)); }
                continue;
            }
            if (k == Mod(i + 1, n))
            {
                var (nd, _, nl) = Side(o, i + 1);
                var dot = Vec2.Dot(nd, outN);
                if (Math.Abs(o.Rise(i + 1)) < 1e-9 && Math.Abs(Vec2.Cross(nd, Side(o, i).Dir)) > Parallel && Math.Abs(dot) > 1e-9)
                {
                    var s = by / dot;
                    if (nl - s < -Tol) throw new CommandException("Too far: a side next to it would turn back on itself.");
                    corners.Add(o.B(i) + nd * s); rs.Add(o.Rise(i + 1));
                }
                else { corners.Add(o.B(i) + shift); rs.Add(0); corners.Add(o.B(i)); rs.Add(o.Rise(i + 1)); }
                continue;
            }
            corners.Add(o.Corners[k]); rs.Add(o.Rises[k]);
        }
        return Finish(corners, rs, before);
    }

    /// <summary>Side i split at <paramref name="at"/> metres from its start: a corner on it, to drag a part of it later.</summary>
    public static Outline Split(Outline o, int i, double at)
    {
        CheckSide(o, i);
        var (dir, _, len) = Side(o, i);
        if (Math.Abs(o.Rise(i)) > 1e-9) throw new CommandException("An arc side is not split: make it straight first.");
        if (!(at > 0.01 && at < len - 0.01)) throw new CommandException($"A side is split between its ends: at 0.01 to {len - 0.01:0.###} m from its start.");
        var c = o.Corners.ToList();
        var r = o.Rises.ToList();
        c.Insert(i + 1, o.A(i) + dir * at);
        r.Insert(i + 1, 0);
        return new(c, [.. r]);
    }

    /// <summary>
    /// Corner k moved to <paramref name="to"/>. A square corner between two straight sides stays square (each of its sides moved
    /// parallel to itself, as two pushes); <paramref name="free"/>, or any other corner, moves alone, its sides following.
    /// </summary>
    public static Outline MoveCorner(Outline o, int k, Vec2 to, bool free = false)
    {
        if (k < 0 || k >= o.Count) throw new CommandException($"The room has corners 0 to {o.Count - 1}.");
        var delta = to - o.Corners[k];
        if (delta.Length < 1e-9) return o;
        var (d1, n1, _) = Side(o, k - 1);
        var (d2, n2, _) = Side(o, k);
        var square = !free && Math.Abs(o.Rise(k - 1)) < 1e-9 && Math.Abs(o.Rise(k)) < 1e-9 && Math.Abs(Vec2.Dot(d1, d2)) < Parallel;
        if (!square)
        {
            var before = Collinear(o);
            var c = o.Corners.ToList();
            c[k] = to;
            return Finish(c, [.. o.Rises], before);
        }
        // The side after the corner pushed first (its start is the corner), then the side before it, found again by where it is.
        var p = Push(o, k, Vec2.Dot(delta, n2));
        var j = Nearest(p, o.Corners[Mod(k - 1, o.Count)], o.Corners[k] + n2 * Vec2.Dot(delta, n2));
        if (j < 0) return p;
        var moved = Push(p, j, Vec2.Dot(delta, n1));
        return moved;
    }

    /// <summary>The side of <paramref name="o"/> that runs from near <paramref name="a"/> to near <paramref name="b"/>; -1 when none does.</summary>
    static int Nearest(Outline o, Vec2 a, Vec2 b)
    {
        for (var i = 0; i < o.Count; i++)
            if ((o.A(i) - a).Length < 1e-6 && (o.B(i) - b).Length < 1e-6) return i;
        // The corner before may have moved along its own side: the side ending at b, along the same line.
        for (var i = 0; i < o.Count; i++)
            if ((o.B(i) - b).Length < 1e-6) return i;
        return -1;
    }

    /// <summary>Side i made an arc bulging <paramref name="sagitta"/> metres outwards (inwards when negative; 0: straight again), at most a half circle.</summary>
    public static Outline SetArc(Outline o, int i, double sagitta)
    {
        CheckSide(o, i);
        var (_, _, len) = Side(o, i);
        if (!double.IsFinite(sagitta)) throw new CommandException("A sagitta is a number, in metres.");
        if (Math.Abs(sagitta) > len / 2 + 1e-9) throw new CommandException($"A side's arc is at most a half circle: a sagitta of {len / 2:0.###} m on this side at most.");
        var r = o.Rises.ToArray();
        r[i] = Math.Abs(sagitta) < 1e-6 ? 0 : -sagitta;
        return Finish(o.Corners.ToList(), [.. r], Collinear(o), merge: false);
    }

    /// <summary>Corner k taken away: its two sides become one straight side.</summary>
    public static Outline RemoveCorner(Outline o, int k)
    {
        if (k < 0 || k >= o.Count) throw new CommandException($"The room has corners 0 to {o.Count - 1}.");
        if (o.Count <= 3) throw new CommandException("A room keeps three corners at least.");
        var c = o.Corners.ToList();
        var r = o.Rises.ToList();
        c.RemoveAt(k);
        r.RemoveAt(k);
        r[Mod(k - 1, c.Count)] = 0;
        return Finish(c, r, Collinear(o));
    }

    /// <summary>
    /// Side i given a new length (a temporary dimension typed): its end moves along it, the side after it pushed parallel to
    /// itself, so a square corner stays square. Refused when the side after it runs along it.
    /// </summary>
    public static Outline SetLength(Outline o, int i, double length)
    {
        CheckSide(o, i);
        if (!(length > 0.01)) throw new CommandException("A side is at least a centimetre long.");
        if (Math.Abs(o.Rise(i)) > 1e-9) throw new CommandException("An arc side's length is not typed: set its sagitta, or make it straight.");
        var (dir, _, len) = Side(o, i);
        var (_, nOut, _) = Side(o, i + 1);
        var dot = Vec2.Dot(dir, nOut);
        if (dot < 0.1) throw new CommandException("The side after it runs along it: drag a corner instead.");
        return Push(o, Mod(i + 1, o.Count), (length - len) * dot);
    }

    /// <summary>The corners between two straight sides on one line (splits).</summary>
    static List<Vec2> Collinear(Outline o)
    {
        var l = new List<Vec2>();
        for (var k = 0; k < o.Count; k++)
            if (IsCollinear(o.Corners, o.Rises, k)) l.Add(o.Corners[k]);
        return l;
    }

    static bool IsCollinear(IReadOnlyList<Vec2> c, IReadOnlyList<double> r, int k)
    {
        var n = c.Count;
        if (Math.Abs(r[Mod(k - 1, n)]) > 1e-9 || Math.Abs(r[k]) > 1e-9) return false;
        var (p, q, s) = (c[Mod(k - 1, n)], c[k], c[Mod(k + 1, n)]);
        var (a, b) = (q - p, s - q);
        var (la, lb) = (a.Length, b.Length);
        if (la < Tol || lb < Tol) return false;
        return Math.Abs(Vec2.Cross(a, b)) / (la * lb) < 1e-6;
    }

    /// <summary>Sides of no length taken out, corners on one line merged (but the splits kept), checked and made anticlockwise.</summary>
    static Outline Finish(List<Vec2> c, List<double> r, List<Vec2> keep, bool merge = true)
    {
        for (var changed = true; changed && c.Count > 2;)
        {
            changed = false;
            for (var k = 0; k < c.Count && c.Count > 2; k++)
            {
                var next = Mod(k + 1, c.Count);
                if ((c[next] - c[k]).Length < Tol)
                {
                    // Side k has no length: corner next goes, side k takes over what left it.
                    r[k] = r[next];
                    c.RemoveAt(next); r.RemoveAt(next);
                    changed = true; break;
                }
                if (merge && IsCollinear(c, r, k) && !keep.Any(p => (p - c[k]).Length < Tol))
                {
                    c.RemoveAt(k); r.RemoveAt(k);
                    r[Mod(k - 1, c.Count)] = 0;
                    changed = true; break;
                }
            }
        }
        if (c.Count < 3) throw new CommandException("The room would have no area.");
        var (cc, rr) = ArcOutline.Check(c, r, "A room", simple: true);
        if (ArcOutline.SignedArea(cc, rr) < 0.01) throw new CommandException("The room would have no area.");
        return new(cc, rr ?? new double[cc.Count]);
    }
}
