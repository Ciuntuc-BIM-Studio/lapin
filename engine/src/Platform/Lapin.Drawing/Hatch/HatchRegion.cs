using Lapin.Geometry;

namespace Lapin.Drawing.Hatch;

/// <summary>
/// "Pick a point inside" (the old Lapin's): the smallest closed loop holding the
/// point is the outline, and every loop nested in it its islands, first-level
/// ones first. Filled even-odd, that is the "normal" island style. An outline
/// given twice (a closed polyline and the area its own segments enclose) would
/// cancel itself under even-odd, so repeats are dropped first.
/// </summary>
public static class HatchRegion
{
    public static double LoopArea(IReadOnlyList<Vec2> pts) => Math.Abs(Polygon2.SignedArea(pts));

    sealed record Loop(IReadOnlyList<Vec2> Pts, double Area, double MinX, double MinY, double MaxX, double MaxY);

    static Loop Info(IReadOnlyList<Vec2> pts) =>
        new(pts, LoopArea(pts), pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y));

    static bool OnBoundary(Vec2 p, Loop l, double tol)
    {
        for (int i = 0, j = l.Pts.Count - 1; i < l.Pts.Count; j = i++)
            if (Polyline2.SegmentDistance(p, l.Pts[j], l.Pts[i]) <= tol) return true;
        return false;
    }

    /// <summary>Even-odd point in polygon (ray casting).</summary>
    public static bool Contains(IReadOnlyList<Vec2> poly, Vec2 p) => Polygon2.Contains(poly, p);

    /// <summary>Whether inner lies in outer: no vertex strictly outside, one strictly inside (touching ones aside; all touching: the centroid decides).</summary>
    static bool Inside(Loop inner, Loop outer)
    {
        if (inner.Area >= outer.Area) return false;
        if (inner.MinX < outer.MinX - 1e-9 || inner.MaxX > outer.MaxX + 1e-9 || inner.MinY < outer.MinY - 1e-9 || inner.MaxY > outer.MaxY + 1e-9) return false;
        var tol = Math.Max(Math.Max(outer.MaxX - outer.MinX, outer.MaxY - outer.MinY) * 1e-9, 1e-12);
        var any = false;
        foreach (var v in inner.Pts)
        {
            if (OnBoundary(v, outer, tol)) continue;
            if (!Contains(outer.Pts, v)) return false;
            any = true;
        }
        if (any) return true;
        var c = new Vec2(inner.Pts.Average(p => p.X), inner.Pts.Average(p => p.Y));
        return Contains(outer.Pts, c);
    }

    static bool Same(Loop a, Loop b)
    {
        var span = Math.Max(Math.Max(a.MaxX - a.MinX, a.MaxY - a.MinY), 1e-9);
        var tol = span * 1e-6;
        if (Math.Abs(a.Area - b.Area) > span * span * 1e-6) return false;
        if (Math.Abs(a.MinX - b.MinX) > tol || Math.Abs(a.MinY - b.MinY) > tol || Math.Abs(a.MaxX - b.MaxX) > tol || Math.Abs(a.MaxY - b.MaxY) > tol) return false;
        return a.Pts.All(v => OnBoundary(v, b, tol)) && b.Pts.All(v => OnBoundary(v, a, tol));
    }

    /// <summary>
    /// How far outside a loop's sides a point may lie and still be on its outline: 1e-6 of its span for straight sides; where the
    /// loop turns by small steps (an arc or a circle in chords, at most <see cref="Chords.MaxStep"/> a corner), the sagitta those
    /// chords leave, never more than <see cref="Chords.Tolerance"/> (the one rule's), so a point clearly outside stays outside.
    /// </summary>
    static double Slack(Loop l)
    {
        var span = Math.Max(l.MaxX - l.MinX, l.MaxY - l.MinY);
        var tol = span * 1e-6;
        var n = l.Pts.Count;
        var sag = 0.0;
        for (var i = 0; i < n; i++)
        {
            var a = l.Pts[(i + n - 1) % n];
            var b = l.Pts[i];
            var c = l.Pts[(i + 1) % n];
            double ux = b.X - a.X, uy = b.Y - a.Y, vx = c.X - b.X, vy = c.Y - b.Y;
            double lu = Math.Sqrt(ux * ux + uy * uy), lv = Math.Sqrt(vx * vx + vy * vy);
            if (!(lu > 0) || !(lv > 0)) continue;
            var turn = Math.Abs(Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy));
            if (turn > Chords.MaxStep + 1e-9 || turn < 1e-9) continue;
            // The circle through a corner turning `turn` between chords this long: its sagitta R(1 − cos(turn/2)), R = chord / (2 sin(turn/2)).
            var chord = Math.Max(lu, lv);
            sag = Math.Max(sag, chord / (2 * Math.Sin(turn / 2)) * (1 - Math.Cos(turn / 2)));
        }
        return Math.Max(tol, Math.Min(sag, Chords.Tolerance) * 1.01);
    }

    /// <summary>The region around p: [outline, …islands] (first-level islands first, then those nested in them), or null when no loop holds p.</summary>
    public static List<IReadOnlyList<Vec2>>? At(Vec2 p, IEnumerable<IReadOnlyList<Vec2>> loops)
    {
        var valid = new List<Loop>();
        foreach (var l in loops)
        {
            if (l.Count < 3) continue;
            var li = Info(l);
            var span = Math.Max(li.MaxX - li.MinX, li.MaxY - li.MinY);
            if (!(li.Area > span * span * 1e-12)) continue;
            if (valid.Any(v => Same(v, li))) continue;
            valid.Add(li);
        }
        // A loop holds p when p is inside it or on its outline, within how far its chords may stray from the curve they stand for
        // (forum topic 608: a click snapped onto a circle lies on the true arc, outside its chords). The smallest such loop is the
        // outline: a point on a circle drawn in a square fills the circle, not the ring round it.
        Loop? outer = null;
        foreach (var l in valid)
        {
            var most = Math.Max(Math.Max(l.MaxX - l.MinX, l.MaxY - l.MinY) * 1e-6, Chords.Tolerance * 1.01);
            if (p.X < l.MinX - most || p.X > l.MaxX + most || p.Y < l.MinY - most || p.Y > l.MaxY + most) continue;
            if (!Contains(l.Pts, p) && !OnBoundary(p, l, Slack(l))) continue;
            if (outer == null || l.Area < outer.Area) outer = l;
        }
        if (outer == null) return null;
        var candidates = valid.Where(l => l != outer && !Contains(l.Pts, p) && Inside(l, outer)).ToList();
        var holes = candidates.Where(l => !candidates.Any(o => o != l && Inside(l, o))).ToList();
        var nested = candidates.Where(l => !holes.Contains(l));
        return [outer.Pts, .. holes.Select(h => h.Pts), .. nested.Select(h => h.Pts)];
    }
}
