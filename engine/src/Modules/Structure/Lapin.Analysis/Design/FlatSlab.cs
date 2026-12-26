using Lapin.Geometry;

namespace Lapin.Analysis.Design;

/// <summary>The support at each end of one span of a virtual frame, which sets its total moments (Guía CE Figure 5.5.2.a).</summary>
public enum SpanEnds { OverColumns, PinnedExterior, Interior, SimplySupported }

/// <summary>Where a moment of a virtual frame is taken, which sets the strips' shares of it.</summary>
public enum FrameMoment { ExteriorSupport, InteriorSupport, Span }

/// <summary>A column of a flat slab as its frames read it: its centre in plan, its sizes along and across the grid's first axis (m), whether a beam frames into it.</summary>
public sealed record FlatSlabColumn(Vec2 At, double Along, double Across, bool Beam = false);

/// <summary>One strip's share of a section of a virtual frame: its width (m), its moment (kN·m/m) and the steel that takes it (m²/m).</summary>
public sealed record FlatSlabStrip(double Width, double M, double As);

/// <summary>
/// One section of a virtual frame, a support (numbered from 1 along it) or the span after that support: its total moment (kN·m, hogging at a support, sagging in a span) split
/// between the column strip and the middle strip. At an interior support, 9.4.1(2)'s steel over the column (m²/m) within
/// <see cref="ConcentratedHalf"/> either side of it; at an edge column, the moment the slab can transfer to it where that cuts
/// the frame's moment (<see cref="Limit"/>) or is exceeded by a cantilever's (<see cref="Over"/>).
/// </summary>
public sealed record FlatSlabSection(FrameMoment Kind, int Support, double Total, FlatSlabStrip Column, FlatSlabStrip Middle,
    double? Concentrated = null, double? ConcentratedHalf = null, double? Limit = null, double? Over = null);

/// <summary>
/// A virtual frame: a line of columns along one grid axis ("x" or "y"), the <see cref="Line"/>th of <see cref="Lines"/> across it, with
/// half the panels either side (the slab to its edge for an edge line), and its spans (m).
/// </summary>
public sealed record FlatSlabFrame(string Axis, int Line, int Lines, double Width, IReadOnlyList<double> Spans, IReadOnlyList<FlatSlabSection> Sections);

/// <summary>A flat slab's virtual frames, or why none are made (<see cref="Reason"/>).</summary>
public sealed record FlatSlabResult(double P, IReadOnlyList<FlatSlabFrame> Frames, bool UnevenSpans, string? Reason = null)
{
    public const string NotAGrid = "grid";
    /// <summary>The ultimate combination that gives <see cref="P"/>.</summary>
    public string Combination { get; init; } = "";
    public string CombinationName { get; init; } = "";
    /// <summary>The run's profile is Spain's, whose strip shares and total moments are the guide's (<see cref="FlatSlab.Shares"/>): the source line says so.</summary>
    public bool Spanish { get; init; }
    /// <summary>Walls carry this slab too: the frames read the columns only.</summary>
    public bool Walls { get; init; }
}

/// <summary>
/// The virtual-frame (equivalent-frame) method of a flat slab on columns: Code Estructural Anejo 19 / EN 1992-1-1 Annex I, with the
/// total and strip moments of the Guía de aplicación del Código Estructural a la edificación §5.5.2 (printed pages 59-60). It reads
/// the slab as a student's hand method does, beside the finite-element analysis the checks use.
/// </summary>
public static class FlatSlab
{
    /// <summary>A virtual frame's isostatic moment p a l²/8 (kN·m), p the load per unit area (kN/m²), a the frame's width and l its span (m).</summary>
    public static double IsostaticMoment(double p, double a, double l) => p * a * l * l / 8;

    /// <summary>One span's total moments as shares of its isostatic moment (kN·m): at the exterior support (the first one, for an interior span), in the span and at the interior support.</summary>
    public static (double Exterior, double Span, double Interior) TotalMoments(SpanEnds ends, double mIso) => ends switch
    {
        SpanEnds.OverColumns => (0.30 * mIso, 0.52 * mIso, 0.70 * mIso),
        SpanEnds.PinnedExterior => (0, 0.63 * mIso, 0.75 * mIso),
        SpanEnds.Interior => (0.65 * mIso, 0.35 * mIso, 0.65 * mIso),
        _ => (0, mIso, 0),
    };

    /// <summary>
    /// The strips' shares of a frame's moment, the concrete profile's (<see cref="ConcreteNdp.StripShares"/>): by default the middle
    /// of EN 1992-1-1 Table I.1's ranges for the column strip (60-80 % of a support moment, 50-70 % of a span's), the middle strip
    /// taking the rest; in the <c>es</c> profile the guide's Table 5.5.2.a (at the exterior support they add to 120 %, where Table
    /// A19.I.1 asks 100 %, on the safe side).
    /// </summary>
    public static (double Column, double Middle) Shares(ConcreteNdp ndp, FrameMoment at) => (ndp.StripShares, at) switch
    {
        (var x, FrameMoment.InteriorSupport) => (x.ColumnInterior, x.MiddleInterior),
        (var x, FrameMoment.ExteriorSupport) => (x.ColumnExterior, x.MiddleExterior),
        (var x, _) => (x.ColumnSpan, x.MiddleSpan),
    };

    /// <summary>A moment split between a column strip and a middle strip, per metre of each (kN·m/m), with a moment the column strip alone carries (kN·m).</summary>
    public static (double Column, double Middle) PerMetre(double total, (double Column, double Middle) shares, double columnWidth, double middleWidth, double columnExtra = 0) =>
        ((total * shares.Column + columnExtra) / columnWidth, total * shares.Middle / middleWidth);

    /// <summary>Figure A19.I.1: the column strip reaches a quarter of the shorter span either side of the column line, or the slab's edge when nearer.</summary>
    public static double ColumnStripSide(double half, double shorterSpan) => Math.Min(half, shorterSpan / 4);

    /// <summary>
    /// 9.4.1(2): half the support steel of the two strips, Σ(width × As)/2, goes within 0.125 of the panel width either side of the
    /// column (<paramref name="sides"/> 2, or 1 where the slab ends at the column line), and its area per metre over those bands.
    /// </summary>
    public static (double Required, double PerMetre) Concentrated((double Column, double Middle) widths, (double Column, double Middle) asPerMetre, int sides, double panel)
    {
        var required = (widths.Column * asPerMetre.Column + widths.Middle * asPerMetre.Middle) / 2;
        return (required, required / (sides * 0.125 * panel));
    }

    /// <summary>What the column strip still takes per metre past the concentrated bars: (strip width × As − the bars' area)/the width left.</summary>
    public static double RestOfColumnStrip(double stripWidth, double asColumn, double concentratedArea, double widthLeft) =>
        (stripWidth * asColumn - concentratedArea) / widthLeft;

    /// <summary>9.4.2(1)'s effective width of an edge column, be = c2 + y, and of a corner column, be = z + y/2 (m; Figure 9.9).</summary>
    public static double EffectiveWidth(bool corner, double c2, double y, double z) => corner ? z + y / 2 : c2 + y;

    /// <summary>Annex I.1.2(5): the moment a slab transfers to an edge or corner column without edge beams designed for torsion, 0.17 be d² fck (kN·m; be and d in m, fck in MPa).</summary>
    public static double TransferMoment(double be, double d, double fck) => 0.17 * be * d * d * fck * 1000;

    /// <summary>Column lines closer than this are one grid line (m): edge columns are often set in from the interior line by half their size.</summary>
    const double LineTolerance = 0.5;

    /// <summary>
    /// The frames along both axes of a level slab on columns: <paramref name="axis"/> the grid's first direction, p the ultimate load per
    /// unit area (kN/m²), dAlong and dAcross the top steel's effective depths along the two axes (m).
    /// </summary>
    public static FlatSlabResult Frames(IReadOnlyList<FlatSlabColumn> columns, IReadOnlyList<Vec2> outline, Vec2 axis, double p, double dAlong, double dAcross, ConcreteValues c)
    {
        var u = axis.Normalized();
        var v = u.Perp;
        var (uLines, iu) = GridLines(columns.Select(x => Vec2.Dot(x.At, u)).ToList());
        var (vLines, iv) = GridLines(columns.Select(x => Vec2.Dot(x.At, v)).ToList());
        var grid = new FlatSlabColumn?[uLines.Count, vLines.Count];
        var complete = uLines.Count >= 2 && vLines.Count >= 2 && columns.Count == uLines.Count * vLines.Count;
        for (var k = 0; complete && k < columns.Count; k++)
        {
            complete = grid[iu[k], iv[k]] == null;
            grid[iu[k], iv[k]] = columns[k];
        }
        if (!complete) return new FlatSlabResult(p, [], false, FlatSlabResult.NotAGrid);

        var frames = new List<FlatSlabFrame>();
        var uneven = Uneven(uLines) || Uneven(vLines);
        var spanish = c.Ndp.Name == ConcreteNdpAnnexes.SpainName;
        foreach (var alongU in new[] { true, false })
        {
            var (stations, lines) = alongU ? (uLines, vLines) : (vLines, uLines);
            var (e, f) = alongU ? (u, v) : (v, u);
            var d = alongU ? dAlong : dAcross;
            FlatSlabColumn ColumnAt(int i, int j) => alongU ? grid[i, j]! : grid[j, i]!;
            double Size(FlatSlabColumn x, bool alongFrame) => alongFrame == alongU ? x.Along : x.Across;
            // The slab past a line of columns, averaged over them: the outer half of an edge frame and the cantilever past an end column.
            double Beyond(int line, Vec2 way, bool acrossLine) => Enumerable.Range(0, acrossLine ? stations.Count : lines.Count)
                .Average(k => EdgeDistance(outline, (acrossLine ? ColumnAt(k, line) : ColumnAt(line, k)).At, way));

            var (below, above) = (Beyond(0, -f, true), Beyond(lines.Count - 1, f, true));
            var (before, after) = (Beyond(0, -e, false), Beyond(stations.Count - 1, e, false));
            for (var j = 0; j < lines.Count; j++)
            {
                var (first, last) = (j == 0, j == lines.Count - 1);
                var (halfLow, halfHigh) = (first ? below : (lines[j] - lines[j - 1]) / 2, last ? above : (lines[j + 1] - lines[j]) / 2);
                var (spanLow, spanHigh) = (first ? lines[j + 1] - lines[j] : lines[j] - lines[j - 1], last ? lines[j] - lines[j - 1] : lines[j + 1] - lines[j]);
                var width = halfLow + halfHigh;
                var n = stations.Count;
                var span = Enumerable.Range(0, n - 1).Select(i => stations[i + 1] - stations[i]).ToArray();
                var support = new double[n];
                var mid = new double[n - 1];
                for (var i = 0; i < n - 1; i++)
                {
                    var ends = n == 2 ? SpanEnds.SimplySupported : i == 0 || i == n - 2 ? SpanEnds.OverColumns : SpanEnds.Interior;
                    var mIso = IsostaticMoment(p, width, span[i]);
                    var (ext, sag, inner) = TotalMoments(ends, mIso);
                    // A single bay over columns has its edge columns' 0.30 at both ends, with the whole isostatic moment in the span.
                    if (ends == SpanEnds.SimplySupported) ext = inner = TotalMoments(SpanEnds.OverColumns, mIso).Exterior;
                    var (left, right) = i == n - 2 && n > 2 ? (inner, ext) : (ext, inner);
                    support[i] = Math.Max(support[i], left);
                    support[i + 1] = Math.Max(support[i + 1], right);
                    mid[i] = sag;
                }

                // The exterior supports: a slab past the column is a cantilever, and the column takes no more than 9.4.2(1) passes to it.
                var limit = new double?[n];
                var over = new double?[n];
                foreach (var i in new[] { 0, n - 1 })
                {
                    var past = i == 0 ? before : after;
                    var cantilever = p * width * past * past / 2;
                    support[i] = Math.Max(support[i], cantilever);
                    var column = ColumnAt(i, j);
                    if (column.Beam) continue; // An edge beam designed for torsion may carry more.
                    var (size, across) = (Size(column, true), Size(column, false));
                    var corner = first || last;
                    var be = Math.Min(width, EffectiveWidth(corner, across, past + size / 2, (first ? below : above) + across / 2));
                    var mt = TransferMoment(be, d, c.FckMpa);
                    if (support[i] <= mt) continue;
                    if (cantilever > mt) { over[i] = mt; continue; }
                    mid[i == 0 ? 0 : n - 2] += (support[i] - mt) / 2;
                    support[i] = mt;
                    limit[i] = mt;
                }

                var sections = new List<FlatSlabSection>();
                for (var i = 0; i < n; i++)
                {
                    var exterior = i == 0 || i == n - 1;
                    var shortest = Math.Min(i > 0 ? span[i - 1] : double.MaxValue, i < n - 1 ? span[i] : double.MaxValue);
                    var section = Section(exterior ? FrameMoment.ExteriorSupport : FrameMoment.InteriorSupport, i + 1, support[i], shortest)
                        with { Limit = limit[i], Over = over[i] };
                    if (!exterior)
                    {
                        var panel = Math.Min(shortest, Math.Min(spanLow, spanHigh));
                        var sides = (first ? 0 : 1) + (last ? 0 : 1);
                        var (_, perMetre) = Concentrated((section.Column.Width, section.Middle.Width), (section.Column.As, section.Middle.As), sides, panel);
                        section = section with { Concentrated = perMetre, ConcentratedHalf = 0.125 * panel };
                    }
                    sections.Add(section);
                    if (i < n - 1) sections.Add(Section(FrameMoment.Span, i + 1, mid[i], span[i]));
                }
                frames.Add(new FlatSlabFrame(Math.Abs(e.X) >= Math.Abs(e.Y) ? "x" : "y", j + 1, lines.Count, width, span, sections));

                FlatSlabSection Section(FrameMoment kind, int at, double total, double along)
                {
                    var low = ColumnStripSide(halfLow, Math.Min(along, spanLow));
                    var high = ColumnStripSide(halfHigh, Math.Min(along, spanHigh));
                    var (cw, mw) = (low + high, width - low - high);
                    var (mc, mm) = PerMetre(total, Shares(c.Ndp, kind), cw, mw);
                    return new FlatSlabSection(kind, at, total, new FlatSlabStrip(cw, mc, Steel(mc)), new FlatSlabStrip(mw, mm, Steel(mm)));
                }
            }

            double Steel(double m) => Math.Max(ConcreteDesign.Bending(m, 1, d, c.Edge, c).As, ConcreteDesign.MinAs(1, d, c));
        }
        return new FlatSlabResult(p, frames, uneven) { Spanish = spanish };
    }

    /// <summary>The grid lines of these coordinates and, for each, the line it lies on.</summary>
    static (List<double> Lines, int[] Of) GridLines(List<double> at)
    {
        var order = Enumerable.Range(0, at.Count).OrderBy(i => at[i]).ToList();
        var groups = new List<List<int>>();
        foreach (var i in order)
        {
            if (groups.Count == 0 || at[i] - at[groups[^1][^1]] > LineTolerance) groups.Add([]);
            groups[^1].Add(i);
        }
        var of = new int[at.Count];
        for (var g = 0; g < groups.Count; g++) foreach (var i in groups[g]) of[i] = g;
        return (groups.Select(g => g.Average(i => at[i])).ToList(), of);
    }

    /// <summary>Adjacent spans more than 15 % apart (CCIP-041's condition for its coefficient tables): the figure's shares suit them less.</summary>
    static bool Uneven(List<double> lines)
    {
        for (var i = 2; i < lines.Count; i++)
        {
            var (a, b) = (lines[i - 1] - lines[i - 2], lines[i] - lines[i - 1]);
            if (Math.Abs(a - b) > 0.15 * Math.Max(a, b)) return true;
        }
        return false;
    }

    /// <summary>The distance from a point inside the outline to it along a direction (m); 0 from a point on or past it.</summary>
    static double EdgeDistance(IReadOnlyList<Vec2> outline, Vec2 from, Vec2 way)
    {
        var best = double.MaxValue;
        for (var k = 0; k < outline.Count; k++)
        {
            var (a, b) = (outline[k], outline[(k + 1) % outline.Count]);
            var side = b - a;
            var det = way.X * -side.Y + way.Y * side.X;
            if (Math.Abs(det) < 1e-12) continue;
            var rel = a - from;
            var t = (rel.X * -side.Y + rel.Y * side.X) / det;
            var s = (way.X * rel.Y - way.Y * rel.X) / det;
            if (t >= -1e-9 && s is >= -1e-9 and <= 1 + 1e-9) best = Math.Min(best, Math.Max(0, t));
        }
        return best == double.MaxValue ? 0 : best;
    }
}
