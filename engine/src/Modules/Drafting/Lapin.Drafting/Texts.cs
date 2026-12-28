using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Geometry;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>
/// Texts on a view (IfcAnnotation TEXT): at a point, in a text style, turned by an angle; with a leader (<c>leader</c>: its
/// arrow's point, then any bends, decision 620) a line from the arrow to the text's nearer side. On a sheet's paper its
/// <c>{…}</c> tokens are live, as a title block's (<c>{sheet.number}</c>, <c>{project.name}</c>); anywhere else it reads as typed.
/// <para>
/// Its lines are aligned (<c>align</c>, forum topic 148) left (as before), centred or right: without a width, on its point (the
/// point is their start, middle or end); with a width, in its box, which stays where it was drawn (from its point along the width).
/// </para>
/// </summary>
public static class Texts
{
    /// <summary>A text's alignments; none: left.</summary>
    public static readonly string[] Alignments = ["left", "center", "right"];

    /// <summary>Where the fields only a text has (its width, alignment, leader) apply: an annotation with a text.</summary>
    public static readonly IReadOnlyList<IReadOnlyDictionary<string, string[]>> OnTexts = [new Dictionary<string, string[]> { ["text"] = ["!"] }];

    /// <summary>A leader's field kind: taken off from the properties (null), never written there.</summary>
    public const string LeaderKind = "removeOnly";

    /// <summary>How far along its width a line's anchor is (0 left, ½ centre, 1 right), and the pen's anchor for it.</summary>
    public static (double Share, string Anchor) AlignOf(Entity t) => t.Str("align") switch
    {
        "center" => (0.5, "middle"),
        "right" => (1, "end"),
        _ => (0, "start"),
    };

    /// <summary>
    /// Where a text's point is on its box (GitHub issue 95): its nine points, row then column; none: as before, the first
    /// line's baseline at the alignment's side (or the box's left side with a width).
    /// </summary>
    public static readonly string[] Anchors = ["top-left", "top-center", "top-right", "middle-left", "middle-center", "middle-right", "bottom-left", "bottom-center", "bottom-right"];

    /// <summary>
    /// A text laid between two points as AutoCAD's TEXT does (in-app report #249): turned along them, its baseline from the first.
    /// <c>Align</c> (fit false): its height (paper mm) so that its widest line runs from one point to the other, its point the first.
    /// <c>Fit</c>: the height given (none: its style's), its line centred between the two; a line longer than the two are apart is
    /// made lower until it fits (Lapin's texts have no width factor to stretch them by, as AutoCAD's Fit does).
    /// </summary>
    public static (Vec2 At, double Angle, double Height, string? Align) Between(StyleBook book, string? textStyle, string body, double scale, Vec2 a, Vec2 b, bool fit, double? height)
    {
        var d = b - a;
        var length = Math.Sqrt(d.X * d.X + d.Y * d.Y);
        if (length < 1e-9) throw new CommandException("The two points are one: pick two points apart.");
        var p = new JsonObject();
        if (textStyle != null) p["textStyle"] = textStyle;
        if (height is { } given) p["o.height"] = given;
        var style = Standards.ResolveText(book, p);
        var mm = scale / 1000;
        var h = style.Height;
        // The widest line at the style's height, in metres on the view.
        var wide = body.Split('\n').Max(l => TextMeasure.Width(l.TrimEnd('\r'), h * mm, style.Font, style.Bold, style.Italic));
        if (wide <= 0) throw new CommandException("A text cannot be empty.");
        var angle = Math.Atan2(d.Y, d.X) * 180 / Math.PI;
        if (!fit) return (a, angle, Math.Round(h * length / wide, 3), null);
        if (wide > length) h = Math.Round(h * length / wide, 3);
        return (a + d * 0.5, angle, h, "center");
    }

    /// <summary>
    /// A text sized in the model (in-app report #377): the view scale its height is meant at (its height and its runs' are paper
    /// mm at 1:<c>modelScale</c>), so on a view at another scale it is drawn larger or smaller with the drawing, as a CAD
    /// program's text that is not annotative. None: annotative, as every text was before, its height on the paper whatever the
    /// view's scale. On a sheet's paper it has no meaning and is left out. Its frame's pen, margin and leader end stay paper sizes.
    /// </summary>
    public const string ModelScaleKey = "modelScale";

    /// <summary>
    /// How much larger a text is drawn on a view of scale <paramref name="viewScale"/> than its paper height (1: annotative, or
    /// at its own scale): its <see cref="ModelScaleKey"/> over the view's scale.
    /// </summary>
    public static double SizeFactor(Entity t, Entity view, double viewScale) =>
        t.NumOrNull(ModelScaleKey) is { } s && s > 0 && viewScale > 0 && !PaperViews.Is(view) ? s / viewScale : 1;

    /// <summary>A text style and a rich text's runs drawn <paramref name="k"/> times their paper height (a model-sized text's).</summary>
    static TextStyle Sized(TextStyle style, double k) => k == 1 ? style : style with { Height = style.Height * k };
    static IReadOnlyList<RichPara> Sized(IReadOnlyList<RichPara> paras, double k) => k == 1 ? paras
        : [.. paras.Select(p => p with { Runs = [.. p.Runs.Select(r => r.Height is { } h ? r with { Height = h * k } : r)] })];

    /// <summary>A text's own formatting, over its style's (GitHub issue 95): bold, italic, and the lines along its words.</summary>
    public static readonly string[] Decorations = ["underline", "overline", "strike"];

    /// <summary>The margin (paper mm) round a text's lines inside its frame or background when it has none of its own.</summary>
    public const double DefaultMargin = 1;

    /// <summary>A frame's pen (paper mm) when the text has none of its own.</summary>
    public const double DefaultFrameWeight = 0.25;

    /// <summary>How far under the baseline a box goes for the letters that hang below it (g, p, y), in the text's heights.</summary>
    public const double Descent = 0.25;

    /// <summary>A text's anchor as shares of its box's width (0 left … 1 right) and height (0 bottom … 1 top); null: none.</summary>
    public static (double X, double Y)? AnchorOf(Entity t) => t.Str("anchor") is { } a && Array.IndexOf(Anchors, a) is var i && i >= 0
        ? ((i % 3) * 0.5, 1 - (i / 3) * 0.5)
        : null;

    /// <summary>The style a text is written in: its style with its own height (<c>textHeight</c>), bold and italic over it.</summary>
    public static TextStyle StyleOf(ViewContext c, Entity t)
    {
        var style = Standards.ResolveText(c.Book, Dimensions.ParamsOf(t));
        if (t.Attrs["bold"] is JsonValue b && b.TryGetValue<bool>(out var bold)) style = style with { Bold = bold };
        if (t.Attrs["italic"] is JsonValue i && i.TryGetValue<bool>(out var italic)) style = style with { Italic = italic };
        return style;
    }

    /// <summary>
    /// A text laid out on its view (forum topic 409): its style, its height on the view (<see cref="H"/>, m), its lines as wrapped,
    /// the first line's baseline start (<see cref="Left"/>), its directions along and up (<see cref="U"/>, <see cref="N"/>), the
    /// lines' width (<see cref="W"/>), its own width if any, the margin, the step between lines, how far it reaches under the
    /// first baseline, and where each line sits across the width (<see cref="Share"/>, the pen's <see cref="Anchor"/>).
    /// </summary>
    public sealed record Layout(TextStyle Style, double H, List<string> Lines, Vec2 Left, Vec2 U, Vec2 N, double W, double? MaxW, double Margin, double LineStep, double Below, double Share, string Anchor)
    {
        /// <summary>The box round the lines and their margin: bottom left, bottom right, top right, top left.</summary>
        public Vec2[] Box()
        {
            var top = Left + N * (H + Margin);
            var bottom = Left - N * (Below + Margin);
            return [bottom - U * Margin, bottom + U * (W + Margin), top + U * (W + Margin), top - U * Margin];
        }
    }

    /// <summary>A text's layout on a view of <paramref name="mm"/> metres a paper millimetre, its body as drawn (tokens filled).</summary>
    public static Layout LayOut(TextStyle style, double mm, Entity t, string body)
    {
        var at = Args.PointOf(t.Attrs["at"]);
        var angle = t.Num("angle");
        var h = style.Height * mm;
        // Wrapped and boxed by the lines' printed widths (TextMeasure, the PDF's own).
        double Width(string l) => TextMeasure.Width(l, h, style.Font, style.Bold, style.Italic);
        var maxW = t.NumOrNull("width") is { } mw && mw > 0 ? mw : (double?)null;
        var lines = TextWrap.Lines(body, Width, maxW);
        var (u, n) = (new Vec2(Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180)), new Vec2(-Math.Sin(angle * Math.PI / 180), Math.Cos(angle * Math.PI / 180)));
        var lineStep = h * TextMeasure.LinePitch;
        var background = t.Str("background") is { Length: > 0 };
        var w = maxW ?? Math.Max(Width("x"), lines.Max(Width));
        var framed = t.Bool("frame");
        // The margin round the lines (paper mm): its own, else a millimetre when framed or filled, else none.
        var margin = (t.NumOrNull("margin") is { } m0 && m0 >= 0 ? m0 : framed || background ? DefaultMargin : 0) * mm;
        // How far the lines reach under the first one's baseline: the others, and the last one's hanging letters.
        var below = (lines.Count - 1) * lineStep + Descent * h;
        var (share, anchor) = AlignOf(t);
        var left = Anchored(t, at, u, n, w, maxW, margin, h, below, ref share, ref anchor);
        return new Layout(style, h, lines, left, u, n, w, maxW, margin, lineStep, below, share, anchor);
    }

    /// <summary>
    /// The first line's baseline start of lines <paramref name="w"/> wide, their first <paramref name="h"/> high, reaching
    /// <paramref name="below"/> under its baseline: from the text's point by its anchor, its width and its alignment.
    /// </summary>
    static Vec2 Anchored(Entity t, Vec2 at, Vec2 u, Vec2 n, double w, double? maxW, double margin, double h, double below, ref double share, ref string anchor)
    {
        if (AnchorOf(t) is { } an)
        {
            // Its point is that point of its box (lines and margin): the lines' left side and the first baseline found from it;
            // the lines justified as their alignment says, else as the anchor's column.
            if (t.Str("align") == null) (share, anchor) = an.X switch { 0.5 => (0.5, "middle"), 1.0 => (1.0, "end"), _ => (0.0, "start") };
            var (bw, bh) = (w + 2 * margin, h + below + 2 * margin);
            var corner = at - u * (an.X * bw) - n * (an.Y * bh);
            return corner + u * margin + n * (margin + below);
        }
        // Its box's left side: its point, or (no width of its own) moved back so that the point is the lines' middle or end.
        return maxW != null ? at : at - u * (share * w);
    }


    /// <summary>
    /// What a text's mark tells the interface (forum topic 409): where its lines' box is, to edit it in place over the drawing
    /// and to drag its sides. <c>x, y</c>: the lines' top left (view m); <c>w</c>: their width; <c>h</c>: a line's height (cap
    /// height, m); <c>pitch</c>: baseline to baseline; <c>lines</c>; <c>angle</c>; <c>width</c>: its own (null: none); its font,
    /// weight, slant and colour; its alignment; <c>left</c>, <c>right</c>: the middles of its box's sides (its grips).
    /// </summary>
    public static JsonObject BoxData(Layout l, double angle, string color, double? ownHeight = null)
    {
        static JsonArray P(Vec2 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6));
        var topLeft = l.Left + l.N * l.H;
        var mid = l.Left + l.N * ((l.H - l.Below) / 2);
        return new JsonObject
        {
            ["x"] = Math.Round(topLeft.X, 6), ["y"] = Math.Round(topLeft.Y, 6), ["w"] = Math.Round(l.W, 6), ["h"] = Math.Round(l.H, 6),
            ["pitch"] = Math.Round(l.LineStep, 6), ["lines"] = l.Lines.Count, ["angle"] = Math.Round(angle, 6),
            ["width"] = l.MaxW is { } mw ? Math.Round(mw, 6) : null,
            ["height"] = ownHeight ?? l.Style.Height, ["font"] = l.Style.Font, ["bold"] = l.Style.Bold, ["italic"] = l.Style.Italic, ["color"] = color,
            ["align"] = l.Anchor switch { "middle" => "center", "end" => "right", _ => "left" },
            ["left"] = P(mid - l.U * l.Margin), ["right"] = P(mid + l.U * (l.W + l.Margin)),
        };
    }

    /// <summary>A piece of a rich text's line: its words, where it starts along the line (view m), its run and its width.</summary>
    sealed record Piece(string Text, RichRun Run, double X, double Width, double FullWidth);

    /// <summary>A rich text's line: its paragraph, its pieces, its width (from its paragraph's indent), its height (the tallest run's, view m).</summary>
    sealed record RichLine(int Para, List<Piece> Pieces, double Width, double Height, bool First);

    /// <summary>The sub- and superscript's size (of the run's height) and how far it is raised or lowered (of the run's height).</summary>
    public const double ScriptSize = 0.6, SupRaise = 0.33, SubDrop = 0.25;

    /// <summary>How far each list or indent level stands in (the text style's heights).</summary>
    public const double IndentStep = 2;

    static double RunHeight(TextStyle style, RichRun r) => r.Height ?? style.Height;
    static bool RunBold(TextStyle style, RichRun r) => r.B || style.Bold;
    static bool RunItalic(TextStyle style, RichRun r) => r.I || style.Italic;
    static double PieceWidth(TextStyle style, RichRun r, string s, double mm) =>
        TextMeasure.Width(s, RunHeight(style, r) * (r.Sub || r.Sup ? ScriptSize : 1) * mm, style.Font, RunBold(style, r), RunItalic(style, r));

    /// <summary>
    /// A rich text's lines (forum topic 409): each paragraph's runs (tokens filled) cut at spaces and wrapped across runs at the
    /// box's width less its indent, each piece measured in its own height, weight and slant; a word wider than the width stands alone.
    /// </summary>
    static List<RichLine> RichLines(IReadOnlyList<RichPara> paras, TextStyle style, double mm, double? maxW, Func<string, string> fill)
    {
        var step = IndentStep * style.Height * mm;
        var lines = new List<RichLine>();
        for (var pi = 0; pi < paras.Count; pi++)
        {
            var p = paras[pi];
            var indent = (p.List != null ? p.Level + 1 : p.Level) * step;
            var avail = maxW is { } w ? Math.Max(step, w - indent) : double.PositiveInfinity;
            var tokens = p.Runs.SelectMany(r => Regex.Matches(fill(r.T), @"\S+\s*|\s+").Select(m => (Run: r, Text: m.Value))).ToList();
            var cur = new List<Piece>();
            var x = 0.0;
            var first = true;
            void Flush()
            {
                // The pieces of one run next to each other drawn as one text.
                var merged = new List<Piece>();
                foreach (var q in cur)
                    if (merged.Count > 0 && ReferenceEquals(merged[^1].Run, q.Run))
                        merged[^1] = merged[^1] with { Text = merged[^1].Text + q.Text, Width = q.X + q.Width - merged[^1].X, FullWidth = q.X + q.FullWidth - merged[^1].X };
                    else merged.Add(q);
                cur = merged;
                // The line's width: its last piece without its trailing spaces.
                var width = cur.Count == 0 ? 0 : cur[^1].X + cur[^1].Width;
                var height = cur.Count == 0 ? style.Height * mm : cur.Max(q => RunHeight(style, q.Run)) * mm;
                lines.Add(new RichLine(pi, cur, width, height, first));
                cur = [];
                x = 0;
                first = false;
            }
            foreach (var (run, text) in tokens)
            {
                var full = PieceWidth(style, run, text, mm);
                var bare = PieceWidth(style, run, text.TrimEnd(), mm);
                if (cur.Count > 0 && x + bare > avail + 1e-9) Flush();
                cur.Add(new Piece(text, run, x, bare, full));
                x += full;
            }
            Flush();
        }
        return lines;
    }

    /// <summary>
    /// A rich text drawn (forum topic 409): its lines as laid out, each piece its own pen text in its height, weight, slant and
    /// colour (a sub- or superscript smaller, lowered or raised), its lines along the words, list markers hanging at the indent;
    /// its box anchored as a plain text's. DXF writes it as one MTEXT with its formatting codes, from an empty first text.
    /// </summary>
    static Layout RichMarks(double mm, Func<string, string> fill, Entity t, ViewMark mk, TextStyle style, IReadOnlyList<RichPara> paras, string color)
    {
        var at = Args.PointOf(t.Attrs["at"]);
        var angle = t.Num("angle");
        var (u, n) = (new Vec2(Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180)), new Vec2(-Math.Sin(angle * Math.PI / 180), Math.Cos(angle * Math.PI / 180)));
        var maxW = t.NumOrNull("width") is { } mw && mw > 0 ? mw : (double?)null;
        var lines = RichLines(paras, style, mm, maxW, fill);
        var step = IndentStep * style.Height * mm;
        double IndentOf(RichPara p) => (p.List != null ? p.Level + 1 : p.Level) * step;
        // Baselines down from the first one: each line a pitch of its own height below the last.
        var drops = new double[lines.Count];
        for (var k = 1; k < lines.Count; k++) drops[k] = drops[k - 1] + TextMeasure.LinePitch * lines[k].Height;
        var h0 = lines[0].Height;
        var below = drops[^1] + Descent * lines[^1].Height;
        var w = maxW ?? Math.Max(TextMeasure.Width("x", style.Height * mm, style.Font, style.Bold, style.Italic), lines.Max(l => IndentOf(paras[l.Para]) + l.Width));
        var (share, anchor) = AlignOf(t);
        var framed = t.Bool("frame");
        var margin = (t.NumOrNull("margin") is { } m0 && m0 >= 0 ? m0 : framed || t.Str("background") is { Length: > 0 } ? DefaultMargin : 0) * mm;
        var left = Anchored(t, at, u, n, w, maxW, margin, h0, below, ref share, ref anchor);
        var markers = RichText.Markers(paras);
        // DXF's MTEXT: hung from the first line's top, from an empty text at the first baseline's start, as tall as that line.
        var mtext = new MText([.. lines.Select(l => string.Concat(l.Pieces.Select(q => q.Text)).TrimEnd())], maxW is { } bw && h0 > 0 ? bw / h0 : 0, style.Bold, style.Italic)
            { Rich = RichText.ForMText(paras, markers, style.Height, color), BaseHeight = style.Height };
        mk.Text(new PenText(left, "", h0 / mm, angle, "start", "bottom", style.Bold, style.Font, style.Italic) { Paragraph = mtext }, color);
        var shares = new Dictionary<string, double> { ["left"] = 0, ["center"] = 0.5, ["right"] = 1 };
        for (var k = 0; k < lines.Count; k++)
        {
            var line = lines[k];
            var p = paras[line.Para];
            var indent = IndentOf(p);
            var s = p.Align is { } pa ? shares[pa] : share;
            var baseAt = left - n * drops[k];
            var x0 = indent + s * (w - indent - line.Width);
            if (line.First && markers[line.Para] is { } marker)
                mk.Text(new PenText(baseAt + u * (p.Level * step), marker, style.Height, angle, "start", "bottom", style.Bold, style.Font, style.Italic) { PartOf = mtext }, color);
            for (var j = 0; j < line.Pieces.Count; j++)
            {
                var q = line.Pieces[j];
                var r = q.Run;
                var rh = RunHeight(style, r);
                var lift = r.Sup ? SupRaise * rh : r.Sub ? -SubDrop * rh : 0;
                var from = baseAt + u * (x0 + q.X) + n * (lift * mm);
                var text = j == line.Pieces.Count - 1 ? q.Text.TrimEnd() : q.Text;
                var drawn = r.Sub || r.Sup ? rh * ScriptSize : rh;
                var runColor = r.Color ?? color;
                if (text.Trim().Length > 0)
                    mk.Text(new PenText(from, text, drawn, angle, "start", "bottom", RunBold(style, r), style.Font, RunItalic(style, r)) { PartOf = mtext }, runColor);
                // Its lines along the words, as long as the piece (the spaces between words too, not those ending the line).
                var lw = j == line.Pieces.Count - 1 ? q.Width : q.FullWidth;
                var dh = drawn * mm;
                var pen = Math.Max(0.13, drawn * 0.07);
                foreach (var (on, up) in new[] { (r.U, -0.15 * dh), (r.O, 1.2 * dh), (r.S, 0.5 * dh) })
                    if (on && lw > 0) mk.Line(from + n * up, from + u * lw + n * up, "TEXT", pen, runColor);
            }
        }
        return new Layout(style, h0, [.. lines.Select(l => string.Concat(l.Pieces.Select(q => q.Text)))], left, u, n, w, maxW, margin, TextMeasure.LinePitch * style.Height * mm, below, share, anchor);
    }

    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        foreach (var source in c.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "TEXT" && x.Str("viewId") == c.View.Id))
        {
            var mark = Mark(c, source, default);
            // Levelled in a plan that adjusts its annotations (forum topic 641): a label the plan may nudge clear of others (decision 4830).
            if (c.LabelAxis != 0 && source.Num("angle") == 0) mark.Label = Spot(c, source, mark);
            yield return mark;
        }
    }

    /// <summary>A levelled text's place for the nudging (<see cref="LabelNudges"/>): its box (its pick lines), moved by hand or not, drawn again moved.</summary>
    static LabelSpot? Spot(ViewContext c, Entity source, ViewMark mark)
    {
        var box = mark.Lines.Where(l => l.Layer == "PICK").Select(l => l.A).Take(4).ToList();
        if (box.Count < 4) return null;
        return new LabelSpot(box, source.Bool(LabelNudges.ByHandKey), by =>
        {
            var again = Mark(c, source, by);
            again.Label = Spot(c, source, again) is { } s ? s with { Redraw = _ => null } : null;
            return again;
        });
    }

    /// <summary>A text as the view draws it, its point moved by <paramref name="nudge"/> (a levelled label parted from another; zero: where it is).</summary>
    static ViewMark Mark(ViewContext c, Entity source, Vec2 nudge)
    {
        {
            // Render a transient layout so frames, rich runs and hit geometry share one basis.
            var t = source;
            if ((c.LabelAxis != 0 && source.Num("angle") == 0) || nudge != default)
            {
                var attrs = source.CloneAttrs();
                if (c.LabelAxis != 0 && source.Num("angle") == 0) attrs["angle"] = c.LabelAxis;
                if (nudge != default) { var p = Args.PointOf(source.Attrs["at"]) + nudge; attrs["at"] = new JsonArray(p.X, p.Y); }
                t = source.With(attrs: attrs);
            }
            // A model-sized text drawn at its scale's size (report #377); the box the editor reads keeps its own paper height.
            var own = StyleOf(c, t);
            var factor = SizeFactor(t, c.View, c.Scale);
            var style = Sized(own, factor);
            var at = Args.PointOf(t.Attrs["at"]);
            var angle = t.Num("angle");
            // A formatted text (forum topic 409) laid out by its runs; a plain one exactly as before.
            if (RichText.Of(t) is { } rich)
            {
                var rmk = new ViewMark(t.Id) { Masks = t.Str("background") is { Length: > 0 } };
                var rcolor = style.Color ?? "#000000";
                var rl = RichMarks(c.Mm, x => PaperViews.Fill(c, x), t, rmk, style, Sized(rich, factor), rcolor);
                Finish(t, rmk, rl, at, angle, rcolor, t.Str("background") is { Length: > 0 } rbg ? rbg : null, t.Bool("frame"), c.Mm, style.LeaderEnd, own.Height);
                return rmk;
            }
            var body = PaperViews.Fill(c, t.Str("text") ?? "");
            var l = LayOut(style, c.Mm, t, body);
            var (h, lines, u, n, w, maxW, margin, lineStep, left) = (l.H, l.Lines, l.U, l.N, l.W, l.MaxW, l.Margin, l.LineStep, l.Left);
            var (share, anchor) = (l.Share, l.Anchor);
            double Width(string s) => TextMeasure.Width(s, h, style.Font, style.Bold, style.Italic);
            var background = t.Str("background") is { Length: > 0 } bg ? bg : null;
            var mk = new ViewMark(t.Id) { Masks = background != null };
            var color = style.Color ?? "#000000";
            var framed = t.Bool("frame");
            // The paragraph DXF writes as one MTEXT, from the first line (decision 1310).
            var paragraph = new MText(lines, maxW is { } bw0 && h > 0 ? bw0 / h : 0, style.Bold, style.Italic);
            var decor = Decorations.Where(t.Bool).ToArray();
            var pen = Math.Max(0.13, style.Height * 0.07);
            for (var k = 0; k < lines.Count; k++)
            {
                var baseAt = left - n * (k * lineStep);
                var line = new PenText(baseAt + u * (share * w), lines[k], style.Height, angle, anchor, "bottom", style.Bold, style.Font, style.Italic)
                    { Paragraph = k == 0 ? paragraph : null, PartOf = k == 0 ? null : paragraph };
                // Its lines along the words (underline, overline, strikethrough), drawn as the text's own lines so PDF, DXF and the screen show them alike.
                if (decor.Length > 0 && lines[k].Length > 0)
                {
                    var lw = Width(lines[k]);
                    var from = baseAt + u * (share * (w - lw));
                    foreach (var d in decor)
                    {
                        var up = d switch { "underline" => -0.15 * h, "overline" => 1.2 * h, _ => 0.5 * h };
                        mk.Line(from + n * up, from + u * lw + n * up, "TEXT", pen, color);
                    }
                }
                mk.Text(line, color);
            }
            Finish(t, mk, l, at, angle, color, background, framed, c.Mm, style.LeaderEnd, own.Height);
            return mk;
        }
    }

    /// <summary>A text's box (what a click hits, its frame, its background), its snap, its leader and what it tells the interface.</summary>
    static void Finish(Entity t, ViewMark mk, Layout l, Vec2 at, double angle, string color, string? background, bool framed, double mmPerPaper, string? leaderEnd, double ownHeight)
    {
        var (h, u, n, w, margin, left) = (l.H, l.U, l.N, l.W, l.Margin, l.Left);
        // Its box: the lines (their hanging letters too) and its margin; what a click hits, its frame, its background.
        var box = l.Box();
        if (background != null)
        {
            // Under its own lines, over the model's: it masks what is drawn behind the text (issue 95).
            mk.Fills.Add(([box], background));
            mk.Hit = ([box], true);
        }
        if (framed)
        {
            var weight = t.NumOrNull("frameWeight") is { } fw && fw > 0 ? fw : DefaultFrameWeight;
            mk.Polyline(box, true, "TEXT-FRAME", weight, t.Str("frameColor") is { Length: > 0 } fc ? fc : color);
        }
        for (var i = 0; i < 4; i++) mk.Lines.Add((box[i], box[(i + 1) % 4], "PICK", 0, "none", null));
        mk.Snaps.Add(at);
        if (Leader(t) is { Count: > 0 } leader)
        {
            // To the side the leader comes from, at the first line's middle, a millimetre off the text (or off its frame).
            var last = leader[^1];
            var right = Vec2.Dot(last - left, u) > w / 2;
            var off = mmPerPaper + margin;
            var attach = left + n * (h / 2) + (right ? u * (w + off) : u * -off);
            var run = new List<Vec2>(leader) { attach };
            for (var i = 0; i + 1 < run.Count; i++) mk.Line(run[i], run[i + 1], "LEADER", 0.18, color);
            var tip = run[0];
            var dir = run[1] - tip;
            if (dir.Length > 1e-12)
            {
                var d = dir * (1 / dir.Length);
                var side = new Vec2(-d.Y, d.X);
                LeaderEnd(mk, leaderEnd, tip, d, side, mmPerPaper, color);
            }
            mk.Snaps.Add(tip);
        }
        mk.Data = new JsonObject { ["textBox"] = BoxData(l, angle, color, ownHeight) };
    }

    /// <summary>A leader end's size on the paper (mm): the filled arrow's length, as it always was; the others take it too.</summary>
    public const double LeaderEndSize = 2.5;

    /// <summary>
    /// A note's leader end at <paramref name="tip"/> (forum topic 560, decision 3870), <paramref name="d"/> the
    /// leader's direction from it, <paramref name="side"/> across: its text style's or its own (<c>leaderEnd</c>). A filled
    /// arrow (none said: as every note was drawn before), else a dimension's terminator (<see cref="DimArrow"/>): an open
    /// arrow, a filled dot, a tick (its pen a dimension tick's), or nothing.
    /// </summary>
    static void LeaderEnd(ViewMark mk, string? kind, Vec2 tip, Vec2 d, Vec2 side, double mmPerPaper, string color)
    {
        var s = LeaderEndSize * mmPerPaper;
        switch (kind)
        {
            case "open": DimArrow.Draw(mk, "arrow", s, tip, d, side, 0.18, DimStyle.DefaultTickWeight, color, "LEADER"); break;
            case "dot": DimArrow.Draw(mk, "dot", s, tip, d, side, 0.18, DimStyle.DefaultTickWeight, color, "LEADER", fillDot: true); break;
            case "tick": DimArrow.Draw(mk, "tick", s, tip, d, side, 0.18, DimStyle.DefaultTickWeight, color, "LEADER"); break;
            case "none": break;
            default:
            {
                var half = 0.8 * mmPerPaper;
                mk.Fills.Add(([new[] { tip, tip + d * s + side * half, tip + d * s - side * half }], color));
                break;
            }
        }
    }

    /// <summary>The style a text is written in, from the project's standards (a command's, with no view drawn).</summary>
    public static TextStyle StyleOf(StyleBook book, Entity t)
    {
        var style = Standards.ResolveText(book, Dimensions.ParamsOf(t));
        if (t.Attrs["bold"] is JsonValue b && b.TryGetValue<bool>(out var bold)) style = style with { Bold = bold };
        if (t.Attrs["italic"] is JsonValue i && i.TryGetValue<bool>(out var italic)) style = style with { Italic = italic };
        return style;
    }

    /// <summary>A text and its view's metres a paper millimetre; the layout as a command reads it (its tokens filled on a sheet's paper).</summary>
    static (Entity View, Layout Layout) Laid(IQueryContext q, Entity t)
    {
        var view = Views.Find(q.Model, t.Str("viewId") ?? "") ?? throw new CommandException("The text has lost its view.");
        var scale = view.NumOrNull("scale") ?? 100;
        var mm = scale / 1000;
        var resolve = PaperViews.Is(view) ? PaperViews.Tokens(q, view) : null;
        string Fill(string s) => resolve != null && s.Contains('{') ? TitleBlocks.Fill(s, resolve) : s;
        var k = SizeFactor(t, view, scale);
        var style = Sized(StyleOf(DraftingResources.Book(q.Model), t), k);
        // A formatted text's box is its runs' (forum topic 409).
        if (RichText.Of(t) is { } rich) return (view, RichMarks(mm, Fill, t, new ViewMark(t.Id), style, Sized(rich, k), style.Color ?? "#000000"));
        return (view, LayOut(style, mm, t, Fill(t.Str("text") ?? "")));
    }

    /// <summary>The narrowest a text's box is dragged to: its height (a letter or two).</summary>
    public static double MinWidth(Layout l) => l.H;

    /// <summary>
    /// A text's box side dragged to <paramref name="to"/> (forum topic 409): its width from there to the other side, which stays
    /// where it is, its point moved so the box keeps its place by its anchor; a text without a width takes one. Its attributes
    /// changed; the text itself unchanged.
    /// </summary>
    public static JsonObject Resized(Layout l, Entity t, string side, Vec2 to)
    {
        var along = Vec2.Dot(to - l.Left, l.U);
        double from, width;
        if (side == "left") { from = Math.Min(along + l.Margin, l.W - MinWidth(l)); width = l.W - from; }
        else if (side == "right") { from = 0; width = Math.Max(MinWidth(l), along - l.Margin); }
        else throw new CommandException("Which side of the box: left or right?");
        var at = Args.PointOf(t.Attrs["at"]);
        // The lines' left side moved by `from`; with an anchor, its point moved as the anchor's share of the width's change too.
        var moved = AnchorOf(t) is { } an ? at + l.U * (from + an.X * (width - l.W)) : l.Left + l.U * from;
        var attrs = t.CloneAttrs();
        attrs["at"] = new JsonArray(Math.Round(moved.X, 9), Math.Round(moved.Y, 9));
        attrs["width"] = Math.Round(width, 9);
        return attrs;
    }

    /// <summary>The name a text goes by in the browser: its first 24 characters.</summary>
    public static string NameOf(string body) => body.Length > 24 ? body[..24] + "…" : body;

    public static void Register(IModuleRegistry r)
    {
        // How texts are sized (in-app report #377): {ids, size: "model"|"paper"} → null, one undo step. "model": each in the model,
        // its height meant at its view's present scale (so nothing moves now; on another scale it grows or shrinks with the
        // drawing); "paper": annotative again, its height on the paper whatever the scale. A text on a sheet's paper stays as it is.
        r.Command("setTextSize", "Text size", (ctx, a) =>
        {
            var size = (string?)a["size"] is "model" or "paper" ? (string)a["size"]! : throw new CommandException("A text is sized on the paper or in the model.");
            var ids = a["ids"] is JsonArray ia ? ia.Select(x => (string?)x).OfType<string>().ToList() : (string?)a["id"] is { } one ? [one] : [];
            var texts = ids.Select(ctx.Model.Get).Where(x => x is { Class: IfcClass.Annotation, PredefinedType: "TEXT" }).Cast<Entity>().ToList();
            if (texts.Count == 0) throw new CommandException("Pick one or more texts.");
            foreach (var t in texts)
            {
                var view = Views.Find(ctx.Model, t.Str("viewId") ?? "");
                if (view == null || PaperViews.Is(view)) continue;
                var attrs = t.CloneAttrs();
                if (size == "model") attrs[ModelScaleKey] = view.NumOrNull("scale") ?? 100; else attrs.Remove(ModelScaleKey);
                ctx.Replace(t.With(attrs: attrs));
            }
            return null;
        });

        // A text's box side dragged on the drawing (forum topic 409): {id, side: left|right, to: [x, y]} → null, one undo step.
        r.Command("setTextWidth", "Text width", (ctx, a) =>
        {
            var t = ctx.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.Annotation, PredefinedType: "TEXT" } x ? x : throw new CommandException("Not a text.");
            var (_, l) = Laid(ctx.Query, t);
            ctx.Replace(t.With(attrs: Resized(l, t, (string?)a["side"] ?? "", Args.PointOf(a["to"]))));
            return null;
        });

        // Texts and tags placed by hand let move again (forum topic 641, decision 4913): {ids} → {cleared}, one undo step. Their
        // placedByHand mark goes, so a levelled plan nudges them clear of others as any label; their points stay as they are.
        // Other elements in the selection are passed over; a selection with no text or tag is refused.
        r.Command("letLabelsMove", "Let labels move", (ctx, a) =>
        {
            var labels = Args.Ids(a).Select(ctx.Model.Get).Where(x => x is { Class: IfcClass.Annotation, PredefinedType: "TEXT" or "TAG" }).Cast<Entity>().ToList();
            if (labels.Count == 0) throw new CommandException("Pick one or more texts or tags.");
            var cleared = 0;
            foreach (var t in labels)
            {
                if (!t.Bool(LabelNudges.ByHandKey)) continue;
                var attrs = t.CloneAttrs();
                attrs.Remove(LabelNudges.ByHandKey);
                ctx.Replace(t.With(attrs: attrs));
                cleared++;
            }
            return new JsonObject { ["cleared"] = cleared };
        });

        // A text edited in place (forum topic 409): {id, text, rich?, textStyle?, side?, to?} → null, one undo step: its words and
        // their formatting (paragraphs of runs; plain words take a formatting that no longer says them off), its style, and its
        // box's side dragged while it was edited.
        r.Command("editText", "Edit text", (ctx, a) =>
        {
            var t = ctx.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.Annotation, PredefinedType: "TEXT" } x ? x : throw new CommandException("Not a text.");
            var attrs = t.CloneAttrs();
            // Its words, and their formatting when given (forum topic 409): `text` stays the plain words.
            var body = RichText.Write(attrs, (string?)a["text"], a["rich"]);
            // Its style, the whole text's ("" or null: the default).
            if (a.ContainsKey("textStyle")) { if ((string?)a["textStyle"] is { Length: > 0 } ts) attrs["textStyle"] = ts; else attrs.Remove("textStyle"); }
            var edited = t.With(name: NameOf(body), attrs: attrs);
            if ((string?)a["side"] is { } side)
            {
                var (_, l) = Laid(ctx.Query, edited);
                edited = edited.With(attrs: Resized(l, edited, side, Args.PointOf(a["to"])));
            }
            ctx.Replace(edited);
            return null;
        });

        // What a new text is written in on a view (forum topic 409: the editor opens at the text's size before it exists):
        // {viewId, textStyle?, textHeight?} → {mm: view m a paper mm, height (paper mm), font, bold, italic, color}.
        r.Query("drafting.textDefaults", (q, a) =>
        {
            var view = Views.Find(q.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("There is no such view.");
            var p = new JsonObject();
            if (((string?)a["textStyle"] ?? ToolDefaults.Style(q.Model, "textStyle")) is { } ts) p["textStyle"] = ts;
            if (Json.Number(a["textHeight"]) is { } th && th > 0) p["o.height"] = th;
            var style = Standards.ResolveText(DraftingResources.Book(q.Model), p);
            return new JsonObject
            {
                ["mm"] = (view.NumOrNull("scale") ?? 100) / 1000, ["height"] = style.Height, ["font"] = style.Font, ["bold"] = style.Bold,
                ["italic"] = style.Italic, ["color"] = style.Color ?? "#000000",
            };
        });
    }

    /// <summary>The highest a text's (or a run's) height may be, paper mm (as addText and the rich text's runs refuse above it).</summary>
    public const double MaxHeight = 500;

    /// <summary>
    /// A text's sizes grown or shrunk by SCALE (in-app report #305, decisions 3310–3312), its point carried by the caller: its
    /// height (paper mm on its view, so its size on the view goes by the same factor: written as its own <c>textHeight</c>, its
    /// style's when it had none), its box's width (view m), its own margin (paper mm) and each rich run's own height, all by
    /// |<paramref name="k"/>|. A negative factor is a half turn about the centre, as a symbol's is: its angle turns by 180°.
    /// Its frame's pen stays (a pen is a pen whatever the size, as every shape's). Refused when a height would pass
    /// <see cref="MaxHeight"/>.
    /// </summary>
    public static void Scale(JsonObject attrs, Entity t, StyleBook book, double k)
    {
        var f = Math.Abs(k);
        double Grown(double h)
        {
            var n = Math.Round(h * f, 4);
            if (n > MaxHeight) throw new CommandException($"„{t.Name}” would be {n:0.##} mm high on paper; a text is at most {MaxHeight:0} mm.");
            return n;
        }
        attrs["textHeight"] = Grown(Standards.ResolveText(book, Dimensions.ParamsOf(t)).Height);
        if (t.NumOrNull("width") is { } w && w > 0) attrs["width"] = Math.Round(w * f, 9);
        if (t.NumOrNull("margin") is { } m && m >= 0) attrs["margin"] = Math.Round(m * f, 4);
        if (attrs[RichText.Key] is JsonArray paras)
            foreach (var run in paras.OfType<JsonObject>().SelectMany(p => p["runs"] as JsonArray ?? []).OfType<JsonObject>())
                if (Json.Number(run["height"]) is { } rh) run["height"] = Math.Round(Grown(rh), 3);
        if (k < 0) attrs["angle"] = Math.Round(((Json.Number(attrs["angle"]) ?? 0) + 180) % 360, 9);
    }

    /// <summary>A text's leader: its arrow's point first, then its bends (view coordinates); empty without one.</summary>
    public static List<Vec2> Leader(Entity t) =>
        t.Attrs["leader"] is JsonArray a ? [.. a.Select(Args.TryPoint).OfType<Vec2>()] : [];

    /// <summary>Split text on newlines and optionally word-wrap each paragraph to <paramref name="maxW"/> (metres): <see cref="TextWrap.Lines"/>.</summary>
    public static List<string> WrapLines(string body, double charW, double? maxW) => TextWrap.Lines(body, charW, maxW);
}
