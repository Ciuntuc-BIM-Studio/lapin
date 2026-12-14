using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Analysis.Design;

/// <summary>
/// The top steel a slab's rebar sets lay where the punching check needs it (GitHub #176): per plan direction, the bars per metre in
/// the strip 6.4.4(1) counts ρl over — the column's width plus 3d either side — and how deep those bars sit, read from the
/// <c>LapinRebarSet</c> elements the rebar module lays on the slab, as <c>DesignRun.ModelledBars</c> reads an ACI beam's bars. A set counts only in a top layer (T1, T2) and
/// only along x (0°) or y (90°) within <see cref="AngleTolerance"/>: a skew set's bars lie in neither direction the check assumes,
/// so it is left out and named in the surface's notes, as is a set whose region does not hold the column's strip. A set is measured
/// as the rebar module lays it: by its step, or by the spacing its count makes over the covered extent; its bars' own diameter and its region
/// are read, its legs ignored (a leg stands in the slab's depth, not in the ratio).
/// <para>
/// Nothing of the rebar module's types is referenced, only the class name and the attributes it writes, so the analysis module keeps
/// needing nothing but core (its module.json). A product without the rebar module therefore reads no sets and keeps the required
/// steel, as before.
/// </para>
/// </summary>
public static class ProvidedSlabSteel
{
    public const string Class = "LapinRebarSet";

    /// <summary>How far off 0° or 90° a set may run and still count as that direction: a detailer's half-degree, not a skew lay-up.</summary>
    public const double AngleTolerance = 1;

    /// <summary>The rebar module's default cover, for a set that names none and a project that sets none.</summary>
    public const double DefaultCover = 0.025;

    /// <summary>A set's bars, as the rebar module clamps its count (<c>RebarSets.MaxPositions</c>): a mistyped count never adds millions.</summary>
    const int MaxCount = 5_000;

    /// <summary>
    /// What the sets lay in a column's strip: the bars per metre in x and in y (null: no set reaches the column); how deep below the
    /// slab's top face those bars' axes sit in each direction, which is 6.4.4(1)'s effective depth read the other way (null: no set
    /// reaches the column that way); the sets left out for their angle, which hold at any column on the slab; and the names of the
    /// sets whose region does not hold this column's strip, which the caller tells only about the columns it checks.
    /// </summary>
    public sealed record Outcome(double? X, double? Y, double? DepthX, double? DepthY, IReadOnlyList<string> Skew, IReadOnlyList<string> Missed);

    /// <summary>
    /// The top steel at a column: the sets' bars per metre in the strip the column holds, in x from a set along 0° and in y from one
    /// along 90°, summed (a top-up set over the column adds to the main one). <paramref name="outline"/> is the slab's plan,
    /// <paramref name="width"/> and <paramref name="depth"/> the column's own extents along x and along y (its section turned into
    /// plan), <paramref name="cover"/> the project's rebar cover, and <paramref name="d"/> the slab's effective depth, which sets the strip.
    /// </summary>
    public static Outcome TopAt(IReadOnlyList<Entity> sets, IReadOnlyList<Vec2> outline, Vec2 centre, double width, double depth, double d, double cover)
        => At(sets, outline, centre, width, depth, d, cover, 'T');

    /// <summary>
    /// The bottom steel at a column, read as <see cref="TopAt"/> reads the top's: the bars of the sets in the bottom layers (B1,
    /// B2) that cross the column's strip in x (0°) or y (90°). 9.4.1(3) asks at least two bottom bars each way through an internal
    /// column and 9.10.2.3's internal ties are bottom bars made continuous there, so the check reads what is laid, not the design's need.
    /// </summary>
    public static Outcome BottomAt(IReadOnlyList<Entity> sets, IReadOnlyList<Vec2> outline, Vec2 centre, double width, double depth, double d, double cover)
        => At(sets, outline, centre, width, depth, d, cover, 'B');

    static Outcome At(IReadOnlyList<Entity> sets, IReadOnlyList<Vec2> outline, Vec2 centre, double width, double depth, double d, double cover, char face)
    {
        var skew = new List<string>();
        var missed = new List<string>();
        double? x = null, y = null, dx = null, dy = null;
        if (outline.Count < 3) return new Outcome(null, null, null, null, skew, missed);
        var strip = Strip(centre, width, depth, d);
        var (what, clause) = face == 'T' ? ("top", "6.4.4(1)") : ("bottom", "9.4.1(3)");
        foreach (var e in sets)
        {
            var layer = e.Str("layer") ?? "";
            if (layer.Length == 0 || layer[0] != face) continue;
            var angle = ((e.Num("angle") % 180) + 180) % 180;
            var dir = Math.Min(angle, 180 - angle) <= AngleTolerance ? 0 : Math.Abs(90 - angle) <= AngleTolerance ? 1 : -1;
            if (dir < 0)
            {
                skew.Add($"A {what} rebar set at {Math.Round(angle, 1).ToString(CultureInfo.InvariantCulture)}° is not read by the punching check ({clause} counts the bars in x and y): {Name(e)}.");
                continue;
            }
            var region = Region(e);
            if (region is { Count: >= 3 } && !Holds(region, strip, outline))
            {
                missed.Add(Name(e));
                continue;
            }
            if (Area(e, outline, dir, region, cover) is not { } a || !(a > 0)) continue;
            var at = Depth(e, cover, sets);
            if (dir == 0) { x = (x ?? 0) + a; dx = dx is { } was ? Math.Max(was, at) : at; }
            else { y = (y ?? 0) + a; dy = dy is { } way ? Math.Max(way, at) : at; }
        }
        return new Outcome(x, y, dx, dy, skew, missed);
    }

    /// <summary>
    /// How deep a set's bars' axes sit below the slab's top face (m), which is what 6.4.4(1)'s effective depth is measured to: the
    /// set's own cover (else the project's), half its bar, and the first layer's bar under it when it lies in the second (T2 sits on
    /// T1's bars) — the same inset <c>RebarSets.Lay</c> lays the bars at. A second layer with no first layer beside it sits on its own
    /// bar, as that code has it.
    /// </summary>
    static double Depth(Entity e, double projectCover, IReadOnlyList<Entity> sets)
    {
        var layer = e.Str("layer") ?? "";
        var bar = e.NumOrNull("diameter") ?? 0.012;
        var first = layer.EndsWith('2')
            ? sets.Where(o => o.Str("layer") == layer[..1] + "1").Select(o => o.NumOrNull("diameter")).FirstOrDefault(v => v != null) ?? bar
            : 0;
        return (e.NumOrNull("cover") ?? projectCover) + first + bar / 2;
    }

    /// <summary>
    /// A set's bars per metre across: one bar's area over the step, or over the spacing its count makes, the extent over count − 1
    /// (the rebar module puts the first and last bar on the extent's ends, Rebar3D.Spread, so n bars leave n − 1 spaces). The cover is
    /// the set's own before the project's, as the rebar module lays it; the first layer's diameter under a second one is not read,
    /// because it moves only that set's height in the slab (RebarSets.Lay's z), not the extent it is spread over across the bars.
    /// </summary>
    static double? Area(Entity e, IReadOnlyList<Vec2> outline, int dir, IReadOnlyList<Vec2>? region, double projectCover)
    {
        var cover = e.NumOrNull("cover") ?? projectCover;
        var bar = e.NumOrNull("diameter") ?? 0.012;
        var area = Math.PI * bar * bar / 4;
        if (e.Str("mode") != "count")
        {
            var step = e.NumOrNull("step") ?? 0.15;
            return step > 0 ? area / step : null;
        }
        var v = dir == 0 ? new Vec2(0, 1) : new Vec2(1, 0);
        var (v0, v1) = (outline.Min(p => Vec2.Dot(p, v)) + cover + bar / 2, outline.Max(p => Vec2.Dot(p, v)) - cover - bar / 2);
        if (region is { Count: >= 3 })
            (v0, v1) = (Math.Max(v0, region.Min(p => Vec2.Dot(p, v))), Math.Min(v1, region.Max(p => Vec2.Dot(p, v))));
        var count = Math.Clamp(Math.Round(e.Num("count", 10)), 1, MaxCount);
        // A single bar has no spacing: it is taken over the whole extent, on the safe side.
        return v1 - v0 > 1e-9 ? Math.Max(1, count - 1) * area / (v1 - v0) : null;
    }

    /// <summary>The strip 6.4.4(1) counts ρl over, at a column: its width and depth plus 3d either side, along the plan's axes.</summary>
    static Vec2[] Strip(Vec2 centre, double width, double depth, double d)
    {
        var (a, b) = (width / 2 + 3 * d, depth / 2 + 3 * d);
        return
        [
            new(centre.X - a, centre.Y - b), new(centre.X + a, centre.Y - b), new(centre.X + a, centre.Y + b), new(centre.X - a, centre.Y + b),
        ];
    }

    /// <summary>
    /// Whether a set's region holds the column's strip: 6.4.4(1) counts the bars over the column plus 3d either side, and at an edge
    /// or a corner column that strip runs past the slab's edge, where no bars are laid and none are asked for — the part the slab
    /// holds is what the region must cover, so a set over the whole slab counts at the columns on its perimeter too. Corners alone
    /// miss a region edge that runs through the held strip, so every corner of the held part is tested and no edge of the region
    /// may pass through its inside.
    /// </summary>
    static bool Holds(IReadOnlyList<Vec2> region, IReadOnlyList<Vec2> strip, IReadOnlyList<Vec2> slab)
    {
        const double Tol = 1e-9;
        // The corners of the part of the strip the slab holds: the strip's own corners in the slab, the slab's corners in the
        // strip, and where the two outlines cross.
        var held = new List<Vec2>();
        foreach (var p in strip) if (Polygon2.Contains(slab, p)) held.Add(p);
        foreach (var p in slab) if (Polygon2.Contains(strip, p)) held.Add(p);
        for (var i = 0; i < strip.Count; i++)
        {
            var (a, ab) = (strip[i], strip[(i + 1) % strip.Count] - strip[i]);
            for (var j = 0; j < slab.Count; j++)
            {
                var (c, cd) = (slab[j], slab[(j + 1) % slab.Count] - slab[j]);
                var den = Vec2.Cross(ab, cd);
                if (Math.Abs(den) < 1e-18) continue;
                var (t, u) = (Vec2.Cross(c - a, cd) / den, Vec2.Cross(c - a, ab) / den);
                if (t < -Tol || t > 1 + Tol || u < -Tol || u > 1 + Tol) continue;
                held.Add(a + ab * t);
            }
        }
        if (held.Count == 0) return false;
        // On the region's edge counts as inside: a set drawn along the slab's outline has its corners on the held strip's edge.
        if (held.Any(p => !Polygon2.Contains(region, p, 1e-6))) return false;
        // A region edge crossing the held strip leaves a band of it with no bars, which no corner shows.
        for (var i = 0; i < region.Count; i++)
        {
            var (a, ab) = (region[i], region[(i + 1) % region.Count] - region[i]);
            var ts = new List<double> { 0, 1 };
            foreach (var ring in new[] { strip, slab })
                for (var j = 0; j < ring.Count; j++)
                {
                    var (c, cd) = (ring[j], ring[(j + 1) % ring.Count] - ring[j]);
                    var den = Vec2.Cross(ab, cd);
                    if (Math.Abs(den) < 1e-18) continue;
                    var t = Vec2.Cross(c - a, cd) / den;
                    if (t > 0 && t < 1) ts.Add(t);
                }
            ts.Sort();
            for (var k = 0; k + 1 < ts.Count; k++)
            {
                if (ts[k + 1] - ts[k] < 1e-12) continue;
                var m = a + ab * ((ts[k] + ts[k + 1]) / 2);
                if (Inside(strip, m) && Inside(slab, m)) return false;
            }
        }
        return true;

        // Strictly inside a ring: not on its boundary, which a region drawn along the slab's edge runs on.
        static bool Inside(IReadOnlyList<Vec2> ring, Vec2 p) => Polygon2.Contains(ring, p) && Away(ring, p) > 1e-7;
    }

    static double Away(IReadOnlyList<Vec2> ring, Vec2 p)
    {
        var best = double.MaxValue;
        for (var i = 0; i < ring.Count; i++)
        {
            var (a, ab) = (ring[i], ring[(i + 1) % ring.Count] - ring[i]);
            var l2 = Vec2.Dot(ab, ab);
            var t = l2 < 1e-18 ? 0 : Math.Clamp(Vec2.Dot(p - a, ab) / l2, 0, 1);
            best = Math.Min(best, (p - (a + ab * t)).Length);
        }
        return best;
    }

    /// <summary>A set's own region in plan, as the rebar module writes it; null when it has none (the whole host).</summary>
    static IReadOnlyList<Vec2>? Region(Entity e) =>
        e.Attrs["region"] is JsonArray ra && ra.Count >= 3 ? ra.Select(Args.PointOf).ToList() : null;

    static string Name(Entity e) => string.IsNullOrWhiteSpace(e.Name) ? e.Id : e.Name;
}
