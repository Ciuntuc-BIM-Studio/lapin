using Lapin.Geometry;

namespace Lapin.Platform;

/// <summary>
/// A levelled label's place for <see cref="LabelNudges"/>: its box's corners in the view's coordinates (square to the plan's
/// label axis), whether the user placed it by hand (then it stays, and others keep clear of it), and the same label drawn
/// again moved by a vector (by the code that drew it, so its leader, grips and pick box move with it).
/// </summary>
public sealed record LabelSpot(IReadOnlyList<Vec2> Box, bool ByHand, Func<Vec2, ViewMark?> Redraw);

/// <summary>
/// Levelled labels that come to overlap in a rotated plan, nudged apart (forum topic 641, decision 4830). Only labels nobody
/// placed by hand move; they move by the smallest step that takes them clear of what they overlap, in a fixed order (pinned
/// labels first, then by id), and stay where they are when no free spot lies within <see cref="Radius"/>. Derived each time the
/// drawing is made, never stored, so the screen, sheets, the PDF and the plan DXF agree. A grid of cells finds a label's
/// neighbours: never every pair.
/// </summary>
public static class LabelNudges
{
    /// <summary>The attribute a text or a tag carries once the user moved it by hand: it is the user's, never nudged.</summary>
    public const string ByHandKey = "placedByHand";

    /// <summary>How far a label may be nudged: one and a half of its height (clear of a label of its size over it), or half its width when that is more.</summary>
    public static double Radius(double height, double width) => Math.Max(1.5 * height, width / 2);

    readonly record struct Box(double X0, double Y0, double X1, double Y1)
    {
        public double W => X1 - X0;
        public double H => Y1 - Y0;
        public Box By(double dx, double dy) => new(X0 + dx, Y0 + dy, X1 + dx, Y1 + dy);
        public bool Overlaps(Box o, double gap) => X0 < o.X1 + gap - 1e-9 && o.X0 < X1 + gap - 1e-9 && Y0 < o.Y1 + gap - 1e-9 && o.Y0 < Y1 + gap - 1e-9;
    }

    /// <summary>
    /// The marks' labels (<see cref="ViewMark.Label"/>) parted, in place: a moved one replaced by its redrawing. <paramref name="axisDeg"/>
    /// is the plan's label axis, <paramref name="gap"/> the clearance kept (m). Returns how many were moved.
    /// </summary>
    public static int Resolve(List<ViewMark> marks, double axisDeg, double gap)
    {
        var items = new List<(int Index, Box Box, bool ByHand, string Key)>();
        var (s, c) = (Math.Sin(-axisDeg * Math.PI / 180), Math.Cos(-axisDeg * Math.PI / 180));
        for (var i = 0; i < marks.Count; i++)
        {
            if (marks[i].Label is not { Box.Count: > 0 } spot) continue;
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (var p in spot.Box)
            {
                var (x, y) = (p.X * c - p.Y * s, p.X * s + p.Y * c);
                x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y);
            }
            items.Add((i, new Box(x0, y0, x1, y1), spot.ByHand, marks[i].Owner ?? ""));
        }
        if (items.Count < 2) return 0;
        // The order: what the user placed first (it never moves), then by id, then as drawn (a stamp's marks share their room's id).
        items.Sort((a, b) => a.ByHand != b.ByHand ? (a.ByHand ? -1 : 1) : string.CompareOrdinal(a.Key, b.Key) is var k and not 0 ? k : a.Index.CompareTo(b.Index));
        // The grid's cell: twice the median label's larger side, so a label spans few cells and a cell holds few labels.
        var sizes = items.Select(x => Math.Max(x.Box.W, x.Box.H)).Order().ToList();
        var cell = Math.Max(2 * sizes[sizes.Count / 2], 1e-6);
        var grid = new Dictionary<(long, long), List<int>>();
        var placed = new List<Box>();
        IEnumerable<(long, long)> Cells(Box b)
        {
            for (var gx = (long)Math.Floor(b.X0 / cell); gx <= (long)Math.Floor(b.X1 / cell); gx++)
                for (var gy = (long)Math.Floor(b.Y0 / cell); gy <= (long)Math.Floor(b.Y1 / cell); gy++)
                    yield return (gx, gy);
        }
        void Place(Box b)
        {
            placed.Add(b);
            foreach (var key in Cells(b)) (grid.TryGetValue(key, out var l) ? l : grid[key] = []).Add(placed.Count - 1);
        }
        List<Box> Near(Box b)
        {
            var seen = new HashSet<int>();
            var o = new List<Box>();
            foreach (var key in Cells(new Box(b.X0 - gap, b.Y0 - gap, b.X1 + gap, b.Y1 + gap)))
                if (grid.TryGetValue(key, out var l))
                    foreach (var j in l)
                        if (seen.Add(j) && placed[j].Overlaps(b, gap)) o.Add(placed[j]);
            return o;
        }
        var moved = 0;
        var turn = axisDeg * Math.PI / 180;
        foreach (var (index, box, byHand, _) in items)
        {
            if (byHand) { Place(box); continue; }
            var hits = Near(box);
            if (hits.Count == 0) { Place(box); continue; }
            // The steps that take it clear of each label it overlaps, along the label's axes, and their pairs.
            var radius = Radius(box.H, box.W);
            var xs = new SortedSet<double> { 0 };
            var ys = new SortedSet<double> { 0 };
            foreach (var h in hits)
            {
                xs.Add(h.X1 + gap - box.X0); xs.Add(h.X0 - gap - box.X1);
                ys.Add(h.Y1 + gap - box.Y0); ys.Add(h.Y0 - gap - box.Y1);
            }
            var steps = xs.SelectMany(dx => ys.Select(dy => (Dx: dx, Dy: dy)))
                .Where(d => (d.Dx != 0 || d.Dy != 0) && Math.Sqrt(d.Dx * d.Dx + d.Dy * d.Dy) <= radius + 1e-9)
                // The shortest first; a tie up before down, then right before left: always the same choice.
                .OrderBy(d => Math.Round(d.Dx * d.Dx + d.Dy * d.Dy, 12)).ThenByDescending(d => d.Dy).ThenByDescending(d => d.Dx);
            Box? free = null;
            (double Dx, double Dy) step = default;
            foreach (var d in steps)
            {
                var b = box.By(d.Dx, d.Dy);
                if (Near(b).Count == 0) { free = b; step = d; break; }
            }
            if (free is not { } f) { Place(box); continue; }
            // The step back in the view's coordinates (the label frame turned by the axis), the label drawn again there.
            var by = new Vec2(step.Dx * Math.Cos(turn) - step.Dy * Math.Sin(turn), step.Dx * Math.Sin(turn) + step.Dy * Math.Cos(turn));
            if (marks[index].Label!.Redraw(by) is not { } again) { Place(box); continue; }
            marks[index] = again;
            Place(f);
            moved++;
        }
        return moved;
    }
}
