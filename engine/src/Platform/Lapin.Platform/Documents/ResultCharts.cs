using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Drawing.Documents;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform.Documents;

/// <summary>
/// A notebook result's chart (<c>lapin.out.chart</c>, decision 3503) drawn for a document (decision 3505): laid out exactly as the
/// Script panel lays it out (ui/src/modules/scripting/results.ts <c>chartDrawing</c> and <c>niceTicks</c>, ported here number for
/// number, in the same units of a 360 × 180 box), then put on paper as pens, so the preview, the PDF (vector) and the DOCX and
/// ODT (the pens' SVG and PNG the interface makes) print the chart the panel shows. A change to one layout is made to both;
/// the tests hold them to the same numbers.
/// </summary>
public static class ResultCharts
{
    public const double BoxW = 360, BoxH = 180;

    /// <summary>A bar of a bar chart (its top left, width and height, in the box's units) and its series.</summary>
    public sealed record Bar(double X, double Y, double W, double H, int Series);

    /// <summary>
    /// A chart laid out in a <c>W × H</c> box: the plot's box, per series its lines (runs of points, broken where a value is
    /// missing), its bars, and the ticks with their labels (numbers with at most two decimals, a point as their decimal mark).
    /// </summary>
    public sealed record Drawing(double W, double H, (double X0, double Y0, double X1, double Y1) Box, List<List<List<(double X, double Y)>>> Lines, List<Bar> Bars, List<(double Y, double Value)> YTicks, List<(double X, string Label)> XTicks);

    /// <summary>JavaScript's Math.round of v × 10, over 10: halves upward.</summary>
    static double R(double v) => Math.Floor(v * 10 + 0.5) / 10;

    /// <summary>Round numbers for an axis from <paramref name="lo"/> to <paramref name="hi"/>: about <paramref name="count"/> of them, at 1, 2 or 5 × 10ⁿ.</summary>
    public static List<double> NiceTicks(double lo, double hi, int count = 4)
    {
        var o = new List<double>();
        if (!double.IsFinite(lo) || !double.IsFinite(hi)) return o;
        if (hi == lo) hi = lo + 1;
        var raw = (hi - lo) / Math.Max(1, count);
        var p = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var f = raw / p;
        var step = (f < 1.5 ? 1 : f < 3 ? 2 : f < 7 ? 5 : 10) * p;
        for (var v = Math.Ceiling(lo / step - 1e-9) * step; v <= hi + step * 1e-9; v += step)
            o.Add(Math.Abs(v) < step * 1e-9 ? 0 : double.Parse(v.ToString("G12", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture));
        return o;
    }

    /// <summary>A number as a result shows it (results.ts <c>formatNumber</c>): at most <paramref name="digits"/> decimals, trailing zeros dropped, never "-0".</summary>
    public static string FormatNumber(double v, int digits = 3)
    {
        if (!double.IsFinite(v)) return "";
        string s;
        if (Math.Abs(v) >= 1e15 || (v != 0 && Math.Abs(v) < 1e-6)) s = v.ToString("0.000e+0", CultureInfo.InvariantCulture);
        else
        {
            s = Math.Round(v, digits, MidpointRounding.AwayFromZero).ToString("F" + digits, CultureInfo.InvariantCulture);
            if (s.Contains('.')) s = s.TrimEnd('0').TrimEnd('.');
        }
        return s == "-0" ? "0" : s;
    }

    static double? Num(JsonNode? n) => n is JsonValue v && v.GetValueKind() == System.Text.Json.JsonValueKind.Number && Json.Number(v) is { } d && double.IsFinite(d) ? d : null;

    /// <summary>The chart of a result's item laid out as the panel lays it out (<c>chartDrawing(c, w, h)</c>).</summary>
    public static Drawing Layout(JsonObject c, double w = BoxW, double h = BoxH)
    {
        var box = (X0: 44.0, Y0: 10.0, X1: w - 10, Y1: h - 24);
        var bar = (string?)c["chartKind"] == "bar";
        var x = c["x"] as JsonArray ?? [];
        var series = (c["y"] as JsonArray ?? []).Select(s => (s as JsonArray ?? []).Select(Num).ToList()).ToList();
        var n = x.Count;
        var numericX = n > 0 && x.All(v => Num(v) != null);
        var ys = series.SelectMany(s => s).OfType<double>().ToList();
        var lo = ys.Count > 0 ? ys.Min() : 0;
        var hi = ys.Count > 0 ? ys.Max() : 1;
        if (bar || (lo > 0 && lo < hi * 0.5)) lo = Math.Min(0, lo);
        if (bar) hi = Math.Max(0, hi);
        var yt = NiceTicks(lo, hi);
        if (yt.Count > 0) { lo = Math.Min(lo, yt[0]); hi = Math.Max(hi, yt[^1]); }
        if (hi == lo) hi = lo + 1;
        double Y(double v) => box.Y1 - (v - lo) / (hi - lo) * (box.Y1 - box.Y0);
        var xs = numericX ? x.Select(v => Num(v)!.Value).ToList() : Enumerable.Range(0, n).Select(i => (double)i).ToList();
        var xlo = numericX ? xs.Min() : 0;
        var xhi = numericX ? xs.Max() : Math.Max(1, n - 1);
        var band = (box.X1 - box.X0) / Math.Max(1, n);
        double X(int i) => bar || !numericX
            ? box.X0 + band * (i + 0.5)
            : box.X0 + (xhi == xlo ? 0.5 : (xs[i] - xlo) / (xhi - xlo)) * (box.X1 - box.X0);
        var lines = new List<List<List<(double, double)>>>();
        var bars = new List<Bar>();
        if (!bar)
        {
            foreach (var s in series)
            {
                var runs = new List<List<(double, double)>>();
                List<(double, double)>? run = null;
                for (var i = 0; i < s.Count && i < n; i++)
                {
                    if (s[i] is not { } v) { run = null; continue; }
                    if (run == null) runs.Add(run = []);
                    run.Add((R(X(i)), R(Y(v))));
                }
                lines.Add(runs);
            }
        }
        else
        {
            var k = Math.Max(1, series.Count);
            var bw = band * 0.8 / k;
            for (var si = 0; si < series.Count; si++)
                for (var i = 0; i < series[si].Count; i++)
                {
                    if (series[si][i] is not { } v) continue;
                    var bx = box.X0 + band * i + band * 0.1 + bw * si;
                    var top = Y(Math.Max(0, v));
                    var bottom = Y(Math.Min(0, v));
                    bars.Add(new Bar(R(bx), R(top), R(Math.Max(1, bw - 1)), R(Math.Max(0.5, bottom - top)), si));
                }
        }
        var every = Math.Max(1, (int)Math.Ceiling(n / 8.0));
        var xTicks = new List<(double, string)>();
        for (var i = 0; i < n; i += every)
        {
            var v = x[i];
            var label = Num(v) is { } d ? FormatNumber(d, 2) : v is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : "";
            xTicks.Add((R(X(i)), label));
        }
        return new Drawing(w, h, box, lines, bars, yt.Select(v => (R(Y(v)), v)).ToList(), xTicks);
    }

    /// <summary>The series' colours on paper (the panel's first is the theme's accent; on paper, this blue).</summary>
    public static readonly string[] Colours = ["#2f6fb3", "#3776ab", "#4e9a06", "#c4a000", "#75507b", "#ce5c00"];

    /// <summary>The height of the chart's texts on paper (mm, capitals).</summary>
    const double TextHeight = 2.0;

    /// <summary>
    /// The chart as a document's picture <paramref name="width"/> mm wide (its height as the box's), its labels with the
    /// document's decimal mark (<paramref name="decimal"/>), a legend under it when it has several named series.
    /// </summary>
    public static DocImage Picture(JsonObject c, double width, string key, string? caption, string @decimal = ".")
    {
        var d = Layout(c);
        var k = width / d.W;
        Vec2 P(double x, double y) => new(x * k, y * k);
        string L(string s) => @decimal == "." ? s : s.Replace(".", @decimal);
        var names = (c["series"] as JsonArray ?? []).Select(s => (string?)s ?? "").ToList();
        var legend = names.Count > 1;
        var h = (d.H + (legend ? 12 : 0)) * k;
        var pens = new List<Pen>();

        var grid = new Pen("CHART", "#c8c8c8", 0.1, null, null);
        foreach (var (y, _) in d.YTicks) grid.Segments.Add((P(d.Box.X0, y), P(d.Box.X1, y)));
        pens.Add(grid);
        var axis = new Pen("CHART", "#000000", 0.25, null, null);
        axis.Segments.Add((P(d.Box.X0, d.Box.Y1), P(d.Box.X1, d.Box.Y1)));
        axis.Segments.Add((P(d.Box.X0, d.Box.Y0), P(d.Box.X0, d.Box.Y1)));
        pens.Add(axis);

        for (var si = 0; si < d.Lines.Count; si++)
        {
            var line = new Pen("CHART", Colours[si % Colours.Length], 0.4, null, null);
            foreach (var run in d.Lines[si])
                for (var i = 0; i + 1 < run.Count; i++) line.Segments.Add((P(run[i].X, run[i].Y), P(run[i + 1].X, run[i + 1].Y)));
            if (line.Segments.Count > 0) pens.Add(line);
        }
        foreach (var group in d.Bars.GroupBy(b => b.Series))
        {
            var fill = new Pen("CHART", null, 0, Colours[group.Key % Colours.Length], null);
            foreach (var b in group) fill.Loops.Add([P(b.X, b.Y), P(b.X + b.W, b.Y), P(b.X + b.W, b.Y + b.H), P(b.X, b.Y + b.H)]);
            pens.Add(fill);
        }

        var texts = new Pen("CHART", "#000000", 0, null, null);
        foreach (var (y, v) in d.YTicks) texts.Texts.Add(new PenText(P(d.Box.X0 - 4, y), L(FormatNumber(v, 2)), TextHeight, 0, "end", "middle"));
        foreach (var (x, label) in d.XTicks) texts.Texts.Add(new PenText(P(x, d.Box.Y1 + 9), L(label), TextHeight, 0, "middle", "middle"));
        if (legend)
        {
            var at = d.Box.X0;
            for (var i = 0; i < names.Count; i++)
            {
                var swatch = new Pen("CHART", null, 0, Colours[i % Colours.Length], null);
                swatch.Loops.Add([P(at, d.H + 2), P(at + 6, d.H + 2), P(at + 6, d.H + 8), P(at, d.H + 8)]);
                pens.Add(swatch);
                texts.Texts.Add(new PenText(P(at + 9, d.H + 5), names[i], TextHeight, 0, "start", "middle"));
                at += 18 + names[i].Length * 5.5;
            }
        }
        pens.Add(texts);
        return new DocImage(key, width, h, pens, caption);
    }
}
