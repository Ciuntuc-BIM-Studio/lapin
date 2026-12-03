using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A polyline's arc sides as code without the drafting's shapes reads them from JSON, and the arc sides of a symbol's or a title block's polyline item (forum topic 344, decision 998, stage 4): <c>bulges</c>, one a
/// point, as a drafted polyline has them (DXF's group 42: tan of a quarter of the side's turn, anticlockwise positive; 0 or none
/// straight). The item keeps them exact; they are laid in chords only where the item lands, by the one rule (<see cref="Chords"/>,
/// at the metres a unit of the item is there), and go to DXF as the polyline with its bulges (<see cref="PenPath"/>) and as arcs.
/// An item without <c>bulges</c> reads and draws as before.
/// </summary>
public static class ItemArcs
{
    /// <summary>The largest bulge an item takes (a side turning all but a hair of a whole circle).</summary>
    public const double MaxBulge = 1000;

    /// <summary>An item's bulges for its <paramref name="n"/> points (missing ones 0); null when every side is straight.</summary>
    public static List<double>? Of(JsonObject item, int n)
    {
        if (item["bulges"] is not JsonArray a) return null;
        var o = Enumerable.Range(0, n).Select(i => i < a.Count && Json.Number(a[i]) is { } b && double.IsFinite(b) && Math.Abs(b) > 1e-12 ? b : 0).ToList();
        return o.Any(b => b != 0) ? o : null;
    }

    /// <summary>Refuses an item's <c>bulges</c> that are not one finite number a point (at most <see cref="MaxBulge"/> either way).</summary>
    public static void Check(JsonObject item, int index, int points)
    {
        if (item["bulges"] is null) return;
        if (item["bulges"] is not JsonArray a || a.Count > points || a.Any(x => Json.Number(x) is not { } b || !double.IsFinite(b) || Math.Abs(b) > MaxBulge))
            throw new CommandException($"Item {index} (polyline): its bulges are one number a point, each at most {MaxBulge} either way.");
    }

    /// <summary>A bent side's arc: its centre, radius, the angle at its start and the signed angle it turns (as a drafted polyline's).</summary>
    public static (Vec2 C, double R, double From, double Sweep) Arc(Vec2 a, Vec2 b, double bulge)
    {
        var theta = 4 * Math.Atan(bulge);
        var chord = (b - a).Length;
        var r = chord / (2 * Math.Sin(Math.Abs(theta) / 2));
        var left = chord > 0 ? ((b - a) * (1 / chord)).Perp : new Vec2(0, 0);
        var c = (a + b) * 0.5 + left * (chord / 2 / Math.Tan(theta / 2));
        return (c, r, Math.Atan2(a.Y - c.Y, a.X - c.X), theta);
    }

    static int Sides(int n, bool closed) => closed ? n : Math.Max(0, n - 1);

    /// <summary>
    /// The points the item is drawn through: each arc side in chords by the one rule for an arc of its radius times
    /// <paramref name="metresPerUnit"/> (what a unit of the item is where it lands); a closed one does not repeat its first point.
    /// </summary>
    public static List<Vec2> Chorded(IReadOnlyList<Vec2> pts, IReadOnlyList<double> bulges, bool closed, double metresPerUnit)
    {
        if (pts.Count < 2) return [.. pts];
        var o = new List<Vec2> { pts[0] };
        for (var i = 0; i < Sides(pts.Count, closed); i++)
        {
            var (a, b) = (pts[i], pts[(i + 1) % pts.Count]);
            var bulge = i < bulges.Count ? bulges[i] : 0;
            if (Math.Abs(bulge) > 1e-12 && (b - a).Length > 1e-15)
            {
                var (c, r, from, sweep) = Arc(a, b, bulge);
                var n = Chords.Count(r * Math.Max(metresPerUnit, 1e-9), sweep, 2);
                for (var k = 1; k < n; k++) { var t = from + sweep * k / n; o.Add(c + new Vec2(Math.Cos(t), Math.Sin(t)) * r); }
            }
            o.Add(b);
        }
        if (closed && o.Count > 1) o.RemoveAt(o.Count - 1);
        return o;
    }

    /// <summary>
    /// <see cref="Chorded"/> (metres, the one rule) with a height at each point (forum topic 344, decision 998, stage 4): each vertex
    /// its own (<paramref name="zs"/>, one a vertex), an arc side's chords between its ends' heights in proportion to the length
    /// along the arc, a straight side's none between. A drafted polyline's <c>heights</c> on arc sides read this way everywhere.
    /// </summary>
    public static (List<Vec2> Pts, List<double> Zs) ChordedWithHeights(IReadOnlyList<Vec2> pts, IReadOnlyList<double> bulges, bool closed, IReadOnlyList<double> zs)
    {
        if (pts.Count < 2) return ([.. pts], [.. zs.Take(pts.Count)]);
        double Z(int i) => zs.Count == 0 ? 0 : zs[Math.Min(i, zs.Count - 1)];
        var o = new List<Vec2> { pts[0] };
        var oz = new List<double> { Z(0) };
        for (var i = 0; i < Sides(pts.Count, closed); i++)
        {
            var j = (i + 1) % pts.Count;
            var (a, b) = (pts[i], pts[j]);
            var (za, zb) = (Z(i), Z(j));
            var bulge = i < bulges.Count ? bulges[i] : 0;
            if (Math.Abs(bulge) > 1e-12 && (b - a).Length > 1e-15)
            {
                var (c, r, from, sweep) = Arc(a, b, bulge);
                var n = Chords.Count(r, sweep, 2);
                // Equal turns are equal lengths along the arc: the height goes up by the same step each.
                for (var k = 1; k < n; k++) { var t = from + sweep * k / n; o.Add(c + new Vec2(Math.Cos(t), Math.Sin(t)) * r); oz.Add(za + (zb - za) * k / n); }
            }
            o.Add(b);
            oz.Add(zb);
        }
        if (closed && o.Count > 1) { o.RemoveAt(o.Count - 1); oz.RemoveAt(oz.Count - 1); }
        return (o, oz);
    }

    /// <summary>The arc sides as the exact curves under their chords (DXF writes a cut one's chords as arcs).</summary>
    public static IEnumerable<PenCurve> Curves(IReadOnlyList<Vec2> pts, IReadOnlyList<double> bulges, bool closed)
    {
        for (var i = 0; i < Sides(pts.Count, closed); i++)
        {
            var (a, b) = (pts[i], pts[(i + 1) % pts.Count]);
            var bulge = i < bulges.Count ? bulges[i] : 0;
            if (Math.Abs(bulge) <= 1e-12 || (b - a).Length < 1e-15) continue;
            var (c, r, from, sweep) = Arc(a, b, bulge);
            yield return sweep >= 0 ? PenCurve.Arc(c, r, from, sweep) : PenCurve.Arc(c, r, from + sweep, -sweep);
        }
    }

    /// <summary>The polyline under its chords, for DXF's LWPOLYLINE: <paramref name="chords"/> as drawn (a closed one back to its first point).</summary>
    public static PenPath Path(IReadOnlyList<Vec2> pts, IReadOnlyList<double> bulges, bool closed, IReadOnlyList<Vec2> chords) =>
        new(pts, [.. Enumerable.Range(0, pts.Count).Select(i => i < bulges.Count ? bulges[i] : 0)], closed,
            closed && chords.Count > 1 && (chords[0] - chords[^1]).Length > 1e-12 ? [.. chords, chords[0]] : chords);
}
